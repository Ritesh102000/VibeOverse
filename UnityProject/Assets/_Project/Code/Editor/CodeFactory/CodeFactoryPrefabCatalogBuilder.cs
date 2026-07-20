using System;
using System.Collections.Generic;
using System.IO;
using ObliteratusAI.CodeFactory;
using UnityEditor;
using UnityEngine;

namespace ObliteratusAI.EditorTools
{
    public static class CodeFactoryPrefabCatalogBuilder
    {
        private const string CatalogPath = "Assets/_Project/Settings/CodeFactory/CodeFactoryPrefabCatalog.asset";
        private const string PrefabRoot = "Assets/_Project/Prefabs/CodeFactory/Buildings/Curated";
        private const string MaterialRoot = "Assets/_Project/Art/CodeFactory/Materials/Catalog";
        private const string MoltenRoot = "Assets/ThirdParty/Moltenbolt/MoltenMapsSciFi";
        private const string QuaterniusRoot = "Assets/ThirdParty/Quaternius/ModularSciFiMegaKitStandard";
        private const string BlenderKitRoot = "Assets/ThirdParty/BlenderKit/CodeFactoryInfrastructure";

        private enum Family
        {
            Molten,
            Quaternius,
            BlenderKit
        }

        private readonly struct Part
        {
            public readonly string AssetPath;
            public readonly Family Family;
            public readonly Vector3 FitSize;
            public readonly Vector3 Position;
            public readonly Vector3 Rotation;

            public Part(string assetPath, Family family, Vector3 fitSize, Vector3 position, Vector3 rotation = default)
            {
                AssetPath = assetPath;
                Family = family;
                FitSize = fitSize;
                Position = position;
                Rotation = rotation;
            }
        }

        private sealed class Materials
        {
            public Material Molten;
            public Material Quaternius;
            public Material Infrastructure;
            public Material Accent;
        }

        [MenuItem("OBLITERATUS AI/Code Factory/Build Curated Prefab Catalog")]
        public static void BuildCatalog()
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            EnsureDirectory(PrefabRoot);
            EnsureDirectory(MaterialRoot);
            EnsureDirectory(Path.GetDirectoryName(CatalogPath));

