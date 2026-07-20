using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using UnityEngine;

namespace ObliteratusAI.CodeFactory
{
    public sealed class CodeFactorySliceManifest
    {
        public string ActiveUnitId { get; }
        public List<CodeFactoryEntityData> Entities { get; } = new List<CodeFactoryEntityData>();
        public List<CodeFactoryEdgeData> Edges { get; } = new List<CodeFactoryEdgeData>();

        private CodeFactorySliceManifest(string activeUnitId)
        {
            ActiveUnitId = activeUnitId;
        }

        public static CodeFactorySliceManifest Build(CodeFactoryBundle bundle, string activeUnitId)
        {
            if (!bundle.UnitIds.Contains(activeUnitId))
            {
                throw new ArgumentException("Unknown active CodeFactory unit: " + activeUnitId, nameof(activeUnitId));
            }

            CodeFactorySliceManifest manifest = new CodeFactorySliceManifest(activeUnitId);
            HashSet<string> visible = new HashSet<string>(StringComparer.Ordinal) { activeUnitId };
            foreach (CodeFactoryEntityData node in bundle.Project.Nodes)
            {
                if (node.Unit == activeUnitId)
                {
                    visible.Add(node.Id);
                }
            }

            // Edge selection is evaluated against the immutable active set.
            // Context endpoints added by one edge must not pull in unrelated
            // context-to-context edges later in YAML order.
            HashSet<string> active = new HashSet<string>(visible, StringComparer.Ordinal);

            foreach (CodeFactoryEdgeData edge in bundle.Project.Edges)
            {
                if (!active.Contains(edge.From) && !active.Contains(edge.To))
                {
                    continue;
                }
                manifest.Edges.Add(edge);
                visible.Add(edge.From);
                visible.Add(edge.To);
                foreach (CodeFactoryCandidateData candidate in edge.Resolution?.CandidateTargets ?? new List<CodeFactoryCandidateData>())
                {
                    visible.Add(candidate.Target);
                }
            }

            List<string> endpointIds = new List<string>(visible);
            foreach (string id in endpointIds)
            {
                if (bundle.Entities.TryGetValue(id, out CodeFactoryEntityData entity) && !string.IsNullOrEmpty(entity.Unit))
                {
                    visible.Add(entity.Unit);
                }
            }

            List<string> orderedIds = new List<string>(visible);
            orderedIds.Sort(StringComparer.Ordinal);
            foreach (string id in orderedIds)
            {
                manifest.Entities.Add(bundle.Entities[id]);
            }
            manifest.Edges.Sort((left, right) => string.CompareOrdinal(left.Id, right.Id));
            return manifest;
        }
    }

    public sealed class CodeFactoryLayoutNode
    {
        public CodeFactoryEntityData Entity { get; }
        public CodeFactoryRenderDecision Render { get; }
        public Vector3 Position { get; internal set; }
        public float Yaw { get; internal set; }
        public string PhysicalParentId { get; internal set; }
        public bool IsPort { get; internal set; }
        public bool IsContext { get; internal set; }

        public CodeFactoryLayoutNode(CodeFactoryEntityData entity, CodeFactoryRenderDecision render)
        {
            Entity = entity;
            Render = render;
        }
    }

    public sealed class CodeFactoryLayoutResult
    {
        public List<CodeFactoryLayoutNode> Nodes { get; } = new List<CodeFactoryLayoutNode>();
        public Dictionary<string, CodeFactoryLayoutNode> ById { get; } =
            new Dictionary<string, CodeFactoryLayoutNode>(StringComparer.Ordinal);

        public string DeterministicSnapshot()
        {
            List<CodeFactoryLayoutNode> ordered = new List<CodeFactoryLayoutNode>(Nodes);
            ordered.Sort((left, right) => string.CompareOrdinal(left.Entity.Id, right.Entity.Id));
            StringBuilder result = new StringBuilder();
            foreach (CodeFactoryLayoutNode node in ordered)
            {
                result.Append(node.Entity.Id).Append('|')
                    .Append(node.PhysicalParentId ?? string.Empty).Append('|')
                    .Append(node.Position.x.ToString("F4", CultureInfo.InvariantCulture)).Append(',')
                    .Append(node.Position.y.ToString("F4", CultureInfo.InvariantCulture)).Append(',')
                    .Append(node.Position.z.ToString("F4", CultureInfo.InvariantCulture)).Append('|')
                    .Append(node.Yaw.ToString("F2", CultureInfo.InvariantCulture)).Append('|')
                    .Append(node.IsPort ? '1' : '0').Append('\n');
            }
            return result.ToString();
        }
    }

