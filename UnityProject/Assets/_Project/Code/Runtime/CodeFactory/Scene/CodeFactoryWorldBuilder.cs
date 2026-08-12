using System;
using System.Collections.Generic;
using System.IO;
using ObliteratusAI.Save;
using ObliteratusAI.Workspace;
using UnityEngine;

namespace ObliteratusAI.CodeFactory
{
    [DisallowMultipleComponent]
    public sealed class CodeFactoryWorldBuilder : MonoBehaviour
    {
        [SerializeField] private string activeUnitId = "n:u2b8e1";
        [SerializeField] private string contractFolder = "codefactory";
        [SerializeField] private Vector3 rootOffset = Vector3.zero;
        [SerializeField] private bool buildOnStart = true;
        [SerializeField] private bool enablePackets = true;
        [SerializeField] private bool preferLinkedRepository = true;
        [SerializeField] private CodeFactoryPrefabCatalog prefabCatalog;

        private readonly Dictionary<string, CodeFactoryEntityController> entityControllers =
            new Dictionary<string, CodeFactoryEntityController>(StringComparer.Ordinal);
        private readonly Dictionary<string, CodeFactoryEdgeController> edgeControllers =
            new Dictionary<string, CodeFactoryEdgeController>(StringComparer.Ordinal);
        private Transform generatedRoot;
        private bool rebuildRequested;
        private bool pendingAgentRescan;
        private float rebuildAtUnscaledTime;

        public IReadOnlyDictionary<string, CodeFactoryEntityController> EntityControllers => entityControllers;
        public IReadOnlyDictionary<string, CodeFactoryEdgeController> EdgeControllers => edgeControllers;
        public CodeFactoryBundle Bundle { get; private set; }
        public CodeFactorySliceManifest Manifest { get; private set; }
        public CodeFactoryLayoutResult Layout { get; private set; }
        public CodeFactoryPrefabCatalog PrefabCatalog => prefabCatalog;
        public bool UsingLinkedRepository { get; private set; }
        public string LinkedRepositoryRoot { get; private set; }
        public string ActiveUnitId => activeUnitId;

        public void SetPrefabCatalog(CodeFactoryPrefabCatalog catalog)
        {
            prefabCatalog = catalog;
        }

        private void Start()
        {
            if (buildOnStart)
            {
                BuildFromStreamingAssets();
            }
        }

        private void OnEnable()
        {
            WorkspaceAgentActivity.WorkspaceLinked += HandleWorkspaceLinked;
            WorkspaceAgentActivity.WorkspaceClosed += HandleWorkspaceClosed;
            WorkspaceAgentActivity.AgentFinished += HandleAgentFinished;
        }

        private void OnDisable()
        {
            WorkspaceAgentActivity.WorkspaceLinked -= HandleWorkspaceLinked;
            WorkspaceAgentActivity.WorkspaceClosed -= HandleWorkspaceClosed;
            WorkspaceAgentActivity.AgentFinished -= HandleAgentFinished;
        }

        private void Update()
        {
            bool scheduled = rebuildAtUnscaledTime > 0f &&
                             Time.unscaledTime >= rebuildAtUnscaledTime;
            if (!rebuildRequested && !scheduled)
            {
                return;
            }
            rebuildRequested = false;
            rebuildAtUnscaledTime = 0f;
            pendingAgentRescan = false;
            BuildFromStreamingAssets();
        }

        [ContextMenu("Build CodeFactory Slice")]
        public void BuildFromStreamingAssets()
        {
            string directory = Path.Combine(Application.streamingAssetsPath, contractFolder);
            WorkspaceLinkData link = preferLinkedRepository ? WorkspaceLink.Load() : null;
            if (link != null)
            {
                try
                {
                    CodeFactoryRepositoryScanner.ScanResult scan =
                        CodeFactoryRepositoryScanner.Scan(link.rootPath, directory);
                    activeUnitId = scan.ActiveUnitId;
                    UsingLinkedRepository = true;
                    LinkedRepositoryRoot = scan.RootPath;
                    Build(scan.Bundle);
                    Debug.Log($"CodeFactory scanned {scan.FilesSeen} files from {scan.RootPath}; " +
                              $"emitted {scan.FilesEmitted} repository buildings.");
                    return;
                }
                catch (Exception exception)
                {
                    Debug.LogWarning("Linked repository scan failed; loading the example factory: " +
                                     exception.Message);
                }
            }

            UsingLinkedRepository = false;
            LinkedRepositoryRoot = null;
            activeUnitId = "n:u2b8e1";
            Build(CodeFactoryYamlLoader.LoadDirectory(directory));
        }