            ConfigureNormalMap(QuaterniusRoot + "/Textures/T_Trim_01_Normal.png");
            Materials materials = BuildMaterials();
            Dictionary<string, GameObject> prefabs = new Dictionary<string, GameObject>(StringComparer.Ordinal)
            {
                ["city_plate"] = BuildWrapper(
                    "CF_CityPlate", new Vector3(4.8f, 2.8f, 3.8f), 3.35f, materials,
                    new Part(M("Floor Metal Square"), Family.Molten, new Vector3(4.8f, 0.16f, 3.8f), Vector3.zero),
                    new Part(M("Command Console"), Family.Molten, new Vector3(3.7f, 2.5f, 2.8f), new Vector3(0f, 0.14f, 0f))),
                ["district_platform"] = BuildWrapper(
                    "CF_DistrictPlatform", new Vector3(4.4f, 2.9f, 3.6f), 3.45f, materials,
                    new Part(M("Floor Metal Square"), Family.Molten, new Vector3(4.4f, 0.16f, 3.6f), Vector3.zero),
                    new Part(M("Corridor Large"), Family.Molten, new Vector3(4f, 2.65f, 3.2f), new Vector3(0f, 0.14f, 0f))),
                ["gate_arch"] = BuildWrapper(
                    "CF_GateArch", new Vector3(3.8f, 4.2f, 1.4f), 4.8f, materials,
                    new Part(Q("Door_Frame_A"), Family.Quaternius, new Vector3(3.8f, 4.2f, 1.3f), Vector3.zero),
                    new Part(M("Wall Light White"), Family.Molten, new Vector3(1.2f, 0.35f, 0.35f), new Vector3(0f, 3.55f, -0.72f))),
                ["horizon_gate"] = BuildWrapper(
                    "CF_HorizonGate", new Vector3(4f, 4.4f, 1.4f), 4.9f, materials,
                    new Part(Q("Door_Frame_A"), Family.Quaternius, new Vector3(3.8f, 4.2f, 1.25f), Vector3.zero)),
                ["wall_door"] = BuildWrapper(
                    "CF_WallDoor", new Vector3(3.6f, 3.4f, 1.1f), 3.9f, materials,
                    new Part(M("Wall with Door Grey"), Family.Molten, new Vector3(3.4f, 3.25f, 1f), Vector3.zero),
                    new Part(Q("Door_Frame_A"), Family.Quaternius, new Vector3(2.7f, 3f, 0.65f), new Vector3(0f, 0.08f, -0.4f))),
                ["portal_ring"] = BuildWrapper(
                    "CF_PortalRing", new Vector3(4.4f, 4.5f, 1.5f), 5f, materials,
                    new Part(Q("Column_MetalSupport_Curve"), Family.Quaternius, new Vector3(2.2f, 4.2f, 1.2f), new Vector3(-1f, 0f, 0f)),
                    new Part(Q("Column_MetalSupport_Curve"), Family.Quaternius, new Vector3(2.2f, 4.2f, 1.2f), new Vector3(1f, 0f, 0f), new Vector3(0f, 180f, 0f))),
                ["machine"] = BuildWrapper(
                    "CF_Machine", new Vector3(3f, 3.4f, 2.6f), 3.9f, materials,
                    new Part(M("Generator"), Family.Molten, new Vector3(2.8f, 2.8f, 2.4f), Vector3.zero)),
                ["tank"] = BuildWrapper(
                    "CF_Tank", new Vector3(2.8f, 3.8f, 2.6f), 4.3f, materials,
                    new Part(M("Cryo Tube ON"), Family.Molten, new Vector3(2.5f, 3.5f, 2.3f), Vector3.zero)),
                ["scaffold"] = BuildWrapper(
                    "CF_Scaffold", new Vector3(4f, 3.8f, 4f), 4.3f, materials,
                    new Part(Q("Column_MetalSupport"), Family.Quaternius, new Vector3(0.5f, 3.2f, 0.5f), new Vector3(-1.45f, 0f, -1.2f)),
                    new Part(Q("Column_MetalSupport"), Family.Quaternius, new Vector3(0.5f, 3.2f, 0.5f), new Vector3(1.45f, 0f, -1.2f)),
                    new Part(Q("Column_MetalSupport"), Family.Quaternius, new Vector3(0.5f, 3.2f, 0.5f), new Vector3(-1.45f, 0f, 1.2f)),
                    new Part(Q("Column_MetalSupport"), Family.Quaternius, new Vector3(0.5f, 3.2f, 0.5f), new Vector3(1.45f, 0f, 1.2f)),
                    new Part(M("Catwalk"), Family.Molten, new Vector3(3f, 0.4f, 2.4f), new Vector3(0f, 1.55f, 0f))),
                ["depot"] = BuildWrapper(
                    "CF_Depot", new Vector3(5f, 3.5f, 4.2f), 4f, materials,
                    new Part(M("Corridor Large"), Family.Molten, new Vector3(4.8f, 3.2f, 4f), Vector3.zero),
                    new Part(Q("Prop_Crate3"), Family.Quaternius, new Vector3(1.1f, 1.1f, 1.1f), new Vector3(-1.5f, 0f, -1.65f))),
                ["terminal"] = BuildWrapper(
                    "CF_Terminal", new Vector3(2.2f, 2.4f, 1.8f), 2.9f, materials,
                    new Part(M("Command Console"), Family.Molten, new Vector3(2f, 2.2f, 1.6f), Vector3.zero),
                    new Part(M("Large Monitor White"), Family.Molten, new Vector3(1.3f, 0.8f, 0.3f), new Vector3(0f, 1.45f, -0.72f))),
                ["generic"] = BuildWrapper(
                    "CF_GenericStructure", new Vector3(3f, 3f, 3f), 3.5f, materials,
                    new Part(M("Generator"), Family.Molten, new Vector3(2.4f, 2.5f, 2.4f), Vector3.zero))
            };

