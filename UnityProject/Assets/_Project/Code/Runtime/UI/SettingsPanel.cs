using System;
using ObliteratusAI.Workspace;
using UnityEngine;
using UnityEngine.InputSystem;

namespace ObliteratusAI.UI
{
    /// <summary>
    /// Settings view for the left slot (⚙ rail icon). Its first section
    /// is agent sign-in: per provider it shows install and auth state
    /// and offers the browser Sign In flow (where the CLI supports it
    /// from pipes) and a masked API-key field stored in the macOS
    /// Keychain and injected as an environment variable at dispatch.
    /// </summary>
    internal sealed class SettingsPanel : IWorkspacePanel
    {
        private const float BlockHeight = 112f;

        private readonly WorkspaceProcessRunner jobRunner;
        private readonly Action focusOutput;

        private string editingProviderId;
        private string keyInput = string.Empty;
        private Rect keyInputRect;

        // Install/auth probes are slow-ish (login shell, keychain), so
        // they refresh on a timer, not per frame.
        private float nextProbeAt;
        private bool[] installed = new bool[AgentRegistry.Providers.Length];
        private bool[] authenticated = new bool[AgentRegistry.Providers.Length];

        public SettingsPanel(WorkspaceProcessRunner jobRunner, Action focusOutput)
        {
            this.jobRunner = jobRunner;
            this.focusOutput = focusOutput;
        }

        public bool InputFocused { get; private set; }

        private void ProbeIfDue()
        {
            if (Time.unscaledTime < nextProbeAt)
            {
                return;
            }
            nextProbeAt = Time.unscaledTime + 6f;
            for (int i = 0; i < AgentRegistry.Providers.Length; i++)
            {
                AgentRegistry.Provider provider = AgentRegistry.Providers[i];
                installed[i] = AgentRegistry.IsInstalled(provider);
                authenticated[i] = AgentRegistry.IsAuthenticated(provider);
            }
        }

        public void HandleInput(WorkspaceUiContext ui)
        {
            if (ui.ClickPending)
            {
                if (editingProviderId != null && keyInputRect.Contains(ui.Pointer))
                {
                    InputFocused = true;
                    ui.ClickPending = false;
                }
                else
                {
                    InputFocused = false;
                }
            }

            if (InputFocused && editingProviderId != null)
            {
                foreach (char character in ui.TypedText)
                {
                    if (character > ' ' && character != '\x7F')
                    {
                        keyInput += character;
                    }
                }
                if (ui.PasteChord)
                {
                    string clipboard = GUIUtility.systemCopyBuffer;
                    if (!string.IsNullOrEmpty(clipboard))
                    {
                        keyInput += clipboard.Trim();
                    }
                }
                if (ui.Fired.Contains(Key.Backspace) && keyInput.Length > 0)
                {
                    keyInput = keyInput.Substring(0, keyInput.Length - 1);
                }
                if (ui.Fired.Contains(Key.Enter))
                {
                    SaveKey(ui);
                }
            }
        }

        private void SaveKey(WorkspaceUiContext ui)
        {
            AgentRegistry.Provider provider = AgentRegistry.ById(editingProviderId);
            if (keyInput.Trim().Length == 0)
            {
                ui.Notify("Paste a key first.");
                return;
            }
            bool stored = WorkspaceSecrets.Store(provider.SecretKey, keyInput.Trim());
            ui.Notify(stored
                ? $"{provider.Name} key stored in the Keychain."
                : "Keychain refused the key.");
            keyInput = string.Empty;
            editingProviderId = null;
            InputFocused = false;
            nextProbeAt = 0f;
        }

        private void RunInstall(AgentRegistry.Provider provider, WorkspaceUiContext ui)
        {
            if (jobRunner.IsRunning)
            {
                ui.Notify("Another process is running in OUTPUT — kill it first.");
                return;
            }
            string npm = RunnerRegistry.ResolveCommandName("npm", out _);
            if (npm == null)
            {
                ui.Notify("Installing needs Node.js (brew install node).");
                return;
            }
            try
            {
                System.IO.Directory.CreateDirectory(AgentRegistry.ManagedRoot);
            }
            catch (Exception exception)
            {
                ui.Notify($"Install folder unavailable: {exception.Message}");
                return;
            }
            string startError = jobRunner.Start(
                $"{provider.Id}-install",
                npm,
                new[]
                {
                    "install", "--prefix", AgentRegistry.ManagedRoot,
                    provider.NpmPackage
                },
                AgentRegistry.ManagedRoot);
            if (startError != null)
            {
                ui.Notify(startError);
                return;
            }
            focusOutput?.Invoke();
            ui.Notify($"Installing {provider.Name} — watch OUTPUT.");
            nextProbeAt = Time.unscaledTime + 4f;
        }

