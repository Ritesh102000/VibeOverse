using System;
using System.Collections.Generic;

namespace ObliteratusAI.CodeFactory
{
    [Serializable]
    public sealed class CodeFactoryProjectData
    {
        public string Schema { get; set; }
        public int SchemaVersion { get; set; }
        public string OntologyVersion { get; set; }
        public string GraphCompleteness { get; set; }
        public string WorkspaceId { get; set; }
        public List<CodeFactoryEntityData> Units { get; set; } = new List<CodeFactoryEntityData>();
        public List<CodeFactoryEntityData> Nodes { get; set; } = new List<CodeFactoryEntityData>();
        public List<CodeFactoryEntityData> Resources { get; set; } = new List<CodeFactoryEntityData>();
        public List<CodeFactoryEntityData> Externals { get; set; } = new List<CodeFactoryEntityData>();
        public List<CodeFactoryEdgeData> Edges { get; set; } = new List<CodeFactoryEdgeData>();
    }

    [Serializable]
    public sealed class CodeFactoryEntityData
    {
        public string Id { get; set; }
        public string Unit { get; set; }
        public string DisplayParent { get; set; }
        public string FilesystemParent { get; set; }
        public string Kind { get; set; }
        public string Subtype { get; set; }
        public string Name { get; set; }
        public string Path { get; set; }
        public int Line { get; set; }
        public string Boundary { get; set; }
        public string ExecutionKind { get; set; }
        public string DeploymentKind { get; set; }
        public string Addressability { get; set; }
        public float Confidence { get; set; } = 1f;
        public List<CodeFactoryRoleData> Roles { get; set; } = new List<CodeFactoryRoleData>();
        public CodeFactorySummaryData Summary { get; set; }
        public Dictionary<string, object> Attributes { get; set; } = new Dictionary<string, object>();

        public string PrimaryRole => Roles != null && Roles.Count > 0 ? Roles[0].Role : null;
    }

    [Serializable]
    public sealed class CodeFactoryRoleData
    {
        public string Role { get; set; }
        public float Confidence { get; set; } = 1f;
    }

    [Serializable]
    public sealed class CodeFactorySummaryData
    {
        public int DirectChildCount { get; set; }
        public int ClassifiedChildCount { get; set; }
        public int EmittedChildCount { get; set; }
        public Dictionary<string, int> PrimaryRoleCounts { get; set; } = new Dictionary<string, int>();
        public float Confidence { get; set; }
    }

    [Serializable]
    public sealed class CodeFactoryEdgeData
    {
        public string Id { get; set; }
        public string From { get; set; }
        public string To { get; set; }
        public string Type { get; set; }
        public string Truth { get; set; }
        public float Confidence { get; set; } = 1f;
        public bool CrossUnit { get; set; }
        public CodeFactoryResolutionData Resolution { get; set; }
    }

    [Serializable]
    public sealed class CodeFactoryResolutionData
    {
        public string Status { get; set; }
        public bool DestinationOwned { get; set; }
        public bool PathRewritesChecked { get; set; }
        public List<CodeFactoryCandidateData> CandidateTargets { get; set; }
    }

    [Serializable]
    public sealed class CodeFactoryCandidateData
    {
        public string Target { get; set; }
        public float Confidence { get; set; }
    }

    [Serializable]
    public sealed class CodeFactoryPolicyData
    {
        public string Schema { get; set; }
        public int SchemaVersion { get; set; }
        public CodeFactoryCitiesPolicy Cities { get; set; }
        public CodeFactoryCollapsePolicy Collapse { get; set; }
        public CodeFactoryRenderPolicy Render { get; set; }
        public CodeFactoryTraversalPolicy Traversal { get; set; }
        public Dictionary<string, float> ConfidenceFloor { get; set; } = new Dictionary<string, float>();
    }

    [Serializable]
    public sealed class CodeFactoryCitiesPolicy
    {
        public Dictionary<string, List<string>> BecomesCityWhen { get; set; } = new Dictionary<string, List<string>>();
        public Dictionary<string, List<string>> BecomesSupplierWhen { get; set; } = new Dictionary<string, List<string>>();
        public string UnknownDeploymentKind { get; set; }
        public bool FreezePositions { get; set; }
        public string PositionsFile { get; set; }
    }

    [Serializable]
    public sealed class CodeFactoryCollapsePolicy
    {
        public Dictionary<string, string> Formulas { get; set; } = new Dictionary<string, string>();
        public Dictionary<string, float> Requires { get; set; } = new Dictionary<string, float>();
        public string OnZeroChildren { get; set; }
        public string OnTiedRoles { get; set; }
        public int MaxDepth { get; set; }
        public List<Dictionary<string, string>> NeverCollapse { get; set; } = new List<Dictionary<string, string>>();
    }

    [Serializable]
    public sealed class CodeFactoryRenderPolicy
    {
        public List<string> ResolutionOrder { get; set; } = new List<string>();
    }

    [Serializable]
    public sealed class CodeFactoryTraversalPolicy
    {
        public Dictionary<string, object> EligibleEdges { get; set; } = new Dictionary<string, object>();
        public List<CodeFactoryTraversalRule> Rules { get; set; } = new List<CodeFactoryTraversalRule>();
        public string CandidatesFilteredBy { get; set; }
        public bool ReturnToExactPosition { get; set; }
        public bool ShowDestinationBeforeTravel { get; set; }
    }

    [Serializable]
    public sealed class CodeFactoryTraversalRule
    {
        public Dictionary<string, object> When { get; set; }
        public string Result { get; set; }
        public string Otherwise { get; set; }
    }

