using System;
using System.Collections.Generic;
using System.IO;
using ObliteratusAI.Workspace;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ObliteratusAI.UI
{
    /// <summary>
    /// Shared per-frame interaction state for workspace widgets. The
    /// project runs the new Input System only, where IMGUI receives no
    /// input events, so pointer clicks, typed text, key repeat, chords,
    /// and scrolling are all captured by the screen in Update and routed
    /// to panels through this context.
    /// </summary>
    internal sealed class WorkspaceUiContext
    {
        public Vector2 Pointer;
        public bool ClickPending;
        public bool RightClickPending;
        public bool PointerHeld;
        public string TypedText = string.Empty;
        public readonly HashSet<Key> Fired = new HashSet<Key>();
        public bool ShiftHeld;
        public bool AltHeld;
        public bool CommentChord;
        public bool ReplaceChord;
        public bool GotoChord;
        public bool DeleteLineChord;
        public bool InsertLineChord;
        public bool SaveChord;
        public bool PasteChord;
        public bool UndoChord;
        public bool RedoChord;
        public bool CloseTabChord;
        public bool CopyChord;
        public bool CutChord;
        public bool SelectAllChord;
        public bool FindChord;
        public bool RunChord;
        public float ScrollDelta;
        public bool PromptActive;
        public bool TerminalFocused;
        public bool AgentFocused;
        public bool SourceControlFocused;

        private string notice;
        private float noticeUntil;

        public string ActiveNotice =>
            Time.unscaledTime < noticeUntil ? notice : null;

        public void Notify(string message)
        {
            notice = message;
            noticeUntil = Time.unscaledTime + 4f;
        }

        /// <summary>Returns this frame's wheel/trackpad delta when the
        /// pointer is over the target and consumes it so an overlay cannot
        /// also scroll the panel underneath.</summary>
        public float ConsumeScroll(Rect rect)
        {
            if (!rect.Contains(Pointer) || Mathf.Approximately(ScrollDelta, 0f))
            {
                return 0f;
            }
            float delta = ScrollDelta;
            ScrollDelta = 0f;
            return delta;
        }

        public bool Button(Rect rect, string label, bool accent = true, GUIStyle labelStyle = null)
        {
            bool hovered = rect.Contains(Pointer);
            Texture2D normal = accent ? WorkspaceTheme.AccentTex : WorkspaceTheme.RailActiveTex;
            Texture2D hover = accent ? WorkspaceTheme.AccentHoverTex : WorkspaceTheme.HoverTex;
            GUI.DrawTexture(rect, normal);
            if (hovered)
            {
                GUI.DrawTexture(rect, hover);
            }
            GUI.Label(rect, label, labelStyle ?? WorkspaceTheme.ButtonLabel);
            return Clicked(rect, hovered);
        }

        /// <summary>Click test over an area drawn by the caller.</summary>
        public bool Clicked(Rect rect, bool? hoveredOverride = null)
        {
            bool hovered = hoveredOverride ?? rect.Contains(Pointer);
            if (hovered && ClickPending)
            {
                ClickPending = false;
                return true;
            }
            return false;
        }
    }

    /// <summary>One dockable region of the workspace screen. Input is
    /// handled once per frame in Update; drawing runs per OnGUI pass.</summary>
    internal interface IWorkspacePanel
    {
        void HandleInput(WorkspaceUiContext ui);
        void Draw(Rect rect, WorkspaceUiContext ui);
    }

    internal sealed class ScrollbarState
    {
        public bool Dragging;
        public float GrabOffset;
    }

    internal static class WorkspaceWidgets
    {
        /// <summary>Converts Input System's platform-dependent scroll value
        /// into predictable content movement. Mouse wheels commonly report
        /// 120-unit notches while macOS trackpads report small continuous
        /// deltas, so treating them with one multiplier makes one of the two
        /// unusably fast or slow.</summary>
        public static float ScrollByWheel(
            float scrollY,
            float rawDelta,
            float lineHeight,
            float maxScroll = float.PositiveInfinity)
        {
            if (Mathf.Approximately(rawDelta, 0f))
            {
                return Mathf.Clamp(scrollY, 0f, maxScroll);
            }

            float lines = Mathf.Abs(rawDelta) >= 20f
                ? rawDelta / 120f * 3f
                : rawDelta * 0.65f;
            lines = Mathf.Clamp(lines, -8f, 8f);
            return Mathf.Clamp(scrollY - lines * lineHeight, 0f, maxScroll);
        }

        /// <summary>Draggable scrollbar with a generous invisible hit area
        /// on the right edge; returns the adjusted scroll value.</summary>
        public static float VerticalScrollbar(
            Rect area,
            float contentHeight,
            float scrollY,
            ScrollbarState state,
            WorkspaceUiContext ui)
        {
            if (contentHeight <= area.height)
            {
                state.Dragging = false;
                return scrollY;
            }

            float maxScroll = contentHeight - area.height;
            float thumbHeight = Mathf.Max(
                26f, area.height * area.height / contentHeight);
            float travel = area.height - thumbHeight;
            float thumbY = area.y + Mathf.Clamp01(scrollY / maxScroll) * travel;
            Rect track = new Rect(area.xMax - 14f, area.y, 14f, area.height);
            Rect thumbHit = new Rect(track.x, thumbY, track.width, thumbHeight);
            Rect thumb = new Rect(area.xMax - 8f, thumbY, 6f, thumbHeight);

            bool hovered = thumbHit.Contains(ui.Pointer);
            GUI.DrawTexture(thumb,
                state.Dragging || hovered
                    ? WorkspaceTheme.AccentTex
                    : WorkspaceTheme.BorderTex);

            if (ui.ClickPending && thumbHit.Contains(ui.Pointer))
            {
                state.Dragging = true;
                state.GrabOffset = ui.Pointer.y - thumbY;
                ui.ClickPending = false;
            }
            else if (ui.ClickPending && track.Contains(ui.Pointer))
            {
                scrollY += (ui.Pointer.y < thumbY ? -1f : 1f) * area.height;
                ui.ClickPending = false;
            }
            if (state.Dragging)
            {
                if (ui.PointerHeld)
                {
                    float newThumbY = ui.Pointer.y - state.GrabOffset;
                    scrollY = travel > 0f
                        ? Mathf.Clamp01((newThumbY - area.y) / travel) * maxScroll
                        : 0f;
                }
                else
                {
                    state.Dragging = false;
                }
            }
            return Mathf.Clamp(scrollY, 0f, maxScroll);
        }
    }

    /// <summary>Live directory tree over the linked folder, with lazy
    /// listing, expansion, file opening, and new file/folder creation.</summary>
    internal sealed class ExplorerPanel : IWorkspacePanel
    {
        private const float RowHeight = 21f;
        private const int MaxEntriesPerDirectory = 150;

        private readonly WorkspaceSession session;
        private readonly Action onRefresh;
        private readonly HashSet<string> expanded = new HashSet<string>();
        private readonly Dictionary<string, (string[] dirs, string[] files)> listings =
            new Dictionary<string, (string[], string[])>();

        private readonly ScrollbarState scrollbar = new ScrollbarState();
        private Rect lastTreeRect;
        private float scrollY;
        private float contentHeight;
        private string creationTarget;
        private int promptMode;
        private string promptText = string.Empty;
        private string renameTarget;

        private string contextPath;
        private bool contextIsDirectory;
        private Vector2 contextPosition;
        private readonly List<(Rect rect, int action)> contextItems =
            new List<(Rect, int)>();

        public ExplorerPanel(WorkspaceSession session, Action onRefresh)
        {
            this.session = session;
            this.onRefresh = onRefresh;
        }

        public bool PromptActive => promptMode != 0;

        /// <summary>Screen uses this to cancel the prompt on outside
        /// clicks so it can never silently swallow editor input.</summary>
        public Rect PromptInputRect { get; private set; }

        public void CancelPrompt()
        {
            promptMode = 0;
            promptText = string.Empty;
        }

        public void BeginCreateFile()
        {
            promptMode = 1;
            promptText = string.Empty;
        }

        public void BeginCreateFolder()
        {
            promptMode = 2;
            promptText = string.Empty;
        }

        public void RefreshListings()
        {
            listings.Clear();
        }

        public void OnWorkspaceRelinked()
        {
            listings.Clear();
            expanded.Clear();
            creationTarget = null;
            onRefresh?.Invoke();
        }

        public void HandleInput(WorkspaceUiContext ui)
        {
            // Context menu clicks resolve first against last frame's
            // rects so they never fall through to tree rows.
            if (contextPath != null && ui.ClickPending)
            {
                ui.ClickPending = false;
                foreach ((Rect rect, int action) in contextItems)
                {
                    if (rect.Contains(ui.Pointer))
                    {
                        ExecuteContextAction(action, ui);
                        break;
                    }
                }
                contextPath = null;
            }

            if (PromptActive)
            {
                foreach (char character in ui.TypedText)
                {
                    if (character >= ' ' && character != '\x7F')
                    {
                        promptText += character;
                    }
                }
                if (ui.Fired.Contains(Key.Backspace) && promptText.Length > 0)
                {
                    promptText = promptText.Substring(0, promptText.Length - 1);
                }
                if (ui.Fired.Contains(Key.Enter))
                {
                    ConfirmPrompt(ui);
                }
            }

            if (lastTreeRect.Contains(ui.Pointer))
            {
                scrollY = WorkspaceWidgets.ScrollByWheel(
                    scrollY,
                    ui.ConsumeScroll(lastTreeRect),
                    RowHeight,
                    Mathf.Max(0f, contentHeight - lastTreeRect.height));
            }
        }

        private void ConfirmPrompt(WorkspaceUiContext ui)
        {
            if (promptMode == 4)
            {
                bool wasDirectory = Directory.Exists(renameTarget);
                string renameError = WorkspaceIO.RenameEntry(
                    session.RootPath, renameTarget, promptText, out string newPath);
                if (renameError != null)
                {
                    ui.Notify(renameError);
                    return;
                }
                session.HandleRenamed(renameTarget, newPath, wasDirectory);
                listings.Clear();
                onRefresh?.Invoke();
                ui.Notify($"Renamed to {Path.GetFileName(newPath)}.");
                CancelPrompt();
                return;
            }

            string directory = creationTarget ?? session.RootPath;
            string error = WorkspaceIO.CreateEntry(
                session.RootPath, directory, promptText, promptMode == 2,
                out string createdPath);
            if (error != null)
            {
                ui.Notify(error);
                return;
            }
            listings.Remove(directory);
            expanded.Add(directory);
            if (promptMode == 1)
            {
                string openError = session.OpenFile(createdPath);
                if (openError != null)
                {
                    ui.Notify(openError);
                }
            }
            CancelPrompt();
        }

        private void ExecuteContextAction(int action, WorkspaceUiContext ui)
        {
            switch (action)
            {
                case 0: // Rename
                    renameTarget = contextPath;
                    promptMode = 4;
                    promptText = Path.GetFileName(contextPath);
                    break;
                case 1: // Diff vs HEAD
                    string diff = WorkspaceGit.Diff(
                        session.RootPath, contextPath, out string diffError);
                    if (diff == null)
                    {
                        ui.Notify(diffError);
                        break;
                    }
                    List<string> lines = new List<string>(
                        diff.Replace("\r\n", "\n").Split('\n'));
                    string openError = session.OpenVirtual(
                        Path.GetFileName(contextPath) + ".diff", lines);
                    if (openError != null)
                    {
                        ui.Notify(openError);
                    }
                    break;
                case 2: // Copy path
                    GUIUtility.systemCopyBuffer = contextPath;
                    ui.Notify("Path copied.");
                    break;
                case 3: // New file here
                    creationTarget = contextPath;
                    promptMode = 1;
                    promptText = string.Empty;
                    break;
                case 4: // New folder here
                    creationTarget = contextPath;
                    promptMode = 2;
                    promptText = string.Empty;
                    break;
            }
        }

        public void Draw(Rect rect, WorkspaceUiContext ui)
        {
            Rect content = WorkspaceTheme.DrawCard(rect, "EXPLORER");
            if (!session.IsLinked)
            {
                GUI.Label(
                    new Rect(content.x + 12f, content.y + 12f, content.width - 24f, 40f),
                    "No folder linked.",
                    WorkspaceTheme.Body);
                if (ui.Button(
                    new Rect(content.x + 12f, content.y + 52f, content.width - 24f, 30f),
                    "Link Folder…"))
                {
                    string error = session.LinkFolder();
                    if (error != null)
                    {
                        ui.Notify(error);
                    }
                    else
                    {
                        OnWorkspaceRelinked();
                        ui.Notify($"Linked {session.RootName}.");
                    }
                }
                return;
            }

            float y = content.y + 4f;
            if (ui.Button(new Rect(content.x + 10f, y, 58f, 22f), "+ File",
                accent: false, labelStyle: WorkspaceTheme.SmallButtonLabel))
            {
                promptMode = 1;
                promptText = string.Empty;
            }
            if (ui.Button(new Rect(content.x + 72f, y, 70f, 22f), "+ Folder",
                accent: false, labelStyle: WorkspaceTheme.SmallButtonLabel))
            {
                promptMode = 2;
                promptText = string.Empty;
            }
            if (ui.Button(new Rect(content.xMax - 36f, y, 26f, 22f), "⟳",
                accent: false, labelStyle: WorkspaceTheme.SmallButtonLabel))
            {
                listings.Clear();
                onRefresh?.Invoke();
            }
            y += 28f;

            if (PromptActive)
            {
                Rect input = new Rect(content.x + 10f, y, content.width - 20f, 24f);
                PromptInputRect = input;
                GUI.DrawTexture(input, WorkspaceTheme.AccentTex);
                GUI.DrawTexture(
                    new Rect(input.x + 1f, input.y + 1f, input.width - 2f, input.height - 2f),
                    WorkspaceTheme.InputTex);
                string caret = Time.unscaledTime % 1f < 0.55f ? "▏" : " ";
                string hint = promptMode switch
                {
                    1 => "file: ",
                    2 => "folder: ",
                    _ => "rename: "
                };
                GUI.Label(
                    new Rect(input.x + 8f, input.y, input.width - 16f, input.height),
                    hint + promptText + caret,
                    WorkspaceTheme.InputText);
                y += 30f;
            }

            lastTreeRect = new Rect(
                content.x, y, content.width, content.yMax - y - 4f);
            GUI.BeginGroup(lastTreeRect);
            float treeY = -scrollY;
            treeY = DrawDirectory(session.RootPath, treeY, 0, ui);
            contentHeight = treeY + scrollY;
            GUI.EndGroup();
            scrollY = WorkspaceWidgets.VerticalScrollbar(
                lastTreeRect, contentHeight, scrollY, scrollbar, ui);
            DrawContextMenu(content, ui);
        }

        private void DrawContextMenu(Rect content, WorkspaceUiContext ui)
        {
            contextItems.Clear();
            if (contextPath == null)
            {
                return;
            }
            (string label, int action)[] entries = contextIsDirectory
                ? new[]
                {
                    ("Rename…", 0),
                    ("New File Here", 3),
                    ("New Folder Here", 4),
                    ("Copy Path", 2)
                }
                : new[]
                {
                    ("Rename…", 0),
                    ("Diff vs HEAD", 1),
                    ("Copy Path", 2)
                };

            float width = 172f;
            float height = entries.Length * 26f + 6f;
            float x = Mathf.Min(contextPosition.x, content.xMax - width - 4f);
            float menuY = Mathf.Min(contextPosition.y, content.yMax - height - 4f);
            Rect menu = new Rect(x, menuY, width, height);
            GUI.DrawTexture(menu, WorkspaceTheme.BorderTex);
            GUI.DrawTexture(
                new Rect(menu.x + 1f, menu.y + 1f, menu.width - 2f, menu.height - 2f),
                WorkspaceTheme.RailTex);
            float rowY = menu.y + 3f;
            foreach ((string label, int action) in entries)
            {
                Rect row = new Rect(menu.x + 2f, rowY, menu.width - 4f, 26f);
                contextItems.Add((row, action));
                if (row.Contains(ui.Pointer))
                {
                    GUI.DrawTexture(row, WorkspaceTheme.HoverTex);
                }
                GUI.Label(
                    new Rect(row.x + 12f, row.y, row.width - 16f, row.height),
                    label,
                    WorkspaceTheme.TreeItemActive);
                rowY += 26f;
            }
        }

        private float DrawDirectory(string directory, float y, int depth, WorkspaceUiContext ui)
        {
            if (!listings.TryGetValue(directory, out (string[] dirs, string[] files) listing))
            {
                WorkspaceIO.TryListDirectory(
                    session.RootPath, directory, out string[] dirs, out string[] files);
                listing = (dirs, files);
                listings[directory] = listing;
            }

            int drawn = 0;
            foreach (string child in listing.dirs)
            {
                if (++drawn > MaxEntriesPerDirectory)
                {
                    break;
                }
                bool isExpanded = expanded.Contains(child);
                if (DrawRow(y, depth,
                    (isExpanded ? "▾ " : "▸ ") + Path.GetFileName(child),
                    child == creationTarget, false, child, true, ui))
                {
                    if (isExpanded)
                    {
                        expanded.Remove(child);
                    }
                    else
                    {
                        expanded.Add(child);
                    }
                    creationTarget = child;
                }
                y += RowHeight;
                if (isExpanded)
                {
                    y = DrawDirectory(child, y, depth + 1, ui);
                }
            }
            foreach (string file in listing.files)
            {
                if (++drawn > MaxEntriesPerDirectory)
                {
                    GUI.Label(
                        new Rect(12f + depth * 14f, y, lastTreeRect.width, RowHeight),
                        "…",
                        WorkspaceTheme.TreeItem);
                    y += RowHeight;
                    break;
                }
                bool isActive = session.Active != null && session.Active.FullPath == file;
                if (DrawRow(y, depth, Path.GetFileName(file), isActive, isActive,
                    file, false, ui))
                {
                    string error = session.OpenFile(file);
                    if (error != null)
                    {
                        ui.Notify(error);
                    }
                    creationTarget = directory;
                }
                y += RowHeight;
            }
            return y;
        }

        /// <summary>Draws one tree row (with git badge) in group-local
        /// space; true on left click. Right click opens the context menu.</summary>
        private bool DrawRow(
            float y,
            int depth,
            string label,
            bool highlighted,
            bool activeStyle,
            string path,
            bool isDirectory,
            WorkspaceUiContext ui)
        {
            Rect row = new Rect(0f, y, lastTreeRect.width, RowHeight);
            Vector2 localPointer = ui.Pointer
                - new Vector2(lastTreeRect.x, lastTreeRect.y);
            bool hovered = row.Contains(localPointer)
                && lastTreeRect.Contains(ui.Pointer);
            if (highlighted)
            {
                GUI.DrawTexture(row, WorkspaceTheme.RailActiveTex);
            }
            else if (hovered)
            {
                GUI.DrawTexture(row, WorkspaceTheme.HoverTex);
            }
            GUI.Label(
                new Rect(10f + depth * 14f, y, row.width - 32f - depth * 14f, RowHeight),
                label,
                activeStyle ? WorkspaceTheme.TreeItemActive : WorkspaceTheme.TreeItem);

            if (session.GitStatus != null
                && session.GitStatus.TryGetValue(path, out char state))
            {
                GUIStyle badgeStyle = state switch
                {
                    'M' or 'R' => WorkspaceTheme.TokenStyles[4],
                    'D' => WorkspaceTheme.CodeError,
                    '•' => WorkspaceTheme.CodeSystem,
                    _ => WorkspaceTheme.TokenStyles[2]
                };
                GUI.Label(
                    new Rect(row.width - 26f, y, 20f, RowHeight),
                    state.ToString(),
                    badgeStyle);
            }

            if (hovered && ui.RightClickPending)
            {
                ui.RightClickPending = false;
                contextPath = path;
                contextIsDirectory = isDirectory;
                contextPosition = ui.Pointer;
            }
            return ui.Clicked(row, hovered);
        }
    }

    /// <summary>
    /// Agent side panel: pick a coding-agent CLI (Codex, Claude Code, or
    /// any installed provider), describe a task, confirm, and that real
    /// agent process runs against the linked folder with its output
    /// streaming into the transcript. Dispatch always requires an
    /// explicit second confirmation click (the security rule from
    /// VIBECODING_FEATURE.md); nothing auto-dispatches.
    /// </summary>
    internal sealed class AgentPanel : IWorkspacePanel
    {
        private const float LineHeight = 17f;

        private readonly WorkspaceSession session;
        private readonly WorkspaceProcessRunner agentRunner;
        private readonly Action onJobFinished;
        private readonly ScrollbarState scrollbar = new ScrollbarState();

        private AgentRegistry.Provider provider =
            AgentRegistry.ById(PlayerPrefs.GetString("workspace.agentProvider", "codex"));
        private readonly AgentRegistry.DispatchOptions options =
            new AgentRegistry.DispatchOptions();
        private bool providerMenuOpen;
        private Rect providerButtonRect;
        private string promptInput = string.Empty;
        private float confirmUntil;
        private float scrollY;
        private bool autoScroll = true;
        private float lastMaxScroll;
        private Rect inputRect;
        private Rect transcriptRect;
        private bool wasRunning;
        private string dispatchedRoot;
        private string dispatchedAgent;
        private Dictionary<string, long> dispatchedFileStamps;

        public AgentPanel(
            WorkspaceSession session,
            WorkspaceProcessRunner agentRunner,
            Action onJobFinished)
        {
            this.session = session;
            this.agentRunner = agentRunner;
            this.onJobFinished = onJobFinished;
            LoadOptions();
        }

        private void LoadOptions()
        {
            options.ModelIndex =
                PlayerPrefs.GetInt($"workspace.agent.{provider.Id}.model", 0);
            options.EffortIndex =
                PlayerPrefs.GetInt($"workspace.agent.{provider.Id}.effort", 0);
            options.AccessIndex =
                PlayerPrefs.GetInt($"workspace.agent.{provider.Id}.access", 1);
        }

        private void SaveOptions()
        {
            PlayerPrefs.SetInt($"workspace.agent.{provider.Id}.model", options.ModelIndex);
            PlayerPrefs.SetInt($"workspace.agent.{provider.Id}.effort", options.EffortIndex);
            PlayerPrefs.SetInt($"workspace.agent.{provider.Id}.access", options.AccessIndex);
        }

        public bool InputFocused { get; private set; }

        public void ClearFocus()
        {
            InputFocused = false;
        }

        public void HandleInput(WorkspaceUiContext ui)
        {
            // Provider dropdown resolves before other clicks so a choice
            // never falls through to the transcript underneath.
            if (providerMenuOpen && ui.ClickPending)
            {
                bool consumed = false;
                for (int i = 0; i < AgentRegistry.Providers.Length; i++)
                {
                    Rect item = new Rect(
                        providerButtonRect.x,
                        providerButtonRect.yMax + 2f + i * 26f,
                        providerButtonRect.width,
                        26f);
                    if (item.Contains(ui.Pointer))
                    {
                        provider = AgentRegistry.Providers[i];
                        PlayerPrefs.SetString("workspace.agentProvider", provider.Id);
                        LoadOptions();
                        consumed = true;
                        break;
                    }
                }
                providerMenuOpen = false;
                if (consumed || !providerButtonRect.Contains(ui.Pointer))
                {
                    ui.ClickPending = false;
                }
            }

            if (ui.ClickPending)
            {
                if (providerButtonRect.Contains(ui.Pointer))
                {
                    providerMenuOpen = !providerMenuOpen;
                    ui.ClickPending = false;
                }
                else if (inputRect.Contains(ui.Pointer))
                {
                    InputFocused = true;
                    ui.ClickPending = false;
                }
                else
                {
                    InputFocused = false;
                }
            }

            if (InputFocused)
            {
                foreach (char character in ui.TypedText)
                {
                    if (character >= ' ' && character != '\x7F')
                    {
                        promptInput += character;
                    }
                }
                if (ui.Fired.Contains(Key.Backspace) && promptInput.Length > 0)
                {
                    promptInput = promptInput.Substring(0, promptInput.Length - 1);
                }
                if (ui.Fired.Contains(Key.Enter))
                {
                    TryDispatch(ui);
                }
            }

            float wheel = ui.ConsumeScroll(transcriptRect);
            if (!Mathf.Approximately(wheel, 0f))
            {
                scrollY = WorkspaceWidgets.ScrollByWheel(
                    scrollY, wheel, LineHeight, lastMaxScroll);
                autoScroll = scrollY >= lastMaxScroll - 2f;
            }
            if (transcriptRect.Contains(ui.Pointer))
            {
                float page = Mathf.Max(LineHeight, transcriptRect.height - LineHeight);
                if (ui.Fired.Remove(Key.PageUp))
                {
                    scrollY = Mathf.Max(0f, scrollY - page);
                    autoScroll = false;
                }
                if (ui.Fired.Remove(Key.PageDown))
                {
                    scrollY = Mathf.Min(lastMaxScroll, scrollY + page);
                    autoScroll = scrollY >= lastMaxScroll - 2f;
                }
            }

            if (wasRunning && !agentRunner.IsRunning)
            {
                RunJob completed = agentRunner.ActiveOrLast;
                WorkspaceAgentActivity.PublishAgentFinished(
                    dispatchedRoot,
                    dispatchedAgent,
                    completed != null && completed.State == RunJob.StateDone,
                    dispatchedFileStamps);
                dispatchedRoot = null;
                dispatchedAgent = null;
                dispatchedFileStamps = null;
                onJobFinished?.Invoke();
                ui.Notify("Agent job finished — check the tree badges and diffs.");
            }
            wasRunning = agentRunner.IsRunning;
        }

        private void TryDispatch(WorkspaceUiContext ui)
        {
            if (!session.IsLinked)
            {
                ui.Notify("Link a folder first.");
                return;
            }
            if (promptInput.Trim().Length == 0)
            {
                ui.Notify("Describe the task first.");
                return;
            }
            if (agentRunner.IsRunning)
            {
                ui.Notify("An agent job is already running — kill it first.");
                return;
            }
            if (Time.unscaledTime > confirmUntil)
            {
                confirmUntil = Time.unscaledTime + 6f;
                ui.Notify(
                    $"Run {provider.Name} on {session.RootName}? It can modify "
                    + "your files. Confirm within 6s.");
                return;
            }

            string buildError = AgentRegistry.TryBuildCommand(
                provider, promptInput, options,
                out string executable, out string[] arguments);
            if (buildError != null)
            {
                ui.Notify(buildError);
                return;
            }
            // A key stored via Settings rides along as an environment
            // variable; without one the CLI falls back to its own login.
            Dictionary<string, string> environment = null;
            string apiKey = WorkspaceSecrets.Load(provider.SecretKey);
            if (apiKey != null)
            {
                environment = new Dictionary<string, string>
                {
                    [provider.ApiKeyEnvVar] = apiKey
                };
            }
            Dictionary<string, long> beforeDispatch =
                WorkspaceAgentActivity.CaptureFileStamps(session.RootPath);
            string startError = agentRunner.Start(
                provider.Id,
                executable,
                arguments,
                session.RootPath,
                environment,
                redirectStandardInput: false);
            if (startError != null)
            {
                ui.Notify(startError);
                return;
            }
            dispatchedRoot = session.RootPath;
            dispatchedAgent = provider.Name;
            dispatchedFileStamps = beforeDispatch;
            WorkspaceAgentActivity.PublishAgentStarted(dispatchedRoot, dispatchedAgent);
            promptInput = string.Empty;
            confirmUntil = 0f;
            autoScroll = true;
            ui.Notify($"{provider.Name} dispatched on {session.RootName}.");
        }

        public void Draw(Rect rect, WorkspaceUiContext ui)
        {
            Rect content = WorkspaceTheme.DrawCard(rect, "AGENT");
            RunJob job = agentRunner.ActiveOrLast;

            // Provider picker sits in the card header.
            providerButtonRect = new Rect(
                content.xMax - 132f, content.y - WorkspaceTheme.CardHeaderHeight + 4f,
                120f, WorkspaceTheme.CardHeaderHeight - 8f);
            GUI.DrawTexture(providerButtonRect,
                providerMenuOpen ? WorkspaceTheme.AccentTex : WorkspaceTheme.RailActiveTex);
            GUI.Label(providerButtonRect, $" {provider.Name}  ▾", WorkspaceTheme.Tab);

            string status = agentRunner.IsRunning
                ? "<color=#E5C07B>●</color> working…"
                : job != null
                    ? "<color=#98C379>●</color> idle"
                    : "<color=#5C6370>●</color> ready";
            GUI.Label(
                new Rect(content.x + 62f, content.y - WorkspaceTheme.CardHeaderHeight,
                    120f, WorkspaceTheme.CardHeaderHeight),
                status,
                WorkspaceTheme.StatusLeft);
            bool showTranscriptTools = agentRunner.IsRunning
                || (!autoScroll && lastMaxScroll > 0f);
            if (agentRunner.IsRunning
                && ui.Button(new Rect(content.x + 12f, content.y + 6f, 56f, 22f), "Kill",
                    accent: true, labelStyle: WorkspaceTheme.SmallButtonLabel))
            {
                agentRunner.Kill();
            }
            if (!autoScroll && lastMaxScroll > 0f
                && ui.Button(
                    new Rect(
                        content.x + (agentRunner.IsRunning ? 76f : 12f),
                        content.y + 6f,
                        68f,
                        22f),
                    "↓ Latest",
                    accent: false,
                    labelStyle: WorkspaceTheme.SmallButtonLabel))
            {
                scrollY = lastMaxScroll;
                autoScroll = true;
            }

            transcriptRect = new Rect(
                content.x,
                content.y + (showTranscriptTools ? 34f : 6f),
                content.width,
                content.yMax - content.y - 110f - (showTranscriptTools ? 34f : 6f));
            if (job == null)
            {
                lastMaxScroll = 0f;
                GUI.Label(
                    new Rect(content.x + 12f, transcriptRect.y + 8f,
                        content.width - 24f, 76f),
                    $"Pick an agent (top-right — currently {provider.Name}), describe "
                    + "a task below, and Dispatch twice to run it on the linked "
                    + "folder. The agent can read and modify your files.",
                    WorkspaceTheme.Body);
            }
            else
            {
                int count = job.Lines.Count;
                float contentHeight = count * LineHeight + 8f;
                float maxScroll = Mathf.Max(0f, contentHeight - transcriptRect.height);
                lastMaxScroll = maxScroll;
                if (autoScroll)
                {
                    scrollY = maxScroll;
                }
                scrollY = Mathf.Clamp(scrollY, 0f, maxScroll);
                GUI.BeginGroup(transcriptRect);
                int first = Mathf.Max(0, Mathf.FloorToInt(scrollY / LineHeight));
                int last = Mathf.Min(count - 1,
                    first + Mathf.CeilToInt(transcriptRect.height / LineHeight) + 1);
                for (int i = first; i <= last; i++)
                {
                    OutputLine line = job.Lines[i];
                    GUIStyle style = line.Kind switch
                    {
                        OutputLine.KindStderr => WorkspaceTheme.CodeError,
                        OutputLine.KindSystem => WorkspaceTheme.CodeSystem,
                        _ => WorkspaceTheme.CodePlain
                    };
                    GUI.Label(
                        new Rect(10f, i * LineHeight - scrollY + 4f,
                            transcriptRect.width - 22f, LineHeight),
                        line.Text,
                        style);
                }
                GUI.EndGroup();
                float adjusted = WorkspaceWidgets.VerticalScrollbar(
                    transcriptRect, contentHeight, scrollY, scrollbar, ui);
                if (!Mathf.Approximately(adjusted, scrollY))
                {
                    scrollY = adjusted;
                    autoScroll = scrollY >= maxScroll - 2f;
                }
            }

            // Per-dispatch options: cycle-buttons for model, effort, and
            // access; persisted per provider.
            string modelChoice = provider.ModelChoices[
                Mathf.Clamp(options.ModelIndex, 0, provider.ModelChoices.Length - 1)];
            if (ui.Button(
                new Rect(content.x + 12f, content.yMax - 104f, content.width - 24f, 22f),
                $"model: {modelChoice}",
                accent: false, labelStyle: WorkspaceTheme.SmallButtonLabel))
            {
                options.ModelIndex =
                    (options.ModelIndex + 1) % provider.ModelChoices.Length;
                SaveOptions();
            }
            float halfWidth = (content.width - 32f) * 0.5f;
            if (provider.SupportsEffort
                && ui.Button(
                    new Rect(content.x + 12f, content.yMax - 78f, halfWidth, 22f),
                    $"effort: {AgentRegistry.DispatchOptions.EffortNames[options.EffortIndex]}",
                    accent: false, labelStyle: WorkspaceTheme.SmallButtonLabel))
            {
                options.EffortIndex = (options.EffortIndex + 1)
                    % AgentRegistry.DispatchOptions.EffortNames.Length;
                SaveOptions();
            }
            if (ui.Button(
                new Rect(
                    content.x + (provider.SupportsEffort ? 20f + halfWidth : 12f),
                    content.yMax - 78f,
                    provider.SupportsEffort ? halfWidth : content.width - 24f,
                    22f),
                $"access: {AgentRegistry.DispatchOptions.AccessNames[options.AccessIndex]}",
                accent: false, labelStyle: WorkspaceTheme.SmallButtonLabel))
            {
                options.AccessIndex = (options.AccessIndex + 1)
                    % AgentRegistry.DispatchOptions.AccessNames.Length;
                SaveOptions();
                if (options.AccessIndex == 2)
                {
                    ui.Notify("Full access: the agent may act outside the linked folder.");
                }
            }

            inputRect = new Rect(
                content.x + 12f, content.yMax - 46f, content.width - 122f, 34f);
            GUI.DrawTexture(inputRect,
                InputFocused ? WorkspaceTheme.AccentTex : WorkspaceTheme.BorderTex);
            GUI.DrawTexture(
                new Rect(inputRect.x + 1f, inputRect.y + 1f,
                    inputRect.width - 2f, inputRect.height - 2f),
                WorkspaceTheme.InputTex);
            string caret = InputFocused && Time.unscaledTime % 1f < 0.55f ? "▏" : "";
            GUI.Label(
                new Rect(inputRect.x + 10f, inputRect.y,
                    inputRect.width - 20f, inputRect.height),
                promptInput.Length == 0 && !InputFocused
                    ? "Describe a task…"
                    : promptInput + caret,
                promptInput.Length == 0 && !InputFocused
                    ? WorkspaceTheme.Body
                    : WorkspaceTheme.InputText);
            bool confirming = Time.unscaledTime <= confirmUntil;
            if (ui.Button(
                new Rect(inputRect.xMax + 8f, inputRect.y,
                    content.width - inputRect.width - 32f, 34f),
                confirming ? "Confirm" : "Dispatch"))
            {
                TryDispatch(ui);
            }

            // Dropdown painted last so it overlays the transcript.
            if (providerMenuOpen)
            {
                for (int i = 0; i < AgentRegistry.Providers.Length; i++)
                {
                    AgentRegistry.Provider option = AgentRegistry.Providers[i];
                    Rect item = new Rect(
                        providerButtonRect.x, providerButtonRect.yMax + 2f + i * 26f,
                        providerButtonRect.width, 26f);
                    GUI.DrawTexture(item, item.Contains(ui.Pointer)
                        ? WorkspaceTheme.AccentTex
                        : WorkspaceTheme.CardTex);
                    GUI.DrawTexture(new Rect(item.x, item.y, item.width, 1f),
                        WorkspaceTheme.BorderTex);
                    GUI.Label(
                        new Rect(item.x + 10f, item.y, item.width - 20f, item.height),
                        option.Name + (option.Id == provider.Id ? "  ✓" : ""),
                        WorkspaceTheme.TreeItem);
                }
            }
        }
    }
}
