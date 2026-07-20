using System.Collections.Generic;
using ObliteratusAI.City;
using UnityEditor;
using UnityEngine;

namespace ObliteratusAI.EditorTools
{
    /// <summary>
    /// Builds the project-owned wrappers for the stylized cartoon city art
    /// (ITHappy Cartoon City Free buildings/vehicles, KayKit City Builder
    /// Bits buildings/vehicles, KayKit Forest Nature trees): URP materials,
    /// normalized prefab wrappers, a CityVisualSet catalog, and a stylized
    /// traffic fleet. Mirrors QuaterniusCityAssetBuilder so the same city
    /// generation can run against either art family.
    /// </summary>
    internal static class StylizedCityAssetBuilder
    {
        private const string CartoonCityModels = StylizedCityImportProcessor.CartoonCityRoot + "/Models";
        private const string CityBitsModels = StylizedCityImportProcessor.CityBitsRoot + "/Models";
        private const string ForestModels = StylizedCityImportProcessor.ForestRoot + "/Models";
        private const string MaterialFolder = "Assets/_Project/Art/Materials/Stylized";
        private const string PrefabFolder = "Assets/_Project/Prefabs/City/Stylized";
        private const string VehiclePrefabFolder = "Assets/_Project/Prefabs/Vehicles";
        private const string VehicleDataFolder = "Assets/_Project/Data/Vehicles";
        private const string CatalogPath = "Assets/_Project/Data/Buildings/StylizedCityVisualSet.asset";
        internal const string PlayerCarVisualPrefabPath =
            VehiclePrefabFolder + "/Stylized_PlayerCarVisual.prefab";

        // Street trees are normalized to this height inside their wrappers;
        // CityLifeDetailBuilder then applies its usual 0.55-0.75 street scale
        // (authored for the ~7.5 m baked trees) for 4-5.5 m planted trees.
        private const float TreeNormalizedHeight = 7.5f;
        private const float BushNormalizedHeight = 1.35f;
        private const float RockNormalizedHeight = 1.25f;

        private readonly struct BuildingSpec
        {
            public readonly string Id;
            public readonly string ModelFolder;
            public readonly string SourceFile;

            public BuildingSpec(string id, string modelFolder, string sourceFile)
            {
                Id = id;
                ModelFolder = modelFolder;
                SourceFile = sourceFile;
            }
        }

        // Every model in both packs is a complete four-sided building, so
        // all variants are corner capable (same reasoning as the baked
        // Quaternius modular buildings).
        private static readonly BuildingSpec[] BuildingSpecs =
        {
            new BuildingSpec("EcoGrid", CartoonCityModels, "Eco_Building_Grid.fbx"),
            new BuildingSpec("EcoSlope", CartoonCityModels, "Eco_Building_Slope.fbx"),
            new BuildingSpec("EcoTerrace", CartoonCityModels, "Eco_Building_Terrace.fbx"),
            new BuildingSpec("TwistedTower", CartoonCityModels, "Regular_Building_TwistedTower_Large.fbx"),
            new BuildingSpec("BitsA", CityBitsModels, "building_A_withoutBase.fbx"),
            new BuildingSpec("BitsB", CityBitsModels, "building_B_withoutBase.fbx"),
            new BuildingSpec("BitsC", CityBitsModels, "building_C_withoutBase.fbx"),
            new BuildingSpec("BitsD", CityBitsModels, "building_D_withoutBase.fbx"),
            new BuildingSpec("BitsE", CityBitsModels, "building_E_withoutBase.fbx"),
            new BuildingSpec("BitsF", CityBitsModels, "building_F_withoutBase.fbx"),
            new BuildingSpec("BitsG", CityBitsModels, "building_G_withoutBase.fbx"),
            new BuildingSpec("BitsH", CityBitsModels, "building_H_withoutBase.fbx")
        };

        private static readonly string[] StreetTreeSources =
        {
            "Tree_1_A_Color1.fbx",
            "Tree_1_C_Color1.fbx",
            "Tree_2_A_Color1.fbx",
            "Tree_2_C_Color1.fbx",
            "Tree_3_A_Color1.fbx",
            "Tree_4_A_Color1.fbx"
        };