        private void RunSignIn(AgentRegistry.Provider provider, WorkspaceUiContext ui)
        {
            if (jobRunner.IsRunning)
            {
                ui.Notify("Another process is running in OUTPUT — kill it first.");
                return;
            }
            string executable = AgentRegistry.ResolveInstalledExecutable(provider);
            if (executable == null)
            {
                ui.Notify($"{provider.Name} is not installed yet. {provider.Hint}");
                return;
            }
            string home = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            string startError = jobRunner.Start(
                $"{provider.Id}-login", executable, provider.LoginArguments, home);
            if (startError != null)
            {
                ui.Notify(startError);
                return;
            }
            focusOutput?.Invoke();
            ui.Notify("Complete the sign-in in your browser; watch OUTPUT.");
            nextProbeAt = Time.unscaledTime + 3f;
        }

        public void Draw(Rect rect, WorkspaceUiContext ui)
        {
            Rect content = WorkspaceTheme.DrawCard(rect, "SETTINGS");
            ProbeIfDue();

            float y = content.y + 8f;
            GUI.Label(
                new Rect(content.x + 12f, y, content.width - 24f, 18f),
                "AGENT SIGN-IN",
                WorkspaceTheme.CardTitle);
            y += 24f;

            for (int i = 0; i < AgentRegistry.Providers.Length; i++)
            {
                AgentRegistry.Provider provider = AgentRegistry.Providers[i];
                bool editing = editingProviderId == provider.Id;
                float blockHeight = BlockHeight + (editing ? 34f : 0f);
                Rect block = new Rect(
                    content.x + 8f, y, content.width - 16f, blockHeight - 8f);
                GUI.DrawTexture(block, WorkspaceTheme.RailTex);

                GUI.Label(
                    new Rect(block.x + 10f, block.y + 6f, block.width - 20f, 18f),
                    provider.Name,
                    WorkspaceTheme.Strong);
                string installState = installed[i]
                    ? "<color=#98C379>installed</color>"
                    : "<color=#E06C75>not installed</color>";
                string authState = authenticated[i]
                    ? "<color=#98C379>signed in</color>"
                    : "<color=#5C6370>not signed in</color>";
                GUI.Label(
                    new Rect(block.x + 10f, block.y + 26f, block.width - 20f, 16f),
                    $"{installState}   •   {authState}",
                    WorkspaceTheme.StatusLeft);
                if (!installed[i])
                {
                    GUI.Label(
                        new Rect(block.x + 10f, block.y + 44f, block.width - 20f, 30f),
                        "One click installs into the game's own folder — "
                        + "no terminal needed.",
                        WorkspaceTheme.Body);
                }

                float buttonY = block.y + (installed[i] ? 48f : 74f);
                float buttonX = block.x + 10f;
                if (!installed[i])
                {
                    if (ui.Button(new Rect(buttonX, buttonY, 84f, 24f), "Install"))
                    {
                        RunInstall(provider, ui);
                    }
                    buttonX += 92f;
                }
                if (installed[i] && provider.LoginArguments != null)
                {
                    if (ui.Button(new Rect(buttonX, buttonY, 84f, 24f), "Sign In"))
                    {
                        RunSignIn(provider, ui);
                    }
                    buttonX += 92f;
                }
                if (installed[i]
                    && ui.Button(new Rect(buttonX, buttonY, 92f, 24f),
                        editing ? "Cancel" : "API Key…",
                        accent: false, labelStyle: WorkspaceTheme.SmallButtonLabel))
                {
                    editingProviderId = editing ? null : provider.Id;
                    keyInput = string.Empty;
                    InputFocused = !editing;
                }
                buttonX += 100f;
                if (installed[i]
                    && WorkspaceSecrets.Exists(provider.SecretKey)
                    && ui.Button(new Rect(buttonX, buttonY, 92f, 24f), "Clear Key",
                        accent: false, labelStyle: WorkspaceTheme.SmallButtonLabel))
                {
                    WorkspaceSecrets.Delete(provider.SecretKey);
                    ui.Notify($"{provider.Name} key removed.");
                    nextProbeAt = 0f;
                }

                if (editing)
                {
                    keyInputRect = new Rect(
                        block.x + 10f, buttonY + 30f, block.width - 20f, 24f);
                    GUI.DrawTexture(keyInputRect,
                        InputFocused ? WorkspaceTheme.AccentTex : WorkspaceTheme.BorderTex);
                    GUI.DrawTexture(
                        new Rect(keyInputRect.x + 1f, keyInputRect.y + 1f,
                            keyInputRect.width - 2f, keyInputRect.height - 2f),
                        WorkspaceTheme.InputTex);
                    string masked = keyInput.Length == 0
                        ? "paste key, Enter to save (Keychain)"
                        : new string('•', Mathf.Min(keyInput.Length, 48));
                    GUI.Label(
                        new Rect(keyInputRect.x + 8f, keyInputRect.y,
                            keyInputRect.width - 16f, keyInputRect.height),
                        masked,
                        keyInput.Length == 0
                            ? WorkspaceTheme.Body
                            : WorkspaceTheme.InputText);
                }
                y += blockHeight;
            }

            GUI.Label(
                new Rect(content.x + 12f, y + 4f, content.width - 24f, 60f),
                "Keys go to the macOS Keychain and are passed to the agent "
                + "process as environment variables — never written to files "
                + "or logs.",
                WorkspaceTheme.Body);
        }
    }
}
