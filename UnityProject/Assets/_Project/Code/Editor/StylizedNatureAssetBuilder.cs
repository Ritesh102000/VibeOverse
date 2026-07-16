using System;
using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ObliteratusAI.EditorTools
{
    /// <summary>
    /// Converts the curated Quaternius nature intake into normalized,
    /// project-owned URP prefab wrappers. Raw third-party models remain
    /// untouched and can be replaced without changing terrain generation.
    /// </summary>
    internal static class StylizedNatureAssetBuilder
    {
        private const string SourceRoot =
            "Assets/ThirdParty/Quaternius/UltimateStylizedNature";
        private const string ModelFolder = SourceRoot + "/Models";
        private const string TextureFolder = SourceRoot + "/Textures";
        private const string MaterialFolder =
            "Assets/_Project/Art/Materials/Stylized/Nature";
        private const string PrefabFolder =
            "Assets/_Project/Prefabs/Nature/Stylized";

        private static readonly string[] TreeSources =
        {
            "BirchTree_1", "BirchTree_2", "BirchTree_3", "BirchTree_4", "BirchTree_5",
            "MapleTree_1", "MapleTree_2", "MapleTree_3", "MapleTree_4", "MapleTree_5",
            "NormalTree_1", "NormalTree_2", "NormalTree_3", "NormalTree_4", "NormalTree_5",
            "PineTree_1", "PineTree_2", "PineTree_3", "PineTree_4", "PineTree_5"
        };

        private static readonly string[] BushSources =
        {
            "Bush", "Bush_Flowers", "Bush_Large", "Bush_Large_Flowers",
            "Bush_Small", "Bush_Small_Flowers"
        };

        private static readonly string[] RockSources =
        {
            "Rock_1", "Rock_2", "Rock_3", "Rock_4", "Rock_5"
        };

        private static readonly string[] GrassSources =
        {
            "Grass_Large", "Grass_Large_Extruded", "Grass_Small"
        };

        private static readonly string[] AccentSources =
        {
            "Flower_1_Clump", "Flower_2_Clump", "Flower_3_Clump",
            "Flower_4_Clump", "Flower_5_Clump",
            "Plant_1", "Plant_2", "Plant_Flowers"
        };

        internal readonly struct NatureAssets
        {
            public readonly GameObject[] Trees;
            public readonly GameObject[] Bushes;
            public readonly GameObject[] Rocks;
            public readonly GameObject[] Grass;
            public readonly GameObject[] Accents;

            public NatureAssets(
                GameObject[] trees,
                GameObject[] bushes,
                GameObject[] rocks,
                GameObject[] grass,
                GameObject[] accents)
            {
                Trees = trees;
                Bushes = bushes;
                Rocks = rocks;
                Grass = grass;
                Accents = accents;
            }
        }

        [MenuItem("OBLITERATUS AI/Assets/Rebuild Stylized Nature")]
        public static void RebuildFromMenu()
        {
            NatureAssets assets = EnsureAssets();
            AssetDatabase.SaveAssets();
            Debug.Log(
                $"Rebuilt stylized nature: {assets.Trees.Length} trees, "
                + $"{assets.Bushes.Length} bushes, {assets.Rocks.Length} rocks, "
                + $"{assets.Grass.Length} grass variants, and "
                + $"{assets.Accents.Length} ground accents.");
        }

        public static NatureAssets EnsureAssets()
        {
            EditorBuildUtility.EnsureFolder(MaterialFolder);
            EditorBuildUtility.EnsureFolder(PrefabFolder);

            return new NatureAssets(
                EnsureWrappers("Tree", TreeSources, 9.0f),
                EnsureWrappers("Bush", BushSources, 1.45f),
                EnsureWrappers("Rock", RockSources, 1.55f),
                EnsureWrappers("Grass", GrassSources, 0.58f),
                EnsureWrappers("Accent", AccentSources, 0.62f));
        }

        private static GameObject[] EnsureWrappers(
            string category,
            string[] sourceNames,
            float normalizedHeight)
        {
            List<GameObject> prefabs = new List<GameObject>(sourceNames.Length);
            foreach (string sourceName in sourceNames)
            {
                GameObject prefab = EnsureWrapper(category, sourceName, normalizedHeight);
                if (prefab != null)
                {
                    prefabs.Add(prefab);
                }
            }
            return prefabs.ToArray();
        }

        private static GameObject EnsureWrapper(
            string category,
            string sourceName,
            float normalizedHeight)
        {
            string sourcePath = $"{ModelFolder}/{sourceName}.fbx";
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (source == null)
            {
                Debug.LogWarning($"Stylized nature model is not imported: {sourcePath}");
                return null;
            }

            GameObject imported = PrefabUtility.InstantiatePrefab(source) as GameObject;
            if (imported == null)
            {
                return null;
            }

            GameObject wrapper = new GameObject($"QSN_{category}_{sourceName}");
            imported.name = "Model";
            imported.transform.SetParent(wrapper.transform, false);

            foreach (Collider collider in wrapper.GetComponentsInChildren<Collider>(true))
            {
                UnityEngine.Object.DestroyImmediate(collider);
            }
            foreach (Camera camera in wrapper.GetComponentsInChildren<Camera>(true))
            {
                UnityEngine.Object.DestroyImmediate(camera.gameObject);
            }
            foreach (Light light in wrapper.GetComponentsInChildren<Light>(true))
            {
                UnityEngine.Object.DestroyImmediate(light.gameObject);
            }

            RemapMaterials(wrapper, sourceName);
            if (wrapper.GetComponentsInChildren<Renderer>(true).Length == 0)
            {
                UnityEngine.Object.DestroyImmediate(wrapper);
                Debug.LogWarning($"Stylized nature model has no renderable bounds: {sourcePath}");
                return null;
            }

            foreach (Renderer renderer in wrapper.GetComponentsInChildren<Renderer>(true))
            {
                renderer.receiveShadows = true;
                renderer.allowOcclusionWhenDynamic = true;
            }

            string prefabPath = $"{PrefabFolder}/{wrapper.name}.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(wrapper, prefabPath);
            UnityEngine.Object.DestroyImmediate(wrapper);
            return NormalizeSavedWrapper(prefab, prefabPath, normalizedHeight);
        }

        private static GameObject NormalizeSavedWrapper(
            GameObject prefab,
            string prefabPath,
            float normalizedHeight)
        {
            // Quaternius FBX files declare centimetre units. Renderer.bounds
            // on a transient nested Model prefab does not include the final
            // 0.01 file-unit conversion, so normalizing before the wrapper is
            // saved produces 9 cm trees instead of 9 m trees. Measure an
            // instantiated saved wrapper, where Unity has applied the import
            // conversion, then write the correction back to the outer prefab.
            GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
            if (instance == null)
            {
                return prefab;
            }

            Transform model = instance.transform.Find("Model");
            if (model == null
                || !EditorBuildUtility.TryGetCombinedBounds(instance, out Bounds bounds)
                || bounds.size.y < 0.0001f)
            {
                UnityEngine.Object.DestroyImmediate(instance);
                Debug.LogWarning($"Could not normalize stylized nature prefab: {prefabPath}");
                return prefab;
            }

            float scaleCorrection = normalizedHeight / bounds.size.y;
            model.localScale *= scaleCorrection;
            EditorBuildUtility.TryGetCombinedBounds(instance, out bounds);
            model.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

            prefab = PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
            UnityEngine.Object.DestroyImmediate(instance);
            return prefab;
        }

        private static void RemapMaterials(GameObject wrapper, string modelName)
        {
            Dictionary<string, Material> cache = new Dictionary<string, Material>();
            foreach (Renderer renderer in wrapper.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                for (int index = 0; index < materials.Length; index++)
                {
                    string importedName = materials[index] != null
                        ? materials[index].name
                        : "Fallback";
                    string sourceName = ResolveMaterialName(
                        modelName, importedName, index, materials.Length);
                    if (!cache.TryGetValue(sourceName, out Material replacement))
                    {
                        replacement = EnsureMaterial(sourceName);
                        cache.Add(sourceName, replacement);
                    }
                    materials[index] = replacement;
                }
                renderer.sharedMaterials = materials;
            }
        }

        private static string ResolveMaterialName(
            string modelName,
            string importedName,
            int materialIndex,
            int materialCount)
        {
            string cleanImported = importedName.Replace(" (Instance)", string.Empty);
            if (!cleanImported.Equals("Lit", StringComparison.OrdinalIgnoreCase)
                && !cleanImported.Equals("Default-Material", StringComparison.OrdinalIgnoreCase)
                && !cleanImported.Equals("Fallback", StringComparison.OrdinalIgnoreCase))
            {
                return cleanImported;
            }

            if (modelName.StartsWith("BirchTree", StringComparison.Ordinal))
            {
                return materialIndex == 0 ? "BirchTree_Bark" : "BirchTree_Leaves";
            }
            if (modelName.StartsWith("MapleTree", StringComparison.Ordinal))
            {
                return materialIndex == 0 ? "MapleTree_Bark" : "MapleTree_Leaves";
            }
            if (modelName.StartsWith("NormalTree", StringComparison.Ordinal))
            {
                return materialIndex == 0 ? "NormalTree_Bark" : "NormalTree_Leaves";
            }
            if (modelName.StartsWith("PineTree", StringComparison.Ordinal))
            {
                return materialIndex == 0 ? "PineTree_Bark" : "PineTree_Leaves";
            }
            if (modelName.StartsWith("Bush", StringComparison.Ordinal))
            {
                return materialIndex == 0 || materialCount == 1
                    ? "Bush_Leaves"
                    : "Flowers";
            }
            if (modelName.StartsWith("Rock", StringComparison.Ordinal))
            {
                return "Rock";
            }
            if (modelName.StartsWith("Grass", StringComparison.Ordinal))
            {
                return "Grass";
            }
            if (modelName.StartsWith("Flower", StringComparison.Ordinal)
                || modelName.StartsWith("Plant", StringComparison.Ordinal))
            {
                return "Flowers";
            }

            return cleanImported;
        }

        private static Material EnsureMaterial(string importedName)
        {
            string sourceName = importedName.Replace(" (Instance)", string.Empty);
            MaterialSpec spec = MaterialSpecFor(sourceName);
            string safeName = sourceName
                .Replace(' ', '_')
                .Replace('/', '_')
                .Replace('.', '_');
            string materialPath = $"{MaterialFolder}/M_QSN_{safeName}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            Shader shader = Shader.Find(spec.WindAnimated
                ? "OBLITERATUS AI/Nature Wind Lit"
                : "Universal Render Pipeline/Lit");
            if (shader == null)
            {
                Debug.LogError($"Required nature shader is unavailable for {sourceName}.");
                return null;
            }

            if (material == null)
            {
                material = new Material(shader) { name = $"M_QSN_{safeName}" };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            else
            {
                material.shader = shader;
            }

            Texture2D texture = string.IsNullOrEmpty(spec.TextureFile)
                ? null
                : AssetDatabase.LoadAssetAtPath<Texture2D>(
                    $"{TextureFolder}/{spec.TextureFile}");
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", spec.Tint);
            material.enableInstancing = true;

            if (spec.WindAnimated)
            {
                material.SetFloat("_Cutoff", spec.Cutoff);
                material.SetFloat("_WindHeight", spec.WindHeight);
                material.SetFloat("_SwayStrength", spec.SwayStrength);
                material.SetFloat("_FlutterStrength", spec.FlutterStrength);
                material.SetFloat("_FadeStart", spec.FadeStart);
                material.SetFloat("_FadeEnd", spec.FadeEnd);
                material.SetFloat("_AlphaClip", 1f);
                material.EnableKeyword("_ALPHATEST_ON");
                material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.AlphaTest;
            }
            else
            {
                material.SetFloat("_Smoothness", 0.07f);
                material.SetFloat("_Metallic", 0f);
                material.SetFloat("_Surface", 0f);
                material.SetFloat("_ZWrite", 1f);
                material.renderQueue = -1;
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static MaterialSpec MaterialSpecFor(string sourceName)
        {
            if (sourceName.IndexOf("BirchTree_Bark", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return MaterialSpec.Static("BirchTree_Bark.jpg", new Color(1f, 0.98f, 0.94f));
            }
            if (sourceName.IndexOf("BirchTree_Leaves", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return MaterialSpec.Foliage("BirchTree_Leaves.png", new Color(1.02f, 1.10f, 0.92f), 9f);
            }
            if (sourceName.IndexOf("MapleTree_Bark", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return MaterialSpec.Static("MapleTree_Bark.jpg", new Color(0.92f, 0.84f, 0.74f));
            }
            if (sourceName.IndexOf("MapleTree_Leaves", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return MaterialSpec.Foliage("MapleTree_Leaves.png", new Color(1.08f, 1.05f, 0.88f), 9f);
            }
            if (sourceName.IndexOf("NormalTree_Bark", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return MaterialSpec.Static("NormalTree_Bark.jpg", new Color(0.94f, 0.87f, 0.78f));
            }
            if (sourceName.IndexOf("NormalTree_Leaves", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return MaterialSpec.Foliage("NormalTree_Leaves.png", new Color(0.96f, 1.11f, 0.87f), 9f);
            }
            if (sourceName.IndexOf("PineTree_Bark", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return MaterialSpec.Static("PineTree_Bark.jpg", new Color(0.93f, 0.84f, 0.73f));
            }
            if (sourceName.IndexOf("PineTree_Leaves", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return MaterialSpec.Foliage("PineTree_Leaves.png", new Color(0.86f, 1.03f, 0.80f), 9f);
            }
            if (sourceName.IndexOf("Bush_Leaves", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return MaterialSpec.Foliage("Bush_Leaves.png", new Color(0.96f, 1.11f, 0.85f), 1.5f);
            }
            if (sourceName.IndexOf("Flowers", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return MaterialSpec.Foliage("Flowers.png", Color.white, 0.7f, 0.22f, 0.08f, 0.04f);
            }
            if (sourceName.IndexOf("Grass", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return MaterialSpec.Foliage(
                    "Grass.png",
                    new Color(0.90f, 1.10f, 0.77f),
                    0.65f,
                    0f,
                    0.14f,
                    0.075f,
                    185f,
                    250f);
            }
            if (sourceName.IndexOf("Rock", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return MaterialSpec.Static("Rocks.jpg", new Color(0.94f, 0.96f, 1f));
            }

            Debug.LogWarning($"Unknown stylized nature material '{sourceName}'; using fallback.");
            return MaterialSpec.Static(null, new Color(0.62f, 0.78f, 0.46f));
        }

        private readonly struct MaterialSpec
        {
            public readonly string TextureFile;
            public readonly Color Tint;
            public readonly bool WindAnimated;
            public readonly float WindHeight;
            public readonly float Cutoff;
            public readonly float SwayStrength;
            public readonly float FlutterStrength;
            public readonly float FadeStart;
            public readonly float FadeEnd;

            private MaterialSpec(
                string textureFile,
                Color tint,
                bool windAnimated,
                float windHeight,
                float cutoff,
                float swayStrength,
                float flutterStrength,
                float fadeStart,
                float fadeEnd)
            {
                TextureFile = textureFile;
                Tint = tint;
                WindAnimated = windAnimated;
                WindHeight = windHeight;
                Cutoff = cutoff;
                SwayStrength = swayStrength;
                FlutterStrength = flutterStrength;
                FadeStart = fadeStart;
                FadeEnd = fadeEnd;
            }

            public static MaterialSpec Static(string textureFile, Color tint)
            {
                return new MaterialSpec(
                    textureFile, tint, false, 1f, 0f, 0f, 0f, 1000f, 1200f);
            }

            public static MaterialSpec Foliage(
                string textureFile,
                Color tint,
                float windHeight,
                float cutoff = 0.32f,
                float swayStrength = 0.20f,
                float flutterStrength = 0.055f,
                float fadeStart = 1000f,
                float fadeEnd = 1200f)
            {
                return new MaterialSpec(
                    textureFile,
                    tint,
                    true,
                    windHeight,
                    cutoff,
                    swayStrength,
                    flutterStrength,
                    fadeStart,
                    fadeEnd);
            }
        }
    }
}
