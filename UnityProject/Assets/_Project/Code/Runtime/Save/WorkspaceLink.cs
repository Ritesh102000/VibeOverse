using System;
using System.IO;
using UnityEngine;

namespace ObliteratusAI.Save
{
    [Serializable]
    public sealed class WorkspaceLinkData
    {
        public int version = 2;
        public string rootPath;
        public string linkedAt;
        public string[] openFiles = new string[0];
        public int activeIndex = -1;
    }

    /// <summary>
    /// Persists which real folder the player linked to the plot workspace.
    /// Stored outside the project in Application.persistentDataPath; only
    /// the path is stored, never file contents or secrets.
    /// </summary>
    public static class WorkspaceLink
    {
        private static string FilePath =>
            Path.Combine(Application.persistentDataPath, "workspace.json");

        /// <summary>Returns the stored link (with the previous session's
        /// open tabs), or null when unlinked or the folder is gone.</summary>
        public static WorkspaceLinkData Load()
        {
            try
            {
                if (!File.Exists(FilePath))
                {
                    return null;
                }
                WorkspaceLinkData data =
                    JsonUtility.FromJson<WorkspaceLinkData>(File.ReadAllText(FilePath));
                return data != null
                    && !string.IsNullOrEmpty(data.rootPath)
                    && Directory.Exists(data.rootPath)
                        ? data
                        : null;
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Workspace link could not be read: {exception.Message}");
                return null;
            }
        }

        public static void Save(string rootPath, string[] openFiles, int activeIndex)
        {
            try
            {
                WorkspaceLinkData data = new WorkspaceLinkData
                {
                    rootPath = rootPath,
                    linkedAt = DateTime.UtcNow.ToString("o"),
                    openFiles = openFiles ?? new string[0],
                    activeIndex = activeIndex
                };
                File.WriteAllText(FilePath, JsonUtility.ToJson(data, true));
            }
            catch (Exception exception)
            {
                Debug.LogWarning($"Workspace link could not be saved: {exception.Message}");
            }
        }
    }
}