            GameObject portPrefab = BuildWrapper(
                "CF_Port", new Vector3(1.4f, 1.9f, 1f), 2.35f, materials,
                new Part(B("ControlPanel_Device"), Family.BlenderKit, new Vector3(1.25f, 1.75f, 0.9f), Vector3.zero));

            CodeFactoryPrefabCatalog catalog = AssetDatabase.LoadAssetAtPath<CodeFactoryPrefabCatalog>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<CodeFactoryPrefabCatalog>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            catalog.SetContents(portPrefab, BuildEntries(prefabs));
            EditorUtility.SetDirty(catalog);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Selection.activeObject = catalog;
            Debug.Log($"CodeFactory curated catalog built: {catalog.Entries.Count} form mappings, " +
                      "Molten Maps primary, Quaternius structure, BlenderKit infrastructure.");
        }

        [MenuItem("OBLITERATUS AI/Code Factory/Validate Curated Prefab Catalog")]
        public static void ValidateCatalog()
        {
            CodeFactoryPrefabCatalog catalog = AssetDatabase.LoadAssetAtPath<CodeFactoryPrefabCatalog>(CatalogPath);
            if (catalog == null)
            {
                throw new InvalidOperationException("CodeFactory prefab catalog has not been built.");
            }

            string[] forms =
            {
                "city_plate", "district_platform", "gate_arch", "horizon_gate", "wall_door",
                "portal_ring", "guard_post", "glass_hall", "workshop", "filing_block", "tank",
                "substation", "gantry", "shed", "scaffold", "supply_depot", "work_cell",
                "terminal", "generic_structure", "utility_conduit"
            };
            foreach (string form in forms)
            {
                if (!catalog.TryResolve(form, false, out _))
                {
                    throw new InvalidOperationException("Missing CodeFactory prefab mapping for form: " + form);
                }
            }
            if (!catalog.TryResolve("terminal", true, out _))
            {
                throw new InvalidOperationException("Missing CodeFactory port prefab.");
            }
            Debug.Log($"CodeFactory curated catalog valid: {forms.Length} forms plus dedicated port prefab.");
        }

        private static List<CodeFactoryPrefabCatalog.Entry> BuildEntries(Dictionary<string, GameObject> prefabs)
        {
            return new List<CodeFactoryPrefabCatalog.Entry>
            {
                Entry("city_plate", prefabs["city_plate"], "Quaternius + Molten Maps"),
                Entry("district_platform", prefabs["district_platform"], "Quaternius + Molten Maps"),
                Entry("gate_arch", prefabs["gate_arch"], "Quaternius + Molten Maps"),
                Entry("horizon_gate", prefabs["horizon_gate"], "Quaternius + Molten Maps"),
                Entry("wall_door", prefabs["wall_door"], "Molten Maps + Quaternius"),
                Entry("portal_ring", prefabs["portal_ring"], "Quaternius + BlenderKit"),
                Entry("guard_post", prefabs["terminal"], "Molten Maps"),
                Entry("glass_hall", prefabs["depot"], "Molten Maps + BlenderKit"),
                Entry("workshop", prefabs["depot"], "Molten Maps + BlenderKit"),
                Entry("filing_block", prefabs["depot"], "Molten Maps + BlenderKit"),
                Entry("tank", prefabs["tank"], "Molten Maps + BlenderKit"),
                Entry("substation", prefabs["machine"], "Molten Maps + BlenderKit"),
                Entry("gantry", prefabs["scaffold"], "Quaternius + Molten Maps + BlenderKit"),
                Entry("shed", prefabs["depot"], "Molten Maps + BlenderKit"),
                Entry("scaffold", prefabs["scaffold"], "Quaternius + Molten Maps + BlenderKit"),
                Entry("supply_depot", prefabs["depot"], "Molten Maps + BlenderKit"),
                Entry("work_cell", prefabs["terminal"], "Molten Maps"),
                Entry("terminal", prefabs["terminal"], "Molten Maps"),
                Entry("generic_structure", prefabs["generic"], "Molten Maps + Quaternius"),
                Entry("utility_conduit", prefabs["machine"], "Molten Maps + BlenderKit")
            };
        }