        public void Build(CodeFactoryBundle bundle)
        {
            ClearWorld();
            Bundle = bundle;
            CodeFactoryPolicyInterpreter interpreter = new CodeFactoryPolicyInterpreter(bundle);
            Manifest = CodeFactorySliceManifest.Build(bundle, activeUnitId);
            Layout = CodeFactoryLayoutEngine.Build(bundle, Manifest, interpreter);

            generatedRoot = new GameObject("[FactoryWorld]").transform;
            generatedRoot.SetParent(transform, false);
            Transform entitiesRoot = Child(generatedRoot, "Entities");
            Transform edgesRoot = Child(generatedRoot, "Edges");
            Child(generatedRoot, "Labels");
            Child(generatedRoot, "VFX");
            Child(generatedRoot, "Debug");
            CodeFactoryModal modal = generatedRoot.gameObject.AddComponent<CodeFactoryModal>();
            CodeFactoryAgentActivityController agentActivity =
                generatedRoot.gameObject.AddComponent<CodeFactoryAgentActivityController>();
            agentActivity.Configure(LinkedRepositoryRoot, activeUnitId);

            foreach (CodeFactoryLayoutNode layoutNode in Layout.Nodes)
            {
                CreateEntity(layoutNode, entitiesRoot, modal, agentActivity);
            }
            ApplyEntityHierarchy();
            foreach (CodeFactoryEdgeData edge in Manifest.Edges)
            {
                CreateEdge(edge, interpreter, edgesRoot, modal);
            }
            agentActivity.RefreshCurrentDiffs();
            if (UsingLinkedRepository)
            {
                CodeFactoryWorkerAgent worker =
                    generatedRoot.gameObject.AddComponent<CodeFactoryWorkerAgent>();
                worker.Configure(
                    LinkedRepositoryRoot,
                    activeUnitId,
                    entityControllers,
                    agentActivity);
            }
        }

        private void HandleWorkspaceLinked(string rootPath)
        {
            rebuildRequested = true;
        }

        private void HandleWorkspaceClosed(string rootPath)
        {
            if (pendingAgentRescan && MatchesLinkedRoot(rootPath))
            {
                // Let the courier visit the changed buildings before the
                // world is regenerated from the updated repository.
                rebuildAtUnscaledTime = Time.unscaledTime + 8f;
            }
        }

        private void HandleAgentFinished(WorkspaceAgentActivity.RunEvent run)
        {
            if (MatchesLinkedRoot(run.RootPath))
            {
                pendingAgentRescan = true;
            }
        }

        private bool MatchesLinkedRoot(string rootPath)
        {
            return UsingLinkedRepository && !string.IsNullOrEmpty(LinkedRepositoryRoot) &&
                   !string.IsNullOrEmpty(rootPath) &&
                   string.Equals(
                       Path.GetFullPath(rootPath).TrimEnd(Path.DirectorySeparatorChar),
                       LinkedRepositoryRoot.TrimEnd(Path.DirectorySeparatorChar),
                       StringComparison.Ordinal);
        }

        public void ClearWorld()
        {
            entityControllers.Clear();
            edgeControllers.Clear();
            if (generatedRoot == null)
            {
                return;
            }
            if (Application.isPlaying)
            {
                Destroy(generatedRoot.gameObject);
            }
            else
            {
                DestroyImmediate(generatedRoot.gameObject);
            }
            generatedRoot = null;
        }

        private void CreateEntity(
            CodeFactoryLayoutNode layoutNode,
            Transform entitiesRoot,
            CodeFactoryModal modal,
            CodeFactoryAgentActivityController agentActivity)
        {
            string objectName = SafeName(layoutNode.Entity.Id) + "_" + layoutNode.Entity.Name;
            GameObject entityObject = new GameObject(objectName);
            entityObject.transform.SetParent(entitiesRoot, false);
            entityObject.transform.localPosition = rootOffset + layoutNode.Position;
            entityObject.transform.localRotation = Quaternion.Euler(0f, layoutNode.Yaw, 0f);

            Color accent = ParseColorOr(layoutNode.Render.Visual.Colour, Color.gray);
            float labelHeight = layoutNode.IsPort ? 1.7f : 3.2f;
            List<Renderer> renderers;
            if (!TryBuildCatalogVisual(entityObject.transform, layoutNode, out renderers, out float catalogLabelHeight))
            {
                renderers = CodeFactoryPrimitiveFactory.Build(
                    entityObject.transform,
                    layoutNode.Render.Visual.Form,
                    accent,
                    layoutNode.IsPort,
                    layoutNode.Entity.Summary?.DirectChildCount ?? 0);
            }
            else
            {
                labelHeight = catalogLabelHeight;
            }
            CodeFactoryEntityController controller = entityObject.AddComponent<CodeFactoryEntityController>();
            controller.Configure(layoutNode, accent, renderers);
            entityControllers.Add(layoutNode.Entity.Id, controller);
            agentActivity.Register(controller);

            bool persistentLabel = layoutNode.Entity.Id == activeUnitId;
            float labelDistance = persistentLabel
                ? 34f
                : layoutNode.Entity.Kind == "container" ? 14f : 8f;
            string label = DisplayName(layoutNode.Entity, layoutNode.Entity.Id == activeUnitId);
            CreateLabel(
                entityObject.transform,
                label,
                CalculateLabelHeight(entityObject.transform, labelHeight),
                accent,
                persistentLabel,
                labelDistance);
            if (layoutNode.Entity.PrimaryRole == "unknown")
            {
                CodeFactoryClassifyInteractable classify = entityObject.AddComponent<CodeFactoryClassifyInteractable>();
                classify.Configure(controller, Bundle.Theme, modal);
            }
        }

