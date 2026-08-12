using System;
using System.Collections.Generic;
using System.IO;
using ObliteratusAI.Workspace;
using UnityEngine;

namespace ObliteratusAI.CodeFactory
{
    public interface IAgentActivitySink
    {
        void OnAgentStarted(string entityId, string agentName);
        void OnFileModified(string entityId, string path);
        void OnDiffReady(string entityId, string diffSummary);
        void OnAgentFinished(string entityId, bool success);
    }

    [DisallowMultipleComponent]
    public sealed class CodeFactoryAgentActivityController : MonoBehaviour, IAgentActivitySink
    {
        private readonly Dictionary<string, CodeFactoryEntityController> entities =
            new Dictionary<string, CodeFactoryEntityController>(StringComparer.Ordinal);
        private readonly Dictionary<string, string> pathToId =
            new Dictionary<string, string>(StringComparer.Ordinal);
        private string repositoryRoot;
        private string activeUnitId;

        public void Configure(string rootPath, string unitId)
        {
            repositoryRoot = string.IsNullOrEmpty(rootPath) ? null : Path.GetFullPath(rootPath);
            activeUnitId = unitId;
        }

        private void OnEnable()
        {
            WorkspaceAgentActivity.AgentStarted += HandleAgentStarted;
            WorkspaceAgentActivity.AgentFinished += HandleAgentFinished;
        }

        private void OnDisable()
        {
            WorkspaceAgentActivity.AgentStarted -= HandleAgentStarted;
            WorkspaceAgentActivity.AgentFinished -= HandleAgentFinished;
        }

        public void Register(CodeFactoryEntityController entity)
        {
            entities[entity.EntityId] = entity;
            if (!string.IsNullOrEmpty(entity.SourcePath))
            {
                pathToId[Normalize(entity.SourcePath)] = entity.EntityId;
            }
        }

        public void RefreshCurrentDiffs()
        {
            if (string.IsNullOrEmpty(repositoryRoot))
            {
                return;
            }
            foreach (WorkspaceGit.ChangeEntry change in
                     WorkspaceGit.ChangeEntries(repositoryRoot) ?? new List<WorkspaceGit.ChangeEntry>())
            {
                OnFileModified(null, change.Relative);
            }
        }

        public CodeFactoryEntityController FindControllerForPath(string path)
        {
            return Resolve(null, path);
        }

        public void OnAgentStarted(string entityId, string agentName)
        {
            Resolve(entityId, null)?.SetAgentState(active: true, hasDiff: false);
        }

        public void OnFileModified(string entityId, string path)
        {
            Resolve(entityId, path)?.SetAgentState(active: true, hasDiff: true);
        }

        public void OnDiffReady(string entityId, string diffSummary)
        {
            Resolve(entityId, null)?.SetAgentState(active: false, hasDiff: true);
        }

        public void OnAgentFinished(string entityId, bool success)
        {
            CodeFactoryEntityController entity = Resolve(entityId, null);
            if (entity != null)
            {
                entity.SetAgentState(active: false, hasDiff: entity.HasDiff);
            }
        }

        private CodeFactoryEntityController Resolve(string entityId, string path)
        {
            if (!string.IsNullOrEmpty(entityId) && entities.TryGetValue(entityId, out CodeFactoryEntityController byId))
            {
                return byId;
            }
            string candidatePath = Normalize(path);
            while (!string.IsNullOrEmpty(candidatePath))
            {
                if (pathToId.TryGetValue(candidatePath, out string mappedId) &&
                    entities.TryGetValue(mappedId, out CodeFactoryEntityController byPath))
                {
                    return byPath;
                }
                int slash = candidatePath.LastIndexOf('/');
                candidatePath = slash > 0 ? candidatePath.Substring(0, slash) : null;
            }
            return null;
        }

        private void HandleAgentStarted(WorkspaceAgentActivity.RunEvent run)
        {
            if (MatchesRoot(run.RootPath))
            {
                OnAgentStarted(activeUnitId, run.AgentName);
            }
        }

        private void HandleAgentFinished(WorkspaceAgentActivity.RunEvent run)
        {
            if (!MatchesRoot(run.RootPath))
            {
                return;
            }
            foreach (WorkspaceGit.ChangeEntry change in run.Changes)
            {
                OnFileModified(null, change.Relative);
            }
            OnDiffReady(activeUnitId, run.Changes.Count + " changed files");
            OnAgentFinished(activeUnitId, run.Success);
        }

        private bool MatchesRoot(string rootPath)
        {
            return !string.IsNullOrEmpty(repositoryRoot) && !string.IsNullOrEmpty(rootPath) &&
                   string.Equals(
                       repositoryRoot.TrimEnd(Path.DirectorySeparatorChar),
                       Path.GetFullPath(rootPath).TrimEnd(Path.DirectorySeparatorChar),
                       StringComparison.Ordinal);
        }

        private static string Normalize(string path)
        {
            return string.IsNullOrWhiteSpace(path)
                ? null
                : path.Replace('\\', '/').Trim().TrimStart('.', '/').TrimEnd('/');
        }
    }
}
