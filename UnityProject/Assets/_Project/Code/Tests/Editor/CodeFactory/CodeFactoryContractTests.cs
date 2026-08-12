using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using ObliteratusAI.CodeFactory;
using UnityEditor;
using UnityEngine;

namespace ObliteratusAI.Tests
{
    public sealed class CodeFactoryContractTests
    {
        private static string ContractDirectory =>
            Path.Combine(Application.dataPath, "StreamingAssets", "codefactory");

        [Test]
        public void Contracts_LoadAndValidate()
        {
            CodeFactoryBundle bundle = Load();
            Assert.That(CodeFactoryValidator.Validate(bundle), Is.Empty);
            Assert.That(bundle.Entities.Count, Is.EqualTo(19));
            Assert.That(bundle.Edges.Count, Is.EqualTo(7));
        }

        [Test]
        public void Collapse_UsesPolicyFormulasAndThresholds()
        {
            CodeFactoryBundle bundle = Load();
            CodeFactoryPolicyInterpreter policy = new CodeFactoryPolicyInterpreter(bundle);

            Assert.That(policy.Collapse(bundle.Entities["n:6e02c9"]).Collapsed, Is.True);
            Assert.That(policy.Collapse(bundle.Entities["n:af8302"]).Collapsed, Is.True);
            Assert.That(policy.Collapse(bundle.Entities["n:c410d8"]).Collapsed, Is.False);
            Assert.That(policy.Collapse(bundle.Entities["n:e7f221"]).Collapsed, Is.True);
        }

        [Test]
        public void Resolution_WalksDeclaredPolicyOrder()
        {
            CodeFactoryBundle bundle = Load();
            CodeFactoryPolicyInterpreter policy = new CodeFactoryPolicyInterpreter(bundle);

            Assert.That(policy.Resolve(bundle.Entities["n:u2b8e1"]).Source, Is.EqualTo("unitTreatment"));
            Assert.That(policy.Resolve(bundle.Entities["n:32ff9c"]).Source, Is.EqualTo("primaryRole"));
            Assert.That(policy.Resolve(bundle.Entities["n:6e02c9"]).Source, Is.EqualTo("collapsedDominantRole"));
            Assert.That(policy.Resolve(bundle.Entities["n:c410d8"]).Source, Is.EqualTo("entityKind"));
            Assert.That(policy.Resolve(bundle.Entities["n:x0091c"]).Source, Is.EqualTo("entityKind"));
        }

        [Test]
        public void Traversal_ProducesNamedOutcomesForEveryFixtureEdge()
        {
            CodeFactoryBundle bundle = Load();
            CodeFactoryPolicyInterpreter policy = new CodeFactoryPolicyInterpreter(bundle);

            Assert.That(policy.Traverse(bundle.Edges["e:44c802"]).Outcome, Is.EqualTo("confirmFirst"));
            Assert.That(policy.Traverse(bundle.Edges["e:44c803"]).Outcome, Is.EqualTo("showCandidates"));
            Assert.That(policy.Traverse(bundle.Edges["e:9a7710"]).Outcome, Is.EqualTo("notTraversable"));
            Assert.That(policy.Traverse(bundle.Edges["e:0f11a2"]).Outcome, Is.EqualTo("notEligible"));
            Assert.That(policy.Traverse(bundle.Edges["e:0f11a3"]).Outcome, Is.EqualTo("notEligible"));
            Assert.That(policy.Traverse(bundle.Edges["e:1c0043"]).Outcome, Is.EqualTo("notEligible"));
        }

        [Test]
        public void SliceManifest_ContainsSeventeenEntitiesAndSixEdges()
        {
            CodeFactorySliceManifest manifest = CodeFactorySliceManifest.Build(Load(), "n:u2b8e1");
            Assert.That(manifest.Entities, Has.Count.EqualTo(17));
            Assert.That(manifest.Edges, Has.Count.EqualTo(6));
            Assert.That(manifest.Edges.Exists(edge => edge.Id == "e:1c0044"), Is.False);
        }

        [Test]
        public void Layout_SameInput_ProducesSameResultTenTimes()
        {
            CodeFactoryBundle bundle = Load();
            CodeFactorySliceManifest manifest = CodeFactorySliceManifest.Build(bundle, "n:u2b8e1");
            string expected = null;
            for (int i = 0; i < 10; i++)
            {
                CodeFactoryPolicyInterpreter policy = new CodeFactoryPolicyInterpreter(bundle);
                string snapshot = CodeFactoryLayoutEngine.Build(bundle, manifest, policy).DeterministicSnapshot();
                expected ??= snapshot;
                Assert.That(snapshot, Is.EqualTo(expected));
            }
        }

