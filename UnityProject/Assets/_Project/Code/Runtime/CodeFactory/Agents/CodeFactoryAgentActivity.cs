using System;
using System.Collections.Generic;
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

        public void Register(CodeFactoryEntityController entity)
        {
            entities[entity.EntityId] = entity;
            if (!string.IsNullOrEmpty(entity.SourcePath))
            {
                pathToId[entity.SourcePath] = entity.EntityId;
            }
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
            if (!string.IsNullOrEmpty(path) && pathToId.TryGetValue(path, out string mappedId) &&
                entities.TryGetValue(mappedId, out CodeFactoryEntityController byPath))
            {
                return byPath;
            }
            return null;
        }
    }
}