        private static readonly string[] SurroundTreeSources =
        {
            "Tree_1_A_Color1.fbx",
            "Tree_1_B_Color1.fbx",
            "Tree_1_C_Color1.fbx",
            "Tree_2_A_Color1.fbx",
            "Tree_2_C_Color1.fbx",
            "Tree_2_E_Color1.fbx",
            "Tree_3_A_Color1.fbx",
            "Tree_3_B_Color1.fbx",
            "Tree_3_C_Color1.fbx",
            "Tree_4_A_Color1.fbx",
            "Tree_4_B_Color1.fbx",
            "Tree_4_C_Color1.fbx"
        };

        private static readonly string[] SurroundBushSources =
        {
            "Bush_1_A_Color1.fbx",
            "Bush_1_C_Color1.fbx",
            "Bush_1_F_Color1.fbx",
            "Bush_2_A_Color1.fbx",
            "Bush_2_D_Color1.fbx",
            "Bush_4_B_Color1.fbx"
        };

        private static readonly string[] SurroundRockSources =
        {
            "Rock_1_A_Color1.fbx",
            "Rock_1_F_Color1.fbx",
            "Rock_2_A_Color1.fbx",
            "Rock_2_D_Color1.fbx",
            "Rock_3_A_Color1.fbx",
            "Rock_3_H_Color1.fbx"
        };

        [MenuItem("OBLITERATUS AI/Assets/Rebuild Stylized City Visuals")]
        public static void RebuildFromMenu()
        {
            CityVisualSet catalog = EnsureAssets();
            EnsureStylizedTraffic();
            EnsurePlayerCarVisual();
            AssetDatabase.SaveAssets();
            Debug.Log(catalog != null
                ? $"Rebuilt stylized city visuals with {catalog.BuildingVariantCount} building variants."
                : "Stylized city visuals could not be built; check that the packs are imported.");
        }

        public static CityVisualSet EnsureAssets()
        {
            EditorBuildUtility.EnsureFolder(MaterialFolder);
            EditorBuildUtility.EnsureFolder(PrefabFolder);
            EditorBuildUtility.EnsureFolder("Assets/_Project/Data/Buildings");
            StylizedNatureAssetBuilder.NatureAssets nature =
                StylizedNatureAssetBuilder.EnsureAssets();

            List<CityVisualSet.BuildingVariant> variants =
                new List<CityVisualSet.BuildingVariant>(BuildingSpecs.Length);
            foreach (BuildingSpec spec in BuildingSpecs)
            {
                GameObject prefab = EnsureWrapperPrefab(
                    $"StylizedBuilding_{spec.Id}",
                    $"{spec.ModelFolder}/{spec.SourceFile}",
                    FallbackAtlasFor(spec.ModelFolder),
                    stripColliders: true);
                if (prefab == null)
                {
                    continue;
                }

                GameObject instance = PrefabUtility.InstantiatePrefab(prefab) as GameObject;
                if (instance == null)
                {
                    continue;
                }

                Vector3 size = EditorBuildUtility.TryGetCombinedBounds(instance, out Bounds bounds)
                    ? bounds.size
                    : new Vector3(20f, 20f, 20f);
                Object.DestroyImmediate(instance);
                variants.Add(new CityVisualSet.BuildingVariant(
                    spec.Id, prefab, size.y, size.x, size.z, true));
            }

            if (variants.Count == 0)
            {
                Debug.LogWarning(
                    "No stylized buildings were imported; the stylized city cannot be built.");
                return null;
            }

            CityVisualSet catalog = AssetDatabase.LoadAssetAtPath<CityVisualSet>(CatalogPath);
            if (catalog == null)
            {
                catalog = ScriptableObject.CreateInstance<CityVisualSet>();
                AssetDatabase.CreateAsset(catalog, CatalogPath);
            }

            catalog.Configure(
                "ITHappy Cartoon City Free + KayKit City + Quaternius Stylized Nature (CC0)",
                variants.ToArray(),
                rotateVariants: true);
            // No kit bollard/planter/manhole/AC in these packs; the life
            // detail builder falls back to its procedural stand-ins.
            catalog.ConfigureProps(null, null, null, null);
            catalog.ConfigureStreetProps(
                EnsureWrapperPrefab(
                    "StylizedProp_TrashCan",
                    $"{CartoonCityModels}/Trash_Can_04.fbx",
                    FallbackAtlasFor(CartoonCityModels),
                    stripColliders: true,
                    normalizedHeight: 0.88f),
                EnsureWrapperPrefab(
                    "StylizedProp_BusStop",
                    $"{CartoonCityModels}/Bus_Stop_02.fbx",
                    FallbackAtlasFor(CartoonCityModels),
                    stripColliders: true,
                    normalizedHeight: 2.75f));
            catalog.ConfigurePlazaProps(
                EnsureWrapperPrefab(
                    "StylizedProp_Fountain",
                    $"{CartoonCityModels}/Fountain_03.fbx",
                    FallbackAtlasFor(CartoonCityModels),
                    stripColliders: true,
                    normalizedHeight: 2.4f),
                EnsureWrapperPrefab(
                    "StylizedProp_Signboard",
                    $"{CartoonCityModels}/Signboard_01.fbx",
                    FallbackAtlasFor(CartoonCityModels),
                    stripColliders: true,
                    normalizedHeight: 1.75f));
            catalog.ConfigureTrees(EnsureTreePrefabs());
            catalog.ConfigureSurroundNature(
                nature.Trees.Length > 0
                    ? nature.Trees
                    : EnsureNaturePrefabs(
                        "StylizedTree", SurroundTreeSources, TreeNormalizedHeight),
                nature.Bushes.Length > 0
                    ? nature.Bushes
                    : EnsureNaturePrefabs(
                        "StylizedBush", SurroundBushSources, BushNormalizedHeight),
                nature.Rocks.Length > 0
                    ? nature.Rocks
                    : EnsureNaturePrefabs(
                        "StylizedRock", SurroundRockSources, RockNormalizedHeight),
                nature.Grass,
                nature.Accents);
            EditorUtility.SetDirty(catalog);
            return catalog;
        }

