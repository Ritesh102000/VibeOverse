using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ObliteratusAI.Workspace
{
    /// <summary>
    /// Maps file extensions to interpreters the player has installed.
    /// Executables resolve once through a login shell because standalone
    /// macOS apps launched from Finder get a minimal PATH; results are
    /// cached. Only these registry-defined executables ever run.
    /// </summary>
    public static class RunnerRegistry
    {
        public sealed class Runner
        {
            public string Name;
            public string[] Candidates;
            public string[] PrefixArguments = Array.Empty<string>();

            // R2 (compiled languages): when CompileArguments is set, the
            // Candidates executable becomes a compile stage whose output
            // goes to the run cache, and a second stage runs either the
            // produced artifact ({out}) or RunCandidates with
            // RunArguments. Tokens: {file} {out} {outdir} {stem}.
            public string[] CompileArguments;
            public string[] RunCandidates;
            public string[] RunArguments = Array.Empty<string>();
            public string Hint;

            // Workspace-relative interpreter locations that win over the
            // globally installed one — this is how a project's Python
            // virtual environment is honored (running the venv's python
            // binary IS activation as far as imports are concerned).
            public string[] LocalCandidates = Array.Empty<string>();

            public bool IsTwoStage => CompileArguments != null;
        }

        private static readonly Dictionary<string, Runner> ByExtension =
            new Dictionary<string, Runner>(StringComparer.OrdinalIgnoreCase)
            {
                [".py"] = new Runner
                {
                    Name = "Python",
                    Candidates = new[] { "python3", "python" },
                    LocalCandidates = new[]
                    {
                        ".venv/bin/python3", ".venv/bin/python",
                        "venv/bin/python3", "venv/bin/python"
                    }
                },
                [".js"] = new Runner { Name = "Node", Candidates = new[] { "node" } },
                [".mjs"] = new Runner { Name = "Node", Candidates = new[] { "node" } },
                [".sh"] = new Runner { Name = "Shell", Candidates = new[] { "/bin/zsh" } },
                [".zsh"] = new Runner { Name = "Shell", Candidates = new[] { "/bin/zsh" } },
                [".go"] = new Runner
                {
                    Name = "Go",
                    Candidates = new[] { "go" },
                    PrefixArguments = new[] { "run" },
                    Hint = "Install Go (go.dev/dl)."
                },
                [".rb"] = new Runner { Name = "Ruby", Candidates = new[] { "ruby" } },
                [".lua"] = new Runner { Name = "Lua", Candidates = new[] { "lua" } },
                [".php"] = new Runner { Name = "PHP", Candidates = new[] { "php" } },
                [".c"] = new Runner
                {
                    Name = "C (clang)",
                    Candidates = new[] { "clang", "cc" },
                    CompileArguments = new[] { "{file}", "-o", "{out}" },
                    Hint = "Install the Xcode command line tools (xcode-select --install)."
                },
                [".cpp"] = new Runner
                {
                    Name = "C++ (clang++)",
                    Candidates = new[] { "clang++", "c++" },
                    CompileArguments = new[] { "{file}", "-std=c++17", "-o", "{out}" },
                    Hint = "Install the Xcode command line tools (xcode-select --install)."
                },
                [".cc"] = new Runner
                {
                    Name = "C++ (clang++)",
                    Candidates = new[] { "clang++", "c++" },
                    CompileArguments = new[] { "{file}", "-std=c++17", "-o", "{out}" },
                    Hint = "Install the Xcode command line tools (xcode-select --install)."
                },
                [".rs"] = new Runner
                {
                    Name = "Rust (rustc)",
                    Candidates = new[] { "rustc" },
                    CompileArguments = new[] { "{file}", "-o", "{out}" },
                    Hint = "Install Rust (rustup.rs)."
                },
                [".java"] = new Runner
                {
                    Name = "Java",
                    Candidates = new[] { "javac" },
                    CompileArguments = new[] { "-d", "{outdir}", "{file}" },
                    RunCandidates = new[] { "java" },
                    RunArguments = new[] { "-cp", "{outdir}", "{stem}" },
                    Hint = "Install a JDK (e.g. brew install openjdk)."
                }
            };

        private static readonly Dictionary<string, string> ResolvedCache =
            new Dictionary<string, string>();

        public static Runner ForFile(string path)
        {
            string extension = Path.GetExtension(path);
            return !string.IsNullOrEmpty(extension)
                && ByExtension.TryGetValue(extension, out Runner runner)
                    ? runner
                    : null;
        }

        /// <summary>Resolves the runner's executable to an absolute path;
        /// null with an error message when nothing is installed.</summary>
        public static string ResolveExecutable(Runner runner, out string error)
        {
            string resolved = ResolveFromCandidates(runner.Candidates);
            error = resolved == null ? MissingMessage(runner, runner.Candidates) : null;
            return resolved;
        }

        /// <summary>
        /// Builds the process stages for running one file: a single
        /// interpreter stage, or compile-to-cache followed by running the
        /// artifact (or the runtime, for Java). Returns an error message
        /// or null on success.
        /// </summary>
        public static string TryCreateStages(
            Runner runner,
            string filePath,
            string workspaceRoot,
            out ProcessStage[] stages)
        {
            stages = null;
            string executable = ResolveLocalCandidates(runner, workspaceRoot)
                ?? ResolveFromCandidates(runner.Candidates);
            if (executable == null)
            {
                return MissingMessage(runner, runner.Candidates);
            }

            if (!runner.IsTwoStage)
            {
                List<string> arguments = new List<string>(runner.PrefixArguments)
                {
                    filePath
                };
                stages = new[]
                {
                    new ProcessStage
                    {
                        Executable = executable,
                        Arguments = arguments.ToArray()
                    }
                };
                return null;
            }

            string stem = Path.GetFileNameWithoutExtension(filePath);
            string outputDirectory = Path.Combine(
                Application.temporaryCachePath, "WorkspaceRuns");
            try
            {
                Directory.CreateDirectory(outputDirectory);
            }
            catch (Exception exception)
            {
                return $"Run cache unavailable: {exception.Message}";
            }
            string artifactPath = Path.Combine(outputDirectory, stem + ".bin");

            string Substitute(string token) => token
                .Replace("{file}", filePath)
                .Replace("{out}", artifactPath)
                .Replace("{outdir}", outputDirectory)
                .Replace("{stem}", stem);

            ProcessStage compileStage = new ProcessStage
            {
                Executable = executable,
                Arguments = Array.ConvertAll(runner.CompileArguments, Substitute)
            };

            ProcessStage runStage;
            if (runner.RunCandidates == null)
            {
                // The compiled artifact is itself the second stage.
                runStage = new ProcessStage
                {
                    Executable = artifactPath,
                    Arguments = Array.ConvertAll(runner.RunArguments, Substitute)
                };
            }
            else
            {
                string runtime = ResolveFromCandidates(runner.RunCandidates);
                if (runtime == null)
                {
                    return MissingMessage(runner, runner.RunCandidates);
                }
                runStage = new ProcessStage
                {
                    Executable = runtime,
                    Arguments = Array.ConvertAll(runner.RunArguments, Substitute)
                };
            }

            stages = new[] { compileStage, runStage };
            return null;
        }

        /// <summary>A project-local interpreter (e.g. .venv) wins over the
        /// global one so runs see the project's own packages.</summary>
        private static string ResolveLocalCandidates(Runner runner, string workspaceRoot)
        {
            if (string.IsNullOrEmpty(workspaceRoot))
            {
                return null;
            }
            foreach (string relative in runner.LocalCandidates)
            {
                string candidate = Path.Combine(workspaceRoot, relative);
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
            return null;
        }

        private static string ResolveFromCandidates(string[] candidates)
        {
            foreach (string candidate in candidates)
            {
                if (candidate.StartsWith("/", StringComparison.Ordinal))
                {
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                    continue;
                }
                if (ResolvedCache.TryGetValue(candidate, out string cached))
                {
                    if (cached != null)
                    {
                        return cached;
                    }
                    continue;
                }
                string resolved = ProbeLoginShell(candidate);
                ResolvedCache[candidate] = resolved;
                if (resolved != null)
                {
                    return resolved;
                }
            }
            return null;
        }

        private static string MissingMessage(Runner runner, string[] candidates)
        {
            string message = $"{runner.Name} was not found on this Mac "
                + $"(looked for: {string.Join(", ", candidates)}).";
            return runner.Hint == null ? message : $"{message} {runner.Hint}";
        }

        /// <summary>Resolves any command name through the login shell
        /// (used for the agent CLI); null with an error when missing.</summary>
        public static string ResolveCommandName(string commandName, out string error)
        {
            error = null;
            if (!ResolvedCache.TryGetValue(commandName, out string resolved))
            {
                resolved = ProbeLoginShell(commandName);
                ResolvedCache[commandName] = resolved;
            }
            if (resolved == null)
            {
                error = $"{commandName} was not found on this Mac.";
            }
            return resolved;
        }

        private static string ProbeLoginShell(string commandName)
        {
            try
            {
                using Process probe = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "/bin/zsh",
                        Arguments = $"-l -c \"command -v {commandName}\"",
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };
                probe.Start();
                string output = probe.StandardOutput.ReadToEnd().Trim();
                probe.WaitForExit(8000);
                return probe.ExitCode == 0 && output.Length > 0 && File.Exists(output)
                    ? output
                    : null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Runner probe failed for {commandName}: {exception.Message}");
                return null;
            }
        }
    }
}