        private static CodeFactoryPrefabCatalog.Entry Entry(string form, GameObject prefab, string family)
        {
            return new CodeFactoryPrefabCatalog.Entry(form, prefab, family);
        }

        private static GameObject BuildWrapper(
            string name,
            Vector3 colliderSize,
            float labelHeight,
            Materials materials,
            params Part[] parts)
        {
            GameObject root = new GameObject(name);
            try
            {
                Transform visualRoot = new GameObject("Models").transform;
                visualRoot.SetParent(root.transform, false);
                foreach (Part part in parts)
                {
                    AddModel(visualRoot, part, MaterialFor(part.Family, materials));
                }

                BoxCollider collider = root.AddComponent<BoxCollider>();
                collider.size = colliderSize;
                collider.center = new Vector3(0f, colliderSize.y * 0.5f, 0f);

                if (name != "CF_CityPlate" && name != "CF_DistrictPlatform")
                {
                    GameObject foundation = GameObject.CreatePrimitive(PrimitiveType.Cube);
                    foundation.name = "Foundation";
                    foundation.transform.SetParent(root.transform, false);
                    foundation.transform.localPosition = new Vector3(0f, 0.045f, 0f);
                    foundation.transform.localScale = new Vector3(colliderSize.x + 0.35f, 0.09f, colliderSize.z + 0.35f);
                    UnityEngine.Object.DestroyImmediate(foundation.GetComponent<Collider>());
                    foundation.GetComponent<Renderer>().sharedMaterial = materials.Infrastructure;
                }

                GameObject accent = GameObject.CreatePrimitive(PrimitiveType.Cube);
                accent.name = "StatusPanel";
                accent.transform.SetParent(root.transform, false);
                accent.transform.localPosition = new Vector3(0f, 0.48f, -colliderSize.z * 0.52f);
                accent.transform.localScale = new Vector3(
                    Mathf.Clamp(colliderSize.x * 0.48f, 0.65f, 2.2f), 0.32f, 0.06f);
                UnityEngine.Object.DestroyImmediate(accent.GetComponent<Collider>());
                Renderer accentRenderer = accent.GetComponent<Renderer>();
                accentRenderer.sharedMaterial = materials.Accent;

                CodeFactoryPrefabVisual binding = root.AddComponent<CodeFactoryPrefabVisual>();
                binding.Configure(new[] { accentRenderer }, labelHeight, "Molten Maps / Quaternius / BlenderKit");

                string path = PrefabRoot + "/" + name + ".prefab";
                return PrefabUtility.SaveAsPrefabAsset(root, path);
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(root);
            }
        }

        private static void AddModel(Transform parent, Part part, Material material)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(part.AssetPath);
            if (source == null)
            {
                throw new InvalidOperationException("Required curated model did not import: " + part.AssetPath);
            }

            GameObject instance = PrefabUtility.InstantiatePrefab(source) as GameObject;
            instance ??= UnityEngine.Object.Instantiate(source);
            instance.name = Path.GetFileNameWithoutExtension(part.AssetPath);
            instance.transform.SetParent(parent, false);
            instance.transform.localPosition = Vector3.zero;
            instance.transform.localRotation = Quaternion.Euler(part.Rotation);
            instance.transform.localScale = Vector3.one;

            Renderer[] renderers = instance.GetComponentsInChildren<Renderer>(true);
            foreach (Renderer renderer in renderers)
            {
                Material[] assigned = new Material[Mathf.Max(1, renderer.sharedMaterials.Length)];
                for (int i = 0; i < assigned.Length; i++)
                {
                    assigned[i] = material;
                }
                renderer.sharedMaterials = assigned;
            }

            Bounds bounds = BoundsOf(renderers);
            Vector3 size = bounds.size;
            float scale = Mathf.Min(
                SafeRatio(part.FitSize.x, size.x),
                SafeRatio(part.FitSize.y, size.y),
                SafeRatio(part.FitSize.z, size.z));
            instance.transform.localScale = Vector3.one * Mathf.Clamp(scale, 0.0001f, 1000f);