        /// <summary>
        /// Stylized traffic fleet reusing the existing definition tuning:
        /// two cartoon cars, the ITHappy van in the truck slot, and the
        /// futuristic car in the shuttle-pod slot. Separate asset paths keep
        /// the Kenney/legacy fleet of the original sandbox untouched.
        /// </summary>
        public static TrafficAssetBuilder.Result EnsureStylizedTraffic()
        {
            EditorBuildUtility.EnsureFolder(VehiclePrefabFolder);
            EditorBuildUtility.EnsureFolder(VehicleDataFolder);

            // NPC traffic fleet from the NextLevelModels pack (one GLB of
            // many cars; see its SOURCE.md for the CC-BY attribution).
            // Real paint textures, so no definition is tintable.
            GameObject carA = BuildPackVehicleVisual(
                "Audi_2022", "Stylized_TrafficCarAVisual");
            GameObject carB = BuildPackVehicleVisual(
                "Fortuner_2023", "Stylized_TrafficCarBVisual");
            GameObject police = BuildPackVehicleVisual(
                "Police_Car_1_1", "Stylized_TrafficPoliceVisual");
            GameObject sport = BuildPackVehicleVisual(
                "Mustang_Gt", "Stylized_TrafficSportVisual");

            TrafficAssetBuilder.Result result;
            result.Car2 = TrafficAssetBuilder.EnsureDefinitionAsset(
                $"{VehicleDataFolder}/Stylized_Traffic_CarA.asset",
                carA, 4.8f, 1.02f, 0.95f, 8.5f, 13.5f, false);
            result.Car9 = TrafficAssetBuilder.EnsureDefinitionAsset(
                $"{VehicleDataFolder}/Stylized_Traffic_CarB.asset",
                carB, 4.9f, 1.02f, 0.95f, 8.5f, 13.5f, false);
            result.Truck = TrafficAssetBuilder.EnsureDefinitionAsset(
                $"{VehicleDataFolder}/Stylized_Traffic_Police.asset",
                police, 5.1f, 1.05f, 0.95f, 7.5f, 12f, false);
            result.Pod = TrafficAssetBuilder.EnsureDefinitionAsset(
                $"{VehicleDataFolder}/Stylized_Traffic_Sport.asset",
                sport, 4.8f, 1.02f, 0.8f, 9f, 14f, false);
            return result;
        }