    public static class CodeFactoryLayoutEngine
    {
        public const float CampusHalfExtent = 18f;

        private static readonly Vector3[] ContextSlots =
        {
            new Vector3(-14f, 0f, 11f),
            new Vector3(14f, 0f, 11f),
            new Vector3(-14f, 0f, -7f),
            new Vector3(14f, 0f, -7f)
        };

        private static readonly Vector3[] ResourceSlots =
        {
            new Vector3(10f, 0f, 12f),
            new Vector3(14f, 0f, 4f),
            new Vector3(10f, 0f, -5f)
        };

        private static readonly Vector3[] ExternalSlots =
        {
            new Vector3(0f, 0f, 17f),
            new Vector3(-9f, 0f, 17f),
            new Vector3(9f, 0f, 17f)
        };

        public static CodeFactoryLayoutResult Build(
            CodeFactoryBundle bundle,
            CodeFactorySliceManifest manifest,
            CodeFactoryPolicyInterpreter interpreter)
        {
            CodeFactoryLayoutResult result = new CodeFactoryLayoutResult();
            HashSet<string> visibleIds = new HashSet<string>(StringComparer.Ordinal);
            foreach (CodeFactoryEntityData entity in manifest.Entities)
            {
                CodeFactoryLayoutNode node = new CodeFactoryLayoutNode(entity, interpreter.Resolve(entity));
                if (!node.Render.IsValid)
                {
                    throw new InvalidOperationException("No render rule for CodeFactory entity " + entity.Id);
                }
                node.IsContext = entity.Id != manifest.ActiveUnitId &&
                    (bundle.UnitIds.Contains(entity.Id) || entity.Unit != manifest.ActiveUnitId);
                result.Nodes.Add(node);
                result.ById.Add(entity.Id, node);
                visibleIds.Add(entity.Id);
            }

            string activeRootId = FindActiveRoot(bundle, manifest.ActiveUnitId);
            result.ById[manifest.ActiveUnitId].Position = new Vector3(0f, 0f, -5f);
            if (activeRootId != null && result.ById.TryGetValue(activeRootId, out CodeFactoryLayoutNode root))
            {
                root.Position = new Vector3(0f, 0f, 1.5f);
                root.PhysicalParentId = manifest.ActiveUnitId;
            }

            PlaceContextUnits(bundle, manifest, result);
            PlaceActiveModules(bundle, manifest, interpreter, result, activeRootId);
            PlaceStandaloneEntities(bundle, result);
            PlaceChildren(bundle, manifest, interpreter, result, visibleIds, activeRootId);
            OrientTowardCampus(result, manifest.ActiveUnitId);
            return result;
        }

        private static void PlaceContextUnits(
            CodeFactoryBundle bundle,
            CodeFactorySliceManifest manifest,
            CodeFactoryLayoutResult result)
        {
            List<CodeFactoryLayoutNode> contextUnits = new List<CodeFactoryLayoutNode>();
            foreach (CodeFactoryLayoutNode node in result.Nodes)
            {
                if (bundle.UnitIds.Contains(node.Entity.Id) && node.Entity.Id != manifest.ActiveUnitId)
                {
                    contextUnits.Add(node);
                }
            }
            contextUnits.Sort((left, right) => string.CompareOrdinal(left.Entity.Id, right.Entity.Id));
            for (int i = 0; i < contextUnits.Count; i++)
            {
                contextUnits[i].Position = i < ContextSlots.Length
                    ? ContextSlots[i]
                    : new Vector3(-14f + (i % 2) * 28f, 0f, 11f - (i / 2) * 7f);
            }
        }

