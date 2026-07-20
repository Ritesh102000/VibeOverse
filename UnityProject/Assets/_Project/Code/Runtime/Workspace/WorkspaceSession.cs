using System;
using System.Collections.Generic;
using System.IO;
using ObliteratusAI.Save;
using UnityEngine;

namespace ObliteratusAI.Workspace
{
    /// <summary>One open editor buffer over a workspace file, with the
    /// caret/edit operations the in-game editor needs, plus grouped
    /// snapshot undo/redo.</summary>
    public sealed class OpenDocument
    {
        private const int MaxUndoDepth = 120;
        private const float UndoGroupSeconds = 0.6f;

        private sealed class Snapshot
        {
            public List<string> Lines;
            public int Line;
            public int Column;
        }

        public string FullPath;
        public string DisplayName;
        public List<string> Lines = new List<string> { string.Empty };
        public bool Dirty;
        public int CaretLine;
        public int CaretColumn;
        public float ScrollY;
        public float ScrollX;
        public bool FollowCaret;
        public float PendingCloseUntil;
        /// <summary>Bumped on every mutation so find/highlight caches can
        /// cheaply detect staleness.</summary>
        public int Version;
        /// <summary>The file's own line-ending style, preserved on save so
        /// opening a CRLF file never rewrites every line ending.</summary>
        public bool UsesCrlf;
        public DateTime DiskMtimeUtc;
        public float AllowOverwriteUntil;
        public bool ExternalWarned;

        public float LastEditAt => lastEditAt;

        private int anchorLine;
        private int anchorColumn;
        private bool anchored;
        private int desiredColumn = -1;

        private readonly List<Snapshot> undoStack = new List<Snapshot>();
        private readonly List<Snapshot> redoStack = new List<Snapshot>();
        private float lastEditAt = -10f;

        private string Line => Lines[CaretLine];

        public bool HasSelection =>
            anchored && (anchorLine != CaretLine || anchorColumn != CaretColumn);

        /// <summary>Called before a caret movement: Shift extends from the
        /// current caret, plain movement drops any selection.</summary>
        public void PrepareMove(bool extend)
        {
            if (extend)
            {
                if (!anchored)
                {
                    anchorLine = CaretLine;
                    anchorColumn = CaretColumn;
                    anchored = true;
                }
            }
            else
            {
                ClearSelection();
            }
        }

        /// <summary>Mouse press: caret placed by the caller, selection
        /// anchored here so dragging extends it.</summary>
        public void BeginMouseSelection()
        {
            anchorLine = CaretLine;
            anchorColumn = CaretColumn;
            anchored = true;
        }

        public void ClearSelection()
        {
            anchored = false;
        }

        public void SelectAll()
        {
            anchorLine = 0;
            anchorColumn = 0;
            anchored = true;
            CaretLine = Lines.Count - 1;
            CaretColumn = Lines[CaretLine].Length;
            FollowCaret = true;
        }

        public void SelectRange(int startLine, int startColumn, int endLine, int endColumn)
        {
            anchorLine = Mathf.Clamp(startLine, 0, Lines.Count - 1);
            anchorColumn = Mathf.Clamp(startColumn, 0, Lines[anchorLine].Length);
            anchored = true;
            PlaceCaret(endLine, endColumn);
            FollowCaret = true;
        }

        /// <summary>Selection bounds ordered top-to-bottom.</summary>
        public void GetSelectionBounds(
            out int startLine, out int startColumn, out int endLine, out int endColumn)
        {
            bool anchorFirst = anchorLine < CaretLine
                || (anchorLine == CaretLine && anchorColumn <= CaretColumn);
            startLine = anchorFirst ? anchorLine : CaretLine;
            startColumn = anchorFirst ? anchorColumn : CaretColumn;
            endLine = anchorFirst ? CaretLine : anchorLine;
            endColumn = anchorFirst ? CaretColumn : anchorColumn;
        }

