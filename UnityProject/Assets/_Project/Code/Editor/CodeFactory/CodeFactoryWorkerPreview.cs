using System.IO;
using ObliteratusAI.UI;
using ObliteratusAI.Workspace;
using UnityEditor;
using UnityEngine;

namespace ObliteratusAI.EditorTools
{
    /// <summary>
    /// Rehearses the visible worker route against the current repository
    /// diff without starting an external agent or modifying a file. This is
    /// intentionally an editor-only capture aid for product demos.
    /// </summary>
    public static class CodeFactoryWorkerPreview
    {
        private static double finishAt;
        private static string repositoryRoot;

        [MenuItem("OBLITERATUS AI/Code Factory/Preview Worker Route", true)]
        private static bool CanPreview()
        {
            return Application.isPlaying;
        }

        [MenuItem("OBLITERATUS AI/Code Factory/Preview Worker Route")]
        private static void Preview()
        {
            repositoryRoot = Directory.GetParent(Application.dataPath)?.Parent?.FullName;
            if (string.IsNullOrEmpty(repositoryRoot))
            {
                Debug.LogWarning("Could not resolve repository root for worker preview.");
                return;
            }
            WorkspaceAgentActivity.PublishAgentStarted(repositoryRoot, "CODEX PREVIEW");
            finishAt = EditorApplication.timeSinceStartup + 2.25d;
            EditorApplication.update -= FinishPreview;
            EditorApplication.update += FinishPreview;
            Debug.Log("Worker preview started. Close the repository workspace after DIFF READY to watch the route.");
        }

        private static void FinishPreview()
        {
            if (EditorApplication.timeSinceStartup < finishAt)
            {
                return;
            }
            EditorApplication.update -= FinishPreview;
            WorkspaceAgentActivity.PublishAgentFinished(repositoryRoot, "CODEX PREVIEW", true);
            ProjectWorkspaceScreen screen = Object.FindFirstObjectByType<ProjectWorkspaceScreen>();
            if (screen != null && screen.IsOpen)
            {
                screen.Close();
            }
            Debug.Log("Worker preview diff is ready; the courier route is now running.");
        }
    }
}