        private bool TryBuildCatalogVisual(
            Transform root,
            CodeFactoryLayoutNode layoutNode,
            out List<Renderer> controlledRenderers,
            out float labelHeight)
        {
            controlledRenderers = null;
            labelHeight = layoutNode.IsPort ? 1.7f : 3.2f;
            if (prefabCatalog == null ||
                !prefabCatalog.TryResolve(layoutNode.Render.Visual.Form, layoutNode.IsPort, out GameObject prefab))
            {
                return false;
            }

            GameObject visual = Instantiate(prefab, root, false);
            visual.name = "Visual_" + prefab.name;
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.identity;

            CodeFactoryPrefabVisual binding = visual.GetComponent<CodeFactoryPrefabVisual>();
            controlledRenderers = new List<Renderer>();
            if (binding != null)
            {
                labelHeight = binding.LabelHeight;
                for (int i = 0; i < binding.AccentRenderers.Count; i++)
                {
                    Renderer renderer = binding.AccentRenderers[i];
                    if (renderer != null)
                    {
                        controlledRenderers.Add(renderer);
                    }
                }
            }

            if (controlledRenderers.Count == 0)
            {
                controlledRenderers.AddRange(visual.GetComponentsInChildren<Renderer>(true));
            }
            return true;
        }

        private void ApplyEntityHierarchy()
        {
            foreach (CodeFactoryLayoutNode node in Layout.Nodes)
            {
                if (string.IsNullOrEmpty(node.PhysicalParentId) ||
                    !entityControllers.TryGetValue(node.PhysicalParentId, out CodeFactoryEntityController parent))
                {
                    continue;
                }
                entityControllers[node.Entity.Id].transform.SetParent(parent.transform, true);
            }
        }

        private void CreateEdge(
            CodeFactoryEdgeData edge,
            CodeFactoryPolicyInterpreter interpreter,
            Transform edgesRoot,
            CodeFactoryModal modal)
        {
            if (!entityControllers.TryGetValue(edge.From, out CodeFactoryEntityController source))
            {
                return;
            }
            CodeFactoryTraversalDecision traversal = interpreter.Traverse(edge);
            List<CodeFactoryCandidateData> targets = new List<CodeFactoryCandidateData>();
            if (edge.Resolution?.Status == "ambiguous")
            {
                targets.AddRange(edge.Resolution.CandidateTargets ?? new List<CodeFactoryCandidateData>());
            }
            else
            {
                targets.Add(new CodeFactoryCandidateData { Target = edge.To, Confidence = edge.Confidence });
            }

            GameObject edgeObject = new GameObject(SafeName(edge.Id));
            edgeObject.transform.SetParent(edgesRoot, false);
            CodeFactoryEdgeController controller = edgeObject.AddComponent<CodeFactoryEdgeController>();
            controller.Configure(edge, traversal, targets.Count);
            edgeControllers.Add(edge.Id, controller);

            Color edgeColor = EdgeColor(edge, traversal);
            for (int i = 0; i < targets.Count; i++)
            {
                CodeFactoryCandidateData candidate = targets[i];
                if (!entityControllers.TryGetValue(candidate.Target, out CodeFactoryEntityController destination))
                {
                    continue;
                }
                float serviceHeight = generatedRoot.position.y + 0.06f;
                CreateGroundRoute(
                    source.transform,
                    destination.transform,
                    serviceHeight,
                    i,
                    targets.Count,
                    out Vector3 p0,
                    out Vector3 p1,
                    out Vector3 p2,
                    out Vector3 p3);
                bool dashed = edge.Truth == "inferred" || targets.Count > 1;
                CreatePath(edgeObject.transform, p0, p1, p2, p3, edgeColor, dashed, i);

                if (targets.Count > 1)
                {
                    Vector3 labelPosition = CodeFactoryPacketMover.Bezier(p0, p1, p2, p3, 0.72f);
                    labelPosition.y += 0.5f;
                    CreateWorldLabel(edgeObject.transform, candidate.Confidence.ToString("0.00"), labelPosition, edgeColor);
                }
                else if (enablePackets)
                {
                    CreatePackets(edgeObject.transform, controller, p0, p1, p2, p3, edgeColor,
                        flowing: traversal.Outcome != "confirmFirst");
                }

                if (traversal.Outcome == "confirmFirst" && i == 0)
                {
                    Vector3 gatePosition = CodeFactoryPacketMover.Bezier(p0, p1, p2, p3, 0.5f);
                    gatePosition.y = serviceHeight + 0.8f;
                    GameObject gate = CodeFactoryPrimitiveFactory.BuildConfirmationGate(
                        edgeObject.transform, gatePosition, new Color(1f, 0.55f, 0.08f));
                    CodeFactoryConfirmationGate interaction = gate.AddComponent<CodeFactoryConfirmationGate>();
                    interaction.Configure(controller, modal);
                    foreach (Renderer renderer in gate.GetComponentsInChildren<Renderer>())
                    {
                        controller.AddGateRenderer(renderer);
                    }
                }
            }
            CodeFactoryInfrastructureVisibility visibility =
                edgeObject.AddComponent<CodeFactoryInfrastructureVisibility>();
            visibility.Configure(source.transform, 6.5f);
        }