        public string GetSelectedText()
        {
            if (!HasSelection)
            {
                return string.Empty;
            }
            GetSelectionBounds(out int sl, out int sc, out int el, out int ec);
            if (sl == el)
            {
                return Lines[sl].Substring(sc, ec - sc);
            }
            System.Text.StringBuilder builder = new System.Text.StringBuilder();
            builder.Append(Lines[sl].Substring(sc));
            for (int i = sl + 1; i < el; i++)
            {
                builder.Append('\n').Append(Lines[i]);
            }
            builder.Append('\n').Append(Lines[el].Substring(0, ec));
            return builder.ToString();
        }

        /// <summary>Removes the selected range. Callers own BeginEdit.</summary>
        private void RemoveSelectionCore()
        {
            GetSelectionBounds(out int sl, out int sc, out int el, out int ec);
            if (sl == el)
            {
                Lines[sl] = Lines[sl].Remove(sc, ec - sc);
            }
            else
            {
                Lines[sl] = Lines[sl].Substring(0, sc) + Lines[el].Substring(ec);
                Lines.RemoveRange(sl + 1, el - sl);
            }
            CaretLine = sl;
            CaretColumn = sc;
            ClearSelection();
            Dirty = true;
            Version++;
        }

        /// <summary>Deletes the selection (typing replaces it, backspace
        /// and delete just remove it).</summary>
        public bool DeleteSelection()
        {
            if (!HasSelection)
            {
                return false;
            }
            BeginEdit();
            RemoveSelectionCore();
            FollowCaret = true;
            return true;
        }

        /// <summary>Printable filter. On macOS the backspace key also
        /// arrives through onTextInput as DEL (0x7F); inserting it used to
        /// leave an invisible glyph, so deletions never looked applied.</summary>
        private static bool IsPrintable(char character)
        {
            return character >= ' ' && character != '\x7F';
        }

        public void InsertText(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return;
            }
            foreach (char character in text)
            {
                if (character == '\n')
                {
                    NewLine();
                }
                else if (character == '\t')
                {
                    InsertChar(' ');
                    InsertChar(' ');
                    InsertChar(' ');
                    InsertChar(' ');
                }
                else if (IsPrintable(character))
                {
                    InsertChar(character);
                }
            }
        }

        public void InsertChar(char character)
        {
            if (!IsPrintable(character))
            {
                return;
            }
            BeginEdit();
            if (HasSelection)
            {
                RemoveSelectionCore();
            }
            CaretColumn = Mathf.Clamp(CaretColumn, 0, Line.Length);
            Lines[CaretLine] = Line.Insert(CaretColumn, character.ToString());
            CaretColumn++;
            Dirty = true;
            Version++;
            FollowCaret = true;
        }

        /// <summary>Splits the line, carrying the current indentation to
        /// the new line the way code editors do.</summary>
        public void NewLine()
        {
            BeginEdit();
            if (HasSelection)
            {
                RemoveSelectionCore();
            }
            CaretColumn = Mathf.Clamp(CaretColumn, 0, Line.Length);
            int indentLength = 0;
            while (indentLength < CaretColumn && Line[indentLength] == ' ')
            {
                indentLength++;
            }
            string indent = Line.Substring(0, indentLength);
            string remainder = Line.Substring(CaretColumn);
            Lines[CaretLine] = Line.Substring(0, CaretColumn);
            Lines.Insert(CaretLine + 1, indent + remainder);
            CaretLine++;
            CaretColumn = indent.Length;
            Dirty = true;
            Version++;
            FollowCaret = true;
        }

        public void Backspace()
        {
            if (DeleteSelection())
            {
                return;
            }
            if (CaretColumn > 0)
            {
                BeginEdit();
                Lines[CaretLine] = Line.Remove(CaretColumn - 1, 1);
                CaretColumn--;
                Dirty = true;
                Version++;
            }
            else if (CaretLine > 0)
            {
                BeginEdit();
                int previousLength = Lines[CaretLine - 1].Length;
                Lines[CaretLine - 1] += Line;
                Lines.RemoveAt(CaretLine);
                CaretLine--;
                CaretColumn = previousLength;
                Dirty = true;
                Version++;
            }
            FollowCaret = true;
        }

