using System;
using System.Diagnostics;
using UnityEngine;
using Debug = UnityEngine.Debug;

namespace ObliteratusAI.Workspace
{
    /// <summary>
    /// Agent API keys live in the macOS Keychain via /usr/bin/security —
    /// never in project files, saves, PlayerPrefs, or logs. Known
    /// limitation: the secret passes through the child argv for the
    /// duration of the call, briefly visible to local `ps`; acceptable
    /// for a local single-user prototype, replaced by a native Keychain
    /// binding before any release.
    /// </summary>
    public static class WorkspaceSecrets
    {
        private const string Account = "obliteratus-workspace";

        private static string ServiceName(string key) => $"obliteratus.{key}";

        /// <summary>Stores (or replaces) a secret; false on failure.</summary>
        public static bool Store(string key, string secret)
        {
            return Run(
                $"add-generic-password -U -a {Account} "
                + $"-s {ServiceName(key)} -w {Quote(secret)}",
                out _);
        }

        /// <summary>The stored secret, or null.</summary>
        public static string Load(string key)
        {
            return Run(
                $"find-generic-password -a {Account} -s {ServiceName(key)} -w",
                out string output)
                    ? output.TrimEnd('\n')
                    : null;
        }

        public static bool Exists(string key)
        {
            return Run(
                $"find-generic-password -a {Account} -s {ServiceName(key)}",
                out _);
        }

        public static void Delete(string key)
        {
            Run($"delete-generic-password -a {Account} -s {ServiceName(key)}", out _);
        }

        private static bool Run(string arguments, out string output)
        {
            output = string.Empty;
            if (Application.platform != RuntimePlatform.OSXEditor
                && Application.platform != RuntimePlatform.OSXPlayer)
            {
                return false;
            }
            try
            {
                using Process process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = "/usr/bin/security",
                        Arguments = arguments,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };
                process.Start();
                output = process.StandardOutput.ReadToEnd();
                process.WaitForExit(5000);
                return process.ExitCode == 0;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Keychain access failed: {exception.Message}");
                return false;
            }
        }

        private static string Quote(string value)
        {
            return "\"" + value.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";
        }
    }
}
