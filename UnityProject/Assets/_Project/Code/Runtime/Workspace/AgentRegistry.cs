using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace ObliteratusAI.Workspace
{
    /// <summary>
    /// Coding-agent CLIs the player can dispatch from the AGENT panel.
    /// Seamless like an editor extension: binaries resolve in three
    /// tiers — the game's own npm-managed install, binaries bundled by
    /// the player's editor extensions (the VS Code Codex extension ships
    /// a full CLI), and finally the login-shell PATH. The panel only
    /// ever runs a resolved provider with the player's typed prompt as
    /// one argument.
    /// </summary>
    public static class AgentRegistry
    {
        /// <summary>Where an editor extension keeps its bundled CLI,
        /// relative to the home directory.</summary>
        public sealed class BundledLocation
        {
            public string ExtensionsRoot;
            public string DirectoryPattern;
            public string BinaryRelative;
        }

        public sealed class Provider
        {
            public string Id;
            public string Name;
            public string Command;

            /// <summary>Arguments around the prompt. {prompt} is replaced
            /// with the player's task text as a single argv element.</summary>
            public string[] ArgumentTemplate;
            public string Hint;

            /// <summary>CLI arguments for the browser sign-in flow, or
            /// null when the provider's login is TTY-only and the API-key
            /// path is the in-game option.</summary>
            public string[] LoginArguments;

            /// <summary>Environment variable a stored API key is injected
            /// through at dispatch.</summary>
            public string ApiKeyEnvVar;

            /// <summary>Home-relative file that exists once the CLI's own
            /// browser sign-in completed.</summary>
            public string AuthMarker;

            /// <summary>npm package for the in-game one-click install.</summary>
            public string NpmPackage;

            /// <summary>Model choices offered in the panel; index 0 is
            /// always "default" (no flag sent).</summary>
            public string[] ModelChoices = { "default" };

            /// <summary>Whether the CLI accepts a reasoning-effort
            /// setting (Codex does; Claude Code does not).</summary>
            public bool SupportsEffort;

            /// <summary>Editor-extension bundles this CLI ships inside
            /// (checked before PATH; auth is shared via the CLI's own
            /// home config, so an extension sign-in carries over).</summary>
            public BundledLocation[] Bundled = Array.Empty<BundledLocation>();

            public string SecretKey => $"agent.{Id}.apikey";
        }

        /// <summary>Game-managed npm prefix for in-game installs.</summary>
        public static string ManagedRoot =>
            Path.Combine(Application.persistentDataPath, "agents");

        // Order is the display order; the first installed one is the
        // default selection.
        public static readonly Provider[] Providers =
        {
            new Provider
            {
                Id = "codex",
                Name = "Codex",
                Command = "codex",
                // `codex exec` is the non-interactive run mode; the git
                // check is skipped because linked folders need not be
                // repos. Runs are ephemeral because the panel has no
                // resume UI, and memory generation is disabled so a
                // one-shot embedded job cannot fail in post-run memory
                // hooks inherited from the user's global Codex config.
                // Sandbox/model/effort flags come from DispatchOptions.
                ArgumentTemplate = new[]
                {
                    "exec", "--skip-git-repo-check", "--ephemeral",
                    "-c", "memories.generate_memories=false", "{prompt}"
                },
                ModelChoices = new[]
                {
                    "default", "gpt-5.6-sol", "gpt-5.6-terra",
                    "gpt-5.6-luna"
                },
                SupportsEffort = true,
                Hint = "Install the OpenAI Codex CLI (npm i -g @openai/codex).",
                // `codex login` opens the browser and waits on a local
                // callback — works fine from redirected pipes.
                LoginArguments = new[] { "login" },
                ApiKeyEnvVar = "OPENAI_API_KEY",
                AuthMarker = ".codex/auth.json",
                NpmPackage = "@openai/codex",
                Bundled = new[]
                {
                    new BundledLocation
                    {
                        ExtensionsRoot = ".vscode/extensions",
                        DirectoryPattern = "openai.chatgpt-*",
                        BinaryRelative = "bin/macos-aarch64/codex"
                    },
                    new BundledLocation
                    {
                        ExtensionsRoot = ".vscode-insiders/extensions",
                        DirectoryPattern = "openai.chatgpt-*",
                        BinaryRelative = "bin/macos-aarch64/codex"
                    },
                    new BundledLocation
                    {
                        ExtensionsRoot = ".cursor/extensions",
                        DirectoryPattern = "openai.chatgpt-*",
                        BinaryRelative = "bin/macos-aarch64/codex"
                    }
                }
            },
            new Provider
            {
                Id = "claude",
                Name = "Claude Code",
                Command = "claude",
                ArgumentTemplate = new[] { "-p", "{prompt}", "--output-format", "text" },
                Hint = "Install Claude Code (npm i -g @anthropic-ai/claude-code).",
                // Claude Code's login wizard needs a TTY; in-game auth is
                // the API-key path.
                LoginArguments = null,
                ApiKeyEnvVar = "ANTHROPIC_API_KEY",
                AuthMarker = ".claude/.credentials.json",
                NpmPackage = "@anthropic-ai/claude-code",
                ModelChoices = new[] { "default", "opus", "sonnet", "haiku" }
            }
        };

        /// <summary>Per-dispatch settings the player picks in the AGENT
        /// panel. Access defaults to workspace: writes confined to the
        /// linked folder, matching the game's own workspace rule
        /// (verified live 2026-07-18 — Codex's default sandbox is
        /// read-only and rejects edits).</summary>
        public sealed class DispatchOptions
        {
            public static readonly string[] EffortNames =
                { "default", "low", "medium", "high" };
            public static readonly string[] AccessNames =
                { "read-only", "workspace", "full access" };

            public int ModelIndex;
            public int EffortIndex;
            public int AccessIndex = 1;
        }

        private static void AppendOptionArguments(
            Provider provider,
            DispatchOptions options,
            List<string> arguments)
        {
            string model = provider.ModelChoices[
                Mathf.Clamp(options.ModelIndex, 0, provider.ModelChoices.Length - 1)];
            if (provider.Id == "codex")
            {
                arguments.Add("--sandbox");
                arguments.Add(options.AccessIndex switch
                {
                    0 => "read-only",
                    2 => "danger-full-access",
                    _ => "workspace-write"
                });
                if (options.EffortIndex > 0)
                {
                    arguments.Add("-c");
                    arguments.Add(
                        $"model_reasoning_effort={DispatchOptions.EffortNames[options.EffortIndex]}");
                }
                if (model != "default")
                {
                    arguments.Add("--model");
                    arguments.Add(model);
                }
                return;
            }

            if (model != "default")
            {
                arguments.Add("--model");
                arguments.Add(model);
            }
            if (options.AccessIndex == 1)
            {
                arguments.Add("--permission-mode");
                arguments.Add("acceptEdits");
            }
            else if (options.AccessIndex == 2)
            {
                arguments.Add("--dangerously-skip-permissions");
            }
        }

        /// <summary>Three-tier binary resolution: game-managed install,
        /// then editor-extension bundles (newest version first), then
        /// the login-shell PATH. Null when nothing is found.</summary>
        public static string ResolveInstalledExecutable(Provider provider)
        {
            string managed = Path.Combine(
                ManagedRoot, "node_modules", ".bin", provider.Command);
            if (File.Exists(managed))
            {
                return managed;
            }

            string home = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            foreach (BundledLocation location in provider.Bundled)
            {
                string root = Path.Combine(home, location.ExtensionsRoot);
                if (!Directory.Exists(root))
                {
                    continue;
                }
                string[] matches =
                    Directory.GetDirectories(root, location.DirectoryPattern);
                Array.Sort(matches, StringComparer.OrdinalIgnoreCase);
                for (int i = matches.Length - 1; i >= 0; i--)
                {
                    string binary = Path.Combine(matches[i], location.BinaryRelative);
                    if (File.Exists(binary))
                    {
                        return binary;
                    }
                }
            }

            return RunnerRegistry.ResolveCommandName(provider.Command, out _);
        }

        /// <summary>True once the provider can run authenticated: either
        /// its own browser sign-in completed or a key is stored.</summary>
        public static bool IsAuthenticated(Provider provider)
        {
            string home = Environment.GetFolderPath(Environment.SpecialFolder.Personal);
            if (provider.AuthMarker != null
                && System.IO.File.Exists(System.IO.Path.Combine(home, provider.AuthMarker)))
            {
                return true;
            }
            return WorkspaceSecrets.Exists(provider.SecretKey);
        }

        public static Provider ById(string id)
        {
            foreach (Provider provider in Providers)
            {
                if (provider.Id == id)
                {
                    return provider;
                }
            }
            return Providers[0];
        }

        public static bool IsInstalled(Provider provider)
        {
            return ResolveInstalledExecutable(provider) != null;
        }

        /// <summary>Resolves the provider's executable and expands its
        /// argument template with the prompt. Returns an error or null.</summary>
        public static string TryBuildCommand(
            Provider provider,
            string prompt,
            DispatchOptions options,
            out string executable,
            out string[] arguments)
        {
            arguments = Array.Empty<string>();
            executable = ResolveInstalledExecutable(provider);
            if (executable == null)
            {
                return $"{provider.Name} was not found on this Mac. {provider.Hint}";
            }

            List<string> built = new List<string>(provider.ArgumentTemplate.Length + 8);
            foreach (string token in provider.ArgumentTemplate)
            {
                if (token == "{prompt}")
                {
                    AppendOptionArguments(provider, options, built);
                    built.Add(prompt);
                }
                else
                {
                    built.Add(token);
                }
            }
            arguments = built.ToArray();
            return null;
        }
    }
}