        public void DeleteForward()
        {
            if (DeleteSelection())
            {
                return;
            }
            if (CaretColumn < Line.Length)
            {
                BeginEdit();
                Lines[CaretLine] = Line.Remove(CaretColumn, 1);
                Dirty = true;
                Version++;
            }
            else if (CaretLine < Lines.Count - 1)
            {
                BeginEdit();
                Lines[CaretLine] += Lines[CaretLine + 1];
                Lines.RemoveAt(CaretLine + 1);
                Dirty = true;
                Version++;
            }
            FollowCaret = true;
        }

        /// <summary>Cut/copy helpers: with no selection they act on the
        /// whole current line, the way VS Code does.</summary>
        public string CopyText()
        {
            return HasSelection ? GetSelectedText() : Line + "\n";
        }

        public string CutText()
        {
            string text = CopyText();
            if (HasSelection)
            {
                DeleteSelection();
                return text;
            }
            BeginEdit();
            if (Lines.Count > 1)
            {
                Lines.RemoveAt(CaretLine);
                CaretLine = Mathf.Min(CaretLine, Lines.Count - 1);
            }
            else
            {
                Lines[0] = string.Empty;
            }
            CaretColumn = 0;
            Dirty = true;
            Version++;
            FollowCaret = true;
            return text;
        }

        public bool Undo()
        {
            if (undoStack.Count == 0)
            {
                return false;
            }
            redoStack.Add(Capture());
            Restore(undoStack[undoStack.Count - 1]);
            undoStack.RemoveAt(undoStack.Count - 1);
            Dirty = true;
            Version++;
            FollowCaret = true;
            return true;
        }

        public bool Redo()
        {
            if (redoStack.Count == 0)
            {
                return false;
            }
            undoStack.Add(Capture());
            Restore(redoStack[redoStack.Count - 1]);
            redoStack.RemoveAt(redoStack.Count - 1);
            Dirty = true;
            Version++;
            FollowCaret = true;
            return true;
        }

        /// <summary>Snapshot before a mutation, grouped so a typing burst
        /// undoes as one step.</summary>
        private void BeginEdit()
        {
            float now = Time.unscaledTime;
            if (undoStack.Count == 0 || now - lastEditAt > UndoGroupSeconds)
            {
                undoStack.Add(Capture());
                if (undoStack.Count > MaxUndoDepth)
                {
                    undoStack.RemoveAt(0);
                }
            }
            redoStack.Clear();
            lastEditAt = now;
        }

        private Snapshot Capture()
        {
            return new Snapshot
            {
                Lines = new List<string>(Lines),
                Line = CaretLine,
                Column = CaretColumn
            };
        }

        private void Restore(Snapshot snapshot)
        {
            Lines = new List<string>(snapshot.Lines);
            if (Lines.Count == 0)
            {
                Lines.Add(string.Empty);
            }
            CaretLine = Mathf.Clamp(snapshot.Line, 0, Lines.Count - 1);
            CaretColumn = Mathf.Clamp(snapshot.Column, 0, Lines[CaretLine].Length);
            ClearSelection();
        }

        public void MoveLeft()
        {
            if (CaretColumn > 0)
            {
                CaretColumn--;
            }
            else if (CaretLine > 0)
            {
                CaretLine--;
                CaretColumn = Line.Length;
            }
            desiredColumn = CaretColumn;
            FollowCaret = true;
        }

        public void MoveRight()
        {
            if (CaretColumn < Line.Length)
            {
                CaretColumn++;
            }
            else if (CaretLine < Lines.Count - 1)
            {
                CaretLine++;
                CaretColumn = 0;
            }
            desiredColumn = CaretColumn;
            FollowCaret = true;
        }

        /// <summary>Vertical moves keep the remembered column so passing
        /// through short lines does not permanently collapse the caret.</summary>
        public void MoveVertical(int delta)
        {
            if (desiredColumn < 0)
            {
                desiredColumn = CaretColumn;
            }
            CaretLine = Mathf.Clamp(CaretLine + delta, 0, Lines.Count - 1);
            CaretColumn = Mathf.Min(desiredColumn, Line.Length);
            FollowCaret = true;
        }

        public void MoveHome()
        {
            CaretColumn = 0;
            desiredColumn = 0;
            FollowCaret = true;
        }

        public void MoveEnd()
        {
            CaretColumn = Line.Length;
            desiredColumn = CaretColumn;
            FollowCaret = true;
        }

