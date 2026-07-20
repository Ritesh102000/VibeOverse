using System;
using System.Collections.Generic;
using System.IO;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace ObliteratusAI.CodeFactory
{
    public static class CodeFactoryYamlLoader
    {
        private static readonly IDeserializer Deserializer = new DeserializerBuilder()
            .WithNamingConvention(CamelCaseNamingConvention.Instance)
            .IgnoreUnmatchedProperties()
            .Build();

        public static CodeFactoryBundle LoadDirectory(string directory)
        {
            if (string.IsNullOrWhiteSpace(directory))
            {
                throw new ArgumentException("A contract directory is required.", nameof(directory));
            }

            CodeFactoryProjectData project = Load<CodeFactoryProjectData>(Path.Combine(directory, "example-project.yml"));
            CodeFactoryPolicyData policy = Load<CodeFactoryPolicyData>(Path.Combine(directory, "example-policy.yml"));
            CodeFactoryThemeData theme = Load<CodeFactoryThemeData>(Path.Combine(directory, "example-theme.yml"));
            CodeFactoryIdentityData identity = Load<CodeFactoryIdentityData>(Path.Combine(directory, "example-identity.yml"));
            CodeFactoryBundle bundle = new CodeFactoryBundle(project, policy, theme, identity);

            List<string> errors = CodeFactoryValidator.Validate(bundle);
            if (errors.Count > 0)
            {
                throw new InvalidDataException("CodeFactory contract validation failed:\n- " + string.Join("\n- ", errors));
            }
            return bundle;
        }

        public static T Load<T>(string path)
        {
            if (!File.Exists(path))
            {
                throw new FileNotFoundException("CodeFactory contract file not found.", path);
            }
            using StreamReader reader = File.OpenText(path);
            T value = Deserializer.Deserialize<T>(reader);
            return value == null
                ? throw new InvalidDataException("CodeFactory contract was empty: " + path)
                : value;
        }
    }

    public static class CodeFactoryValidator
    {
        public static List<string> Validate(CodeFactoryBundle bundle)
        {
            List<string> errors = new List<string>();
            Require(bundle.Project.Schema == "codefactory/project", "Unsupported project schema.", errors);
            Require(bundle.Policy.Schema == "codefactory/policy", "Unsupported policy schema.", errors);
            Require(bundle.Theme.Schema == "codefactory/theme", "Unsupported theme schema.", errors);
            Require(bundle.Identity.Schema == "codefactory/identity", "Unsupported identity schema.", errors);
            Require(bundle.Project.SchemaVersion == 0 && bundle.Policy.SchemaVersion == 0 &&
                    bundle.Theme.SchemaVersion == 0 && bundle.Identity.SchemaVersion == 0,
                "Only schemaVersion 0 is supported.", errors);
            Require(OntologyMajor(bundle.Project.OntologyVersion) == OntologyMajor(bundle.Theme.OntologyVersion),
                "Project and theme ontology major versions differ.", errors);
            Require(bundle.Project.WorkspaceId == bundle.Identity.WorkspaceId,
                "Project and identity workspace IDs differ.", errors);

            foreach (CodeFactoryEdgeData edge in bundle.Project.Edges)
            {
                Require(bundle.Entities.ContainsKey(edge.From), "Dangling edge source: " + edge.Id, errors);
                Require(bundle.Entities.ContainsKey(edge.To), "Dangling edge target: " + edge.Id, errors);
                if (edge.Resolution?.CandidateTargets == null)
                {
                    continue;
                }
                foreach (CodeFactoryCandidateData candidate in edge.Resolution.CandidateTargets)
                {
                    Require(bundle.Entities.ContainsKey(candidate.Target),
                        "Dangling candidate target " + candidate.Target + " on " + edge.Id, errors);
                }
            }

            foreach (CodeFactoryEntityData entity in bundle.Project.Nodes)
            {
                if (!string.IsNullOrEmpty(entity.Unit))
                {
                    Require(bundle.UnitIds.Contains(entity.Unit), "Unknown unit on " + entity.Id, errors);
                }
                if (!string.IsNullOrEmpty(entity.DisplayParent))
                {
                    Require(bundle.Entities.ContainsKey(entity.DisplayParent), "Unknown display parent on " + entity.Id, errors);
                }
                ValidateSummary(entity, errors);
            }

            HashSet<string> exemptKinds = new HashSet<string>(
                bundle.Identity.Exempt?.Kinds ?? new List<string>(), StringComparer.Ordinal);
            foreach (CodeFactoryEntityData entity in bundle.Entities.Values)
            {
                if (!exemptKinds.Contains(entity.Kind))
                {
                    Require(bundle.Identity.Entities.ContainsKey(entity.Id), "Missing identity entry: " + entity.Id, errors);
                }
                if (bundle.Identity.Entities.TryGetValue(entity.Id, out CodeFactoryIdentityEntry identity) &&
                    !string.IsNullOrEmpty(entity.Path))
                {
                    Require(entity.Path == identity.CurrentPath, "Identity path mismatch: " + entity.Id, errors);
                }
            }

            HashSet<string> live = new HashSet<string>(bundle.Identity.Entities.Keys, StringComparer.Ordinal);
            foreach (CodeFactoryTombstoneEntry tombstone in bundle.Identity.Tombstones?.Entries ?? new List<CodeFactoryTombstoneEntry>())
            {
                Require(!live.Contains(tombstone.Id), "ID is both live and tombstoned: " + tombstone.Id, errors);
            }
            return errors;
        }

        private static void ValidateSummary(CodeFactoryEntityData entity, List<string> errors)
        {
            CodeFactorySummaryData summary = entity.Summary;
            if (summary == null)
            {
                return;
            }
            Require(summary.ClassifiedChildCount >= 0 && summary.ClassifiedChildCount <= summary.DirectChildCount,
                "Invalid classified child count on " + entity.Id, errors);
            Require(summary.EmittedChildCount >= 0 && summary.EmittedChildCount <= summary.DirectChildCount,
                "Invalid emitted child count on " + entity.Id, errors);
            int roleCount = 0;
            foreach (int count in summary.PrimaryRoleCounts.Values)
            {
                roleCount += count;
            }
            Require(roleCount == summary.ClassifiedChildCount,
                "Primary role counts do not equal classified children on " + entity.Id, errors);
            Require(summary.Confidence >= 0f && summary.Confidence <= 1f,
                "Summary confidence is outside 0..1 on " + entity.Id, errors);
        }

        private static string OntologyMajor(string version)
        {
            return string.IsNullOrEmpty(version) ? string.Empty : version.Split('.')[0];
        }

        private static void Require(bool condition, string message, List<string> errors)
        {
            if (!condition)
            {
                errors.Add(message);
            }
        }
    }
}