        private static void PlaceActiveModules(
            CodeFactoryBundle bundle,
            CodeFactorySliceManifest manifest,
            CodeFactoryPolicyInterpreter interpreter,
            CodeFactoryLayoutResult result,
            string activeRootId)
        {
            Dictionary<string, List<CodeFactoryLayoutNode>> zones =
                new Dictionary<string, List<CodeFactoryLayoutNode>>(StringComparer.Ordinal);
            foreach (CodeFactoryLayoutNode node in result.Nodes)
            {
                CodeFactoryEntityData entity = node.Entity;
                if (entity.Id == manifest.ActiveUnitId || entity.Id == activeRootId || bundle.UnitIds.Contains(entity.Id))
                {
                    continue;
                }
                bool activeTopLevel = entity.Unit == manifest.ActiveUnitId &&
                    (string.IsNullOrEmpty(entity.DisplayParent) || entity.DisplayParent == activeRootId);
                if (!activeTopLevel)
                {
                    continue;
                }
                string zone = interpreter.RingFor(entity, node.Render);
                if (!zones.TryGetValue(zone, out List<CodeFactoryLayoutNode> nodes))
                {
                    nodes = new List<CodeFactoryLayoutNode>();
                    zones.Add(zone, nodes);
                }
                nodes.Add(node);
                node.PhysicalParentId = activeRootId ?? manifest.ActiveUnitId;
            }

            string[] zoneOrder = { "boundary", "application", "domain", "infrastructure", "support", "external" };
            foreach (string zone in zoneOrder)
            {
                if (!zones.TryGetValue(zone, out List<CodeFactoryLayoutNode> nodes))
                {
                    continue;
                }
                nodes.Sort((left, right) => string.CompareOrdinal(left.Entity.Id, right.Entity.Id));
                Vector3[] slots = SlotsFor(zone);
                for (int i = 0; i < nodes.Count; i++)
                {
                    nodes[i].Position = i < slots.Length
                        ? slots[i]
                        : slots[slots.Length - 1] + new Vector3((i - slots.Length + 1) * 5.5f, 0f, 0f);
                }
            }

            foreach (KeyValuePair<string, List<CodeFactoryLayoutNode>> pair in zones)
            {
                bool known = false;
                for (int i = 0; i < zoneOrder.Length; i++)
                {
                    known |= pair.Key == zoneOrder[i];
                }
                if (known)
                {
                    continue;
                }
                pair.Value.Sort((left, right) => string.CompareOrdinal(left.Entity.Id, right.Entity.Id));
                for (int i = 0; i < pair.Value.Count; i++)
                {
                    pair.Value[i].Position = new Vector3(7f + i * 5.5f, 0f, -9f);
                }
            }
        }

        private static void PlaceStandaloneEntities(CodeFactoryBundle bundle, CodeFactoryLayoutResult result)
        {
            List<CodeFactoryLayoutNode> resources = new List<CodeFactoryLayoutNode>();
            List<CodeFactoryLayoutNode> externals = new List<CodeFactoryLayoutNode>();
            foreach (CodeFactoryLayoutNode node in result.Nodes)
            {
                if (!string.IsNullOrEmpty(node.Entity.Unit) || bundle.UnitIds.Contains(node.Entity.Id))
                {
                    continue;
                }
                if (node.Entity.Kind == "external")
                {
                    externals.Add(node);
                }
                else
                {
                    resources.Add(node);
                }
            }
            resources.Sort((left, right) => string.CompareOrdinal(left.Entity.Id, right.Entity.Id));
            externals.Sort((left, right) => string.CompareOrdinal(left.Entity.Id, right.Entity.Id));
            PlaceInSlots(resources, ResourceSlots);
            PlaceInSlots(externals, ExternalSlots);
        }

        private static void PlaceChildren(
            CodeFactoryBundle bundle,
            CodeFactorySliceManifest manifest,
            CodeFactoryPolicyInterpreter interpreter,
            CodeFactoryLayoutResult result,
            HashSet<string> visibleIds,
            string activeRootId)
        {
            Dictionary<string, List<CodeFactoryLayoutNode>> children =
                new Dictionary<string, List<CodeFactoryLayoutNode>>(StringComparer.Ordinal);
            foreach (CodeFactoryLayoutNode node in result.Nodes)
            {
                CodeFactoryEntityData entity = node.Entity;
                if (entity.Id == manifest.ActiveUnitId || entity.Id == activeRootId || bundle.UnitIds.Contains(entity.Id))
                {
                    continue;
                }
                if (entity.Unit == manifest.ActiveUnitId &&
                    (string.IsNullOrEmpty(entity.DisplayParent) || entity.DisplayParent == activeRootId))
                {
                    continue;
                }
                if (string.IsNullOrEmpty(entity.Unit))
                {
                    continue;
                }

                string parentId = visibleIds.Contains(entity.DisplayParent)
                    ? entity.DisplayParent
                    : entity.Unit;
                if (string.IsNullOrEmpty(parentId) || !result.ById.ContainsKey(parentId))
                {
                    continue;
                }
                if (!children.TryGetValue(parentId, out List<CodeFactoryLayoutNode> list))
                {
                    list = new List<CodeFactoryLayoutNode>();
                    children.Add(parentId, list);
                }
                list.Add(node);
                node.PhysicalParentId = parentId;
            }

            List<string> parentIds = new List<string>(children.Keys);
            parentIds.Sort((left, right) =>
            {
                int depthCompare = HierarchyDepth(result, left).CompareTo(HierarchyDepth(result, right));
                return depthCompare != 0 ? depthCompare : string.CompareOrdinal(left, right);
            });

            foreach (string parentId in parentIds)
            {
                CodeFactoryLayoutNode parent = result.ById[parentId];
                List<CodeFactoryLayoutNode> childNodes = children[parentId];
                childNodes.Sort((left, right) => string.CompareOrdinal(left.Entity.Id, right.Entity.Id));
                bool collapsed = interpreter.Collapse(parent.Entity).Collapsed;
                Vector3 towardCampus = -parent.Position;
                towardCampus.y = 0f;
                if (towardCampus.sqrMagnitude < 0.01f)
                {
                    towardCampus = Vector3.back;
                }
                towardCampus.Normalize();
                Vector3 lateral = Vector3.Cross(Vector3.up, towardCampus);
                float distance = collapsed ? 2.4f : 5f;
                float spacing = collapsed ? 1.8f : 4.2f;
                float span = (childNodes.Count - 1) * spacing;
                Vector3 rowCenter = parent.Position + towardCampus * distance;
                for (int i = 0; i < childNodes.Count; i++)
                {
                    childNodes[i].Position = rowCenter + lateral * (i * spacing - span * 0.5f);
                    childNodes[i].Position = ClampToCampus(childNodes[i].Position);
                    childNodes[i].IsPort = collapsed;
                }
            }
        }