        private static void CreateGroundRoute(
            Transform source,
            Transform destination,
            float height,
            int pathIndex,
            int pathCount,
            out Vector3 p0,
            out Vector3 p1,
            out Vector3 p2,
            out Vector3 p3)
        {
            Vector3 sourceCenter = VisualCenter(source);
            Vector3 destinationCenter = VisualCenter(destination);
            Vector3 direction = destinationCenter - sourceCenter;
            direction.y = 0f;
            float distance = direction.magnitude;
            if (distance < 0.01f)
            {
                direction = Vector3.forward;
                distance = 0.01f;
            }
            else
            {
                direction /= distance;
            }

            float sourceClearance = Mathf.Min(VisualRadius(source, direction) + 0.35f, distance * 0.3f);
            float destinationClearance = Mathf.Min(VisualRadius(destination, -direction) + 0.35f, distance * 0.3f);
            p0 = sourceCenter + direction * sourceClearance;
            p3 = destinationCenter - direction * destinationClearance;
            p0.y = height;
            p3.y = height;

            Vector3 lateral = Vector3.Cross(Vector3.up, direction);
            float branchOffset = (pathIndex - (pathCount - 1) * 0.5f) * 0.8f;
            p1 = Vector3.Lerp(p0, p3, 0.34f) + lateral * branchOffset;
            p2 = Vector3.Lerp(p0, p3, 0.66f) + lateral * branchOffset;
            p1.y = height;
            p2.y = height;
        }

        private static Vector3 VisualCenter(Transform root)
        {
            return TryGetVisualBounds(root, out Bounds bounds)
                ? new Vector3(bounds.center.x, root.position.y, bounds.center.z)
                : root.position;
        }

        private static float VisualRadius(Transform root, Vector3 direction)
        {
            if (!TryGetVisualBounds(root, out Bounds bounds))
            {
                return 0.75f;
            }
            return Mathf.Abs(direction.x) * bounds.extents.x +
                   Mathf.Abs(direction.z) * bounds.extents.z;
        }

        private static float CalculateLabelHeight(Transform root, float configuredHeight)
        {
            if (!TryGetVisualBounds(root, out Bounds bounds))
            {
                return configuredHeight;
            }
            float visualTop = bounds.max.y - root.position.y;
            return Mathf.Max(configuredHeight, visualTop + 0.45f);
        }

        private static bool TryGetVisualBounds(Transform root, out Bounds bounds)
        {
            bounds = default;
            bool found = false;
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer == null || renderer.GetComponent<TextMesh>() != null)
                {
                    continue;
                }
                if (!found)
                {
                    bounds = renderer.bounds;
                    found = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }
            return found;
        }

        private static void CreatePath(
            Transform parent,
            Vector3 p0,
            Vector3 p1,
            Vector3 p2,
            Vector3 p3,
            Color color,
            bool dashed,
            int pathIndex)
        {
            const int segments = 32;
            Color trayColor = new Color(0.25f, 0.34f, 0.38f, 0.78f);
            GameObject trayObject = new GameObject("ServiceTray_" + pathIndex);
            trayObject.transform.SetParent(parent, false);
            LineRenderer tray = ConfigureLine(trayObject, trayColor, 0.08f);
            tray.positionCount = segments + 1;
            for (int i = 0; i <= segments; i++)
            {
                tray.SetPosition(i, CodeFactoryPacketMover.Bezier(p0, p1, p2, p3, i / (float)segments));
            }

            if (!dashed)
            {
                GameObject lineObject = new GameObject("Path_" + pathIndex);
                lineObject.transform.SetParent(parent, false);
                LineRenderer line = ConfigureLine(lineObject, color, 0.035f);
                line.positionCount = segments + 1;
                for (int i = 0; i <= segments; i++)
                {
                    line.SetPosition(i, CodeFactoryPacketMover.Bezier(p0, p1, p2, p3, i / (float)segments));
                }
                return;
            }

            for (int i = 0; i < segments; i += 2)
            {
                GameObject dashObject = new GameObject("Dash_" + pathIndex + "_" + i);
                dashObject.transform.SetParent(parent, false);
                LineRenderer dash = ConfigureLine(dashObject, color, 0.032f);
                dash.positionCount = 2;
                dash.SetPosition(0, CodeFactoryPacketMover.Bezier(p0, p1, p2, p3, i / (float)segments));
                dash.SetPosition(1, CodeFactoryPacketMover.Bezier(p0, p1, p2, p3, (i + 1) / (float)segments));
            }
        }