        [Test]
        public void Layout_CollapsedRoutesKeepEmittedChildrenAsPorts()
        {
            CodeFactoryBundle bundle = Load();
            CodeFactorySliceManifest manifest = CodeFactorySliceManifest.Build(bundle, "n:u2b8e1");
            CodeFactoryLayoutResult layout = CodeFactoryLayoutEngine.Build(
                bundle, manifest, new CodeFactoryPolicyInterpreter(bundle));

            Assert.That(layout.ById["n:1b5e40"].IsPort, Is.True);
            Assert.That(layout.ById["n:1b5e41"].IsPort, Is.True);
            Assert.That(layout.ById["n:70bb15"].IsPort, Is.False);
            Assert.That(layout.ById["n:32ff9c"].IsPort, Is.False);
        }

        [Test]
        public void Layout_StaysInsideCampusAndDoesNotStackEntities()
        {
            CodeFactoryBundle bundle = Load();
            CodeFactorySliceManifest manifest = CodeFactorySliceManifest.Build(bundle, "n:u2b8e1");
            CodeFactoryLayoutResult layout = CodeFactoryLayoutEngine.Build(
                bundle, manifest, new CodeFactoryPolicyInterpreter(bundle));

            for (int i = 0; i < layout.Nodes.Count; i++)
            {
                CodeFactoryLayoutNode node = layout.Nodes[i];
                Assert.That(Mathf.Abs(node.Position.x), Is.LessThanOrEqualTo(CodeFactoryLayoutEngine.CampusHalfExtent));
                Assert.That(Mathf.Abs(node.Position.z), Is.LessThanOrEqualTo(CodeFactoryLayoutEngine.CampusHalfExtent));
                Assert.That(node.Position.y, Is.EqualTo(0f).Within(0.001f));
                for (int j = i + 1; j < layout.Nodes.Count; j++)
                {
                    float separation = Vector3.Distance(node.Position, layout.Nodes[j].Position);
                    Assert.That(separation, Is.GreaterThanOrEqualTo(1.65f),
                        $"{node.Entity.Id} at {node.Position} overlaps {layout.Nodes[j].Entity.Id} " +
                        $"at {layout.Nodes[j].Position}");
                }
            }
        }

