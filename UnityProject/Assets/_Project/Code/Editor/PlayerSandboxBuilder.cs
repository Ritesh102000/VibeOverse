using System.Collections.Generic;
using System.Linq;
using ObliteratusAI.CameraSystem;
using ObliteratusAI.City;
using ObliteratusAI.Debugging;
using ObliteratusAI.Interactions;
using ObliteratusAI.Pedestrians;
using ObliteratusAI.Player;
using ObliteratusAI.Traffic;
using ObliteratusAI.Vehicles;
using ObliteratusAI.World;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace ObliteratusAI.EditorTools
{
    public static class PlayerSandboxBuilder
    {
        private const float GarageFloorSurfaceY = 0.05f;
        private const float ParkedVehicleClearance = 0.002f;
        private const string VehiclePhysicsMaterialPath =
            "Assets/_Project/Art/Physics/PM_ArcadeVehicle.asset";
        private const string ScenePath = "Assets/_Project/Scenes/Test/PlayerSandbox.unity";
        private const string PlayerPrefabPath = "Assets/_Project/Prefabs/Characters/PrototypePlayer.prefab";
        // Exclusive player skin: Suit_Male is reserved for the player and is
        // deliberately absent from the pedestrian variant roster.
        private const string PlayerCharacterModelPath =
            "Assets/ThirdParty/Quaternius/UltimateAnimatedCharacters/Models/Suit_Male.gltf";
        private const string PlayerCharacterControllerPath =
            "Assets/_Project/Art/Characters/Player_SuitMale.controller";
        private const string CharacterModelPath = "Assets/ThirdParty/Khronos/CesiumMan/human-casual.glb";
        private const string CharacterControllerPath = "Assets/_Project/Art/Characters/CesiumMan.controller";
        private const string VehicleDefinitionPath = "Assets/_Project/Data/Vehicles/PrototypeSedan.asset";
        private const string VehicleVisualPrefabPath = "Assets/_Project/Prefabs/Vehicles/PrototypeSedanVisual.prefab";
        private const string VehiclePrefabPath = "Assets/_Project/Prefabs/Vehicles/PrototypeSedan.prefab";
        private const string MaterialFolder = "Assets/_Project/Art/Materials";
        private const string ReflectionProbePath =
            "Assets/_Project/Scenes/Lighting/DowntownReflectionProbe.exr";

        /// <summary>
        /// Everything that differs between the sandbox variants. The
        /// stylized city scene supplies its own scene path, art catalog,
        /// traffic fleet, player car, and per-scene asset paths so the two
        /// scenes never overwrite each other's baked assets.
        /// </summary>
        internal struct SandboxOptions
        {
            public string ScenePath;
            public ObliteratusAI.City.CityVisualSet CityVisuals;
            public TrafficAssetBuilder.Result? TrafficAssets;
            public GameObject PlayerCarVisual;
            public bool Stylized;
            public string VehicleDefinitionPath;
            public string VehicleVisualPrefabPath;
            public string VehiclePrefabPath;
            public string ReflectionProbePath;
            public string PostProfilePath;
            public string PlayerPrefabPath;
            public string PlayerCharacterControllerPath;
            public GameObject PlayerCharacterVisualPrefab;
            public string[] PlayerAnimationSourcePaths;
            public PedestrianDefinition PedestrianDefinition;
            public bool StylizedCharacters;
        }

        private static SandboxOptions DefaultOptions()
        {
            return new SandboxOptions
            {
                ScenePath = ScenePath,
                CityVisuals = null,
                TrafficAssets = null,
                PlayerCarVisual = null,
                Stylized = false,
                VehicleDefinitionPath = VehicleDefinitionPath,
                VehicleVisualPrefabPath = VehicleVisualPrefabPath,
                VehiclePrefabPath = VehiclePrefabPath,
                ReflectionProbePath = ReflectionProbePath,
                PostProfilePath = null,
                PlayerPrefabPath = PlayerPrefabPath,
                PlayerCharacterControllerPath = PlayerCharacterControllerPath,
                PlayerCharacterVisualPrefab = null,
                PlayerAnimationSourcePaths = new[] { PlayerCharacterModelPath },
                PedestrianDefinition = null,
                StylizedCharacters = false
            };
        }

        [MenuItem("OBLITERATUS AI/Build Player Sandbox")]
        public static void Build()
        {
            BuildSandbox(DefaultOptions());
        }

        internal static void BuildSandbox(SandboxOptions options)
        {
            ProjectLayerBootstrap.EnsureLayers();
            Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            Material playerMaterial = GetOrCreateMaterial("M_PrototypePlayer", new Color(0.96f, 0.72f, 0.16f));
            Material vehicleBody = GetOrCreateMaterial("M_VehicleBody", new Color(0.04f, 0.72f, 0.66f));
            Material vehicleTrim = GetOrCreateMaterial("M_VehicleTrim", new Color(0.025f, 0.035f, 0.045f));

            ReflectionProbe reflectionProbe = CreateLighting(options.Stylized);
            CreateWind();
            GameObject playerVehicleVisual = LegacyCityPortBuilder.Build(
                options.CityVisuals,
                options.TrafficAssets,
                options.PlayerCarVisual,
                options.Stylized);
            GameObject player = CreatePlayer(
                playerMaterial,
                options.PlayerCharacterControllerPath,
                options.StylizedCharacters,
                options.PlayerCharacterVisualPrefab,
                options.PlayerAnimationSourcePaths);
            CreateCamera(player.transform, options.Stylized);
            CreateGarage(options.Stylized);
            CreateVehicle(
                vehicleBody,
                vehicleTrim,
                playerVehicleVisual,
                options.VehicleDefinitionPath,
                options.VehicleVisualPrefabPath,
                options.VehiclePrefabPath);
            CreateCityLifeSystems(options.TrafficAssets, options.PedestrianDefinition);
            if (options.Stylized)
            {
                CreatePostProcessingVolume(options.PostProfilePath);
            }

            PrefabUtility.SaveAsPrefabAssetAndConnect(
                player, options.PlayerPrefabPath, InteractionMode.AutomatedAction);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, options.ScenePath);
            BakeReflectionProbe(reflectionProbe, options.ReflectionProbePath);
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, options.ScenePath);
            AddSceneToBuildSettings(options.ScenePath);
            AssetDatabase.SaveAssets();

            Selection.activeGameObject = player;
            SceneView.lastActiveSceneView?.FrameSelected();
            Debug.Log($"Player sandbox created at {options.ScenePath}");
        }

        private static ReflectionProbe CreateLighting(bool stylized)
        {
            GameObject lightObject = new GameObject("Sun");
            Light sun = lightObject.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = stylized
                ? new Color(1f, 0.955f, 0.88f)
                : new Color(0.95f, 0.97f, 1f);
            sun.intensity = stylized ? 1.34f : 1.6f;
            sun.shadows = LightShadows.Soft;
            sun.shadowStrength = stylized ? 0.68f : 1f;
            lightObject.transform.rotation = Quaternion.Euler(50f, -35f, 0f);

            // Stand-in for the legacy player-following sun rig: a directional
            // light with enough shadow range to cover the downtown view.
            if (GraphicsSettings.currentRenderPipeline
                is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urpAsset
                && urpAsset.shadowDistance < 150f)
            {
                urpAsset.shadowDistance = 150f;
                EditorUtility.SetDirty(urpAsset);
            }

            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.18f, 0.3f, 0.42f);
            RenderSettings.ambientEquatorColor = new Color(0.2f, 0.16f, 0.24f);
            RenderSettings.ambientGroundColor = new Color(0.055f, 0.06f, 0.075f);
            RenderSettings.fog = true;
            RenderSettings.fogColor = new Color(0.16f, 0.24f, 0.3f);
            RenderSettings.fogMode = FogMode.Linear;
            RenderSettings.fogStartDistance = 35f;
            RenderSettings.fogEndDistance = 95f;

            GameObject probeObject = new GameObject("DowntownReflectionProbe");
            ReflectionProbe probe = probeObject.AddComponent<ReflectionProbe>();
            probe.mode = ReflectionProbeMode.Baked;
            probe.refreshMode = ReflectionProbeRefreshMode.ViaScripting;
            probe.resolution = 128;
            probe.hdr = true;
            probe.intensity = stylized ? 1.25f : 0.75f;
            probe.boxProjection = true;
            probe.size = new Vector3(340f, 90f, 340f);
            probe.center = new Vector3(0f, 28f, 0f);
            probe.blendDistance = 24f;
            probe.nearClipPlane = 0.3f;
            probe.farClipPlane = 650f;
            probe.clearFlags = ReflectionProbeClearFlags.Skybox;
            return probe;
        }

        private static void BakeReflectionProbe(ReflectionProbe probe, string probePath)
        {
            EditorBuildUtility.EnsureFolder("Assets/_Project/Scenes/Lighting");
            if (AssetDatabase.LoadAssetAtPath<Texture>(probePath) != null)
            {
                AssetDatabase.DeleteAsset(probePath);
            }

            if (!Lightmapping.BakeReflectionProbe(probe, probePath))
            {
                Debug.LogWarning(
                    $"Downtown reflection probe could not be baked to {probePath}.",
                    probe);
                return;
            }

            AssetDatabase.ImportAsset(probePath, ImportAssetOptions.ForceUpdate);
            Texture bakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(probePath);
            probe.mode = ReflectionProbeMode.Custom;
            probe.customBakedTexture = bakedTexture;
            EditorUtility.SetDirty(probe);
        }

        private static void CreateWind()
        {
            GameObject windObject = new GameObject("WorldWind", typeof(WindZone));
            windObject.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
            windObject.AddComponent<TreeWindController>().Configure(
                main: 0.32f,
                turbulence: 0.16f,
                pulseMagnitude: 0.22f,
                pulseFrequency: 0.11f);
        }

        private static GameObject CreatePlayer(
            Material material,
            string controllerPath,
            bool stylizedCharacters,
            GameObject preferredVisualPrefab,
            string[] animationSourcePaths)
        {
            GameObject player = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            player.name = "PrototypePlayer";
            // Start on the inner east sidewalk, facing the active district.
            // The home garage stays directly across the ring road.
            player.transform.SetPositionAndRotation(
                new Vector3(CityLayout.OuterStreet - 8f, 1.15f, 22f),
                Quaternion.Euler(0f, -90f, 0f));
            Object.DestroyImmediate(player.GetComponent<CapsuleCollider>());
            player.GetComponent<Renderer>().sharedMaterial = material;

            CharacterController controller = player.AddComponent<CharacterController>();
            controller.center = Vector3.zero;
            controller.height = 2f;
            controller.radius = 0.45f;
            controller.stepOffset = 0.3f;
            controller.slopeLimit = 50f;
            player.AddComponent<PlayerMotor>();
            player.AddComponent<PlayerInteractor>();
            AttachCharacterVisual(
                player,
                material,
                controllerPath,
                stylizedCharacters,
                preferredVisualPrefab,
                animationSourcePaths);
            return player;
        }

        private static void AttachCharacterVisual(
            GameObject player,
            Material fallbackMaterial,
            string controllerPath,
            bool stylizedCharacters,
            GameObject preferredVisualPrefab,
            string[] animationSourcePaths)
        {
            Renderer capsuleRenderer = player.GetComponent<Renderer>();
            string modelPath = PlayerCharacterModelPath;
            GameObject modelAsset = preferredVisualPrefab != null
                ? preferredVisualPrefab
                : AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            if (modelAsset == null)
            {
                modelPath = CharacterModelPath;
                modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
            }
            if (modelAsset == null)
            {
                capsuleRenderer.sharedMaterial = fallbackMaterial;
                Debug.LogWarning($"Character model is not imported yet; using capsule visual: {modelPath}");
                return;
            }

            GameObject visual = PrefabUtility.InstantiatePrefab(modelAsset, player.transform) as GameObject;
            if (visual == null)
            {
                capsuleRenderer.sharedMaterial = fallbackMaterial;
                Debug.LogWarning("Character model could not be instantiated; using capsule visual.");
                return;
            }

            visual.name = "CharacterVisual";
            visual.transform.SetLocalPositionAndRotation(Vector3.zero, Quaternion.identity);
            visual.transform.localScale = Vector3.one;

            Renderer[] renderers = visual.GetComponentsInChildren<Renderer>();
            if (!TryGetCombinedBounds(renderers, out Bounds bounds) || bounds.size.y <= 0.001f)
            {
                Object.DestroyImmediate(visual);
                capsuleRenderer.sharedMaterial = fallbackMaterial;
                Debug.LogWarning("Character model has no usable renderer bounds; using capsule visual.");
                return;
            }

            const float targetHeight = 1.8f;
            float uniformScale = targetHeight / bounds.size.y;
            visual.transform.localScale = Vector3.one * uniformScale;

            if (TryGetCombinedBounds(renderers, out bounds))
            {
                float capsuleFeetY = player.transform.position.y - 1f;
                visual.transform.position += Vector3.up * (capsuleFeetY - bounds.min.y);
            }

            if (stylizedCharacters)
            {
                StylizedCharacterMaterialBuilder.Apply(visual, "Player_SuitMale");
            }

            capsuleRenderer.enabled = false;
            ConfigureCharacterAnimation(
                player, visual, modelPath, controllerPath, animationSourcePaths);
        }

        private static void ConfigureCharacterAnimation(
            GameObject player,
            GameObject visual,
            string modelPath,
            string controllerPath,
            string[] animationSourcePaths)
        {
            Animator animator = visual.GetComponentInChildren<Animator>(true);
            if (animator == null)
            {
                Debug.LogWarning("Character rig was not imported; movement animation is disabled.");
                return;
            }

            AnimatorController controller;
            if (animationSourcePaths != null && animationSourcePaths.Length > 0)
            {
                // Quaternius characters use their embedded clip set; modular
                // Humanoid visuals can instead use a dedicated retarget source.
                controller = CharacterAnimationBuilder.EnsureController(
                    string.IsNullOrEmpty(controllerPath)
                        ? PlayerCharacterControllerPath
                        : controllerPath,
                    animationSourcePaths);
            }
            else
            {
                // Legacy CesiumMan fallback: single looping walk clip.
                AnimationClip animationClip = AssetDatabase.LoadAllAssetsAtPath(modelPath)
                    .OfType<AnimationClip>()
                    .FirstOrDefault(clip => !clip.name.StartsWith("__preview__"));
                if (animationClip == null)
                {
                    Debug.LogWarning("Character animation clip was not imported; movement animation is disabled.");
                    return;
                }
                controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(CharacterControllerPath);
                if (controller == null)
                {
                    controller = AnimatorController.CreateAnimatorControllerAtPathWithClip(
                        CharacterControllerPath,
                        animationClip);
                }
            }

            if (controller == null)
            {
                Debug.LogWarning("No animator controller could be built; movement animation is disabled.");
                return;
            }

            animator.runtimeAnimatorController = controller;
            animator.applyRootMotion = false;
            player.AddComponent<PlayerAnimationDriver>().Configure(animator);
            Debug.Log($"Character animation configured from '{modelPath}'.");
        }

        private static bool TryGetCombinedBounds(Renderer[] renderers, out Bounds bounds)
        {
            bounds = default;
            bool hasBounds = false;
            foreach (Renderer renderer in renderers)
            {
                if (!renderer.enabled)
                {
                    continue;
                }

                if (!hasBounds)
                {
                    bounds = renderer.bounds;
                    hasBounds = true;
                }
                else
                {
                    bounds.Encapsulate(renderer.bounds);
                }
            }

            return hasBounds;
        }

        private static void CreateCamera(Transform target, bool stylized)
        {
            GameObject cameraObject = new GameObject("GameplayCamera", typeof(UnityEngine.Camera), typeof(AudioListener));
            cameraObject.tag = "MainCamera";
            UnityEngine.Camera gameCamera = cameraObject.GetComponent<UnityEngine.Camera>();
            gameCamera.fieldOfView = stylized ? 58f : 65f;
            gameCamera.nearClipPlane = 0.1f;
            gameCamera.farClipPlane = 500f;
            if (stylized)
            {
                UniversalAdditionalCameraData cameraData =
                    gameCamera.GetUniversalAdditionalCameraData();
                cameraData.renderPostProcessing = true;
                cameraData.antialiasing = AntialiasingMode.FastApproximateAntialiasing;
            }
            ThirdPersonCamera followCamera = cameraObject.AddComponent<ThirdPersonCamera>();
            followCamera.SetTarget(target);
            if (stylized)
            {
                followCamera.SetInitialOrbit(-90f, 12f);
            }
        }

        /// <summary>
        /// Global URP volume for the stylized scene: ACES tonemapping,
        /// restrained bloom, and a saturation push — the approved "soft
        /// gradient, saturated toy-city" grade without ink outlines.
        /// </summary>
        private static void CreatePostProcessingVolume(string profilePath)
        {
            EditorBuildUtility.EnsureFolder("Assets/_Project/Scenes/Lighting");
            VolumeProfile profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>(profilePath);
            if (profile == null)
            {
                profile = ScriptableObject.CreateInstance<VolumeProfile>();
                AssetDatabase.CreateAsset(profile, profilePath);
            }

            Tonemapping tonemapping = EnsureOverride<Tonemapping>(profile);
            tonemapping.mode.Override(TonemappingMode.ACES);

            Bloom bloom = EnsureOverride<Bloom>(profile);
            bloom.intensity.Override(0.19f);
            bloom.threshold.Override(1.22f);
            bloom.scatter.Override(0.48f);

            ColorAdjustments colorAdjustments = EnsureOverride<ColorAdjustments>(profile);
            colorAdjustments.saturation.Override(16f);
            colorAdjustments.contrast.Override(-3f);
            colorAdjustments.postExposure.Override(0.20f);

            WhiteBalance whiteBalance = EnsureOverride<WhiteBalance>(profile);
            whiteBalance.temperature.Override(3f);
            whiteBalance.tint.Override(0f);

            Vignette vignette = EnsureOverride<Vignette>(profile);
            vignette.intensity.Override(0.045f);
            vignette.smoothness.Override(0.28f);

            EditorUtility.SetDirty(profile);

            GameObject volumeObject = new GameObject("StylizedPostVolume");
            Volume volume = volumeObject.AddComponent<Volume>();
            volume.isGlobal = true;
            volume.sharedProfile = profile;
        }

        private static T EnsureOverride<T>(VolumeProfile profile) where T : VolumeComponent
        {
            if (profile.TryGet(out T component))
            {
                component.active = true;
                return component;
            }

            component = profile.Add<T>(true);
            if (EditorUtility.IsPersistent(profile))
            {
                AssetDatabase.AddObjectToAsset(component, profile);
            }
            return component;
        }

        /// <summary>
        /// Home garage for the player's car at the east ring road, opening
        /// west onto the street. The driveway pad bridges the curb so the car
        /// rolls out smoothly, and VehicleGarageReturn teleports the car back
        /// to this slot when abandoned.
        /// </summary>
        private static void CreateGarage(bool stylized)
        {
            Material wall = GetOrCreateMaterial(
                stylized ? "M_StylizedGarageWall" : "M_GarageWall",
                stylized ? new Color(0.70f, 0.82f, 0.82f) : new Color(0.62f, 0.60f, 0.56f));
            Material floor = GetOrCreateMaterial(
                stylized ? "M_StylizedGarageFloor" : "M_GarageFloor",
                stylized ? new Color(0.20f, 0.28f, 0.32f) : new Color(0.30f, 0.31f, 0.33f));
            Material roof = GetOrCreateMaterial(
                stylized ? "M_StylizedGarageRoof" : "M_GarageRoof",
                stylized ? new Color(0.055f, 0.22f, 0.30f) : new Color(0.22f, 0.22f, 0.24f));

            GameObject garage = new GameObject("Garage");
            CreatePrimitive("DrivewayPad", PrimitiveType.Cube,
                EastGaragePosition(8.7f, -0.03f, 14f), new Vector3(11f, 0.16f, 8f), floor, garage.transform);
            CreatePrimitive("BackWall", PrimitiveType.Cube,
                EastGaragePosition(13.9f, 1.6f, 14f), new Vector3(0.3f, 3.2f, 6.4f), wall, garage.transform);
            CreatePrimitive("SideWallNorth", PrimitiveType.Cube,
                EastGaragePosition(10.2f, 1.6f, 17.05f), new Vector3(7.4f, 3.2f, 0.3f), wall, garage.transform);
            CreatePrimitive("SideWallSouth", PrimitiveType.Cube,
                EastGaragePosition(10.2f, 1.6f, 10.95f), new Vector3(7.4f, 3.2f, 0.3f), wall, garage.transform);
            CreatePrimitive("DoorHeader", PrimitiveType.Cube,
                EastGaragePosition(6.6f, 2.85f, 14f), new Vector3(0.3f, 0.9f, 6.4f), wall, garage.transform);
            CreatePrimitive("Roof", PrimitiveType.Cube,
                EastGaragePosition(10.2f, 3.35f, 14f), new Vector3(7.8f, 0.3f, 7.0f), roof, garage.transform);

            if (stylized)
            {
                Material coral = GetOrCreateMaterial(
                    "M_StylizedGarageCoral", new Color(0.94f, 0.31f, 0.36f));
                Material yellow = GetOrCreateMaterial(
                    "M_StylizedGarageYellow", new Color(0.98f, 0.72f, 0.18f));
                CreatePrimitive("FrontFascia", PrimitiveType.Cube,
                    EastGaragePosition(6.38f, 3.12f, 14f), new Vector3(0.16f, 0.35f, 6.55f), coral, garage.transform);
                CreatePrimitive("NorthTrim", PrimitiveType.Cube,
                    EastGaragePosition(10.2f, 2.15f, 17.23f), new Vector3(7.6f, 0.22f, 0.12f), yellow, garage.transform);
                CreatePrimitive("SouthTrim", PrimitiveType.Cube,
                    EastGaragePosition(10.2f, 2.15f, 10.77f), new Vector3(7.6f, 0.22f, 0.12f), yellow, garage.transform);
            }
        }

        private static Vector3 EastGaragePosition(float roadOffset, float y, float z)
        {
            return new Vector3(CityLayout.OuterStreet + roadOffset, y, z);
        }

        private static void CreateVehicle(
            Material bodyMaterial,
            Material trimMaterial,
            GameObject preferredVisualPrefab,
            string definitionPath,
            string visualPrefabPath,
            string vehiclePrefabPath)
        {
            GameObject visualPrefab = preferredVisualPrefab;
            if (visualPrefab == null)
            {
                GameObject visualRoot = new GameObject("PrototypeSedanVisual");
                CreateVisualPrimitive("Body", PrimitiveType.Cube, new Vector3(0f, 0.15f, 0f),
                    new Vector3(1.9f, 0.65f, 4.1f), bodyMaterial, visualRoot.transform);
                CreateVisualPrimitive("Cabin", PrimitiveType.Cube, new Vector3(0f, 0.72f, -0.2f),
                    new Vector3(1.55f, 0.65f, 1.9f), trimMaterial, visualRoot.transform);

                Vector3[] wheelPositions =
                {
                    new Vector3(-1f, -0.18f, 1.25f),
                    new Vector3(1f, -0.18f, 1.25f),
                    new Vector3(-1f, -0.18f, -1.25f),
                    new Vector3(1f, -0.18f, -1.25f)
                };
                for (int i = 0; i < wheelPositions.Length; i++)
                {
                    GameObject wheel = CreateVisualPrimitive($"Wheel_{i + 1}", PrimitiveType.Cylinder,
                        wheelPositions[i], new Vector3(0.42f, 0.16f, 0.42f), trimMaterial, visualRoot.transform);
                    wheel.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                }

                visualPrefab = PrefabUtility.SaveAsPrefabAsset(visualRoot, visualPrefabPath);
                Object.DestroyImmediate(visualRoot);
            }

            VehicleDefinition definition = AssetDatabase.LoadAssetAtPath<VehicleDefinition>(definitionPath);
            if (definition == null)
            {
                definition = ScriptableObject.CreateInstance<VehicleDefinition>();
                AssetDatabase.CreateAsset(definition, definitionPath);
            }

            definition.ConfigurePrototype(visualPrefab);
            EditorUtility.SetDirty(definition);

            Vector3 garagePosition = new Vector3(
                CityLayout.OuterStreet + 10.4f,
                GarageFloorSurfaceY + ParkedVehicleClearance,
                14f);
            GameObject vehicle = new GameObject("PrototypeSedan");
            GameObject vehicleVisual = PrefabUtility.InstantiatePrefab(
                visualPrefab, vehicle.transform) as GameObject;

            Bounds visualBounds = new Bounds(Vector3.up * 0.75f, new Vector3(1.95f, 1.4f, 4.15f));
            if (vehicleVisual != null
                && !EditorBuildUtility.TryGetCombinedBounds(vehicleVisual, out visualBounds))
            {
                visualBounds = new Bounds(
                    Vector3.up * 0.75f,
                    new Vector3(1.95f, 1.4f, 4.15f));
            }

            Rigidbody vehicleBody = vehicle.AddComponent<Rigidbody>();
            vehicleBody.mass = definition.Mass;
            PrometeoWheelVehiclePhysics wheelPhysics = CreateWheelPhysics(
                vehicle,
                vehicleVisual);
            BoxCollider vehicleCollider = vehicle.AddComponent<BoxCollider>();
            Vector3 vehicleColliderSize;
            if (wheelPhysics != null)
            {
                vehicleColliderSize = new Vector3(
                    Mathf.Max(1.2f, visualBounds.size.x * 0.84f),
                    Mathf.Clamp(visualBounds.size.y * 0.58f, 0.62f, 0.9f),
                    Mathf.Max(2.4f, visualBounds.size.z * 0.8f));
                vehicleCollider.center = new Vector3(
                    visualBounds.center.x,
                    0.26f + vehicleColliderSize.y * 0.5f,
                    visualBounds.center.z);
            }
            else
            {
                vehicleColliderSize = new Vector3(
                    Mathf.Max(1.2f, visualBounds.size.x),
                    1.25f,
                    Mathf.Max(2.4f, visualBounds.size.z + 0.1f));
                // Legacy visuals use the box itself as the road contact.
                vehicleCollider.center = new Vector3(
                    visualBounds.center.x,
                    vehicleColliderSize.y * 0.5f,
                    visualBounds.center.z);
            }
            vehicleCollider.size = vehicleColliderSize;
            vehicleCollider.sharedMaterial = GetOrCreateVehiclePhysicsMaterial();

            vehicleBody.linearDamping = wheelPhysics != null ? 0.05f : 0.35f;
            vehicleBody.angularDamping = wheelPhysics != null ? 1.4f : 3f;
            vehicleBody.interpolation = RigidbodyInterpolation.Interpolate;
            vehicleBody.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
            vehicleBody.constraints = wheelPhysics != null
                ? RigidbodyConstraints.None
                : RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;

            ArcadeVehicleController controller = vehicle.AddComponent<ArcadeVehicleController>();
            controller.Configure(definition, wheelPhysics);
            vehicle.AddComponent<VehicleSeat>().Configure(controller);
            vehicle.AddComponent<VehicleGarageReturn>()
                .Configure(garagePosition, -90f);
            vehicle.AddComponent<VehicleWheelAnimator>().Configure(
                controller,
                vehicleVisual != null ? vehicleVisual.transform : null,
                wheelPhysics != null ? wheelPhysics.WheelColliders : null);

            // Parked inside the home garage, nose facing the west opening.
            vehicle.transform.SetPositionAndRotation(
                garagePosition,
                Quaternion.Euler(0f, -90f, 0f));
            PrefabUtility.SaveAsPrefabAssetAndConnect(vehicle, vehiclePrefabPath, InteractionMode.AutomatedAction);
        }

        private static PrometeoWheelVehiclePhysics CreateWheelPhysics(
            GameObject vehicle,
            GameObject visual)
        {
            if (visual == null)
            {
                return null;
            }

            Transform frontLeftPivot = FindWheelPivot(visual.transform, "FrontLeftWheel");
            Transform frontRightPivot = FindWheelPivot(visual.transform, "FrontRightWheel");
            Transform rearLeftPivot = FindWheelPivot(visual.transform, "RearLeftWheel");
            Transform rearRightPivot = FindWheelPivot(visual.transform, "RearRightWheel");
            if (frontLeftPivot == null
                || frontRightPivot == null
                || rearLeftPivot == null
                || rearRightPivot == null)
            {
                return null;
            }

            Transform holder = new GameObject("PrometeoWheelColliders").transform;
            holder.SetParent(vehicle.transform, false);
            WheelCollider frontLeft = CreateWheelCollider(vehicle, holder, frontLeftPivot);
            WheelCollider frontRight = CreateWheelCollider(vehicle, holder, frontRightPivot);
            WheelCollider rearLeft = CreateWheelCollider(vehicle, holder, rearLeftPivot);
            WheelCollider rearRight = CreateWheelCollider(vehicle, holder, rearRightPivot);

            PrometeoWheelVehiclePhysics physics =
                vehicle.AddComponent<PrometeoWheelVehiclePhysics>();
            physics.Configure(frontLeft, frontRight, rearLeft, rearRight);
            return physics;
        }

        private static Transform FindWheelPivot(Transform root, string wheelName)
        {
            string expected = $"WheelPivot_{wheelName}";
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name == expected)
                {
                    return child;
                }
            }
            return null;
        }

        private static WheelCollider CreateWheelCollider(
            GameObject vehicle,
            Transform holder,
            Transform visualPivot)
        {
            GameObject wheelObject = new GameObject($"Physics_{visualPivot.name}");
            wheelObject.transform.SetParent(holder, false);
            wheelObject.transform.localPosition = vehicle.transform.InverseTransformPoint(
                visualPivot.position);

            WheelCollider wheel = wheelObject.AddComponent<WheelCollider>();
            float radius = 0.34f;
            if (EditorBuildUtility.TryGetCombinedBounds(visualPivot.gameObject, out Bounds bounds))
            {
                radius = Mathf.Clamp(Mathf.Max(bounds.extents.y, bounds.extents.z), 0.24f, 0.5f);
            }
            wheel.radius = radius;
            wheel.mass = 20f;
            wheel.wheelDampingRate = 0.32f;
            wheel.suspensionDistance = 0.18f;
            wheel.forceAppPointDistance = 0.12f;

            JointSpring spring = wheel.suspensionSpring;
            spring.spring = 35000f;
            spring.damper = 4500f;
            spring.targetPosition = 0.5f;
            wheel.suspensionSpring = spring;

            WheelFrictionCurve forward = wheel.forwardFriction;
            forward.stiffness = 1.45f;
            wheel.forwardFriction = forward;
            WheelFrictionCurve sideways = wheel.sidewaysFriction;
            sideways.stiffness = 1.65f;
            wheel.sidewaysFriction = sideways;
            return wheel;
        }

        private static PhysicsMaterial GetOrCreateVehiclePhysicsMaterial()
        {
            EditorBuildUtility.EnsureFolder("Assets/_Project/Art/Physics");
            PhysicsMaterial material = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(
                VehiclePhysicsMaterialPath);
            if (material == null)
            {
                material = new PhysicsMaterial("PM_ArcadeVehicle");
                AssetDatabase.CreateAsset(material, VehiclePhysicsMaterialPath);
            }

            // Longitudinal acceleration, braking, and lateral grip are all
            // explicit controller forces. Surface friction would duplicate
            // them and can pin a box chassis at low speed.
            material.dynamicFriction = 0f;
            material.staticFriction = 0f;
            material.bounciness = 0f;
            material.frictionCombine = PhysicsMaterialCombine.Minimum;
            material.bounceCombine = PhysicsMaterialCombine.Minimum;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void CreateCityLifeSystems(
            TrafficAssetBuilder.Result? preferredTraffic,
            PedestrianDefinition preferredPedestrians)
        {
            TrafficAssetBuilder.Result trafficAssets =
                preferredTraffic ?? TrafficAssetBuilder.EnsureAssets();
            TrafficSignalNetwork signals = Object.FindFirstObjectByType<TrafficSignalNetwork>();

            GameObject trafficObject = new GameObject("TrafficSystem");
            trafficObject.AddComponent<TrafficSystem>().Configure(
                signals,
                trafficAssets.Car2,
                trafficAssets.Car9,
                trafficAssets.Truck,
                trafficAssets.Pod);

            PedestrianDefinition pedestrianDefinition =
                preferredPedestrians != null
                    ? preferredPedestrians
                    : PedestrianAssetBuilder.EnsureAssets();
            GameObject pedestrianObject = new GameObject("PedestrianSystem");
            pedestrianObject.AddComponent<PedestrianSystem>().Configure(
                pedestrianDefinition,
                signals);

            GameObject developerTools = new GameObject("DeveloperTools");
            developerTools.AddComponent<DebugTools>();
            developerTools.AddComponent<PerformanceHud>();

            Material cloudMaterial = CloudTextureBaker.EnsureCloudMaterial();
            GameObject cloudObject = new GameObject("CloudLayer");
            cloudObject.AddComponent<ObliteratusAI.World.CloudLayer>().Configure(cloudMaterial);
        }

        private static GameObject CreateVisualPrimitive(
            string name,
            PrimitiveType type,
            Vector3 localPosition,
            Vector3 localScale,
            Material material,
            Transform parent)
        {
            GameObject visual = GameObject.CreatePrimitive(type);
            visual.name = name;
            visual.transform.SetParent(parent, false);
            visual.transform.localPosition = localPosition;
            visual.transform.localScale = localScale;
            visual.GetComponent<Renderer>().sharedMaterial = material;
            Object.DestroyImmediate(visual.GetComponent<Collider>());
            return visual;
        }

        private static GameObject CreatePrimitive(
            string name,
            PrimitiveType type,
            Vector3 position,
            Vector3 scale,
            Material material,
            Transform parent)
        {
            GameObject gameObject = GameObject.CreatePrimitive(type);
            gameObject.name = name;
            gameObject.transform.SetParent(parent);
            gameObject.transform.SetPositionAndRotation(position, Quaternion.identity);
            gameObject.transform.localScale = scale;
            gameObject.GetComponent<Renderer>().sharedMaterial = material;
            return gameObject;
        }

        private static Material GetOrCreateMaterial(string name, Color color)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            Material existing = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (existing != null)
            {
                return existing;
            }

            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Material material = new Material(shader)
            {
                name = name,
                color = color
            };
            AssetDatabase.CreateAsset(material, path);
            return material;
        }

        private static void AddSceneToBuildSettings(string scenePath)
        {
            List<EditorBuildSettingsScene> scenes = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
            if (scenes.Exists(scene => scene.path == scenePath))
            {
                return;
            }

            scenes.Add(new EditorBuildSettingsScene(scenePath, true));
            EditorBuildSettings.scenes = scenes.ToArray();
        }
    }
}