        private const string CarsPackModel =
            "Assets/ThirdParty/NextLevelModels/DifferentCarsPack/Models/DifferentCarsPack.glb";

        private static GameObject BuildPackVehicleVisual(
            string nodeName,
            string prefabName)
        {
            // The pack's cars are authored facing -Z (observed in play:
            // traffic drove backwards), so flip them forward.
            GameObject prefab = TrafficAssetBuilder.BuildVisualFromSourceNode(
                CarsPackModel,
                nodeName,
                $"{VehiclePrefabFolder}/{prefabName}.prefab",
                targetLength: 4.8f,
                targetWidth: 2.04f,
                spinWheels: true,
                flipForward: true);
            if (prefab == null)
            {
                Debug.LogWarning(
                    $"Traffic car '{nodeName}' could not be built from the cars pack.");
            }
            return prefab;
        }

        /// <summary>AFRC player car, with the KayKit sedan retained as fallback.</summary>
        public static GameObject EnsurePlayerCarVisual()
        {
            GameObject afrc = AfrcPlayerCarAssetBuilder.EnsureAssets();
            return afrc != null
                ? afrc
                : BuildVehicleVisual(
                $"{CityBitsModels}/car_sedan.fbx", "Stylized_PlayerCarVisual", 4.3f, 1.95f);
        }

        private static GameObject BuildVehicleVisual(
            string sourcePath,
            string prefabName,
            float targetLength,
            float targetWidth)
        {
            GameObject prefab = TrafficAssetBuilder.BuildVisualFromSource(
                sourcePath,
                $"{VehiclePrefabFolder}/{prefabName}.prefab",
                targetLength,
                targetWidth,
                spinWheels: true);
            if (prefab == null)
            {
                Debug.LogWarning($"Stylized vehicle could not be built from {sourcePath}.");
            }
            return prefab;
        }

        private static GameObject[] EnsureTreePrefabs()
        {
            List<GameObject> prefabs = new List<GameObject>(
                EnsureNaturePrefabs("StylizedTree", StreetTreeSources, TreeNormalizedHeight));

            GameObject palm = EnsureWrapperPrefab(
                "StylizedTree_Palm_03",
                $"{CartoonCityModels}/Palm_03.fbx",
                FallbackAtlasFor(CartoonCityModels),
                stripColliders: true,
                normalizedHeight: TreeNormalizedHeight);
            if (palm != null)
            {
                prefabs.Add(palm);
            }

            return prefabs.ToArray();
        }

        private static GameObject[] EnsureNaturePrefabs(
            string namePrefix,
            string[] sourceFiles,
            float normalizedHeight)
        {
            List<GameObject> prefabs = new List<GameObject>(sourceFiles.Length);
            foreach (string source in sourceFiles)
            {
                GameObject prefab = EnsureWrapperPrefab(
                    $"{namePrefix}_{System.IO.Path.GetFileNameWithoutExtension(source)}",
                    $"{ForestModels}/{source}",
                    FallbackAtlasFor(ForestModels),
                    stripColliders: true,
                    normalizedHeight: normalizedHeight);
                if (prefab != null)
                {
                    prefabs.Add(prefab);
                }
            }
            return prefabs.ToArray();
        }

        /// <summary>
        /// Instantiate an imported model, strip scene extras, remap every
        /// renderer material to a project-owned URP material, ground and
        /// center the pivot, optionally normalize the height, and save the
        /// result as a wrapper prefab.
        /// </summary>
        private static GameObject EnsureWrapperPrefab(
            string wrapperName,
            string sourcePath,
            string fallbackAtlasPath,
            bool stripColliders,
            float normalizedHeight = 0f)
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(sourcePath);
            if (source == null)
            {
                Debug.LogWarning($"Stylized model is not imported: {sourcePath}");
                return null;
            }

            GameObject imported = PrefabUtility.InstantiatePrefab(source) as GameObject;
            if (imported == null)
            {
                return null;
            }

            GameObject wrapper = new GameObject(wrapperName);
            imported.name = "Model";
            imported.transform.SetParent(wrapper.transform, false);