            bounds = BoundsOf(instance.GetComponentsInChildren<Renderer>(true));
            Vector3 bottomCenter = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            instance.transform.position += part.Position - bottomCenter;
        }

        private static Bounds BoundsOf(Renderer[] renderers)
        {
            if (renderers.Length == 0)
            {
                return new Bounds(Vector3.zero, Vector3.one);
            }
            Bounds bounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
            {
                bounds.Encapsulate(renderers[i].bounds);
            }
            return bounds;
        }

        private static float SafeRatio(float target, float current)
        {
            return current > 0.0001f ? target / current : float.MaxValue;
        }

        private static Materials BuildMaterials()
        {
            Texture2D moltenAtlas = AssetDatabase.LoadAssetAtPath<Texture2D>(
                MoltenRoot + "/Textures/Gradient Texture Atlas by Imphenzia.png");
            Texture2D quaterniusBase = AssetDatabase.LoadAssetAtPath<Texture2D>(
                QuaterniusRoot + "/Textures/T_Trim_01_BaseColor.png");
            Texture2D quaterniusNormal = AssetDatabase.LoadAssetAtPath<Texture2D>(
                QuaterniusRoot + "/Textures/T_Trim_01_Normal.png");
            Texture2D quaterniusEmission = AssetDatabase.LoadAssetAtPath<Texture2D>(
                QuaterniusRoot + "/Textures/T_Trim_01_Emissive.png");

            return new Materials
            {
                Molten = CreateOrUpdateMaterial("M_CF_MoltenAtlas", new Color(1f, 1f, 1f), moltenAtlas),
                Quaternius = CreateOrUpdateMaterial(
                    "M_CF_QuaterniusTrim", new Color(0.92f, 0.96f, 1f), quaterniusBase, quaterniusNormal, quaterniusEmission),
                Infrastructure = CreateOrUpdateMaterial("M_CF_Infrastructure", new Color(0.16f, 0.2f, 0.24f)),
                Accent = CreateOrUpdateMaterial("M_CF_AccentCyan", new Color(0.02f, 0.72f, 0.95f), emissionColor: new Color(0.02f, 0.35f, 0.55f))
            };
        }

        private static Material CreateOrUpdateMaterial(
            string name,
            Color color,
            Texture2D baseMap = null,
            Texture2D normalMap = null,
            Texture2D emissionMap = null,
            Color? emissionColor = null)
        {
            string path = MaterialRoot + "/" + name + ".mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            else
            {
                material.shader = shader;
            }

            material.color = color;
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", color);
            if (baseMap != null && material.HasProperty("_BaseMap")) material.SetTexture("_BaseMap", baseMap);
            if (normalMap != null && material.HasProperty("_BumpMap"))
            {
                material.SetTexture("_BumpMap", normalMap);
                material.EnableKeyword("_NORMALMAP");
            }
            if (emissionMap != null && material.HasProperty("_EmissionMap"))
            {
                material.SetTexture("_EmissionMap", emissionMap);
                material.EnableKeyword("_EMISSION");
            }
            if (emissionColor.HasValue && material.HasProperty("_EmissionColor"))
            {
                material.SetColor("_EmissionColor", emissionColor.Value);
                material.EnableKeyword("_EMISSION");
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material MaterialFor(Family family, Materials materials)
        {
            return family switch
            {
                Family.Molten => materials.Molten,
                Family.Quaternius => materials.Quaternius,
                _ => materials.Infrastructure
            };
        }

        private static void ConfigureNormalMap(string path)
        {
            if (AssetImporter.GetAtPath(path) is TextureImporter importer && importer.textureType != TextureImporterType.NormalMap)
            {
                importer.textureType = TextureImporterType.NormalMap;
                importer.SaveAndReimport();
            }
        }

        private static string M(string name) => MoltenRoot + "/Models/" + name + ".fbx";
        private static string Q(string name) => QuaterniusRoot + "/Models/" + name + ".fbx";
        private static string B(string name) => BlenderKitRoot + "/Models/" + name + ".glb";

        private static void EnsureDirectory(string assetPath)
        {
            Directory.CreateDirectory(Path.Combine(Directory.GetCurrentDirectory(), assetPath));
        }
    }
}