    [Serializable]
    public sealed class CodeFactoryThemeData
    {
        public string Schema { get; set; }
        public int SchemaVersion { get; set; }
        public string OntologyVersion { get; set; }
        public string Name { get; set; }
        public List<string> Rings { get; set; } = new List<string>();
        public Dictionary<string, CodeFactoryVisualRule> Roles { get; set; } = new Dictionary<string, CodeFactoryVisualRule>();
        public Dictionary<string, CodeFactoryVisualRule> Kinds { get; set; } = new Dictionary<string, CodeFactoryVisualRule>();
        public Dictionary<string, CodeFactoryEdgeVisualRule> Edges { get; set; } = new Dictionary<string, CodeFactoryEdgeVisualRule>();
        public Dictionary<string, CodeFactoryTruthVisualRule> Truth { get; set; } = new Dictionary<string, CodeFactoryTruthVisualRule>();
        public CodeFactoryFallbackData Fallbacks { get; set; }
    }

    [Serializable]
    public sealed class CodeFactoryVisualRule
    {
        public string Label { get; set; }
        public string Form { get; set; }
        public string Colour { get; set; }
        public string Ring { get; set; }
        public string Placement { get; set; }
        public bool OnCityWall { get; set; }
        public bool MarkAsUnmapped { get; set; }
    }

    [Serializable]
    public sealed class CodeFactoryEdgeVisualRule
    {
        public string Form { get; set; }
        public CodeFactoryEdgeVisualRule WhenCrossUnit { get; set; }
        public bool MarkAsUnmapped { get; set; }
    }

    [Serializable]
    public sealed class CodeFactoryTruthVisualRule
    {
        public string Stroke { get; set; }
        public float Opacity { get; set; } = 1f;
        public float Saturation { get; set; } = 1f;
        public bool MarkAsUnmapped { get; set; }
    }

    [Serializable]
    public sealed class CodeFactoryFallbackData
    {
        public CodeFactoryVisualRule UnknownRole { get; set; }
        public CodeFactoryVisualRule UnknownKind { get; set; }
        public CodeFactoryEdgeVisualRule UnknownEdge { get; set; }
        public CodeFactoryTruthVisualRule UnknownTruth { get; set; }
    }

    [Serializable]
    public sealed class CodeFactoryIdentityData
    {
        public string Schema { get; set; }
        public int SchemaVersion { get; set; }
        public string WorkspaceId { get; set; }
        public CodeFactoryIdentityExempt Exempt { get; set; }
        public Dictionary<string, CodeFactoryIdentityEntry> Entities { get; set; } = new Dictionary<string, CodeFactoryIdentityEntry>();
        public CodeFactoryTombstones Tombstones { get; set; }
    }

    [Serializable]
    public sealed class CodeFactoryIdentityExempt
    {
        public List<string> Kinds { get; set; } = new List<string>();
        public string Edges { get; set; }
    }

    [Serializable]
    public sealed class CodeFactoryIdentityEntry
    {
        public string CurrentPath { get; set; }
        public List<string> PreviousPaths { get; set; } = new List<string>();
    }

    [Serializable]
    public sealed class CodeFactoryTombstones
    {
        public string RetainFor { get; set; }
        public List<CodeFactoryTombstoneEntry> Entries { get; set; } = new List<CodeFactoryTombstoneEntry>();
    }

    [Serializable]
    public sealed class CodeFactoryTombstoneEntry
    {
        public string Id { get; set; }
        public string LastPath { get; set; }
        public string RemovedAt { get; set; }
    }

    public sealed class CodeFactoryBundle
    {
        public CodeFactoryProjectData Project { get; }
        public CodeFactoryPolicyData Policy { get; }
        public CodeFactoryThemeData Theme { get; }
        public CodeFactoryIdentityData Identity { get; }
        public Dictionary<string, CodeFactoryEntityData> Entities { get; } = new Dictionary<string, CodeFactoryEntityData>(StringComparer.Ordinal);
        public Dictionary<string, CodeFactoryEdgeData> Edges { get; } = new Dictionary<string, CodeFactoryEdgeData>(StringComparer.Ordinal);
        public HashSet<string> UnitIds { get; } = new HashSet<string>(StringComparer.Ordinal);
        public HashSet<string> ExternalIds { get; } = new HashSet<string>(StringComparer.Ordinal);

        public CodeFactoryBundle(
            CodeFactoryProjectData project,
            CodeFactoryPolicyData policy,
            CodeFactoryThemeData theme,
            CodeFactoryIdentityData identity)
        {
            Project = project ?? throw new ArgumentNullException(nameof(project));
            Policy = policy ?? throw new ArgumentNullException(nameof(policy));
            Theme = theme ?? throw new ArgumentNullException(nameof(theme));
            Identity = identity ?? throw new ArgumentNullException(nameof(identity));
            AddEntities(project.Units, UnitIds);
            AddEntities(project.Nodes, null);
            AddEntities(project.Resources, null);
            AddEntities(project.Externals, ExternalIds);
            foreach (CodeFactoryEdgeData edge in project.Edges)
            {
                Edges.Add(edge.Id, edge);
            }
        }

        private void AddEntities(List<CodeFactoryEntityData> source, HashSet<string> category)
        {
            if (source == null)
            {
                return;
            }
            foreach (CodeFactoryEntityData entity in source)
            {
                Entities.Add(entity.Id, entity);
                category?.Add(entity.Id);
            }
        }
    }
}