        private static Vector3[] SlotsFor(string zone)
        {
            return zone switch
            {
                "boundary" => new[]
                {
                    new Vector3(-8f, 0f, -4f),
                    new Vector3(-8f, 0f, 3.5f),
                    new Vector3(-8f, 0f, 11f)
                },
                "application" => new[]
                {
                    new Vector3(-3f, 0f, 9f),
                    new Vector3(-3f, 0f, 14f)
                },
                "domain" => new[]
                {
                    new Vector3(4f, 0f, 9f),
                    new Vector3(4f, 0f, 14f),
                    new Vector3(1f, 0f, 17f)
                },
                "infrastructure" => new[]
                {
                    new Vector3(9f, 0f, 3.5f),
                    new Vector3(9f, 0f, 10.5f)
                },
                "support" => new[]
                {
                    new Vector3(8f, 0f, -4f),
                    new Vector3(4f, 0f, -9f)
                },
                "external" => ExternalSlots,
                _ => new[] { new Vector3(7f, 0f, -9f) }
            };
        }

        private static void PlaceInSlots(List<CodeFactoryLayoutNode> nodes, Vector3[] slots)
        {
            for (int i = 0; i < nodes.Count; i++)
            {
                nodes[i].Position = i < slots.Length
                    ? slots[i]
                    : slots[slots.Length - 1] + new Vector3((i - slots.Length + 1) * 4f, 0f, 0f);
            }
        }

        private static int HierarchyDepth(CodeFactoryLayoutResult result, string id)
        {
            int depth = 0;
            HashSet<string> visited = new HashSet<string>(StringComparer.Ordinal);
            while (result.ById.TryGetValue(id, out CodeFactoryLayoutNode node) &&
                   !string.IsNullOrEmpty(node.PhysicalParentId) &&
                   visited.Add(id))
            {
                depth++;
                id = node.PhysicalParentId;
            }
            return depth;
        }

        private static void OrientTowardCampus(CodeFactoryLayoutResult result, string activeUnitId)
        {
            foreach (CodeFactoryLayoutNode node in result.Nodes)
            {
                Vector3 target = node.Entity.Id == activeUnitId
                    ? new Vector3(0f, 0f, -18f)
                    : Vector3.zero;
                Vector3 awayFromTarget = node.Position - target;
                awayFromTarget.y = 0f;
                if (awayFromTarget.sqrMagnitude < 0.01f)
                {
                    awayFromTarget = Vector3.forward;
                }
                node.Yaw = Mathf.Atan2(awayFromTarget.x, awayFromTarget.z) * Mathf.Rad2Deg;
            }
        }

        private static Vector3 ClampToCampus(Vector3 position)
        {
            position.x = Mathf.Clamp(position.x, -CampusHalfExtent, CampusHalfExtent);
            position.y = 0f;
            position.z = Mathf.Clamp(position.z, -CampusHalfExtent, CampusHalfExtent);
            return position;
        }

        private static string FindActiveRoot(CodeFactoryBundle bundle, string activeUnitId)
        {
            List<string> roots = new List<string>();
            foreach (CodeFactoryEntityData node in bundle.Project.Nodes)
            {
                if (node.Unit == activeUnitId && node.Kind == "container" && string.IsNullOrEmpty(node.DisplayParent))
                {
                    roots.Add(node.Id);
                }
            }
            roots.Sort(StringComparer.Ordinal);
            return roots.Count > 0 ? roots[0] : null;
        }

    }
}