        [Test]
        public void WorldBuilder_CreatesExpectedControllerCountsAndTearsDown()
        {
            GameObject host = new GameObject("CodeFactoryTestHost");
            try
            {
                CodeFactoryWorldBuilder builder = host.AddComponent<CodeFactoryWorldBuilder>();
                builder.Build(Load());
                Assert.That(builder.EntityControllers, Has.Count.EqualTo(17));
                Assert.That(builder.EdgeControllers, Has.Count.EqualTo(6));
                Assert.That(builder.EdgeControllers["e:44c803"].CandidateCount, Is.EqualTo(3));
                builder.ClearWorld();
                Assert.That(builder.EntityControllers, Is.Empty);
                Assert.That(builder.EdgeControllers, Is.Empty);
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void WorldBuilder_RoutesConnectionsAtGroundLevel()
        {
            GameObject host = new GameObject("CodeFactoryGroundRouteHost");
            try
            {
                CodeFactoryWorldBuilder builder = host.AddComponent<CodeFactoryWorldBuilder>();
                builder.Build(Load());

                LineRenderer[] routes = host.GetComponentsInChildren<LineRenderer>(true);
                Assert.That(routes, Is.Not.Empty);
                foreach (LineRenderer route in routes)
                {
                    for (int i = 0; i < route.positionCount; i++)
                    {
                        Assert.That(route.GetPosition(i).y, Is.EqualTo(0.06f).Within(0.01f), route.name);
                    }
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void WorldBuilder_HidesInfrastructureUntilPlayerApproachesItsSource()
        {
            GameObject host = new GameObject("CodeFactoryInfrastructureVisibilityHost");
            try
            {
                CodeFactoryWorldBuilder builder = host.AddComponent<CodeFactoryWorldBuilder>();
                builder.Build(Load());

                CodeFactoryInfrastructureVisibility[] visibility =
                    host.GetComponentsInChildren<CodeFactoryInfrastructureVisibility>(true);
                Assert.That(visibility, Has.Length.EqualTo(builder.EdgeControllers.Count));
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void WorldBuilder_GivesEveryEntityLabelAContrastPlate()
        {
            GameObject host = new GameObject("CodeFactoryLabelContrastHost");
            try
            {
                CodeFactoryWorldBuilder builder = host.AddComponent<CodeFactoryWorldBuilder>();
                builder.Build(Load());

                foreach (CodeFactoryEntityController entity in builder.EntityControllers.Values)
                {
                    Transform label = entity.transform.Find("Label");
                    Assert.That(label, Is.Not.Null, entity.EntityId);
                    Assert.That(label.Find("Background"), Is.Not.Null, entity.EntityId);
                    Assert.That(label.Find("AccentStrip"), Is.Not.Null, entity.EntityId);
                    Assert.That(label.Find("Text")?.GetComponent<TextMesh>(), Is.Not.Null, entity.EntityId);
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void PrefabCatalog_ResolvesFormsAndUsesDedicatedPortPrefab()
        {
            CodeFactoryPrefabCatalog catalog = ScriptableObject.CreateInstance<CodeFactoryPrefabCatalog>();
            GameObject terminal = new GameObject("TerminalPrefab");
            GameObject port = new GameObject("PortPrefab");
            try
            {
                catalog.SetContents(port, new[]
                {
                    new CodeFactoryPrefabCatalog.Entry("terminal", terminal, "Molten Maps")
                });

                Assert.That(catalog.TryResolve("terminal", false, out GameObject resolvedTerminal), Is.True);
                Assert.That(resolvedTerminal, Is.SameAs(terminal));
                Assert.That(catalog.TryResolve("terminal", true, out GameObject resolvedPort), Is.True);
                Assert.That(resolvedPort, Is.SameAs(port));
                Assert.That(catalog.TryResolve("unmapped", false, out _), Is.False);
            }
            finally
            {
                Object.DestroyImmediate(catalog);
                Object.DestroyImmediate(terminal);
                Object.DestroyImmediate(port);
            }
        }

        [Test]
        public void CuratedCatalogAsset_BuildsEverySliceEntityWithoutPrimitiveFallback()
        {
            const string catalogPath = "Assets/_Project/Settings/CodeFactory/CodeFactoryPrefabCatalog.asset";
            CodeFactoryPrefabCatalog catalog = AssetDatabase.LoadAssetAtPath<CodeFactoryPrefabCatalog>(catalogPath);
            Assert.That(catalog, Is.Not.Null);
            Assert.That(catalog.Entries, Has.Count.EqualTo(20));

            GameObject host = new GameObject("CodeFactoryCatalogIntegrationHost");
            try
            {
                CodeFactoryWorldBuilder builder = host.AddComponent<CodeFactoryWorldBuilder>();
                builder.SetPrefabCatalog(catalog);
                builder.Build(Load());

                Assert.That(builder.EntityControllers, Has.Count.EqualTo(17));
                foreach (CodeFactoryEntityController controller in builder.EntityControllers.Values)
                {
                    Assert.That(
                        controller.GetComponentInChildren<CodeFactoryPrefabVisual>(true),
                        Is.Not.Null,
                        $"Entity {controller.EntityId} form {controller.Form} used primitive fallback.");
                }
            }
            finally
            {
                Object.DestroyImmediate(host);
            }
        }

        [Test]
        public void Mutations_AreDetectedByInterpreterOrValidator()
        {
            CodeFactoryBundle noRules = Load();
            noRules.Policy.Traversal.Rules.Clear();
            Assert.That(new CodeFactoryPolicyInterpreter(noRules).Traverse(noRules.Edges["e:44c802"]).IsValid, Is.False);

            CodeFactoryBundle noCandidates = Load();
            noCandidates.Edges["e:44c803"].Resolution.CandidateTargets = null;
            Assert.That(new CodeFactoryPolicyInterpreter(noCandidates).Traverse(noCandidates.Edges["e:44c803"]).IsValid, Is.False);

            CodeFactoryBundle highThreshold = Load();
            highThreshold.Policy.Collapse.Requires["uniformity"] = 1.5f;
            Assert.That(new CodeFactoryPolicyInterpreter(highThreshold).Collapse(highThreshold.Entities["n:6e02c9"]).Collapsed, Is.False);

            CodeFactoryBundle rewritesChecked = Load();
            rewritesChecked.Edges["e:44c802"].Resolution.PathRewritesChecked = true;
            Assert.That(new CodeFactoryPolicyInterpreter(rewritesChecked).Traverse(rewritesChecked.Edges["e:44c802"]).Outcome,
                Is.EqualTo("autoTraverse"));

            CodeFactoryBundle wrongWorkspace = Load();
            wrongWorkspace.Identity.WorkspaceId = "w:wrong";
            Assert.That(CodeFactoryValidator.Validate(wrongWorkspace), Has.Some.Contains("workspace IDs differ"));

            CodeFactoryBundle missingIdentity = Load();
            missingIdentity.Identity.Entities.Remove("n:1b5e40");
            Assert.That(CodeFactoryValidator.Validate(missingIdentity), Has.Some.Contains("Missing identity entry"));

            CodeFactoryBundle missingRole = Load();
            missingRole.Theme.Roles.Remove("persistence");
            Assert.That(new CodeFactoryPolicyInterpreter(missingRole).Resolve(missingRole.Entities["n:af8302"]).IsFallback, Is.True);

            CodeFactoryBundle badSummary = Load();
            badSummary.Entities["n:6e02c9"].Summary.ClassifiedChildCount = 99;
            Assert.That(CodeFactoryValidator.Validate(badSummary), Has.Some.Contains("Invalid classified child count"));

            CodeFactoryBundle missingFallback = Load();
            missingFallback.Theme.Fallbacks.UnknownKind = null;
            CodeFactoryEntityData unknown = new CodeFactoryEntityData { Id = "n:probe", Kind = "futureKind" };
            Assert.That(new CodeFactoryPolicyInterpreter(missingFallback).Resolve(unknown).IsValid, Is.False);
        }

        [Test]
        public void RepositoryScanner_EmitsStableValidSparseFactory()
        {
            string root = Path.Combine(Path.GetTempPath(), "codefactory-scan-" + System.Guid.NewGuid().ToString("N"));
            try
            {
                Directory.CreateDirectory(Path.Combine(root, "src", "billing"));
                Directory.CreateDirectory(Path.Combine(root, "tests"));
                Directory.CreateDirectory(Path.Combine(root, "node_modules", "ignored"));
                File.WriteAllText(Path.Combine(root, "package.json"), "{\"scripts\":{\"start\":\"node src/index.js\"}}");
                File.WriteAllText(Path.Combine(root, "src", "index.js"), "export const start = true;");
                File.WriteAllText(Path.Combine(root, "src", "billing", "invoice.ts"), "export const invoice = 1;");
                File.WriteAllText(Path.Combine(root, "tests", "invoice.test.ts"), "test('invoice', () => {});");
                File.WriteAllText(Path.Combine(root, "node_modules", "ignored", "vendor.js"), "ignored");

                CodeFactoryRepositoryScanner.ScanResult first =
                    CodeFactoryRepositoryScanner.Scan(root, ContractDirectory);
                CodeFactoryRepositoryScanner.ScanResult second =
                    CodeFactoryRepositoryScanner.Scan(root, ContractDirectory);

                Assert.That(CodeFactoryValidator.Validate(first.Bundle), Is.Empty);
                Assert.That(first.Bundle.Entities.Keys, Is.EquivalentTo(second.Bundle.Entities.Keys));
                Assert.That(first.Bundle.Project.GraphCompleteness, Is.EqualTo("sparse"));
                Assert.That(first.Bundle.Project.Nodes.Exists(node => node.Path.Contains("node_modules")), Is.False);
                Assert.That(first.FilesEmitted, Is.GreaterThanOrEqualTo(3));

                CodeFactorySliceManifest manifest =
                    CodeFactorySliceManifest.Build(first.Bundle, first.ActiveUnitId);
                CodeFactoryLayoutResult layout = CodeFactoryLayoutEngine.Build(
                    first.Bundle,
                    manifest,
                    new CodeFactoryPolicyInterpreter(first.Bundle));
                Assert.That(layout.Nodes, Is.Not.Empty);
            }
            finally
            {
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, true);
                }
            }
        }

        private static CodeFactoryBundle Load()
        {
            return CodeFactoryYamlLoader.LoadDirectory(ContractDirectory);
        }
    }
}