            if (stripColliders)
            {
                foreach (Collider collider in wrapper.GetComponentsInChildren<Collider>(true))
                {
                    Object.DestroyImmediate(collider);
                }
            }
            foreach (Camera camera in wrapper.GetComponentsInChildren<Camera>(true))
            {
                Object.DestroyImmediate(camera.gameObject);
            }
            foreach (Light light in wrapper.GetComponentsInChildren<Light>(true))
            {
                Object.DestroyImmediate(light.gameObject);
            }

            RemapRenderers(wrapper, fallbackAtlasPath);

            if (!EditorBuildUtility.TryGetCombinedBounds(wrapper, out Bounds bounds)
                || bounds.size.y < 0.01f)
            {
                Object.DestroyImmediate(wrapper);
                Debug.LogWarning($"Stylized model has no renderable bounds: {sourcePath}");
                return null;
            }

            if (normalizedHeight > 0f)
            {
                imported.transform.localScale =
                    Vector3.one * (normalizedHeight / bounds.size.y);
                EditorBuildUtility.TryGetCombinedBounds(wrapper, out bounds);
            }

            imported.transform.position -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);

            string prefabPath = $"{PrefabFolder}/{wrapperName}.prefab";
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(wrapper, prefabPath);
            Object.DestroyImmediate(wrapper);
            return prefab;
        }

        private static string FallbackAtlasFor(string modelFolder)
        {
            if (modelFolder == CityBitsModels)
            {
                return $"{CityBitsModels}/citybits_texture.png";
            }
            if (modelFolder == ForestModels)
            {
                return $"{ForestModels}/forest_texture.png";
            }
            return $"{CartoonCityModels}/Textures1.png";
        }

        /// <summary>
        /// Replace every imported material with a project-owned matte URP
        /// material named after it, carrying the imported base map (or the
        /// pack atlas when the importer did not link a texture) and base
        /// color. Matte response is the stylized direction's material rule.
        /// </summary>
        private static void RemapRenderers(GameObject wrapper, string fallbackAtlasPath)
        {
            Dictionary<string, Material> cache = new Dictionary<string, Material>();
            foreach (Renderer renderer in wrapper.GetComponentsInChildren<Renderer>(true))
            {
                Material[] remapped = renderer.sharedMaterials;
                for (int i = 0; i < remapped.Length; i++)
                {
                    remapped[i] = EnsureWrappedMaterial(remapped[i], fallbackAtlasPath, cache);
                }
                renderer.sharedMaterials = remapped;
                renderer.receiveShadows = true;
            }
        }

        private static Material EnsureWrappedMaterial(
            Material source,
            string fallbackAtlasPath,
            Dictionary<string, Material> cache)
        {
            string sourceName = source != null ? source.name : "Fallback";
            string safeName = sourceName.Replace(' ', '_').Replace('/', '_').Replace('.', '_');
            if (cache.TryGetValue(safeName, out Material cached))
            {
                return cached;
            }

            string path = $"{MaterialFolder}/M_SC_{safeName}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    name = $"M_SC_{safeName}"
                };
                AssetDatabase.CreateAsset(material, path);
            }

            Texture baseMap = source != null && source.HasProperty("_BaseMap")
                ? source.GetTexture("_BaseMap")
                : null;
            if (baseMap == null && source != null && source.HasProperty("_MainTex"))
            {
                baseMap = source.GetTexture("_MainTex");
            }
            if (baseMap == null)
            {
                baseMap = AssetDatabase.LoadAssetAtPath<Texture2D>(fallbackAtlasPath);
            }

            Color baseColor = Color.white;
            if (source != null && source.HasProperty("_BaseColor"))
            {
                baseColor = source.GetColor("_BaseColor");
            }
            else if (source != null && source.HasProperty("_Color"))
            {
                baseColor = source.GetColor("_Color");
            }

            material.SetTexture("_BaseMap", baseMap);
            material.SetColor("_BaseColor", baseColor);
            bool glass = sourceName.IndexOf(
                "glass", System.StringComparison.OrdinalIgnoreCase) >= 0;
            material.SetFloat("_Smoothness", glass ? 0.9f : 0.65f);
            material.SetFloat("_Metallic", glass ? 0.8f : 0.4f);
            material.SetFloat("_Surface", 0f);
            material.SetFloat("_ZWrite", 1f);
            material.renderQueue = -1;
            EditorUtility.SetDirty(material);

            cache[safeName] = material;
            return material;
        }
    }
}