        private static LineRenderer ConfigureLine(GameObject target, Color color, float width)
        {
            LineRenderer line = target.AddComponent<LineRenderer>();
            line.useWorldSpace = true;
            line.widthMultiplier = width;
            line.numCapVertices = 3;
            line.numCornerVertices = 3;
            line.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            line.receiveShadows = false;
            line.material = CodeFactoryPrimitiveFactory.CreateMaterial(color, unlit: true);
            line.startColor = color;
            line.endColor = color;
            return line;
        }

        private static void CreatePackets(
            Transform parent,
            CodeFactoryEdgeController controller,
            Vector3 p0,
            Vector3 p1,
            Vector3 p2,
            Vector3 p3,
            Color color,
            bool flowing)
        {
            for (int i = 0; i < 3; i++)
            {
                GameObject packet = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                packet.name = "Packet_" + i;
                packet.transform.SetParent(parent, false);
                packet.transform.localScale = Vector3.one * 0.13f;
                Collider collider = packet.GetComponent<Collider>();
                if (Application.isPlaying)
                {
                    Destroy(collider);
                }
                else
                {
                    DestroyImmediate(collider);
                }
                packet.GetComponent<Renderer>().sharedMaterial = CodeFactoryPrimitiveFactory.CreateMaterial(color, unlit: true);
                CodeFactoryPacketMover mover = packet.AddComponent<CodeFactoryPacketMover>();
                mover.P0 = p0;
                mover.P1 = p1;
                mover.P2 = p2;
                mover.P3 = p3;
                mover.Phase = i / 3f;
                mover.Flowing = flowing;
                packet.transform.position = CodeFactoryPacketMover.Bezier(p0, p1, p2, p3, mover.Phase);
                controller.AddPacketMover(mover);
            }
        }

        private static void CreateLabel(
            Transform parent,
            string text,
            float height,
            Color color,
            bool persistent,
            float maxDistance)
        {
            GameObject labelObject = new GameObject("Label");
            labelObject.transform.SetParent(parent, false);
            labelObject.transform.localPosition = Vector3.up * height;
            BuildLabelPlate(labelObject.transform, text, color, persistent ? 0.1f : 0.06f, 48, persistent);
            CodeFactoryBillboard billboard = labelObject.AddComponent<CodeFactoryBillboard>();
            billboard.Configure(persistent, maxDistance);
        }

        private static void BuildLabelPlate(
            Transform parent,
            string text,
            Color accent,
            float characterSize,
            int fontSize,
            bool prominent = false)
        {
            float width = Mathf.Clamp(
                text.Length * characterSize * 0.68f + 0.5f,
                prominent ? 2.2f : 1f,
                prominent ? 4.5f : 3.8f);
            float height = characterSize * 2.5f + 0.25f;

            GameObject background = GameObject.CreatePrimitive(PrimitiveType.Cube);
            background.name = "Background";
            background.transform.SetParent(parent, false);
            background.transform.localPosition = new Vector3(0f, height * 0.5f, 0.05f);
            background.transform.localScale = new Vector3(width, height, 0.07f);
            background.GetComponent<Renderer>().sharedMaterial = CodeFactoryPrimitiveFactory.CreateMaterial(
                new Color(0.025f, 0.055f, 0.09f), unlit: true);
            RemoveCollider(background);

            GameObject accentStrip = GameObject.CreatePrimitive(PrimitiveType.Cube);
            accentStrip.name = "AccentStrip";
            accentStrip.transform.SetParent(parent, false);
            accentStrip.transform.localPosition = new Vector3(0f, 0.03f, -0.005f);
            accentStrip.transform.localScale = new Vector3(width, 0.07f, 0.04f);
            accentStrip.GetComponent<Renderer>().sharedMaterial =
                CodeFactoryPrimitiveFactory.CreateMaterial(accent, unlit: true);
            RemoveCollider(accentStrip);

            GameObject textObject = new GameObject("Text");
            textObject.transform.SetParent(parent, false);
            textObject.transform.localPosition = new Vector3(0f, height * 0.5f, -0.045f);
            TextMesh textMesh = textObject.AddComponent<TextMesh>();
            textMesh.text = text;
            textMesh.anchor = TextAnchor.MiddleCenter;
            textMesh.alignment = TextAlignment.Center;
            textMesh.fontSize = fontSize;
            textMesh.characterSize = characterSize;
            textMesh.fontStyle = FontStyle.Bold;
            textMesh.richText = false;
            textMesh.color = new Color(0.9f, 0.96f, 1f);
        }

        private static void CreateWorldLabel(Transform parent, string text, Vector3 position, Color color)
        {
            GameObject labelObject = new GameObject("Confidence_" + text);
            labelObject.transform.SetParent(parent, false);
            labelObject.transform.position = position;
            BuildLabelPlate(labelObject.transform, text, color, 0.052f, 42);
            CodeFactoryBillboard billboard = labelObject.AddComponent<CodeFactoryBillboard>();
            billboard.Configure(false, 5f);
        }

        private static void RemoveCollider(GameObject target)
        {
            Collider collider = target.GetComponent<Collider>();
            if (collider == null)
            {
                return;
            }
            if (Application.isPlaying)
            {
                Destroy(collider);
            }
            else
            {
                DestroyImmediate(collider);
            }
        }

