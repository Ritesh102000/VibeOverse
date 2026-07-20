using System.Collections.Generic;
using ObliteratusAI.Workspace;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ObliteratusAI.UI
{
    /// <summary>
    /// VS Code-style source control view for the left slot: branch line,
    /// commit message box, Stage All / Commit, and the change list split
    /// into STAGED CHANGES and CHANGES with per-file stage/unstage.
    /// Clicking a row opens the file. Stage, unstage, and commit are the
    /// only mutations; discard deliberately does not exist here.
    /// </summary>
    internal sealed class SourceControlPanel : IWorkspacePanel
    {
        private const float RowHeight = 22f;
        private const float RefreshSeconds = 3f;

        private readonly WorkspaceSession session;
        private readonly ScrollbarState scrollbar = new ScrollbarState();

        private List<WorkspaceGit.ChangeEntry> entries =
            new List<WorkspaceGit.ChangeEntry>();
        private float nextRefreshAt;
        private string message = string.Empty;
        private Rect messageRect;
        private Rect lastBodyRect;
        private float scrollY;
        private float contentHeight;

        public SourceControlPanel(WorkspaceSession session)
        {
            this.session = session;
        }

        public bool InputFocused { get; private set; }

        public void HandleInput(WorkspaceUiContext ui)
        {
            if (ui.ClickPending)
            {
                if (messageRect.Contains(ui.Pointer))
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
                        message += character;
                    }
                }
                if (ui.Fired.Contains(Key.Backspace) && message.Length > 0)
                {
                    message = message.Substring(0, message.Length - 1);
                }
                if (ui.Fired.Contains(Key.Enter))
                {
                    CommitNow(ui);
                }
            }

            float wheel = ui.ConsumeScroll(lastBodyRect);
            if (!Mathf.Approximately(wheel, 0f))
            {
                scrollY = WorkspaceWidgets.ScrollByWheel(
                    scrollY,
                    wheel,
                    RowHeight,
                    Mathf.Max(0f, contentHeight - lastBodyRect.height));
            }
        }

        private void RefreshIfDue()
        {
            if (!session.IsLinked || Time.unscaledTime < nextRefreshAt)
            {
                return;
            }
            nextRefreshAt = Time.unscaledTime + RefreshSeconds;
            entries = WorkspaceGit.ChangeEntries(session.RootPath)
                ?? new List<WorkspaceGit.ChangeEntry>();
        }

        private void AfterMutation()
        {
            nextRefreshAt = 0f;
            session.RefreshGitStatus(force: true);
        }

        private void CommitNow(WorkspaceUiContext ui)
        {
            if (message.Trim().Length == 0)
            {
                ui.Notify("Write a commit message first.");
                return;
            }
            bool anyStaged = false;
            foreach (WorkspaceGit.ChangeEntry entry in entries)
            {
                anyStaged |= entry.Staged;
            }
            if (!anyStaged)
            {
                ui.Notify("Stage changes first (+ on a file, or Stage All).");
                return;
            }
            string error = WorkspaceGit.Commit(session.RootPath, message);
            if (error != null)
            {
                ui.Notify(error);
                return;
            }
            ui.Notify("Committed.");
            message = string.Empty;
            InputFocused = false;
            AfterMutation();
        }

        public void Draw(Rect rect, WorkspaceUiContext ui)
        {
            Rect content = WorkspaceTheme.DrawCard(rect, "SOURCE CONTROL");
            RefreshIfDue();

            if (!session.IsLinked)
            {
                GUI.Label(
                    new Rect(content.x + 12f, content.y + 12f, content.width - 24f, 40f),
                    "Link a folder first.",
                    WorkspaceTheme.Body);
                return;
            }
            if (session.GitBranch == null)
            {
                GUI.Label(
                    new Rect(content.x + 12f, content.y + 12f, content.width - 24f, 56f),
                    "Not a git repository (or git is unavailable).",
                    WorkspaceTheme.Body);
                return;
            }

            float y = content.y + 8f;
            GUI.Label(
                new Rect(content.x + 12f, y, content.width - 24f, 20f),
                $"⎇ {session.GitBranch}",
                WorkspaceTheme.Strong);
            y += 26f;

            messageRect = new Rect(content.x + 10f, y, content.width - 20f, 26f);
            GUI.DrawTexture(messageRect,
                InputFocused ? WorkspaceTheme.AccentTex : WorkspaceTheme.BorderTex);
            GUI.DrawTexture(
                new Rect(messageRect.x + 1f, messageRect.y + 1f,
                    messageRect.width - 2f, messageRect.height - 2f),
                WorkspaceTheme.InputTex);
            string caret = InputFocused && Time.unscaledTime % 1f < 0.55f ? "▏" : "";
            GUI.Label(
                new Rect(messageRect.x + 8f, messageRect.y, messageRect.width - 16f,
                    messageRect.height),
                message.Length == 0 && !InputFocused
                    ? "Commit message…"
                    : message + caret,
                message.Length == 0 && !InputFocused
                    ? WorkspaceTheme.Body
                    : WorkspaceTheme.InputText);
            y += 32f;

            float half = (content.width - 28f) * 0.5f;
            if (ui.Button(new Rect(content.x + 10f, y, half, 26f), "Commit"))
            {
                CommitNow(ui);
            }
            if (ui.Button(new Rect(content.x + 18f + half, y, half, 26f), "Stage All",
                accent: false, labelStyle: WorkspaceTheme.SmallButtonLabel))
            {
                string error = WorkspaceGit.StageAll(session.RootPath);
                ui.Notify(error ?? "All changes staged.");
                AfterMutation();
            }
            y += 34f;

            lastBodyRect = new Rect(content.x, y, content.width, content.yMax - y - 4f);
            scrollY = Mathf.Clamp(
                scrollY, 0f, Mathf.Max(0f, contentHeight - lastBodyRect.height));
            GUI.BeginGroup(lastBodyRect);
            float groupY = -scrollY;
            groupY = DrawGroup("STAGED CHANGES", staged: true, groupY, ui);
            groupY = DrawGroup("CHANGES", staged: false, groupY, ui);
            if (entries.Count == 0)
            {
                GUI.Label(
                    new Rect(12f, groupY + 4f, lastBodyRect.width - 24f, 20f),
                    "No changes.",
                    WorkspaceTheme.Body);
                groupY += 28f;
            }
            contentHeight = groupY + scrollY;
            GUI.EndGroup();
            scrollY = WorkspaceWidgets.VerticalScrollbar(
                lastBodyRect, contentHeight, scrollY, scrollbar, ui);
        }

        private float DrawGroup(
            string title,
            bool staged,
            float y,
            WorkspaceUiContext ui)
        {
            bool any = false;
            foreach (WorkspaceGit.ChangeEntry entry in entries)
            {
                any |= entry.Staged == staged;
            }
            if (!any)
            {
                return y;
            }

            GUI.Label(
                new Rect(12f, y, lastBodyRect.width - 24f, RowHeight),
                title,
                WorkspaceTheme.CardTitle);
            y += RowHeight;

            Vector2 localPointer = ui.Pointer
                - new Vector2(lastBodyRect.x, lastBodyRect.y);
            foreach (WorkspaceGit.ChangeEntry entry in entries)
            {
                if (entry.Staged != staged)
                {
                    continue;
                }

                Rect row = new Rect(0f, y, lastBodyRect.width - 12f, RowHeight);
                bool rowHovered = row.Contains(localPointer)
                    && lastBodyRect.Contains(ui.Pointer);
                if (rowHovered)
                {
                    GUI.DrawTexture(row, WorkspaceTheme.HoverTex);
                }

                char state = staged ? entry.Index : entry.Work;
                GUI.Label(
                    new Rect(12f, y, 16f, RowHeight),
                    state.ToString(),
                    WorkspaceTheme.TreeItemActive);
                GUI.Label(
                    new Rect(30f, y, row.width - 56f, RowHeight),
                    entry.Relative,
                    WorkspaceTheme.TreeItem);

                Rect action = new Rect(row.xMax - 24f, y + 2f, 18f, RowHeight - 4f);
                bool actionHovered = action.Contains(localPointer)
                    && lastBodyRect.Contains(ui.Pointer);
                if (rowHovered || actionHovered)
                {
                    if (actionHovered)
                    {
                        GUI.DrawTexture(action, WorkspaceTheme.HoverTex);
                    }
                    GUI.Label(action, staged ? "−" : "+", WorkspaceTheme.Tab);
                }
                if (ui.Clicked(action, actionHovered))
                {
                    string error = staged
                        ? WorkspaceGit.Unstage(session.RootPath, entry.Relative)
                        : WorkspaceGit.Stage(session.RootPath, entry.Relative);
                    if (error != null)
                    {
                        ui.Notify(error);
                    }
                    AfterMutation();
                }
                else if (ui.Clicked(row, rowHovered))
                {
                    if (state == 'D')
                    {
                        ui.Notify("File is deleted in the worktree.");
                    }
                    else
                    {
                        string error = session.OpenFile(entry.Absolute);
                        if (error != null)
                        {
                            ui.Notify(error);
                        }
                    }
                }
                y += RowHeight;
            }
            return y + 6f;
        }
    }
}
