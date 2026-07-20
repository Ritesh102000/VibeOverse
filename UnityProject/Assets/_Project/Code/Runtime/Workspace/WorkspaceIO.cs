using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ObliteratusAI.Workspace
{
    /// <summary>
    /// All real file-system access for the in-game workspace, kept behind
    /// the security rules from VIBECODING_FEATURE.md: every operation is
    /// confined to the linked root, deletion is not implemented at all,
    /// and oversized or binary files are refused for editing.
    /// </summary>
    public static class WorkspaceIO
    {
        public const long MaxFileBytes = 256 * 1024;
        public const int MaxFileLines = 6000;

        private static readonly HashSet<string> NoiseDirectories =
            new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "node_modules", "Library", "Temp", "obj", "Logs",
                "Build", "Builds", "UserSettings", ".git", "dist", ".vs"
            };

        /// <summary>Native macOS folder dialog via osascript; false on
        /// cancel or on non-macOS platforms.</summary>
        public static bool TryPickFolder(out string path)
        {
            path = null;
            if (Application.platform != RuntimePlatform.OSXEditor
                && Application.platform != RuntimePlatform.OSXPlayer)
            {
                return false;
            }

            try
            {
                using Process process = new Process();
                process.StartInfo = new ProcessStartInfo
                {
                    FileName = "/usr/bin/osascript",
                    Arguments =
                        "-e \"POSIX path of (choose folder with prompt "
                        + "\\\"Link a project folder\\\")\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };
                process.Start();
                string output = process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                if (process.ExitCode != 0)
                {
                    return false;
                }
                output = output.Trim();
                if (output.Length == 0 || !Directory.Exists(output))
                {
                    return false;
                }
                path = Path.GetFullPath(output).TrimEnd(Path.DirectorySeparatorChar);
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Folder picker failed: {exception.Message}");
                return false;
            }
        }

        public static bool IsInsideRoot(string root, string path)
        {
            if (string.IsNullOrEmpty(root) || string.IsNullOrEmpty(path))
            {
                return false;
            }
            string fullRoot = Path.GetFullPath(root)
                .TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string fullPath = Path.GetFullPath(path);
            return fullPath.StartsWith(fullRoot, StringComparison.Ordinal)
                || fullPath == fullRoot.TrimEnd(Path.DirectorySeparatorChar);
        }

        public static bool TryListDirectory(
            string root,
            string directory,
            out string[] directories,
            out string[] files)
        {
            directories = Array.Empty<string>();
            files = Array.Empty<string>();
            if (!IsInsideRoot(root, directory) || !Directory.Exists(directory))
            {
                return false;
            }

            try
            {
                List<string> keptDirectories = new List<string>();
                foreach (string entry in Directory.GetDirectories(directory))
                {
                    string name = Path.GetFileName(entry);
                    if (!NoiseDirectories.Contains(name))
                    {
                        keptDirectories.Add(entry);
                    }
                }
                List<string> keptFiles = new List<string>();
                foreach (string entry in Directory.GetFiles(directory))
                {
                    if (Path.GetFileName(entry) != ".DS_Store")
                    {
                        keptFiles.Add(entry);
                    }
                }
                keptDirectories.Sort(StringComparer.OrdinalIgnoreCase);
                keptFiles.Sort(StringComparer.OrdinalIgnoreCase);
                directories = keptDirectories.ToArray();
                files = keptFiles.ToArray();
                return true;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Directory listing failed: {exception.Message}");
                return false;
            }
        }

        /// <summary>Reads a text file into lines; returns an error message
        /// or null on success. The file's own line-ending style and mtime
        /// come back so saves can preserve one and guard on the other.</summary>
        public static string ReadDocument(
            string root,
            string path,
            out List<string> lines,
            out bool usesCrlf,
            out DateTime mtimeUtc)
        {
            lines = null;
            usesCrlf = false;
            mtimeUtc = default;
            if (!IsInsideRoot(root, path))
            {
                return "That file is outside the linked folder.";
            }
            try
            {
                FileInfo info = new FileInfo(path);
                if (!info.Exists)
                {
                    return "File not found.";
                }
                if (info.Length > MaxFileBytes)
                {
                    return $"File is larger than {MaxFileBytes / 1024} KB.";
                }

                byte[] bytes = File.ReadAllBytes(path);
                int sniffLength = Mathf.Min(bytes.Length, 8000);
                for (int i = 0; i < sniffLength; i++)
                {
                    if (bytes[i] == 0)
                    {
                        return "Binary files cannot be edited here.";
                    }
                }

                string raw = System.Text.Encoding.UTF8.GetString(bytes);
                usesCrlf = raw.Contains("\r\n");
                string text = raw.Replace("\r\n", "\n").Replace('\r', '\n');
                string[] split = text.Split('\n');
                if (split.Length > MaxFileLines)
                {
                    return $"File has more than {MaxFileLines} lines.";
                }
                lines = new List<string>(split);
                if (lines.Count == 0)
                {
                    lines.Add(string.Empty);
                }
                mtimeUtc = info.LastWriteTimeUtc;
                return null;
            }
            catch (Exception exception)
            {
                return $"Read failed: {exception.Message}";
            }
        }

        /// <summary>Writes a document's lines back in the file's own
        /// line-ending style; returns an error message or null.</summary>
        public static string WriteDocument(
            string root,
            string path,
            List<string> lines,
            bool usesCrlf,
            out DateTime mtimeUtc)
        {
            mtimeUtc = default;
            if (!IsInsideRoot(root, path))
            {
                return "That file is outside the linked folder.";
            }
            try
            {
                File.WriteAllText(
                    path, string.Join(usesCrlf ? "\r\n" : "\n", lines));
                mtimeUtc = new FileInfo(path).LastWriteTimeUtc;
                return null;
            }
            catch (Exception exception)
            {
                return $"Save failed: {exception.Message}";
            }
        }

        /// <summary>Renames a file or directory in place; returns an
        /// error message or null. Never overwrites.</summary>
        public static string RenameEntry(
            string root,
            string path,
            string newName,
            out string newPath)
        {
            newPath = null;
            newName = newName?.Trim();
            if (string.IsNullOrEmpty(newName))
            {
                return "Enter a name first.";
            }
            if (newName.Contains("..")
                || newName.IndexOfAny(new[] { '/', '\\', ':', '\0' }) >= 0)
            {
                return "That name is not allowed.";
            }
            string target = Path.Combine(Path.GetDirectoryName(path) ?? root, newName);
            if (!IsInsideRoot(root, path) || !IsInsideRoot(root, target))
            {
                return "That path is outside the linked folder.";
            }
            try
            {
                if (File.Exists(target) || Directory.Exists(target))
                {
                    return "Something with that name already exists.";
                }
                if (File.Exists(path))
                {
                    File.Move(path, target);
                }
                else if (Directory.Exists(path))
                {
                    Directory.Move(path, target);
                }
                else
                {
                    return "Nothing to rename.";
                }
                newPath = target;
                return null;
            }
            catch (Exception exception)
            {
                return $"Rename failed: {exception.Message}";
            }
        }

        /// <summary>Creates a file or directory; returns an error message
        /// or null on success. Never overwrites and never deletes.</summary>
        public static string CreateEntry(
            string root,
            string directory,
            string name,
            bool isDirectory,
            out string createdPath)
        {
            createdPath = null;
            name = name?.Trim();
            if (string.IsNullOrEmpty(name))
            {
                return "Enter a name first.";
            }
            if (name.Contains("..")
                || name.IndexOfAny(new[] { '/', '\\', ':', '\0' }) >= 0)
            {
                return "That name is not allowed.";
            }

            string path = Path.Combine(directory, name);
            if (!IsInsideRoot(root, path))
            {
                return "That path is outside the linked folder.";
            }
            try
            {
                if (File.Exists(path) || Directory.Exists(path))
                {
                    return "Something with that name already exists.";
                }
                if (isDirectory)
                {
                    Directory.CreateDirectory(path);
                }
                else
                {
                    File.WriteAllText(path, string.Empty);
                }
                createdPath = path;
                return null;
            }
            catch (Exception exception)
            {
                return $"Create failed: {exception.Message}";
            }
        }
    }
}
