using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ObliteratusAI.Workspace
{
    /// <summary>
    /// Minimal synchronous git access for the linked folder: status
    /// badges, per-file diffs, and the player-initiated source-control
    /// verbs (stage, unstage, commit). Deliberately absent: discard,
    /// checkout, reset --hard, push — nothing here can destroy work.
    /// Calls are short with a hard timeout so the UI never hangs on a
    /// broken repo.
    /// </summary>
    public static class WorkspaceGit
    {
        /// <summary>One changed file from porcelain status: index column
        /// (staged) and worktree column.</summary>
        public sealed class ChangeEntry
        {
            public string Absolute;
            public string Relative;
            public char Index;
            public char Work;
            public bool Staged => Index != ' ' && Index != '?';
        }

        private static string resolvedGit;
        private static bool probed;

        public static bool IsAvailable(string root)
        {
            return ResolveGit() != null
                && Directory.Exists(Path.Combine(root ?? string.Empty, ".git"));
        }

        private static string ResolveGit()
        {
            if (probed)
            {
                return resolvedGit;
            }
            probed = true;
            foreach (string candidate in new[] { "/usr/bin/git", "/opt/homebrew/bin/git" })
            {
                if (File.Exists(candidate))
                {
                    resolvedGit = candidate;
                    return resolvedGit;
                }
            }
            return null;
        }

        private static string Run(string root, string arguments, out string output)
        {
            output = string.Empty;
            string git = ResolveGit();
            if (git == null)
            {
                return "git is not installed.";
            }
            try
            {
                using Process process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = git,
                        Arguments = arguments,
                        WorkingDirectory = root,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        StandardOutputEncoding = System.Text.Encoding.UTF8,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };
                process.Start();
                output = process.StandardOutput.ReadToEnd();
                string errorOutput = process.StandardError.ReadToEnd();
                if (!process.WaitForExit(4000))
                {
                    process.Kill();
                    return "git timed out.";
                }
                if (process.ExitCode == 0)
                {
                    return null;
                }
                errorOutput = errorOutput.Trim();
                return errorOutput.Length > 0
                    ? $"git: {errorOutput}"
                    : "git failed.";
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"git failed: {exception.Message}");
                return exception.Message;
            }
        }

        /// <summary>Absolute path → porcelain status char ('M', 'A', '?',
        /// 'D'…). Null when git or the repo is unavailable.</summary>
        public static Dictionary<string, char> Status(string root)
        {
            if (!IsAvailable(root))
            {
                return null;
            }
            if (Run(root, "status --porcelain", out string output) != null)
            {
                return null;
            }
            Dictionary<string, char> map =
                new Dictionary<string, char>(StringComparer.Ordinal);
            foreach (string line in output.Split('\n'))
            {
                if (line.Length < 4)
                {
                    continue;
                }
                char state = line[0] != ' ' && line[0] != '?' ? line[0] : line[1];
                string relative = line.Substring(3).Trim().Trim('"');
                string absolute = Path.GetFullPath(Path.Combine(root, relative));
                map[absolute] = state;
                // Propagate a marker up the directory chain so collapsed
                // folders show that something inside changed.
                string parent = Path.GetDirectoryName(absolute);
                string fullRoot = Path.GetFullPath(root);
                while (!string.IsNullOrEmpty(parent)
                    && parent.StartsWith(fullRoot, StringComparison.Ordinal)
                    && parent.Length > fullRoot.Length)
                {
                    if (!map.ContainsKey(parent))
                    {
                        map[parent] = '•';
                    }
                    parent = Path.GetDirectoryName(parent);
                }
            }
            return map;
        }

        /// <summary>Current branch name, or null when unavailable.</summary>
        public static string Branch(string root)
        {
            if (!IsAvailable(root)
                || Run(root, "rev-parse --abbrev-ref HEAD", out string output) != null)
            {
                return null;
            }
            string branch = output.Trim();
            return branch.Length > 0 ? branch : null;
        }

        /// <summary>Per-file porcelain entries with both the staged and
        /// worktree columns; null when unavailable.</summary>
        public static List<ChangeEntry> ChangeEntries(string root)
        {
            if (!IsAvailable(root)
                || Run(root, "status --porcelain", out string output) != null)
            {
                return null;
            }
            List<ChangeEntry> entries = new List<ChangeEntry>();
            foreach (string line in output.Split('\n'))
            {
                if (line.Length < 4)
                {
                    continue;
                }
                string relative = line.Substring(3).Trim().Trim('"');
                int renameArrow = relative.IndexOf(" -> ", StringComparison.Ordinal);
                if (renameArrow >= 0)
                {
                    relative = relative.Substring(renameArrow + 4).Trim().Trim('"');
                }
                entries.Add(new ChangeEntry
                {
                    Relative = relative,
                    Absolute = Path.GetFullPath(Path.Combine(root, relative)),
                    Index = line[0],
                    Work = line[1]
                });
            }
            return entries;
        }

        /// <summary>git add one file; returns an error or null.</summary>
        public static string Stage(string root, string relative)
        {
            return Run(root, $"add -- \"{relative}\"", out _);
        }

        /// <summary>git reset HEAD for one file (keeps the worktree
        /// content untouched); returns an error or null.</summary>
        public static string Unstage(string root, string relative)
        {
            return Run(root, $"reset -q HEAD -- \"{relative}\"", out _);
        }

        /// <summary>git add -A; returns an error or null.</summary>
        public static string StageAll(string root)
        {
            return Run(root, "add -A", out _);
        }

        /// <summary>git commit with a sanitized single-line message;
        /// returns an error (e.g. missing identity) or null.</summary>
        public static string Commit(string root, string message)
        {
            string sanitized = message
                .Replace('\n', ' ')
                .Replace('\r', ' ')
                .Replace("\"", "'")
                .Trim();
            if (sanitized.Length == 0)
            {
                return "Commit message is empty.";
            }
            return Run(root, $"commit -m \"{sanitized}\"", out _);
        }

        /// <summary>Unified diff for one file vs HEAD (staged+unstaged);
        /// untracked files diff against /dev/null.</summary>
        public static string Diff(string root, string absolutePath, out string error)
        {
            error = null;
            if (!IsAvailable(root))
            {
                error = "git is not available for this folder.";
                return null;
            }
            string relative = absolutePath.Substring(
                Path.GetFullPath(root).Length).TrimStart('/');
            string runError = Run(
                root, $"diff HEAD -- \"{relative}\"", out string output);
            if (runError != null)
            {
                error = runError;
                return null;
            }
            if (string.IsNullOrWhiteSpace(output))
            {
                string untrackedError = Run(
                    root, $"diff --no-index -- /dev/null \"{relative}\"",
                    out string untracked);
                if (!string.IsNullOrWhiteSpace(untracked))
                {
                    return untracked;
                }
                error = "No changes vs HEAD.";
                return null;
            }
            return output;
        }
    }
}
