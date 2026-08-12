using System.IO;
using ObliteratusAI.CameraSystem;
using ObliteratusAI.CodeFactory;
using ObliteratusAI.Interactions;
using ObliteratusAI.UI;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ObliteratusAI.EditorTools
{
    public static class CodeFactorySliceSceneBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Test/CodeFactorySlice.unity";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Characters/Stylized/PrototypePlayer.prefab";
        private const string CatalogPath = "Assets/_Project/Settings/CodeFactory/CodeFactoryPrefabCatalog.asset";

        [MenuItem("OBLITERATUS AI/Code Factory/Build Vertical Slice Scene")]
        public static void BuildScene()
        {
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            scene.name = "CodeFactorySlice";

            GameObject world = new GameObject("CodeFactorySliceRuntime");
            CodeFactoryWorldBuilder builder = world.AddComponent<CodeFactoryWorldBuilder>();
            builder.SetPrefabCatalog(AssetDatabase.LoadAssetAtPath<CodeFactoryPrefabCatalog>(CatalogPath));
            BuildGround();
            BuildSetDressing();
            BuildLighting();
            BuildRepositoryTerminal();
            BuildPlayerAndCamera();

            Directory.CreateDirectory(Path.GetDirectoryName(ScenePath));
            EditorSceneManager.SaveScene(scene, ScenePath);
            EnsureInBuildSettings();
            AssetDatabase.SaveAssets();
            Selection.activeGameObject = world;
            Debug.Log("CodeFactory vertical slice scene built at " + ScenePath);
        }

        [MenuItem("OBLITERATUS AI/Code Factory/Validate Contracts")]
        public static void ValidateContracts()
        {
            string directory = Path.Combine(Application.streamingAssetsPath, "codefactory");
            CodeFactoryBundle bundle = CodeFactoryYamlLoader.LoadDirectory(directory);
            CodeFactoryPolicyInterpreter interpreter = new CodeFactoryPolicyInterpreter(bundle);
            CodeFactorySliceManifest manifest = CodeFactorySliceManifest.Build(bundle, "n:u2b8e1");
            CodeFactoryLayoutResult layout = CodeFactoryLayoutEngine.Build(bundle, manifest, interpreter);
            Debug.Log($"CodeFactory contracts valid: {manifest.Entities.Count} entities, " +
                      $"{manifest.Edges.Count} edges, {layout.Nodes.Count} layout nodes.");
        }

        private static void BuildGround()
        {
            GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
            ground.name = "FactoryGround";
            ground.transform.position = Vector3.zero;
            ground.transform.localScale = new Vector3(12f, 1f, 12f);
            Material material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.color = new Color(0.2f, 0.28f, 0.3f);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", material.color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", 0.28f);
            ground.GetComponent<Renderer>().sharedMaterial = material;

            Material deck = MaterialOf(new Color(0.12f, 0.17f, 0.19f), false);
            Material aisle = MaterialOf(new Color(0.035f, 0.075f, 0.095f), false);
            Material seam = MaterialOf(new Color(0.08f, 0.62f, 0.78f), true);
            Material safety = MaterialOf(new Color(0.95f, 0.62f, 0.12f), true);

            BuildPad("FactoryDeck", new Vector3(0f, 0.012f, 1f), new Vector3(40f, 0.024f, 40f), deck);
            BuildPad("MainAisle", new Vector3(0f, 0.03f, 0f), new Vector3(3.6f, 0.026f, 36f), aisle);
            BuildPad("CrossAisle", new Vector3(0f, 0.031f, 6f), new Vector3(31f, 0.026f, 3.2f), aisle);

            BuildPad("MainAisleLeft", new Vector3(-1.88f, 0.05f, 0f), new Vector3(0.08f, 0.02f, 36f), seam);
            BuildPad("MainAisleRight", new Vector3(1.88f, 0.05f, 0f), new Vector3(0.08f, 0.02f, 36f), seam);
            BuildPad("CrossAisleNear", new Vector3(0f, 0.051f, 4.36f), new Vector3(31f, 0.02f, 0.08f), seam);
            BuildPad("CrossAisleFar", new Vector3(0f, 0.051f, 7.64f), new Vector3(31f, 0.02f, 0.08f), seam);

            BuildPad("ExternalSafetyLine", new Vector3(0f, 0.052f, 16.2f), new Vector3(20f, 0.022f, 0.1f), safety);
            BuildPad("DeckNorthEdge", new Vector3(0f, 0.045f, 20.85f), new Vector3(40.2f, 0.12f, 0.16f), aisle);
            BuildPad("DeckSouthEdge", new Vector3(0f, 0.045f, -18.85f), new Vector3(40.2f, 0.12f, 0.16f), aisle);
            BuildPad("DeckWestEdge", new Vector3(-20.05f, 0.045f, 1f), new Vector3(0.16f, 0.12f, 40f), aisle);
            BuildPad("DeckEastEdge", new Vector3(20.05f, 0.045f, 1f), new Vector3(0.16f, 0.12f, 40f), aisle);
        }

        private static void BuildSetDressing()
        {
            GameObject dressing = new GameObject("WarehouseSetDressing");
            Material shell = MaterialOf(new Color(0.025f, 0.065f, 0.085f), false);
            Material accent = MaterialOf(new Color(0.08f, 0.9f, 1f), true);

            // Frame the live repository architecture like a production bay.
            // The imported SciFi Warehouse materials are still built-in-pipeline
            // shaders, so this capture scene uses URP-safe forms until that pack
            // gets a deliberate material conversion pass.
            for (int i = -3; i <= 3; i++)
            {
                float height = i == 0 ? 3.4f : 4.8f;
                BuildPad("ProductionBay_" + i,
                    new Vector3(i * 5f, height * 0.5f, 20f),
                    new Vector3(4.65f, height, 0.45f), shell);
                BuildPad("ProductionBayLight_" + i,
                    new Vector3(i * 5f, height - 0.22f, 19.74f),
                    new Vector3(4.2f, 0.08f, 0.04f), accent);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                for (int z = -8; z <= 12; z += 5)
                {
                    BuildPad("BayPylon_" + side + "_" + z,
                        new Vector3(side * 18f, 2.2f, z),
                        new Vector3(0.45f, 4.4f, 0.65f), shell);
                    BuildPad("BayPylonLight_" + side + "_" + z,
                        new Vector3(side * 17.74f, 2.2f, z),
                        new Vector3(0.035f, 3.7f, 0.12f), accent);
                }
            }

            BuildProcessMarker(dressing.transform, "01  LINK REPOSITORY", new Vector3(-6.2f, 0.08f, -11.2f));
            BuildProcessMarker(dressing.transform, "02  DISPATCH AGENT", new Vector3(6.2f, 0.08f, -11.2f));
            BuildProcessMarker(dressing.transform, "03  WATCH THE DIFF MOVE", new Vector3(0f, 0.08f, -7.8f));
        }

        private static void BuildLighting()
        {
            GameObject lightObject = new GameObject("Directional Light");
            Light light = lightObject.AddComponent<Light>();
            light.type = LightType.Directional;
            light.color = new Color(1f, 0.96f, 0.9f);
            light.intensity = 0.92f;
            light.shadows = LightShadows.Soft;
            lightObject.transform.rotation = Quaternion.Euler(52f, -38f, 0f);
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.10f, 0.19f, 0.25f);
            RenderSettings.ambientEquatorColor = new Color(0.07f, 0.13f, 0.17f);
            RenderSettings.ambientGroundColor = new Color(0.025f, 0.045f, 0.055f);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogColor = new Color(0.025f, 0.065f, 0.085f);
            RenderSettings.fogStartDistance = 28f;
            RenderSettings.fogEndDistance = 72f;
        }

        private static void BuildPlayerAndCamera()
        {
            GameObject playerPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(PlayerPrefabPath);
            GameObject player = playerPrefab != null
                ? (GameObject)PrefabUtility.InstantiatePrefab(playerPrefab)
                : GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "PrototypePlayer";
            player.transform.position = new Vector3(0f, 1f, -16f);

            GameObject cameraObject = new GameObject("Main Camera");
            cameraObject.tag = "MainCamera";
            Camera camera = cameraObject.AddComponent<Camera>();
            camera.fieldOfView = 57f;
            camera.nearClipPlane = 0.08f;
            camera.farClipPlane = 140f;
            camera.clearFlags = CameraClearFlags.SolidColor;
            camera.backgroundColor = new Color(0.018f, 0.045f, 0.065f);
            cameraObject.AddComponent<AudioListener>();
            ThirdPersonCamera follow = cameraObject.AddComponent<ThirdPersonCamera>();
            follow.SetTarget(player.transform, new Vector3(0f, 1.35f, 0f), 5.8f);
            follow.SetInitialOrbit(0f, 16f);
        }

        private static void BuildRepositoryTerminal()
        {
            GameObject terminal = new GameObject("RepositoryAgentTerminal");
            terminal.transform.position = new Vector3(0f, 0f, -13.3f);
            terminal.AddComponent<VacantLotInteractable>();
            terminal.AddComponent<ProjectWorkspaceScreen>();

            Material shell = MaterialOf(new Color(0.035f, 0.09f, 0.13f), false);
            Material accent = MaterialOf(new Color(0.08f, 0.9f, 1f), true);
            Material screen = MaterialOf(new Color(0.02f, 0.32f, 0.42f), true);
            BuildTerminalPart(terminal.transform, "Plinth", new Vector3(0f, 0.2f, 0f),
                new Vector3(2.8f, 0.4f, 1.5f), shell, true);
            BuildTerminalPart(terminal.transform, "Console", new Vector3(0f, 1.25f, 0.1f),
                new Vector3(2.4f, 1.75f, 0.65f), shell, true);
            BuildTerminalPart(terminal.transform, "Display", new Vector3(0f, 1.42f, -0.245f),
                new Vector3(1.9f, 1.05f, 0.05f), screen, false);
            BuildTerminalPart(terminal.transform, "StatusStrip", new Vector3(0f, 2.24f, 0.03f),
                new Vector3(2.5f, 0.08f, 0.72f), accent, false);

            GameObject label = new GameObject("TerminalLabel");
            label.transform.SetParent(terminal.transform, false);
            label.transform.localPosition = new Vector3(0f, 2.65f, 0f);
            label.transform.localRotation = Quaternion.identity;
            TextMesh text = label.AddComponent<TextMesh>();
            text.text = "REPOSITORY + AGENT TERMINAL\nLINK  •  DISPATCH  •  REVIEW";
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 54;
            text.characterSize = 0.055f;
            text.fontStyle = FontStyle.Bold;
            text.color = new Color(0.82f, 0.96f, 1f);
        }

        private static void BuildTerminalPart(
            Transform parent,
            string name,
            Vector3 localPosition,
            Vector3 localScale,
            Material material,
            bool keepCollider)
        {
            GameObject part = GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name = name;
            part.transform.SetParent(parent, false);
            part.transform.localPosition = localPosition;
            part.transform.localScale = localScale;
            part.GetComponent<Renderer>().sharedMaterial = material;
            if (!keepCollider)
            {
                Object.DestroyImmediate(part.GetComponent<Collider>());
            }
        }

        private static void BuildProcessMarker(Transform parent, string copy, Vector3 position)
        {
            Material plate = MaterialOf(new Color(0.025f, 0.08f, 0.11f), false);
            Material accent = MaterialOf(new Color(0.08f, 0.9f, 1f), true);
            GameObject root = new GameObject(copy.Replace(' ', '_'));
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            BuildTerminalPart(root.transform, "MarkerPlate", Vector3.zero,
                new Vector3(4.5f, 0.12f, 1.1f), plate, false);
            BuildTerminalPart(root.transform, "MarkerAccent", new Vector3(0f, 0.07f, -0.48f),
                new Vector3(4.35f, 0.035f, 0.08f), accent, false);
            GameObject label = new GameObject("Label");
            label.transform.SetParent(root.transform, false);
            label.transform.localPosition = new Vector3(0f, 0.09f, 0f);
            label.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            TextMesh text = label.AddComponent<TextMesh>();
            text.text = copy;
            text.anchor = TextAnchor.MiddleCenter;
            text.alignment = TextAlignment.Center;
            text.fontSize = 44;
            text.characterSize = 0.045f;
            text.fontStyle = FontStyle.Bold;
            text.color = new Color(0.8f, 0.96f, 1f);
        }

        private static void EnsureInBuildSettings()
        {
            EditorBuildSettingsScene[] current = EditorBuildSettings.scenes;
            foreach (EditorBuildSettingsScene scene in current)
            {
                if (scene.path == ScenePath)
                {
                    return;
                }
            }
            EditorBuildSettingsScene[] updated = new EditorBuildSettingsScene[current.Length + 1];
            current.CopyTo(updated, 0);
            updated[current.Length] = new EditorBuildSettingsScene(ScenePath, true);
            EditorBuildSettings.scenes = updated;
        }

        private static void BuildPad(string name, Vector3 position, Vector3 scale, Material material)
        {
            GameObject pad = GameObject.CreatePrimitive(PrimitiveType.Cube);
            pad.name = name;
            pad.transform.position = position;
            pad.transform.localScale = scale;
            pad.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(pad.GetComponent<Collider>());
        }

        private static Material MaterialOf(Color color, bool unlit)
        {
            Shader shader = Shader.Find(unlit
                ? "Universal Render Pipeline/Unlit"
                : "Universal Render Pipeline/Lit");
            shader ??= Shader.Find(unlit ? "Unlit/Color" : "Standard");
            Material material = new Material(shader) { color = color };
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            return material;
        }
    }
}
