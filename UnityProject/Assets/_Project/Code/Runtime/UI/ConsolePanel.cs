using System.Collections.Generic;
using ObliteratusAI.Workspace;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ObliteratusAI.UI
{
    /// <summary>
    /// Bottom console with three tabs: TERMINAL (a persistent login-shell
    /// zsh session behind an explicit per-workspace trust gate), OUTPUT
    /// (run-file jobs, which can also receive stdin while running), and
    /// TASKS (history). The input row has caret editing, command history
    /// (Up/Down), paste, and Ctrl+C / Ctrl+D / Ctrl+L. Still not a PTY:
    /// no tab completion, prompts, or full-screen programs.
    /// </summary>
    internal sealed class ConsolePanel : IWorkspacePanel
    {
        private const float LineHeight = 18f;
        private const float TabRowHeight = 28f;
        private const float InputRowHeight = 26f;
        private const int MaxHistory = 60;

        private readonly WorkspaceSession session;
        private readonly WorkspaceProcessRunner jobRunner;
        private readonly WorkspaceProcessRunner shellRunner;
        private readonly ScrollbarState scrollbar = new ScrollbarState();
        private readonly List<string> commandHistory = new List<string>();
        private int historyIndex = -1;
        private string historyDraft = string.Empty;
        private int activeTab;
        private float scrollY;
        private bool autoScroll = true;
        private float lastMaxScroll;
        private Rect lastBodyRect;
        private Rect inputRowRect;
        private string shellInput = string.Empty;
        private int inputCaret;
        private float inputCharWidth;

        public ConsolePanel(
            WorkspaceSession session,
            WorkspaceProcessRunner jobRunner,
            WorkspaceProcessRunner shellRunner)
        {
            this.session = session;
            this.jobRunner = jobRunner;
            this.shellRunner = shellRunner;
        }

        public bool InputFocused { get; private set; }

        /// <summary>OUTPUT tab — where ▶ Run jobs stream.</summary>
        public void FocusOutput()
        {
            activeTab = 1;
            autoScroll = true;
        }

        /// <summary>TERMINAL tab — the interactive shell.</summary>
        public void FocusShell()
        {
            activeTab = 0;
            autoScroll = true;
        }

        public void FocusTasks()
        {
            activeTab = 2;
        }

        public void ClearFocus()
        {
            InputFocused = false;
        }

        public void ClearOutput()
        {
            ActiveRunner.ActiveOrLast?.Lines.Clear();
            scrollY = 0f;
            lastMaxScroll = 0f;
            autoScroll = true;
        }

        public void KillActive()
        {
            ActiveRunner.Kill();
        }

        /// <summary>The runner whose stream the active tab shows (TASKS
        /// maps to the job runner).</summary>
        private WorkspaceProcessRunner ActiveRunner =>
            activeTab == 0 ? shellRunner : jobRunner;

        /// <summary>The input row feeds the shell on TERMINAL and the
        /// running job's stdin on OUTPUT.</summary>
        private bool InputRowAvailable =>
            activeTab == 0
                ? session.IsLinked && session.TerminalTrusted
                : activeTab == 1 && jobRunner.IsRunning;

        public void HandleInput(WorkspaceUiContext ui)
        {
            if (ui.ClickPending)
            {
                if (InputRowAvailable && inputRowRect.Contains(ui.Pointer))
                {
                    InputFocused = true;
                    ui.ClickPending = false;
                }
                else
                {
                    InputFocused = false;
                }
            }

            if (InputFocused && InputRowAvailable)
            {
                HandleTypedInput(ui);
                HandleControlKeys(ui);
            }

            float wheel = ui.ConsumeScroll(lastBodyRect);
            if (!Mathf.Approximately(wheel, 0f))
            {
                scrollY = WorkspaceWidgets.ScrollByWheel(
                    scrollY, wheel, LineHeight, lastMaxScroll);
                autoScroll = scrollY >= lastMaxScroll - 2f;
            }
            if (lastBodyRect.Contains(ui.Pointer) && activeTab < 2)
            {
                float page = Mathf.Max(LineHeight, lastBodyRect.height - LineHeight);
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
        }

        private void HandleTypedInput(WorkspaceUiContext ui)
        {
            foreach (char character in ui.TypedText)
            {
                if (character >= ' ' && character != '\x7F')
                {
                    InsertAtCaret(character.ToString());
                }
            }
            if (ui.PasteChord)
            {
                PasteClipboard(ui);
            }
            if (ui.Fired.Contains(Key.Backspace) && inputCaret > 0)
            {
                shellInput = shellInput.Remove(inputCaret - 1, 1);
                inputCaret--;
            }
            if (ui.Fired.Contains(Key.Delete) && inputCaret < shellInput.Length)
            {
                shellInput = shellInput.Remove(inputCaret, 1);
            }
            if (ui.Fired.Contains(Key.LeftArrow))
            {
                inputCaret = Mathf.Max(0, inputCaret - 1);
            }
            if (ui.Fired.Contains(Key.RightArrow))
            {
                inputCaret = Mathf.Min(shellInput.Length, inputCaret + 1);
            }
            if (ui.Fired.Contains(Key.Home))
            {
                inputCaret = 0;
            }
            if (ui.Fired.Contains(Key.End))
            {
                inputCaret = shellInput.Length;
            }
            if (ui.Fired.Contains(Key.UpArrow))
            {
                RecallHistory(-1);
            }
            if (ui.Fired.Contains(Key.DownArrow))
            {
                RecallHistory(1);
            }
            if (ui.Fired.Contains(Key.Enter))
            {
                SubmitLine(ui);
            }
        }

        /// <summary>Ctrl+C interrupt, Ctrl+D EOF, Ctrl+L clear — read
        /// directly because these are terminal verbs, not editor chords.</summary>
        private void HandleControlKeys(WorkspaceUiContext ui)
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null
                || (!keyboard.leftCtrlKey.isPressed && !keyboard.rightCtrlKey.isPressed))
            {
                return;
            }
            if (keyboard.cKey.wasPressedThisFrame)
            {
                if (ActiveRunner.IsRunning)
                {
                    ActiveRunner.Interrupt();
                }
                shellInput = string.Empty;
                inputCaret = 0;
            }
            if (keyboard.dKey.wasPressedThisFrame && ActiveRunner.IsRunning)
            {
                string error = ActiveRunner.CloseInput();
                ActiveRunner.AppendSystemLine("^D");
                if (error != null)
                {
                    ui.Notify(error);
                }
            }
            if (keyboard.lKey.wasPressedThisFrame)
            {
                ActiveRunner.ActiveOrLast?.Lines.Clear();
            }
        }

        private void InsertAtCaret(string text)
        {
            inputCaret = Mathf.Clamp(inputCaret, 0, shellInput.Length);
            shellInput = shellInput.Insert(inputCaret, text);
            inputCaret += text.Length;
        }

        /// <summary>Multiline paste behaves like a terminal: complete
        /// lines submit immediately, the last fragment stays editable.</summary>
        private void PasteClipboard(WorkspaceUiContext ui)
        {
            string clipboard = GUIUtility.systemCopyBuffer;
            if (string.IsNullOrEmpty(clipboard))
            {
                return;
            }
            clipboard = clipboard.Replace("\r\n", "\n").Replace('\r', '\n');
            string[] segments = clipboard.Split('\n');
            for (int i = 0; i < segments.Length; i++)
            {
                InsertAtCaret(segments[i]);
                if (i < segments.Length - 1)
                {
                    SubmitLine(ui);
                }
            }
        }

        private void RecallHistory(int direction)
        {
            if (commandHistory.Count == 0)
            {
                return;
            }
            if (historyIndex < 0)
            {
                if (direction > 0)
                {
                    return;
                }
                historyDraft = shellInput;
                historyIndex = commandHistory.Count;
            }
            historyIndex += direction;
            if (historyIndex >= commandHistory.Count)
            {
                historyIndex = -1;
                shellInput = historyDraft;
            }
            else
            {
                historyIndex = Mathf.Max(0, historyIndex);
                shellInput = commandHistory[historyIndex];
            }
            inputCaret = shellInput.Length;
        }

        private void SubmitLine(WorkspaceUiContext ui)
        {
            string line = shellInput;
            shellInput = string.Empty;
            inputCaret = 0;
            historyIndex = -1;
            if (line.Length > 0
                && (commandHistory.Count == 0
                    || commandHistory[commandHistory.Count - 1] != line))
            {
                commandHistory.Add(line);
                if (commandHistory.Count > MaxHistory)
                {
                    commandHistory.RemoveAt(0);
                }
            }

            if (activeTab == 1)
            {
                if (!jobRunner.IsRunning)
                {
                    ui.Notify("No running program to send input to.");
                    return;
                }
                jobRunner.AppendSystemLine($"→ {line}");
                string sendError = jobRunner.SendInput(line);
                if (sendError != null)
                {
                    ui.Notify(sendError);
                }
                autoScroll = true;
                return;
            }

            if (!session.IsLinked)
            {
                ui.Notify("Link a folder first.");
                return;
            }
            if (!shellRunner.IsRunning)
            {
                string error = StartShell();
                if (error != null)
                {
                    ui.Notify(error);
                    return;
                }
            }
            shellRunner.AppendSystemLine($"❯ {line}");
            string inputError = shellRunner.SendInput(line);
            if (inputError != null)
            {
                ui.Notify(inputError);
            }
            autoScroll = true;
        }

        /// <summary>Login shell (-l) so the terminal sees the same PATH
        /// (Homebrew, rustup, nvm…) as the file runners' probe.</summary>
        private string StartShell()
        {
            return shellRunner.Start(
                "shell", "/bin/zsh", new[] { "-l", "-s" }, session.RootPath);
        }

        public void Draw(Rect rect, WorkspaceUiContext ui)
        {
            Rect content = WorkspaceTheme.DrawCard(rect, null);
            string[] labels = { "TERMINAL", "OUTPUT", "TASKS" };
            for (int i = 0; i < labels.Length; i++)
            {
                Rect tab = new Rect(content.x + i * 104f, content.y, 104f, TabRowHeight);
                bool active = i == activeTab;
                if (active)
                {
                    GUI.DrawTexture(
                        new Rect(tab.x, tab.y, tab.width, 2f), WorkspaceTheme.AccentTex);
                }
                else if (tab.Contains(ui.Pointer))
                {
                    GUI.DrawTexture(tab, WorkspaceTheme.HoverTex);
                }
                GUI.Label(tab, labels[i], active ? WorkspaceTheme.Tab : WorkspaceTheme.TabMuted);
                if (ui.Clicked(tab))
                {
                    activeTab = i;
                    autoScroll = true;
                }
            }

            WorkspaceProcessRunner runner = ActiveRunner;
            RunJob job = runner.ActiveOrLast;
            if (activeTab < 2)
            {
                float buttonX = content.xMax - 66f;
                if (runner.IsRunning)
                {
                    if (ui.Button(new Rect(buttonX, content.y + 3f, 56f, 22f), "Kill",
                        accent: true, labelStyle: WorkspaceTheme.SmallButtonLabel))
                    {
                        runner.Kill();
                    }
                    buttonX -= 66f;
                }
                if (job != null
                    && ui.Button(new Rect(buttonX, content.y + 3f, 56f, 22f), "Clear",
                        accent: false, labelStyle: WorkspaceTheme.SmallButtonLabel))
                {
                    job.Lines.Clear();
                    scrollY = 0f;
                    autoScroll = true;
                }
                if (job != null && !autoScroll && lastMaxScroll > 0f)
                {
                    buttonX -= 76f;
                    if (ui.Button(
                        new Rect(buttonX, content.y + 3f, 66f, 22f),
                        "↓ Latest",
                        accent: false,
                        labelStyle: WorkspaceTheme.SmallButtonLabel))
                    {
                        scrollY = lastMaxScroll;
                        autoScroll = true;
                    }
                }
                if (activeTab == 0 && session.TerminalTrusted)
                {
                    buttonX -= 76f;
                    if (ui.Button(new Rect(buttonX, content.y + 3f, 66f, 22f), "⟳ New",
                        accent: false, labelStyle: WorkspaceTheme.SmallButtonLabel))
                    {
                        RestartShell(ui);
                    }
                }
            }

            GUI.DrawTexture(
                new Rect(content.x, content.y + TabRowHeight, content.width, 1f),
                WorkspaceTheme.BorderTex);
            bool showInputRow = InputRowAvailable;
            float bodyBottom = showInputRow
                ? content.yMax - InputRowHeight - 2f
                : content.yMax;
            lastBodyRect = new Rect(
                content.x,
                content.y + TabRowHeight + 1f,
                content.width,
                bodyBottom - content.y - TabRowHeight - 1f);

            if (activeTab == 2)
            {
                DrawTasks();
            }
            else if (activeTab == 0 && session.IsLinked && !session.TerminalTrusted)
            {
                DrawTrustGate(ui);
            }
            else
            {
                DrawStream(job, ui, activeTab == 0);
            }

            if (showInputRow)
            {
                DrawInputRow(content, ui);
            }
        }

        private void RestartShell(WorkspaceUiContext ui)
        {
            if (shellRunner.IsRunning)
            {
                shellRunner.Kill();
            }
            shellRunner.ActiveOrLast?.Lines.Clear();
            string error = StartShell();
            ui.Notify(error ?? "New shell session started.");
            autoScroll = true;
        }

        /// <summary>The shell can run anything and leave the linked
        /// folder, unlike every other workspace surface — so it requires
        /// one explicit consent per workspace.</summary>
        private void DrawTrustGate(WorkspaceUiContext ui)
        {
            GUI.Label(
                new Rect(lastBodyRect.x + 14f, lastBodyRect.y + 8f,
                    lastBodyRect.width - 28f, LineHeight * 2f),
                "The terminal runs real commands with your user account and "
                + "is not confined to the linked folder.",
                WorkspaceTheme.CodeSystem);
            if (ui.Button(
                new Rect(lastBodyRect.x + 14f, lastBodyRect.y + LineHeight * 2f + 12f,
                    220f, 26f),
                "Trust Workspace & Enable"))
            {
                session.TrustTerminal();
                ui.Notify("Terminal enabled for this workspace.");
            }
        }

        private void DrawInputRow(Rect content, WorkspaceUiContext ui)
        {
            inputRowRect = new Rect(
                content.x, content.yMax - InputRowHeight, content.width, InputRowHeight);
            GUI.DrawTexture(
                new Rect(inputRowRect.x, inputRowRect.y - 1f, inputRowRect.width, 1f),
                InputFocused ? WorkspaceTheme.AccentTex : WorkspaceTheme.BorderTex);
            GUI.DrawTexture(inputRowRect, WorkspaceTheme.InputTex);

            string hint = activeTab == 1
                ? "→ stdin: "
                : shellRunner.IsRunning
                    ? "❯ "
                    : "❯ (Enter starts a shell in the linked folder)  ";
            GUI.Label(
                new Rect(inputRowRect.x + 12f, inputRowRect.y,
                    inputRowRect.width - 24f, inputRowRect.height),
                hint + shellInput,
                WorkspaceTheme.InputText);

            if (InputFocused && Time.unscaledTime % 1f < 0.55f)
            {
                if (inputCharWidth <= 0f)
                {
                    inputCharWidth = WorkspaceTheme.InputText
                        .CalcSize(new GUIContent("0123456789")).x / 10f;
                }
                float caretX = inputRowRect.x + 12f
                    + (hint.Length + inputCaret) * inputCharWidth;
                GUI.DrawTexture(
                    new Rect(caretX, inputRowRect.y + 4f, 2f, InputRowHeight - 8f),
                    WorkspaceTheme.AccentTex);
            }
        }

        private void DrawStream(RunJob job, WorkspaceUiContext ui, bool shellMode)
        {
            if (job == null)
            {
                lastMaxScroll = 0f;
                string idle = shellMode
                    ? "Interactive shell — click the row below, type a command, press Enter."
                    : session.IsLinked
                        ? $"> {session.RootPath}"
                        : "> waiting for workspace…";
                GUI.Label(
                    new Rect(lastBodyRect.x + 14f, lastBodyRect.y + 8f,
                        lastBodyRect.width - 28f, LineHeight * 2f),
                    idle,
                    WorkspaceTheme.CodeSystem);
                return;
            }

            int lineCount = job.Lines.Count;
            float contentHeight = lineCount * LineHeight + 10f;
            float maxScroll = Mathf.Max(0f, contentHeight - lastBodyRect.height);
            lastMaxScroll = maxScroll;
            if (autoScroll)
            {
                scrollY = maxScroll;
            }
            scrollY = Mathf.Clamp(scrollY, 0f, maxScroll);
            if (scrollY >= maxScroll - 2f)
            {
                autoScroll = true;
            }

            GUI.BeginGroup(lastBodyRect);
            int firstLine = Mathf.Max(0, Mathf.FloorToInt(scrollY / LineHeight));
            int lastLine = Mathf.Min(
                lineCount - 1,
                firstLine + Mathf.CeilToInt(lastBodyRect.height / LineHeight) + 1);
            for (int i = firstLine; i <= lastLine; i++)
            {
                OutputLine line = job.Lines[i];
                GUIStyle style = line.Kind switch
                {
                    OutputLine.KindStderr => WorkspaceTheme.CodeError,
                    OutputLine.KindSystem => WorkspaceTheme.CodeSystem,
                    _ => WorkspaceTheme.CodePlain
                };
                GUI.Label(
                    new Rect(14f, i * LineHeight - scrollY + 5f,
                        lastBodyRect.width - 28f, LineHeight),
                    line.Text,
                    style);
            }
            GUI.EndGroup();

            float adjusted = WorkspaceWidgets.VerticalScrollbar(
                lastBodyRect, contentHeight, scrollY, scrollbar, ui);
            if (!Mathf.Approximately(adjusted, scrollY))
            {
                scrollY = adjusted;
                autoScroll = scrollY >= maxScroll - 2f;
            }
        }

        private void DrawTasks()
        {
            if (jobRunner.History.Count == 0 && !jobRunner.IsRunning)
            {
                GUI.Label(
                    new Rect(lastBodyRect.x + 14f, lastBodyRect.y + 8f,
                        lastBodyRect.width - 28f, LineHeight),
                    "No runs yet — open a file and press ▶ Run.",
                    WorkspaceTheme.CodeSystem);
                return;
            }

            float y = lastBodyRect.y + 6f;
            RunJob active = jobRunner.ActiveOrLast;
            if (jobRunner.IsRunning && active != null)
            {
                GUI.Label(
                    new Rect(lastBodyRect.x + 14f, y, lastBodyRect.width - 28f, LineHeight),
                    $"● {active.Name} — running "
                    + $"({Time.realtimeSinceStartup - active.StartedAt:F0}s)",
                    WorkspaceTheme.CodePlain);
                y += LineHeight;
            }
            foreach (RunJob job in jobRunner.History)
            {
                if (y > lastBodyRect.yMax - LineHeight)
                {
                    break;
                }
                string state = job.State switch
                {
                    RunJob.StateDone => "ok",
                    RunJob.StateKilled => "killed",
                    _ => $"exit {job.ExitCode}"
                };
                GUIStyle style = job.State == RunJob.StateDone
                    ? WorkspaceTheme.CodeSystem
                    : WorkspaceTheme.CodeError;
                GUI.Label(
                    new Rect(lastBodyRect.x + 14f, y, lastBodyRect.width - 28f, LineHeight),
                    $"{job.Name}  —  {state}  —  {job.Duration:F2}s",
                    style);
                y += LineHeight;
            }
        }
    }
}