        public void PlaceCaret(int line, int column)
        {
            CaretLine = Mathf.Clamp(line, 0, Lines.Count - 1);
            CaretColumn = Mathf.Clamp(column, 0, Lines[CaretLine].Length);
            desiredColumn = CaretColumn;
        }

        private static bool IsWordChar(char character)
        {
            return char.IsLetterOrDigit(character) || character == '_';
        }

        public void MoveWordLeft()
        {
            if (CaretColumn == 0)
            {
                MoveLeft();
                return;
            }
            string line = Line;
            int column = CaretColumn;
            while (column > 0 && !IsWordChar(line[column - 1]))
            {
                column--;
            }
            while (column > 0 && IsWordChar(line[column - 1]))
            {
                column--;
            }
            CaretColumn = column;
            desiredColumn = column;
            FollowCaret = true;
        }

        public void MoveWordRight()
        {
            string line = Line;
            if (CaretColumn >= line.Length)
            {
                MoveRight();
                return;
            }
            int column = CaretColumn;
            while (column < line.Length && !IsWordChar(line[column]))
            {
                column++;
            }
            while (column < line.Length && IsWordChar(line[column]))
            {
                column++;
            }
            CaretColumn = column;
            desiredColumn = column;
            FollowCaret = true;
        }

        public void DeleteWordLeft()
        {
            if (DeleteSelection())
            {
                return;
            }
            if (CaretColumn == 0)
            {
                Backspace();
                return;
            }
            BeginEdit();
            string line = Line;
            int column = CaretColumn;
            while (column > 0 && !IsWordChar(line[column - 1]))
            {
                column--;
            }
            while (column > 0 && IsWordChar(line[column - 1]))
            {
                column--;
            }
            Lines[CaretLine] = line.Remove(column, CaretColumn - column);
            CaretColumn = column;
            desiredColumn = column;
            Dirty = true;
            Version++;
            FollowCaret = true;
        }

        public void SelectWordAtCaret()
        {
            string line = Line;
            if (line.Length == 0)
            {
                return;
            }
            int start = Mathf.Clamp(CaretColumn, 0, line.Length - 1);
            if (!IsWordChar(line[start]) && start > 0 && IsWordChar(line[start - 1]))
            {
                start--;
            }
            int end = start;
            while (start > 0 && IsWordChar(line[start - 1]))
            {
                start--;
            }
            while (end < line.Length && IsWordChar(line[end]))
            {
                end++;
            }
            if (end > start)
            {
                SelectRange(CaretLine, start, CaretLine, end);
            }
        }

        /// <summary>Typing entry point with bracket/quote auto-close and
        /// skip-over of a just-closed pair.</summary>
        public void TypeChar(char character, bool autoClose)
        {
            if (autoClose && !HasSelection)
            {
                string line = Line;
                if ((character == ')' || character == ']' || character == '}'
                        || character == '"' || character == '\'' || character == '`')
                    && CaretColumn < line.Length
                    && line[CaretColumn] == character)
                {
                    MoveRight();
                    return;
                }
                char closer = character switch
                {
                    '(' => ')',
                    '[' => ']',
                    '{' => '}',
                    '"' => '"',
                    '\'' => '\'',
                    '`' => '`',
                    _ => '\0'
                };
                if (closer != '\0')
                {
                    InsertChar(character);
                    InsertChar(closer);
                    CaretColumn--;
                    desiredColumn = CaretColumn;
                    return;
                }
            }
            InsertChar(character);
        }

