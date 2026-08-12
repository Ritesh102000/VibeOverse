using System;
using System.Collections.Generic;
using System.IO;

namespace ObliteratusAI.Workspace
{
    /// <summary>
    /// Shared runtime signal between the city terminal and the factory.
    /// It carries paths and status only; prompts, file contents and secrets
    /// never leave the workspace screen.
    /// </summary>
    public static class WorkspaceAgentActivity
    {
        public sealed class RunEvent
        {
            public string RootPath;
            public string AgentName;
            public bool Success;
            public List<WorkspaceGit.ChangeEntry> Changes = new List<WorkspaceGit.ChangeEntry>();
        }

        public static event Action<string> WorkspaceLinked;
        public static event Action<string> WorkspaceClosed;
        public static event Action<RunEvent> AgentStarted;
        public static event Action<RunEvent> AgentFinished;

        public static void PublishWorkspaceLinked(string rootPath)
        {
            WorkspaceLinked?.Invoke(rootPath);
        }

        public static void PublishWorkspaceClosed(string rootPath)
        {
            WorkspaceClosed?.Invoke(rootPath);
        }

        public static void PublishAgentStarted(string rootPath, string agentName)
        {
            AgentStarted?.Invoke(new RunEvent
            {
                RootPath = rootPath,
                AgentName = agentName
            });
        }

        public static void PublishAgentFinished(string rootPath, string agentName, bool success)
        {
            PublishAgentFinished(rootPath, agentName, success, null);
        }

        public static void PublishAgentFinished(
            string rootPath,
            string agentName,
            bool success,
            Dictionary<string, long> baselineFileStamps)
        {
            AgentFinished?.Invoke(new RunEvent
            {
                RootPath = rootPath,
                AgentName = agentName,
                Success = success,
                Changes = ChangesSince(rootPath, baselineFileStamps)
            });
        }

        public static Dictionary<string, long> CaptureFileStamps(string rootPath)
        {
            Dictionary<string, long> result =
                new Dictionary<string, long>(StringComparer.Ordinal);
            if (string.IsNullOrEmpty(rootPath) || !Directory.Exists(rootPath))
            {
                return result;
            }

            string root = Path.GetFullPath(rootPath).TrimEnd(Path.DirectorySeparatorChar);
            Stack<string> pending = new Stack<string>();
            pending.Push(root);
            int seen = 0;
            while (pending.Count > 0 && seen < 20000)
            {
                string directory = pending.Pop();
                try
                {
                    foreach (string child in Directory.GetDirectories(directory))
                    {
                        string name = Path.GetFileName(child);
                        if (name == ".git" || name == "Library" || name == "Temp" ||
                            name == "node_modules" || name == "obj" || name == "bin" ||
                            name == "dist" || name == "Build" || name == "Builds" ||
                            (File.GetAttributes(child) & FileAttributes.ReparsePoint) != 0)
                        {
                            continue;
                        }
                        pending.Push(child);
                    }
                    foreach (string file in Directory.GetFiles(directory))
                    {
                        if (seen++ >= 20000 ||
                            (File.GetAttributes(file) & FileAttributes.ReparsePoint) != 0)
                        {
                            continue;
                        }
                        FileInfo info = new FileInfo(file);
                        result[Relative(root, file)] = info.LastWriteTimeUtc.Ticks ^ info.Length;
                    }
                }
                catch (UnauthorizedAccessException)
                {
                }
                catch (IOException)
                {
                }
            }
            return result;
        }

        private static List<WorkspaceGit.ChangeEntry> ChangesSince(
            string rootPath,
            Dictionary<string, long> baseline)
        {
            List<WorkspaceGit.ChangeEntry> gitChanges =
                WorkspaceGit.ChangeEntries(rootPath) ?? new List<WorkspaceGit.ChangeEntry>();
            if (baseline == null)
            {
                return gitChanges;
            }

            List<WorkspaceGit.ChangeEntry> result = new List<WorkspaceGit.ChangeEntry>();
            foreach (WorkspaceGit.ChangeEntry change in gitChanges)
            {
                if (!File.Exists(change.Absolute))
                {
                    if (baseline.ContainsKey(change.Relative))
                    {
                        result.Add(change);
                    }
                    continue;
                }
                FileInfo info = new FileInfo(change.Absolute);
                long stamp = info.LastWriteTimeUtc.Ticks ^ info.Length;
                if (!baseline.TryGetValue(change.Relative, out long before) || before != stamp)
                {
                    result.Add(change);
                }
            }
            return result;
        }

        private static string Relative(string root, string absolute)
        {
            Uri rootUri = new Uri(root.TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar);
            return Uri.UnescapeDataString(rootUri.MakeRelativeUri(new Uri(absolute)).ToString())
                .Replace('\\', '/');
        }
    }
}
