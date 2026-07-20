using System;
using System.Collections.Generic;
using System.IO;
using ObliteratusAI.Workspace;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ObliteratusAI.UI
{
    /// <summary>
    /// Tabbed text editor over the session's open documents: selection
    /// (shift+arrows and mouse drag) with copy/cut, find-in-file,
    /// per-token syntax coloring, and a Run action that hands the active
    /// file to the process runner. Tokens draw as separately positioned
    /// monospace labels, never rich text, so file content cannot be
    /// misparsed as markup.
    /// </summary>
    internal sealed class CodeEditorPanel : IWorkspacePanel
    {
        private const float TabHeight = 32f;
        private const float TabWidth = 152f;
        private const float LineHeight = 19f;
        private const float GutterWidth = 46f;
        private const int TokenCacheCap = 800;

        private static readonly string[] WelcomeLines =
        {
            "<color=#5C6370>// obliteratus code — workspace shell</color>",
            "<color=#C678DD>const</color> workspace = <color=#61AFEF>link</color>(<color=#98C379>\"~/Projects/…\"</color>);",
            "",
            "workspace.<color=#61AFEF>on</color>(<color=#98C379>\"linked\"</color>, () => {",
            "    explorer.<color=#61AFEF>mount</color>(workspace.tree);",
            "    agent.<color=#61AFEF>ready</color>(<color=#98C379>\"dispatch jobs from this terminal\"</color>);",
            "});",
            "",
            "<color=#5C6370>// link a folder to begin</color>"
        };

        private readonly WorkspaceSession session;
        private readonly WorkspaceProcessRunner processRunner;
        private readonly Action focusTerminal;
        private readonly Dictionary<string, List<SyntaxToken>> tokenCache =
            new Dictionary<string, List<SyntaxToken>>();

        private Rect lastTextRect;
        private float charWidth;
        private bool dragSelecting;
        private string languagePath;
        private SyntaxHighlighter.Language language;
        private readonly Dictionary<string, (string display, int[] map)> layoutCache =
            new Dictionary<string, (string, int[])>();
        private readonly ScrollbarState scrollbar = new ScrollbarState();
        private float nextExternalPollAt;
        private float lastClickAt;
        private Vector2 lastClickPointer;
        private int clickStreak;

        private bool findActive;
        private bool replaceMode;
        private int findFocus;
        private string findQuery = string.Empty;
        private string replaceQuery = string.Empty;
        private int findTotal;
        private int cachedFindVersion = -1;
        private string cachedFindQuery;
        private bool gotoActive;
        private string gotoText = string.Empty;

        public CodeEditorPanel(
            WorkspaceSession session,
            WorkspaceProcessRunner processRunner,
            Action focusTerminal)
        {
            this.session = session;
            this.processRunner = processRunner;
            this.focusTerminal = focusTerminal;
        }

        public bool FindActive => findActive || gotoActive;

        public void CloseFind()
        {
            findActive = false;
            replaceMode = false;
            findFocus = 0;
            gotoActive = false;
            gotoText = string.Empty;
        }

        /// <summary>Line-comment prefix for the active language, used by
        /// the ⌘/ toggle.</summary>
        private string CommentPrefix()
        {
            if (language == null)
            {
                return null;
            }
            return language.LineComment ?? (language.HashComment ? "#" : null);
        }

        /// <summary>Tab-aware display layout: expands tabs to 4-column
        /// stops for rendering and maps buffer columns to display columns
        /// so caret, clicks, and selection stay aligned (review item C3).</summary>
        private (string display, int[] map) LayoutOf(string line)
        {
            if (line.IndexOf('\t') < 0)
            {
                return (line, null);
            }
            if (layoutCache.TryGetValue(line, out (string, int[]) cached))
            {
                return cached;
            }
            if (layoutCache.Count > TokenCacheCap)
            {
                layoutCache.Clear();
            }
            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            int[] map = new int[line.Length + 1];
            for (int i = 0; i < line.Length; i++)
            {
                map[i] = builder.Length;
                if (line[i] == '\t')
                {
                    builder.Append(' ', 4 - builder.Length % 4);
                }
                else
                {
                    builder.Append(line[i]);
                }
            }
            map[line.Length] = builder.Length;
            (string, int[]) layout = (builder.ToString(), map);
            layoutCache[line] = layout;
            return layout;
        }

        private static int DisplayColumn(int[] map, int bufferColumn, int lineLength)
        {
            return map == null
                ? bufferColumn
                : map[Mathf.Clamp(bufferColumn, 0, lineLength)];
        }

        private static int BufferColumn(int[] map, int lineLength, int displayColumn)
        {
            if (map == null)
            {
                return displayColumn;
            }
            for (int i = lineLength; i >= 0; i--)
            {
                if (map[i] <= displayColumn)
                {
                    return i;
                }
            }
            return 0;
        }

        public void HandleInput(WorkspaceUiContext ui)
        {
            OpenDocument document = session.Active;
            if (document == null || ui.PromptActive)
            {
                return;
            }

            // External-change guard (review C2): agents and other editors
            // touch the linked folder while this editor is open.
            if (Time.unscaledTime >= nextExternalPollAt)
            {
                nextExternalPollAt = Time.unscaledTime + 2f;
                string change = session.PollExternalChange();
                if (change != null)
                {
                    ui.Notify(change);
                }
            }

            if (ui.FindChord || ui.ReplaceChord)
            {
                findActive = true;
                replaceMode |= ui.ReplaceChord;
                findFocus = 0;
                gotoActive = false;
                if (document.HasSelection)
                {
                    document.GetSelectionBounds(
                        out int sl, out int sc, out int el, out int ec);
                    if (sl == el)
                    {
                        findQuery = document.Lines[sl].Substring(sc, ec - sc);
                    }
                }
            }
            if (ui.GotoChord)
            {
                gotoActive = true;
                gotoText = string.Empty;
                findActive = false;
            }
            if (ui.RunChord)
            {
                TriggerRun(ui);
            }

            if (gotoActive)
            {
                HandleGotoInput(ui, document);
                return;
            }
            if (findActive)
            {
                HandleFindInput(ui, document);
                return;
            }

            if (ui.SaveChord)
            {
                string error = session.SaveActive();
                ui.Notify(error ?? $"Saved {document.DisplayName}.");
                if (error == null)
                {
                    session.RefreshGitStatus();
                }
            }
            if (ui.PasteChord)
            {
                document.InsertText(GUIUtility.systemCopyBuffer);
            }
            if (ui.CopyChord)
            {
                GUIUtility.systemCopyBuffer = document.CopyText();
                ui.Notify("Copied.");
            }
            if (ui.CutChord)
            {
                GUIUtility.systemCopyBuffer = document.CutText();
            }
            if (ui.SelectAllChord)
            {
                document.SelectAll();
            }
            if (ui.CommentChord)
            {
                string prefix = CommentPrefix();
                if (prefix != null)
                {
                    document.ToggleComment(prefix);
                }
                else
                {
                    ui.Notify("No comment style known for this file type.");
                }
            }
            if (ui.DeleteLineChord)
            {
                document.DeleteLine();
            }
            if (ui.InsertLineChord)
            {
                document.InsertLineBelow();
            }
            if (ui.UndoChord && !document.Undo())
            {
                ui.Notify("Nothing to undo.");
            }
            if (ui.RedoChord && !document.Redo())
            {
                ui.Notify("Nothing to redo.");
            }
            if (ui.CloseTabChord)
            {
                RequestClose(document, ui);
                if (session.Active != document)
                {
                    return;
                }
            }

            foreach (char character in ui.TypedText)
            {
                document.TypeChar(character, autoClose: true);
            }
            if (ui.Fired.Contains(Key.Enter) && !ui.InsertLineChord)
            {
                document.NewLine();
            }
            if (ui.Fired.Contains(Key.Tab))
            {
                document.InsertText("\t");
            }
            if (ui.Fired.Contains(Key.Backspace))
            {
                if (ui.AltHeld)
                {
                    document.DeleteWordLeft();
                }
                else
                {
                    document.Backspace();
                }
            }
            if (ui.Fired.Contains(Key.Delete))
            {
                document.DeleteForward();
            }
            if (ui.Fired.Contains(Key.LeftArrow))
            {
                document.PrepareMove(ui.ShiftHeld);
                if (ui.AltHeld)
                {
                    document.MoveWordLeft();
                }
                else
                {
                    document.MoveLeft();
                }
            }
            if (ui.Fired.Contains(Key.RightArrow))
            {
                document.PrepareMove(ui.ShiftHeld);
                if (ui.AltHeld)
                {
                    document.MoveWordRight();
                }
                else
                {
                    document.MoveRight();
                }
            }
            if (ui.Fired.Contains(Key.UpArrow))
            {
                if (ui.AltHeld)
                {
                    document.MoveLineVertical(-1);
                }
                else
                {
                    document.PrepareMove(ui.ShiftHeld);
                    document.MoveVertical(-1);
                }
            }
            if (ui.Fired.Contains(Key.DownArrow))
            {
                if (ui.AltHeld)
                {
                    document.MoveLineVertical(1);
                }
                else
                {
                    document.PrepareMove(ui.ShiftHeld);
                    document.MoveVertical(1);
                }
            }
            if (ui.Fired.Contains(Key.Home))
            {
                document.PrepareMove(ui.ShiftHeld);
                document.MoveHome();
            }
            if (ui.Fired.Contains(Key.End))
            {
                document.PrepareMove(ui.ShiftHeld);
                document.MoveEnd();
            }
            if (ui.Fired.Contains(Key.PageUp))
            {
                document.PrepareMove(ui.ShiftHeld);
                document.MoveVertical(-18);
            }
            if (ui.Fired.Contains(Key.PageDown))
            {
                document.PrepareMove(ui.ShiftHeld);
                document.MoveVertical(18);
            }

            if (lastTextRect.Contains(ui.Pointer))
            {
                document.ScrollY = WorkspaceWidgets.ScrollByWheel(
                    document.ScrollY,
                    ui.ConsumeScroll(lastTextRect),
                    LineHeight,
                    Mathf.Max(
                        0f,
                        document.Lines.Count * LineHeight + 10f - lastTextRect.height));
            }
        }

        private void HandleGotoInput(WorkspaceUiContext ui, OpenDocument document)
        {
            foreach (char character in ui.TypedText)
            {
                if (char.IsDigit(character) && gotoText.Length < 6)
                {
                    gotoText += character;
                }
            }
            if (ui.Fired.Contains(Key.Backspace) && gotoText.Length > 0)
            {
                gotoText = gotoText.Substring(0, gotoText.Length - 1);
            }
            if (ui.Fired.Contains(Key.Enter) && gotoText.Length > 0
                && int.TryParse(gotoText, out int lineNumber))
            {
                document.ClearSelection();
                document.PlaceCaret(lineNumber - 1, 0);
                document.FollowCaret = true;
                CloseFind();
            }
        }

        private void ReplaceCurrent(OpenDocument document, WorkspaceUiContext ui)
        {
            if (findQuery.Length == 0)
            {
                return;
            }
            if (document.HasSelection
                && string.Equals(
                    document.GetSelectedText(), findQuery,
                    StringComparison.OrdinalIgnoreCase))
            {
                document.DeleteSelection();
                document.InsertText(replaceQuery);
            }
            FindNext(document, 1);
        }

        private void HandleFindInput(WorkspaceUiContext ui, OpenDocument document)
        {
            foreach (char character in ui.TypedText)
            {
                if (character < ' ' || character == '\x7F')
                {
                    continue;
                }
                if (findFocus == 0)
                {
                    findQuery += character;
                }
                else
                {
                    replaceQuery += character;
                }
            }
            if (ui.Fired.Contains(Key.Backspace))
            {
                if (findFocus == 0 && findQuery.Length > 0)
                {
                    findQuery = findQuery.Substring(0, findQuery.Length - 1);
                }
                else if (findFocus == 1 && replaceQuery.Length > 0)
                {
                    replaceQuery = replaceQuery.Substring(0, replaceQuery.Length - 1);
                }
            }
            if (replaceMode && ui.Fired.Contains(Key.Tab))
            {
                findFocus = 1 - findFocus;
            }
            if (ui.Fired.Contains(Key.Enter) && findQuery.Length > 0)
            {
                if (replaceMode && findFocus == 1)
                {
                    ReplaceCurrent(document, ui);
                }
                else
                {
                    FindNext(document, ui.ShiftHeld ? -1 : 1);
                }
            }
        }

        private void FindNext(OpenDocument document, int direction)
        {
            int lineCount = document.Lines.Count;
            int startLine = document.CaretLine;
            int startColumn = direction > 0
                ? document.CaretColumn
                : Mathf.Max(0, document.CaretColumn - findQuery.Length - 1);

            for (int step = 0; step <= lineCount; step++)
            {
                int lineIndex = ((startLine + step * direction) % lineCount + lineCount)
                    % lineCount;
                string line = document.Lines[lineIndex];
                int from = step == 0
                    ? Mathf.Clamp(startColumn, 0, line.Length)
                    : direction > 0 ? 0 : line.Length;
                int match = direction > 0
                    ? line.IndexOf(findQuery, from, StringComparison.OrdinalIgnoreCase)
                    : line.LastIndexOf(
                        findQuery,
                        Mathf.Clamp(from, 0, Mathf.Max(0, line.Length - 1)),
                        StringComparison.OrdinalIgnoreCase);
                if (match >= 0)
                {
                    document.SelectRange(
                        lineIndex, match, lineIndex, match + findQuery.Length);
                    return;
                }
            }
        }

        private void RefreshFindCount(OpenDocument document)
        {
            if (cachedFindVersion == document.Version && cachedFindQuery == findQuery)
            {
                return;
            }
            cachedFindVersion = document.Version;
            cachedFindQuery = findQuery;
            findTotal = 0;
            if (findQuery.Length == 0)
            {
                return;
            }
            foreach (string line in document.Lines)
            {
                int index = 0;
                while ((index = line.IndexOf(
                    findQuery, index, StringComparison.OrdinalIgnoreCase)) >= 0)
                {
                    findTotal++;
                    index += findQuery.Length;
                }
            }
        }

        private void TriggerRun(WorkspaceUiContext ui)
        {
            OpenDocument document = session.Active;
            if (document == null)
            {
                ui.Notify("Open a file to run.");
                return;
            }
            RunnerRegistry.Runner runner = RunnerRegistry.ForFile(document.FullPath);
            if (runner == null)
            {
                ui.Notify($"No runner for {Path.GetExtension(document.FullPath)} files.");
                return;
            }
            string saveError = session.SaveActive();
            if (saveError != null)
            {
                ui.Notify(saveError);
                return;
            }
            string stageError = RunnerRegistry.TryCreateStages(
                runner, document.FullPath, session.RootPath, out ProcessStage[] stages);
            if (stageError != null)
            {
                ui.Notify(stageError);
                return;
            }
            string startError = processRunner.Start(
                document.DisplayName, stages, session.RootPath);
            if (startError != null)
            {
                ui.Notify(startError);
                return;
            }
            focusTerminal?.Invoke();
            ui.Notify(runner.IsTwoStage
                ? $"Compiling {document.DisplayName}…"
                : $"Running {document.DisplayName}…");
        }

        public void Draw(Rect rect, WorkspaceUiContext ui)
        {
            Rect content = WorkspaceTheme.DrawCard(rect, null);
            if (charWidth <= 0f)
            {
                charWidth = WorkspaceTheme.CodePlain
                    .CalcSize(new GUIContent("0123456789")).x / 10f;
            }

            if (session.Documents.Count == 0)
            {
                DrawWelcome(content);
                return;
            }

            DrawTabs(content, ui);
            GUI.DrawTexture(
                new Rect(content.x, content.y + TabHeight, content.width, 1f),
                WorkspaceTheme.BorderTex);
            DrawDocument(content, ui);
            if (findActive)
            {
                DrawFindBar(content, ui);
            }
            if (gotoActive)
            {
                DrawGotoBar(content);
            }
        }

        private void DrawGotoBar(Rect content)
        {
            Rect bar = new Rect(content.xMax - 240f, content.y + TabHeight + 7f, 230f, 28f);
            GUI.DrawTexture(bar, WorkspaceTheme.AccentTex);
            GUI.DrawTexture(
                new Rect(bar.x + 1f, bar.y + 1f, bar.width - 2f, bar.height - 2f),
                WorkspaceTheme.InputTex);
            string caret = Time.unscaledTime % 1f < 0.55f ? "▏" : " ";
            GUI.Label(
                new Rect(bar.x + 10f, bar.y, bar.width - 20f, bar.height),
                "go to line: " + gotoText + caret,
                WorkspaceTheme.InputText);
        }

        private void DrawTabs(Rect content, WorkspaceUiContext ui)
        {
            // Tabs shrink when many are open so the strip never overflows.
            float tabWidth = Mathf.Clamp(
                (content.width - 96f) / Mathf.Max(1, session.Documents.Count),
                88f,
                TabWidth);
            for (int i = 0; i < session.Documents.Count; i++)
            {
                OpenDocument document = session.Documents[i];
                Rect tab = new Rect(content.x + i * tabWidth, content.y, tabWidth, TabHeight);
                bool isActive = i == session.ActiveIndex;
                if (isActive)
                {
                    GUI.DrawTexture(tab, WorkspaceTheme.TabActiveTex);
                    GUI.DrawTexture(
                        new Rect(tab.x, tab.y, tab.width, 2f), WorkspaceTheme.AccentTex);
                }
                else if (tab.Contains(ui.Pointer))
                {
                    GUI.DrawTexture(tab, WorkspaceTheme.HoverTex);
                }

                string label = document.DisplayName + (document.Dirty ? " ●" : "");
                GUI.Label(tab, label, isActive ? WorkspaceTheme.Tab : WorkspaceTheme.TabMuted);

                if (isActive)
                {
                    Rect close = new Rect(tab.xMax - 22f, tab.y + 7f, 18f, 18f);
                    bool closeHovered = close.Contains(ui.Pointer);
                    if (closeHovered)
                    {
                        GUI.DrawTexture(close, WorkspaceTheme.HoverTex);
                    }
                    GUI.Label(close, "✕", WorkspaceTheme.TabMuted);
                    if (ui.Clicked(close, closeHovered))
                    {
                        RequestClose(document, ui);
                    }
                    continue;
                }
                if (ui.Clicked(tab))
                {
                    session.ActiveIndex = i;
                }
            }

            OpenDocument active = session.Active;
            if (active != null
                && RunnerRegistry.ForFile(active.FullPath) != null
                && session.IsLinked)
            {
                Rect run = new Rect(content.xMax - 76f, content.y + 5f, 66f, 22f);
                if (ui.Button(run, processRunner.IsRunning ? "Running…" : "▶ Run",
                    accent: !processRunner.IsRunning,
                    labelStyle: WorkspaceTheme.SmallButtonLabel)
                    && !processRunner.IsRunning)
                {
                    TriggerRun(ui);
                }
            }
        }

        private void RequestClose(OpenDocument document, WorkspaceUiContext ui)
        {
            if (document.Dirty && Time.unscaledTime > document.PendingCloseUntil)
            {
                document.PendingCloseUntil = Time.unscaledTime + 3.5f;
                ui.Notify("Unsaved changes — close again to discard.");
                return;
            }
            session.CloseActive();
        }

        private List<SyntaxToken> TokensFor(string line)
        {
            if (tokenCache.TryGetValue(line, out List<SyntaxToken> cached))
            {
                return cached;
            }
            if (tokenCache.Count > TokenCacheCap)
            {
                tokenCache.Clear();
            }
            List<SyntaxToken> tokens = SyntaxHighlighter.Tokenize(line, language);
            tokenCache[line] = tokens;
            return tokens;
        }

        private void DrawDocument(Rect content, WorkspaceUiContext ui)
        {
            OpenDocument document = session.Active;
            if (document == null)
            {
                return;
            }

            if (languagePath != document.FullPath)
            {
                languagePath = document.FullPath;
                language = SyntaxHighlighter.ForFile(document.FullPath);
                tokenCache.Clear();
            }

            lastTextRect = new Rect(
                content.x,
                content.y + TabHeight + 1f,
                content.width,
                content.height - TabHeight - 1f);

            float maxScroll = Mathf.Max(
                0f, document.Lines.Count * LineHeight - lastTextRect.height + 10f);
            document.ScrollY = Mathf.Clamp(document.ScrollY, 0f, maxScroll);
            if (document.FollowCaret)
            {
                float caretY = document.CaretLine * LineHeight;
                if (caretY < document.ScrollY)
                {
                    document.ScrollY = caretY;
                }
                else if (caretY > document.ScrollY + lastTextRect.height - LineHeight * 2f)
                {
                    document.ScrollY = caretY - lastTextRect.height + LineHeight * 2f;
                }
                document.FollowCaret = false;
            }

            string caretLineText = document.Lines[document.CaretLine];
            (string _, int[] caretMap) = LayoutOf(caretLineText);
            float caretX = DisplayColumn(
                caretMap, document.CaretColumn, caretLineText.Length) * charWidth;
            float textViewWidth = lastTextRect.width - GutterWidth - 24f;
            if (caretX - document.ScrollX > textViewWidth)
            {
                document.ScrollX = caretX - textViewWidth;
            }
            else if (caretX < document.ScrollX)
            {
                document.ScrollX = Mathf.Max(0f, caretX - textViewWidth * 0.25f);
            }

            Rect textClickRect = new Rect(
                lastTextRect.x, lastTextRect.y,
                lastTextRect.width - 12f, lastTextRect.height);
            if (ui.Clicked(textClickRect))
            {
                if (findActive || gotoActive)
                {
                    CloseFind();
                }
                PlaceCaretAtPointer(document, ui.Pointer);
                float now = Time.unscaledTime;
                bool nearLast =
                    (ui.Pointer - lastClickPointer).sqrMagnitude < 36f;
                clickStreak = now - lastClickAt < 0.35f && nearLast
                    ? clickStreak + 1
                    : 1;
                lastClickAt = now;
                lastClickPointer = ui.Pointer;
                if (clickStreak >= 3)
                {
                    document.SelectRange(
                        document.CaretLine, 0,
                        document.CaretLine,
                        document.Lines[document.CaretLine].Length);
                    dragSelecting = false;
                }
                else if (clickStreak == 2)
                {
                    document.SelectWordAtCaret();
                    dragSelecting = false;
                }
                else
                {
                    document.BeginMouseSelection();
                    dragSelecting = true;
                }
            }
            if (dragSelecting)
            {
                if (ui.PointerHeld && session.Active == document)
                {
                    PlaceCaretAtPointer(document, ui.Pointer);
                }
                else
                {
                    dragSelecting = false;
                }
            }

            GUI.BeginGroup(lastTextRect);
            int firstLine = Mathf.Max(0, Mathf.FloorToInt(document.ScrollY / LineHeight));
            int lastLine = Mathf.Min(
                document.Lines.Count - 1,
                firstLine + Mathf.CeilToInt(lastTextRect.height / LineHeight) + 1);

            float caretRowY = document.CaretLine * LineHeight - document.ScrollY + 6f;
            GUI.DrawTexture(
                new Rect(0f, caretRowY, lastTextRect.width, LineHeight),
                WorkspaceTheme.RailActiveTex);

            bool hasSelection = document.HasSelection;
            int selStartLine = 0, selStartCol = 0, selEndLine = 0, selEndCol = 0;
            if (hasSelection)
            {
                document.GetSelectionBounds(
                    out selStartLine, out selStartCol, out selEndLine, out selEndCol);
            }

            for (int i = firstLine; i <= lastLine; i++)
            {
                float y = i * LineHeight - document.ScrollY + 6f;
                string line = document.Lines[i];
                (string display, int[] map) = LayoutOf(line);

                if (hasSelection && i >= selStartLine && i <= selEndLine)
                {
                    int fromCol = DisplayColumn(
                        map, i == selStartLine ? selStartCol : 0, line.Length);
                    int toCol = i == selEndLine
                        ? DisplayColumn(map, selEndCol, line.Length)
                        : display.Length;
                    float x = GutterWidth + 6f + fromCol * charWidth - document.ScrollX;
                    float width = (toCol - fromCol) * charWidth
                        + (i < selEndLine ? 7f : 0f);
                    GUI.DrawTexture(
                        new Rect(x, y, Mathf.Max(3f, width), LineHeight),
                        WorkspaceTheme.SelectionTex);
                }

                float baseX = GutterWidth + 6f - document.ScrollX;
                if (language != null)
                {
                    List<SyntaxToken> tokens = TokensFor(display);
                    for (int t = 0; t < tokens.Count; t++)
                    {
                        SyntaxToken token = tokens[t];
                        GUI.Label(
                            new Rect(
                                baseX + token.Start * charWidth,
                                y,
                                token.Length * charWidth + 4f,
                                LineHeight),
                            display.Substring(token.Start, token.Length),
                            WorkspaceTheme.TokenStyles[token.Kind]);
                    }
                }
                else
                {
                    GUI.Label(
                        new Rect(baseX, y,
                            lastTextRect.width - GutterWidth - 16f + document.ScrollX,
                            LineHeight),
                        display,
                        WorkspaceTheme.CodePlain);
                }
            }

            // Gutter drawn after the text masks horizontally scrolled
            // lines sliding underneath the numbers.
            GUI.DrawTexture(
                new Rect(0f, 0f, GutterWidth - 4f, lastTextRect.height),
                WorkspaceTheme.CardTex);
            GUI.DrawTexture(
                new Rect(0f, caretRowY, GutterWidth - 4f, LineHeight),
                WorkspaceTheme.RailActiveTex);
            for (int i = firstLine; i <= lastLine; i++)
            {
                GUI.Label(
                    new Rect(0f, i * LineHeight - document.ScrollY + 6f,
                        GutterWidth - 10f, LineHeight),
                    (i + 1).ToString(),
                    WorkspaceTheme.LineNumber);
            }

            if (!ui.PromptActive && !findActive && !gotoActive
                && Time.unscaledTime % 1f < 0.55f)
            {
                GUI.DrawTexture(
                    new Rect(
                        GutterWidth + 6f + caretX - document.ScrollX,
                        caretRowY + 1f,
                        2f,
                        LineHeight - 3f),
                    WorkspaceTheme.AccentTex);
            }
            GUI.EndGroup();

            document.ScrollY = WorkspaceWidgets.VerticalScrollbar(
                lastTextRect,
                document.Lines.Count * LineHeight + 10f,
                document.ScrollY,
                scrollbar,
                ui);
        }

        private void PlaceCaretAtPointer(OpenDocument document, Vector2 pointer)
        {
            Vector2 local = pointer - new Vector2(lastTextRect.x, lastTextRect.y);
            int line = Mathf.Clamp(
                Mathf.FloorToInt((local.y + document.ScrollY - 6f) / LineHeight),
                0,
                document.Lines.Count - 1);
            string lineText = document.Lines[line];
            (string _, int[] map) = LayoutOf(lineText);
            int displayColumn = Mathf.Max(0, Mathf.RoundToInt(
                (local.x - GutterWidth - 6f + document.ScrollX)
                / Mathf.Max(1f, charWidth)));
            document.PlaceCaret(
                line, BufferColumn(map, lineText.Length, displayColumn));
        }

        private void DrawFindBar(Rect content, WorkspaceUiContext ui)
        {
            OpenDocument document = session.Active;
            if (document == null)
            {
                return;
            }
            RefreshFindCount(document);

            float barHeight = replaceMode ? 62f : 28f;
            Rect bar = new Rect(
                content.xMax - 366f, content.y + TabHeight + 7f, 356f, barHeight);
            GUI.DrawTexture(bar, WorkspaceTheme.AccentTex);
            GUI.DrawTexture(
                new Rect(bar.x + 1f, bar.y + 1f, bar.width - 2f, bar.height - 2f),
                WorkspaceTheme.InputTex);
            string caret = Time.unscaledTime % 1f < 0.55f ? "▏" : " ";

            string findLabel = "find: " + findQuery
                + (findFocus == 0 ? caret : " ");
            GUI.Label(
                new Rect(bar.x + 10f, bar.y, bar.width - 140f, 28f),
                findLabel,
                WorkspaceTheme.InputText);
            GUI.Label(
                new Rect(bar.xMax - 130f, bar.y, 92f, 28f),
                findQuery.Length == 0 ? "" : $"{findTotal} found",
                WorkspaceTheme.Pill);

            Rect close = new Rect(bar.xMax - 28f, bar.y + 4f, 20f, 20f);
            bool closeHovered = close.Contains(ui.Pointer);
            if (closeHovered)
            {
                GUI.DrawTexture(close, WorkspaceTheme.HoverTex);
            }
            GUI.Label(close, "✕", WorkspaceTheme.TabMuted);
            if (ui.Clicked(close, closeHovered))
            {
                CloseFind();
            }

            if (!replaceMode)
            {
                return;
            }
            GUI.DrawTexture(
                new Rect(bar.x + 1f, bar.y + 31f, bar.width - 2f, 1f),
                WorkspaceTheme.BorderTex);
            string replaceLabel = "replace: " + replaceQuery
                + (findFocus == 1 ? caret : " ");
            GUI.Label(
                new Rect(bar.x + 10f, bar.y + 32f, bar.width - 190f, 28f),
                replaceLabel,
                WorkspaceTheme.InputText);
            if (ui.Button(
                new Rect(bar.xMax - 176f, bar.y + 35f, 78f, 22f), "Replace",
                accent: false, labelStyle: WorkspaceTheme.SmallButtonLabel))
            {
                ReplaceCurrent(document, ui);
            }
            if (ui.Button(
                new Rect(bar.xMax - 92f, bar.y + 35f, 54f, 22f), "All",
                accent: true, labelStyle: WorkspaceTheme.SmallButtonLabel))
            {
                int replaced = document.ReplaceAll(findQuery, replaceQuery);
                ui.Notify($"Replaced {replaced} occurrence(s).");
            }
        }

        private void DrawWelcome(Rect content)
        {
            Rect tab = new Rect(content.x, content.y, 150f, TabHeight);
            GUI.DrawTexture(tab, WorkspaceTheme.TabActiveTex);
            GUI.DrawTexture(
                new Rect(tab.x, tab.y, tab.width, 2f), WorkspaceTheme.AccentTex);
            GUI.Label(tab, "welcome.code", WorkspaceTheme.Tab);
            GUI.DrawTexture(
                new Rect(content.x, content.y + TabHeight, content.width, 1f),
                WorkspaceTheme.BorderTex);

            float y = content.y + TabHeight + 14f;
            for (int i = 0; i < WelcomeLines.Length; i++)
            {
                GUI.Label(
                    new Rect(content.x, y, GutterWidth - 10f, 21f),
                    (i + 1).ToString(),
                    WorkspaceTheme.LineNumber);
                GUI.Label(
                    new Rect(content.x + GutterWidth + 6f, y,
                        content.width - GutterWidth - 18f, 21f),
                    WelcomeLines[i],
                    WorkspaceTheme.Code);
                y += 21f;
            }
        }
    }
}