        private static Color EdgeColor(CodeFactoryEdgeData edge, CodeFactoryTraversalDecision traversal)
        {
            Color color = edge.Type switch
            {
                "imports" => new Color(0.2f, 0.75f, 1f),
                "connects" => new Color(0.15f, 0.9f, 0.65f),
                "calls" => new Color(0.35f, 0.75f, 1f),
                _ => new Color(0.1f, 0.85f, 1f)
            };
            if (edge.Truth == "derived")
            {
                color.a = 0.85f;
            }
            else if (edge.Truth == "inferred")
            {
                color = Color.Lerp(Color.gray, color, 0.4f);
                color.a = 0.5f;
            }
            if (traversal.Outcome == "confirmFirst")
            {
                color = Color.Lerp(color, new Color(1f, 0.55f, 0.08f), 0.45f);
            }
            return color;
        }

        private static string DisplayName(CodeFactoryEntityData entity, bool activeUnit)
        {
            string value = string.IsNullOrWhiteSpace(entity.Name) ? "Unnamed" : entity.Name.Trim();
            if (activeUnit)
            {
                return value.ToUpperInvariant() + " PROJECT";
            }
            const int maxLength = 26;
            return value.Length <= maxLength ? value : value.Substring(0, maxLength - 3) + "...";
        }

        public static bool TryParseColor(string html, out Color color)
        {
            return ColorUtility.TryParseHtmlString(html, out color);
        }

        private static Color ParseColorOr(string html, Color fallback)
        {
            return TryParseColor(html, out Color parsed) ? parsed : fallback;
        }