        /// <summary>Adds or removes the language's line-comment prefix on
        /// every selected line (or the caret line).</summary>
        public void ToggleComment(string prefix)
        {
            if (string.IsNullOrEmpty(prefix))
            {
                return;
            }
            int from = CaretLine;
            int to = CaretLine;
            if (HasSelection)
            {
                GetSelectionBounds(out from, out int _, out to, out int endColumn);
                if (endColumn == 0 && to > from)
                {
                    to--;
                }
            }

            bool allCommented = true;
            for (int i = from; i <= to; i++)
            {
                string trimmed = Lines[i].TrimStart();
                if (trimmed.Length > 0 && !trimmed.StartsWith(prefix, StringComparison.Ordinal))
                {
                    allCommented = false;
                    break;
                }
            }

            BeginEdit();
            for (int i = from; i <= to; i++)
            {
                string line = Lines[i];
                int indent = 0;
                while (indent < line.Length && line[indent] == ' ')
                {
                    indent++;
                }
                if (allCommented)
                {
                    int at = line.IndexOf(prefix, indent, StringComparison.Ordinal);
                    if (at >= 0)
                    {
                        int cut = prefix.Length;
                        if (at + cut < line.Length && line[at + cut] == ' ')
                        {
                            cut++;
                        }
                        Lines[i] = line.Remove(at, cut);
                    }
                }
                else if (line.TrimStart().Length > 0)
                {
                    Lines[i] = line.Insert(indent, prefix + " ");
                }
            }
            CaretColumn = Mathf.Min(CaretColumn, Line.Length);
            desiredColumn = CaretColumn;
            Dirty = true;
            Version++;
            FollowCaret = true;
        }

        public void MoveLineVertical(int delta)
        {
            int target = CaretLine + delta;
            if (target < 0 || target >= Lines.Count)
            {
                return;
            }
            BeginEdit();
            ClearSelection();
            (Lines[CaretLine], Lines[target]) = (Lines[target], Lines[CaretLine]);
            CaretLine = target;
            CaretColumn = Mathf.Min(CaretColumn, Line.Length);
            Dirty = true;
            Version++;
            FollowCaret = true;
        }

        public void DeleteLine()
        {
            BeginEdit();
            ClearSelection();
            if (Lines.Count > 1)
            {
                Lines.RemoveAt(CaretLine);
                CaretLine = Mathf.Min(CaretLine, Lines.Count - 1);
            }
            else
            {
                Lines[0] = string.Empty;
            }
            CaretColumn = Mathf.Min(CaretColumn, Line.Length);
            desiredColumn = CaretColumn;
            Dirty = true;
            Version++;
            FollowCaret = true;
        }

        public void InsertLineBelow()
        {
            BeginEdit();
            ClearSelection();
            string line = Line;
            int indent = 0;
            while (indent < line.Length && line[indent] == ' ')
            {
                indent++;
            }
            Lines.Insert(CaretLine + 1, line.Substring(0, indent));
            CaretLine++;
            CaretColumn = indent;
            desiredColumn = indent;
            Dirty = true;
            Version++;
            FollowCaret = true;
        }