        private static Transform Child(Transform parent, string name)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child.transform;
        }

        private static string SafeName(string value)
        {
            return value.Replace(':', '_').Replace('/', '_').Replace(' ', '_');
        }
    }

    public sealed class CodeFactoryBillboard : MonoBehaviour
    {
        private static readonly List<CodeFactoryBillboard> Active = new List<CodeFactoryBillboard>();

        private Renderer[] renderers;
        private bool persistent;
        private float maxDistance = 10f;
        private bool visible = true;
        private Vector3 baseScale;

        public bool Persistent => persistent;
        public float MaxDistance => maxDistance;

        public void Configure(bool keepVisible, float visibilityDistance)
        {
            persistent = keepVisible;
            maxDistance = Mathf.Max(2f, visibilityDistance);
            CacheVisuals();
        }

        private void Awake()
        {
            baseScale = transform.localScale;
            CacheVisuals();
        }

        private void OnEnable()
        {
            if (!Active.Contains(this))
            {
                Active.Add(this);
            }
        }

        private void OnDisable()
        {
            Active.Remove(this);
        }

        private void LateUpdate()
        {
            Camera camera = Camera.main;
            if (camera == null)
            {
                SetVisible(false);
                return;
            }

            Vector3 flatDirection = transform.position - camera.transform.position;
            flatDirection.y = 0f;
            if (flatDirection.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(flatDirection.normalized, Vector3.up);
            }

            float distance = Vector3.Distance(camera.transform.position, transform.position);
            bool shouldShow = distance <= maxDistance &&
                IsInFrontOf(camera, transform.position) &&
                (persistent || IsClosestDetailLabel(camera));
            SetVisible(shouldShow);

            float scale = persistent
                ? Mathf.Clamp(distance * 0.035f, 0.72f, 1.12f)
                : Mathf.Clamp(distance * 0.045f, 0.58f, 0.9f);
            transform.localScale = baseScale * scale;
        }

        private bool IsClosestDetailLabel(Camera camera)
        {
            float ownDistance = Vector3.SqrMagnitude(transform.position - camera.transform.position);
            foreach (CodeFactoryBillboard candidate in Active)
            {
                if (candidate == null || candidate == this || candidate.persistent ||
                    !candidate.isActiveAndEnabled ||
                    !IsInFrontOf(camera, candidate.transform.position))
                {
                    continue;
                }
                float candidateDistance = Vector3.Distance(camera.transform.position, candidate.transform.position);
                if (candidateDistance > candidate.maxDistance)
                {
                    continue;
                }
                if ((candidate.transform.position - camera.transform.position).sqrMagnitude < ownDistance)
                {
                    return false;
                }
            }
            return true;
        }

        private static bool IsInFrontOf(Camera camera, Vector3 position)
        {
            return Vector3.Dot(camera.transform.forward, position - camera.transform.position) > 0.1f;
        }

        private void CacheVisuals()
        {
            renderers = GetComponentsInChildren<Renderer>(true);
            baseScale = transform.localScale;
        }

        private void SetVisible(bool value)
        {
            if (visible == value || renderers == null)
            {
                return;
            }
            visible = value;
            foreach (Renderer target in renderers)
            {
                if (target != null)
                {
                    target.enabled = value;
                }
            }
        }
    }

    public sealed class CodeFactoryInfrastructureVisibility : MonoBehaviour
    {
        private Transform source;
        private float maxDistance = 6.5f;
        private Renderer[] controlledRenderers = Array.Empty<Renderer>();
        private bool visible = true;

        public void Configure(Transform sourceTransform, float visibilityDistance)
        {
            source = sourceTransform;
            maxDistance = Mathf.Max(2f, visibilityDistance);
            CacheRenderers();
            RefreshVisibility();
        }

        private void Awake()
        {
            CacheRenderers();
        }

        private void LateUpdate()
        {
            RefreshVisibility();
        }

        private void CacheRenderers()
        {
            List<Renderer> renderers = new List<Renderer>();
            foreach (Renderer renderer in GetComponentsInChildren<Renderer>(true))
            {
                if (renderer != null && renderer.GetComponentInParent<CodeFactoryBillboard>() == null)
                {
                    renderers.Add(renderer);
                }
            }
            controlledRenderers = renderers.ToArray();
        }

        private void RefreshVisibility()
        {
            Camera camera = Camera.main;
            bool shouldShow = source != null && camera != null &&
                Vector3.SqrMagnitude(camera.transform.position - source.position) <= maxDistance * maxDistance;
            SetVisible(shouldShow);
        }

        private void SetVisible(bool value)
        {
            if (visible == value)
            {
                return;
            }
            visible = value;
            foreach (Renderer renderer in controlledRenderers)
            {
                if (renderer != null)
                {
                    renderer.enabled = value;
                }
            }
        }
    }

    internal static class CodeFactoryPrimitiveFactory
    {
        private static readonly Color Structure = new Color(0.88f, 0.92f, 0.94f);
        private static readonly Color Mechanical = new Color(0.09f, 0.12f, 0.16f);

        public static List<Renderer> Build(
            Transform root,
            string form,
            Color accent,
            bool isPort,
            int childCount)
        {
            List<Renderer> renderers = new List<Renderer>();
            if (isPort)
            {
                AddCube(root, "Port", new Vector3(0f, 0.7f, 0f), new Vector3(0.75f, 1.4f, 0.5f), accent, renderers);
                AddCube(root, "PortFrame", new Vector3(0f, 1.5f, 0f), new Vector3(1.05f, 0.18f, 0.7f), Mechanical, renderers);
                return renderers;
            }

            switch (form)
            {
                case "city_plate":
                    AddCylinder(root, "CityPlate", new Vector3(0f, -0.18f, 0f), new Vector3(11f, 0.18f, 11f), Structure, renderers);
                    AddCylinder(root, "CityRim", Vector3.zero, new Vector3(10.4f, 0.1f, 10.4f), accent, renderers);
                    break;
                case "district_platform":
                    float size = Mathf.Clamp(3.5f + Mathf.Log(Mathf.Max(1, childCount) + 1f), 3.5f, 5.5f);
                    AddCube(root, "District", new Vector3(0f, 0.2f, 0f), new Vector3(size, 0.4f, size), Structure, renderers);
                    AddCube(root, "DistrictCore", new Vector3(0f, 0.65f, 0f), new Vector3(size * 0.55f, 0.5f, size * 0.55f), accent, renderers);
                    break;
                case "gate_arch":
                case "horizon_gate":
                    BuildArch(root, accent, form == "horizon_gate" ? 1.5f : 1f, renderers);
                    break;
                case "wall_door":
                    AddCube(root, "Door", new Vector3(0f, 1.25f, 0f), new Vector3(2.5f, 2.5f, 0.8f), Structure, renderers);
                    AddCube(root, "DoorGlow", new Vector3(0f, 1.1f, -0.46f), new Vector3(1.2f, 1.7f, 0.12f), accent, renderers);
                    break;
                case "portal_ring":
                    BuildRing(root, accent, 1.5f, renderers);
                    break;
                case "tank":
                    AddCylinder(root, "Tank", new Vector3(0f, 1.3f, 0f), new Vector3(1.35f, 1.3f, 1.35f), Structure, renderers);
                    AddCylinder(root, "TankBand", new Vector3(0f, 1.3f, 0f), new Vector3(1.43f, 0.16f, 1.43f), accent, renderers);
                    break;
                case "scaffold":
                    BuildScaffold(root, accent, renderers);
                    break;
                case "supply_depot":
                    AddCube(root, "Depot", new Vector3(0f, 1.1f, 0f), new Vector3(4f, 2.2f, 3f), Structure, renderers);
                    AddCube(root, "DepotDoor", new Vector3(0f, 0.9f, -1.56f), new Vector3(1.8f, 1.5f, 0.12f), accent, renderers);
                    break;
                case "terminal":
                    AddCube(root, "Terminal", new Vector3(0f, 0.9f, 0f), new Vector3(1.2f, 1.8f, 0.8f), Mechanical, renderers);
                    AddCube(root, "Screen", new Vector3(0f, 1.15f, -0.46f), new Vector3(0.85f, 0.55f, 0.08f), accent, renderers);
                    break;
                default:
                    AddCube(root, "Structure", new Vector3(0f, 1.2f, 0f), new Vector3(2.5f, 2.4f, 2.5f), Structure, renderers);
                    AddCube(root, "Accent", new Vector3(0f, 1.6f, -1.3f), new Vector3(1.5f, 0.45f, 0.1f), accent, renderers);
                    break;
            }
            return renderers;
        }

        public static GameObject BuildConfirmationGate(Transform parent, Vector3 position, Color color)
        {
            GameObject gate = new GameObject("ConfirmationGate");
            gate.transform.SetParent(parent, false);
            gate.transform.position = position;
            List<Renderer> unused = new List<Renderer>();
            AddCube(gate.transform, "Left", new Vector3(-0.7f, 0f, 0f), new Vector3(0.18f, 1.6f, 0.18f), color, unused);
            AddCube(gate.transform, "Right", new Vector3(0.7f, 0f, 0f), new Vector3(0.18f, 1.6f, 0.18f), color, unused);
            AddCube(gate.transform, "Top", new Vector3(0f, 0.75f, 0f), new Vector3(1.55f, 0.18f, 0.18f), color, unused);
            BoxCollider collider = gate.AddComponent<BoxCollider>();
            collider.size = new Vector3(1.8f, 2f, 1f);
            collider.center = new Vector3(0f, 0.1f, 0f);
            return gate;
        }

        public static Material CreateMaterial(Color color, bool unlit = false)
        {
            Shader shader = Shader.Find(unlit ? "Universal Render Pipeline/Unlit" : "Universal Render Pipeline/Lit");
            shader ??= Shader.Find(unlit ? "Unlit/Color" : "Standard");
            Material material = new Material(shader) { color = color };
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }
            return material;
        }

        private static void BuildArch(Transform root, Color accent, float scale, List<Renderer> renderers)
        {
            AddCube(root, "ArchLeft", new Vector3(-1.2f * scale, 1.5f * scale, 0f),
                new Vector3(0.55f * scale, 3f * scale, 0.8f * scale), Structure, renderers);
            AddCube(root, "ArchRight", new Vector3(1.2f * scale, 1.5f * scale, 0f),
                new Vector3(0.55f * scale, 3f * scale, 0.8f * scale), Structure, renderers);
            AddCube(root, "ArchTop", new Vector3(0f, 3f * scale, 0f),
                new Vector3(2.95f * scale, 0.55f * scale, 0.8f * scale), accent, renderers);
        }

        private static void BuildRing(Transform root, Color accent, float radius, List<Renderer> renderers)
        {
            const int count = 12;
            for (int i = 0; i < count; i++)
            {
                float angle = i / (float)count * Mathf.PI * 2f;
                Vector3 position = new Vector3(Mathf.Cos(angle) * radius, 1.7f + Mathf.Sin(angle) * radius, 0f);
                GameObject segment = AddCube(root, "RingSegment", position, new Vector3(0.62f, 0.22f, 0.45f), accent, renderers);
                segment.transform.localRotation = Quaternion.Euler(0f, 0f, angle * Mathf.Rad2Deg + 90f);
            }
        }

        private static void BuildScaffold(Transform root, Color accent, List<Renderer> renderers)
        {
            for (int x = -1; x <= 1; x += 2)
            {
                for (int z = -1; z <= 1; z += 2)
                {
                    AddCube(root, "ScaffoldPost", new Vector3(x, 1.5f, z), new Vector3(0.12f, 3f, 0.12f), accent, renderers);
                }
            }
            AddCube(root, "ScaffoldDeck", new Vector3(0f, 1.2f, 0f), new Vector3(2.2f, 0.12f, 2.2f), Structure, renderers);
            AddCube(root, "Blueprint", new Vector3(0f, 2.6f, 0f), new Vector3(1.4f, 0.08f, 1.4f), new Color(0.1f, 0.8f, 1f), renderers);
        }

        private static GameObject AddCube(
            Transform parent,
            string name,
            Vector3 localPosition,
            Vector3 localScale,
            Color color,
            List<Renderer> renderers)
        {
            return AddPrimitive(PrimitiveType.Cube, parent, name, localPosition, localScale, color, renderers);
        }

        private static GameObject AddCylinder(
            Transform parent,
            string name,
            Vector3 localPosition,
            Vector3 localScale,
            Color color,
            List<Renderer> renderers)
        {
            return AddPrimitive(PrimitiveType.Cylinder, parent, name, localPosition, localScale, color, renderers);
        }

        private static GameObject AddPrimitive(
            PrimitiveType type,
            Transform parent,
            string name,
            Vector3 localPosition,
            Vector3 localScale,
            Color color,
            List<Renderer> renderers)
        {
            GameObject primitive = GameObject.CreatePrimitive(type);
            primitive.name = name;
            primitive.transform.SetParent(parent, false);
            primitive.transform.localPosition = localPosition;
            primitive.transform.localScale = localScale;
            Renderer renderer = primitive.GetComponent<Renderer>();
            renderer.sharedMaterial = CreateMaterial(color);
            renderers.Add(renderer);
            return primitive;
        }
    }
}