        /// <summary>Case-insensitive replace-all; returns replacements.</summary>
        public int ReplaceAll(string query, string replacement)
        {
            if (string.IsNullOrEmpty(query))
            {
                return 0;
            }
            BeginEdit();
            int total = 0;
            for (int i = 0; i < Lines.Count; i++)
            {
                string line = Lines[i];
                int index = 0;
                while ((index = line.IndexOf(
                    query, index, StringComparison.OrdinalIgnoreCase)) >= 0)
                {
                    line = line.Remove(index, query.Length).Insert(index, replacement);
                    index += replacement.Length;
                    total++;
                }
                Lines[i] = line;
            }
            if (total > 0)
            {
                ClearSelection();
                CaretColumn = Mathf.Min(CaretColumn, Line.Length);
                Dirty = true;
                Version++;
            }
            return total;
        }
    }

    /// <summary>
    /// The linked folder plus the set of open editor buffers. Pure state
    /// and file plumbing; drawing lives in the UI panels.
    /// </summary>
    public sealed class WorkspaceSession
    {
        public const int MaxOpenDocuments = 12;

        public const string VirtualPrefix = "«diff»";

        public readonly List<OpenDocument> Documents = new List<OpenDocument>();
        public int ActiveIndex = -1;
        /// <summary>Absolute path → git porcelain state; null when git or
        /// the repo is unavailable.</summary>
        public Dictionary<string, char> GitStatus;

        /// <summary>Current branch, refreshed with the status; null when
        /// the folder is not a git repository.</summary>
        public string GitBranch;

        /// <summary>Explicit per-workspace consent before the interactive
        /// terminal will execute anything — the shell is the one surface
        /// that can act outside the linked folder.</summary>
        public bool TerminalTrusted =>
            IsLinked && PlayerPrefs.GetInt("workspace.trust:" + RootPath, 0) == 1;

        public void TrustTerminal()
        {
            if (IsLinked)
            {
                PlayerPrefs.SetInt("workspace.trust:" + RootPath, 1);
            }
        }

        private bool restored;
        private float nextGitRefreshAllowedAt;

        public string RootPath { get; private set; }
        public bool IsLinked => !string.IsNullOrEmpty(RootPath);
        public string RootName =>
            IsLinked ? Path.GetFileName(RootPath.TrimEnd('/')) : null;

        public OpenDocument Active =>
            ActiveIndex >= 0 && ActiveIndex < Documents.Count
                ? Documents[ActiveIndex]
                : null;

        /// <summary>Reload the persisted link on first screen open,
        /// including the previous session's open tabs.</summary>
        public void RestoreOnce()
        {
            if (restored)
            {
                return;
            }
            restored = true;
            WorkspaceLinkData data = WorkspaceLink.Load();
            if (data == null)
            {
                return;
            }
            RootPath = data.rootPath;
            foreach (string file in data.openFiles)
            {
                OpenFile(file);
            }
            if (data.activeIndex >= 0 && data.activeIndex < Documents.Count)
            {
                ActiveIndex = data.activeIndex;
            }
        }

        /// <summary>Persist the link plus the open-tab set (session
        /// restore); called when the screen closes.</summary>
        public void PersistState()
        {
            if (!IsLinked)
            {
                return;
            }
            List<string> openFiles = new List<string>();
            foreach (OpenDocument document in Documents)
            {
                if (!IsVirtualPath(document.FullPath))
                {
                    openFiles.Add(document.FullPath);
                }
            }
            WorkspaceLink.Save(RootPath, openFiles.ToArray(), ActiveIndex);
        }

        /// <summary>Opens the native picker; returns an error message or
        /// null on success.</summary>
        public string LinkFolder()
        {
            if (!WorkspaceIO.TryPickFolder(out string picked))
            {
                return "Folder selection was cancelled.";
            }
            RootPath = picked;
            WorkspaceLink.Save(picked, new string[0], -1);
            Documents.Clear();
            ActiveIndex = -1;
            return null;
        }

        /// <summary>Opens (or focuses) a file; returns an error message or
        /// null on success.</summary>
        public string OpenFile(string fullPath)
        {
            for (int i = 0; i < Documents.Count; i++)
            {
                if (Documents[i].FullPath == fullPath)
                {
                    ActiveIndex = i;
                    return null;
                }
            }
            if (Documents.Count >= MaxOpenDocuments)
            {
                return "Close a tab first.";
            }

            string error = WorkspaceIO.ReadDocument(
                RootPath, fullPath, out List<string> lines,
                out bool usesCrlf, out DateTime mtime);
            if (error != null)
            {
                return error;
            }
            Documents.Add(new OpenDocument
            {
                FullPath = fullPath,
                DisplayName = Path.GetFileName(fullPath),
                Lines = lines,
                UsesCrlf = usesCrlf,
                DiskMtimeUtc = mtime
            });
            ActiveIndex = Documents.Count - 1;
            return null;
        }

        /// <summary>Throttled git status refresh for tree badges.</summary>
        public void RefreshGitStatus(bool force = false)
        {
            if (!IsLinked)
            {
                return;
            }
            if (!force && Time.unscaledTime < nextGitRefreshAllowedAt)
            {
                return;
            }
            nextGitRefreshAllowedAt = Time.unscaledTime + 3f;
            GitStatus = WorkspaceGit.Status(RootPath);
            GitBranch = WorkspaceGit.Branch(RootPath);
        }

        public static bool IsVirtualPath(string path)
        {
            return path != null && path.StartsWith(VirtualPrefix, StringComparison.Ordinal);
        }

        /// <summary>Opens a read-only virtual buffer (e.g. a git diff).</summary>
        public string OpenVirtual(string title, List<string> lines)
        {
            string key = VirtualPrefix + title;
            for (int i = 0; i < Documents.Count; i++)
            {
                if (Documents[i].FullPath == key)
                {
                    Documents[i].Lines = lines;
                    Documents[i].Version++;
                    ActiveIndex = i;
                    return null;
                }
            }
            if (Documents.Count >= MaxOpenDocuments)
            {
                return "Close a tab first.";
            }
            Documents.Add(new OpenDocument
            {
                FullPath = key,
                DisplayName = title,
                Lines = lines
            });
            ActiveIndex = Documents.Count - 1;
            return null;
        }

        /// <summary>After a rename on disk, keep open buffers pointing at
        /// the moved file or directory.</summary>
        public void HandleRenamed(string oldPath, string newPath, bool isDirectory)
        {
            foreach (OpenDocument document in Documents)
            {
                if (IsVirtualPath(document.FullPath))
                {
                    continue;
                }
                if (!isDirectory && document.FullPath == oldPath)
                {
                    document.FullPath = newPath;
                    document.DisplayName = Path.GetFileName(newPath);
                }
                else if (isDirectory && document.FullPath.StartsWith(
                    oldPath + "/", StringComparison.Ordinal))
                {
                    document.FullPath = newPath
                        + document.FullPath.Substring(oldPath.Length);
                }
            }
        }

        /// <summary>Saves the active buffer; returns an error message or
        /// null on success. Refuses (once) when the file changed on disk
        /// since load — saving again within a few seconds overwrites.</summary>
        public string SaveActive()
        {
            OpenDocument document = Active;
            if (document == null)
            {
                return "Nothing to save.";
            }
            if (IsVirtualPath(document.FullPath))
            {
                return "This is a read-only view.";
            }

            try
            {
                if (File.Exists(document.FullPath)
                    && File.GetLastWriteTimeUtc(document.FullPath) != document.DiskMtimeUtc
                    && Time.unscaledTime > document.AllowOverwriteUntil)
                {
                    document.AllowOverwriteUntil = Time.unscaledTime + 5f;
                    return $"{document.DisplayName} changed on disk — save again to overwrite.";
                }
            }
            catch
            {
                // Unreadable mtime falls through to a normal save attempt.
            }

            string error = WorkspaceIO.WriteDocument(
                RootPath, document.FullPath, document.Lines,
                document.UsesCrlf, out DateTime mtime);
            if (error == null)
            {
                document.Dirty = false;
                document.DiskMtimeUtc = mtime;
                document.ExternalWarned = false;
            }
            return error;
        }

        /// <summary>Detects external edits to the active document. Clean
        /// buffers reload silently; dirty buffers warn once. Returns a
        /// notice string or null. Agents editing the linked folder make
        /// this a first-class path, not an edge case.</summary>
        public string PollExternalChange()
        {
            OpenDocument document = Active;
            if (document == null || IsVirtualPath(document.FullPath))
            {
                return null;
            }
            try
            {
                if (!File.Exists(document.FullPath))
                {
                    if (document.ExternalWarned)
                    {
                        return null;
                    }
                    document.ExternalWarned = true;
                    return $"{document.DisplayName} was deleted on disk.";
                }
                DateTime mtime = File.GetLastWriteTimeUtc(document.FullPath);
                if (mtime == document.DiskMtimeUtc)
                {
                    return null;
                }
                if (document.Dirty)
                {
                    if (document.ExternalWarned)
                    {
                        return null;
                    }
                    document.ExternalWarned = true;
                    return $"{document.DisplayName} changed on disk — saving will overwrite it.";
                }
                string error = WorkspaceIO.ReadDocument(
                    RootPath, document.FullPath, out List<string> lines,
                    out bool usesCrlf, out DateTime newMtime);
                if (error != null)
                {
                    document.DiskMtimeUtc = mtime;
                    return null;
                }
                document.Lines = lines;
                document.UsesCrlf = usesCrlf;
                document.DiskMtimeUtc = newMtime;
                document.PlaceCaret(document.CaretLine, document.CaretColumn);
                document.ClearSelection();
                document.Version++;
                return $"Reloaded {document.DisplayName} (changed on disk).";
            }
            catch
            {
                return null;
            }
        }

        public void CloseActive()
        {
            if (Active == null)
            {
                return;
            }
            Documents.RemoveAt(ActiveIndex);
            ActiveIndex = Mathf.Min(ActiveIndex, Documents.Count - 1);
        }
    }
}
