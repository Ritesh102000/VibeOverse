using ObliteratusAI.City;
using UnityEditor;
using UnityEngine;

namespace ObliteratusAI.EditorTools
{
    /// <summary>
    /// Adds the serialized, city-wide presentation layer used only by the
    /// stylized sandbox. Geometry stays simple; color, repetition control,
    /// landmarks, and vegetation carry the playful modern direction.
    /// </summary>
    internal static class StylizedDistrictPolishBuilder
    {
        private const float SurfaceY = CityLayout.SlabTop + 0.035f;
        private const int ConstructionBlockIndex = 10;
        private const int PlazaBlockIndex = 14;

        private static readonly Color Teal = new Color(0.04f, 0.62f, 0.67f);
        private static readonly Color Coral = new Color(0.94f, 0.31f, 0.37f);
        private static readonly Color Yellow = new Color(0.98f, 0.72f, 0.18f);
        private static readonly Color Blue = new Color(0.16f, 0.47f, 0.83f);
        private static readonly Color Navy = new Color(0.045f, 0.16f, 0.23f);
        private static readonly Color WarmWhite = new Color(0.84f, 0.88f, 0.84f);
        private static readonly Color Garden = new Color(0.16f, 0.43f, 0.28f);

        public static void Build(Transform cityRoot, CityVisualSet visuals)
        {
            Material[] accents =
            {
                Material("M_StylizedAccentTeal", Teal, 0.2f),
                Material("M_StylizedAccentCoral", Coral, 0.2f),
                Material("M_StylizedAccentYellow", Yellow, 0.2f),
                Material("M_StylizedAccentBlue", Blue, 0.2f)
            };
            Material navy = Material("M_StylizedAccentNavy", Navy, 0.25f);
            Material warmWhite = Material("M_StylizedPlazaWarmWhite", WarmWhite, 0.12f);
            Material garden = Material("M_StylizedPlazaGarden", Garden, 0.08f);

            Transform polish = new GameObject("StylizedDistrictPolish").transform;
            polish.SetParent(cityRoot, false);

            BuildMobilityLanes(polish, accents[0]);
            BuildBlockWayfinding(polish, accents);
            BuildStreetBanners(cityRoot, accents, warmWhite);
            RestyleStreetFurniture(cityRoot, accents, navy);
            RestyleConstructionSite(cityRoot, accents);
            BuildCivicPlaza(polish, visuals, accents, navy, warmWhite, garden);
        }

        private static void BuildMobilityLanes(Transform parent, Material lane)
        {
            Transform lanes = new GameObject("MobilityLanes").transform;
            lanes.SetParent(parent, false);
            float laneOffset = CityLayout.RoadWidth * 0.40f;

            for (int i = 0; i < CityLayout.Streets.Length - 1; i++)
            {
                float start = CityLayout.Streets[i] + CityLayout.RoadWidth * 0.5f + 1.1f;
                float end = CityLayout.Streets[i + 1] - CityLayout.RoadWidth * 0.5f - 1.1f;
                float center = (start + end) * 0.5f;
                float length = end - start;
                foreach (float side in new[] { -1f, 1f })
                {
                    EditorBuildUtility.CreateLocalBox(
                        $"NorthSouth_{i}_{side}",
                        new Vector3(side * laneOffset, CityLayout.RoadY + 0.045f, center),
                        new Vector3(1.05f, 0.018f, length),
                        lane,
                        lanes);
                    EditorBuildUtility.CreateLocalBox(
                        $"EastWest_{i}_{side}",
                        new Vector3(center, CityLayout.RoadY + 0.047f, side * laneOffset),
                        new Vector3(length, 0.018f, 1.05f),
                        lane,
                        lanes);
                }
            }
        }

        private static void BuildBlockWayfinding(Transform parent, Material[] accents)
        {
            Transform markers = new GameObject("BlockWayfinding").transform;
            markers.SetParent(parent, false);
            for (int i = 0; i < CityLayout.Blocks.Length; i++)
            {
                if (i == ConstructionBlockIndex || i == PlazaBlockIndex)
                {
                    continue;
                }

                CityLayout.BlockRect block = CityLayout.Blocks[i];
                Material material = accents[i % accents.Length];
                Vector3 position;
                Vector3 scale;
                switch (i % 4)
                {
                    case 0:
                        position = new Vector3(block.CenterX, SurfaceY, block.MinZ + 3.25f);
                        scale = new Vector3(5.4f, 0.018f, 0.72f);
                        break;
                    case 1:
                        position = new Vector3(block.MaxX - 3.25f, SurfaceY, block.CenterZ);
                        scale = new Vector3(0.72f, 0.018f, 5.4f);
                        break;
                    case 2:
                        position = new Vector3(block.CenterX, SurfaceY, block.MaxZ - 3.25f);
                        scale = new Vector3(5.4f, 0.018f, 0.72f);
                        break;
                    default:
                        position = new Vector3(block.MinX + 3.25f, SurfaceY, block.CenterZ);
                        scale = new Vector3(0.72f, 0.018f, 5.4f);
                        break;
                }
                EditorBuildUtility.CreateLocalBox(
                    $"BlockMarker_{i}", position, scale, material, markers);
            }
        }

        private static void BuildStreetBanners(
            Transform cityRoot,
            Material[] accents,
            Material trim)
        {
            Transform streetLights = cityRoot.Find("StreetLights");
            if (streetLights == null)
            {
                return;
            }

            Material lampGlow = EditorBuildUtility.GetOrCreateEmissiveMaterial(
                "M_StylizedLampGlow", new Color(1f, 0.78f, 0.36f), 1.5f);
            int index = 0;
            foreach (Transform streetLight in streetLights)
            {
                Transform lamp = streetLight.Find("Lamp");
                Renderer lampRenderer = lamp != null ? lamp.GetComponent<Renderer>() : null;
                if (lampRenderer != null)
                {
                    lampRenderer.sharedMaterial = lampGlow;
                }

                if (index % 2 == 0)
                {
                    Material material = accents[(index / 2) % accents.Length];
                    EditorBuildUtility.CreateLocalBox(
                        "DistrictBanner",
                        new Vector3(0.05f, 3.45f, 0f),
                        new Vector3(0.08f, 1.15f, 0.62f),
                        material,
                        streetLight);
                    EditorBuildUtility.CreateLocalBox(
                        "BannerTrim",
                        new Vector3(0.04f, 2.84f, 0f),
                        new Vector3(0.10f, 0.08f, 0.68f),
                        trim,
                        streetLight);
                }
                index++;
            }
        }

        private static void RestyleStreetFurniture(
            Transform cityRoot,
            Material[] accents,
            Material dark)
        {
            Transform furniture = cityRoot.Find("SidewalkFurniture");
            if (furniture == null)
            {
                return;
            }

            int index = 0;
            foreach (Transform item in furniture)
            {
                if (item.name == "Bench")
                {
                    AssignNamedRenderer(item, "Seat", accents[index % accents.Length]);
                    AssignNamedRenderer(item, "Back", accents[index % accents.Length]);
                    AssignNamedRenderer(item, "Leg", dark);
                    index++;
                }
                else if (item.name == "CafeUmbrella")
                {
                    AssignNamedRenderer(item, "Canopy", accents[index++ % accents.Length]);
                }
                else if (item.name == "StreetTree")
                {
                    AssignNamedRenderer(item, "Planter", dark);
                }
            }
        }

        private static void RestyleConstructionSite(Transform cityRoot, Material[] accents)
        {
            Transform site = cityRoot.Find("ConstructionSite");
            if (site == null)
            {
                return;
            }

            int index = 0;
            foreach (Renderer renderer in site.GetComponentsInChildren<Renderer>(true))
            {
                string objectName = renderer.gameObject.name;
                if (objectName.StartsWith("Fence") || objectName.StartsWith("Cone"))
                {
                    renderer.sharedMaterial = accents[index++ % 3];
                }
            }
        }

        private static void BuildCivicPlaza(
            Transform parent,
            CityVisualSet visuals,
            Material[] accents,
            Material navy,
            Material warmWhite,
            Material garden)
        {
            CityLayout.BlockRect block = CityLayout.Blocks[PlazaBlockIndex];
            Vector3 center = new Vector3(block.CenterX, SurfaceY, block.CenterZ);
            Transform plaza = new GameObject("CivicPlaza").transform;
            plaza.SetParent(parent, false);

            EditorBuildUtility.CreateLocalBox(
                "PlazaField", center, new Vector3(50f, 0.035f, 50f), warmWhite, plaza);
            EditorBuildUtility.CreateLocalCylinder(
                "FountainRing", center + Vector3.up * 0.035f,
                new Vector3(19f, 0.025f, 19f), accents[0], plaza);
            EditorBuildUtility.CreateLocalCylinder(
                "FountainCourt", center + Vector3.up * 0.065f,
                new Vector3(15.5f, 0.025f, 15.5f), warmWhite, plaza);

            EditorBuildUtility.CreateLocalBox(
                "SouthArrival", center + new Vector3(0f, 0.065f, -18f),
                new Vector3(3.2f, 0.022f, 14f), accents[1], plaza);
            EditorBuildUtility.CreateLocalBox(
                "EastArrival", center + new Vector3(18f, 0.067f, 0f),
                new Vector3(14f, 0.022f, 3.2f), accents[2], plaza);

            Vector3[] gardenCenters =
            {
                center + new Vector3(-17f, 0.05f, -16f),
                center + new Vector3(17f, 0.05f, 16f),
                center + new Vector3(-17f, 0.05f, 16f),
                center + new Vector3(17f, 0.05f, -16f)
            };
            for (int i = 0; i < gardenCenters.Length; i++)
            {
                EditorBuildUtility.CreateLocalBox(
                    $"GardenBed_{i}", gardenCenters[i],
                    new Vector3(7.5f, 0.14f, 5f), garden, plaza);
                CreateGardenShrubs(plaza, gardenCenters[i], i, visuals);
            }

            CreateFountain(plaza, center, visuals, accents[0], warmWhite);
            CreatePlazaSign(plaza, center + new Vector3(22f, 0f, -8f), navy, accents[2]);

            Vector3[] benchPositions =
            {
                center + new Vector3(-11.5f, 0f, 0f),
                center + new Vector3(11.5f, 0f, 0f),
                center + new Vector3(0f, 0f, -11.5f),
                center + new Vector3(0f, 0f, 11.5f)
            };
            float[] benchYaws = { 90f, -90f, 0f, 180f };
            for (int i = 0; i < benchPositions.Length; i++)
            {
                CreateBench(plaza, benchPositions[i], benchYaws[i],
                    accents[(i + 1) % accents.Length], navy);
            }

            Vector3[] treePositions =
            {
                center + new Vector3(-20f, 0f, -20f),
                center + new Vector3(20f, 0f, 20f),
                center + new Vector3(-20f, 0f, 20f),
                center + new Vector3(20f, 0f, -20f)
            };
            for (int i = 0; i < treePositions.Length; i++)
            {
                CreateTreePlanter(plaza, treePositions[i], i, visuals, navy, accents[i]);
            }
        }

        private static void CreateFountain(
            Transform parent,
            Vector3 position,
            CityVisualSet visuals,
            Material water,
            Material stone)
        {
            GameObject fountain = new GameObject("PlazaFountain");
            fountain.transform.SetParent(parent, false);
            fountain.transform.position = position + Vector3.up * 0.09f;
            if (visuals != null && visuals.PlazaFountainPrefab != null)
            {
                PrefabUtility.InstantiatePrefab(visuals.PlazaFountainPrefab, fountain.transform);
            }
            else
            {
                EditorBuildUtility.CreateLocalCylinder(
                    "Basin", new Vector3(0f, 0.2f, 0f),
                    new Vector3(5f, 0.2f, 5f), stone, fountain.transform);
                EditorBuildUtility.CreateLocalCylinder(
                    "Water", new Vector3(0f, 0.42f, 0f),
                    new Vector3(4.3f, 0.03f, 4.3f), water, fountain.transform);
            }
            BoxCollider collider = fountain.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 0.75f, 0f);
            collider.size = new Vector3(5.2f, 1.5f, 5.2f);
        }

        private static void CreatePlazaSign(
            Transform parent,
            Vector3 position,
            Material frame,
            Material accent)
        {
            GameObject sign = new GameObject("PlazaWayfindingSign");
            sign.transform.SetParent(parent, false);
            sign.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, -45f, 0f));
            EditorBuildUtility.CreateLocalBox(
                "Post", new Vector3(0f, 0.9f, 0f),
                new Vector3(0.18f, 1.8f, 0.18f), frame, sign.transform);
            EditorBuildUtility.CreateLocalBox(
                "Face", new Vector3(0f, 1.65f, 0f),
                new Vector3(2.15f, 1.35f, 0.16f), frame, sign.transform);
            EditorBuildUtility.CreateLocalBox(
                "RouteBar", new Vector3(0f, 1.88f, -0.10f),
                new Vector3(1.55f, 0.18f, 0.08f), accent, sign.transform);
            EditorBuildUtility.CreateLocalBox(
                "RouteDotLeft", new Vector3(-0.58f, 1.48f, -0.10f),
                new Vector3(0.32f, 0.32f, 0.08f), accent, sign.transform);
            EditorBuildUtility.CreateLocalBox(
                "RouteDotRight", new Vector3(0.10f, 1.48f, -0.10f),
                new Vector3(0.82f, 0.16f, 0.08f), accent, sign.transform);
            BoxCollider collider = sign.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 1.15f, 0f);
            collider.size = new Vector3(2.2f, 2.3f, 0.55f);
        }

        private static void CreateGardenShrubs(
            Transform parent,
            Vector3 gardenCenter,
            int gardenIndex,
            CityVisualSet visuals)
        {
            if (visuals == null
                || visuals.SurroundBushPrefabs == null
                || visuals.SurroundBushPrefabs.Length == 0)
            {
                return;
            }

            for (int i = 0; i < 2; i++)
            {
                GameObject prefab = visuals.SurroundBushPrefabs[
                    (gardenIndex * 2 + i) % visuals.SurroundBushPrefabs.Length];
                GameObject bush = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
                if (bush == null)
                {
                    continue;
                }
                bush.name = $"GardenShrub_{gardenIndex}_{i}";
                bush.transform.position = gardenCenter
                    + new Vector3(i == 0 ? -1.7f : 1.7f, 0.10f, 0f);
                bush.transform.rotation = Quaternion.Euler(0f, gardenIndex * 71f + i * 113f, 0f);
                bush.transform.localScale = Vector3.one * (0.78f + i * 0.08f);
            }
        }

        private static void CreateBench(
            Transform parent,
            Vector3 position,
            float yaw,
            Material seat,
            Material frame)
        {
            GameObject bench = new GameObject("PlazaBench");
            bench.transform.SetParent(parent, false);
            bench.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
            EditorBuildUtility.CreateLocalBox(
                "Seat", new Vector3(0f, 0.46f, 0f),
                new Vector3(2.1f, 0.12f, 0.62f), seat, bench.transform);
            EditorBuildUtility.CreateLocalBox(
                "Back", new Vector3(0f, 0.82f, -0.28f),
                new Vector3(2.1f, 0.58f, 0.10f), seat, bench.transform);
            EditorBuildUtility.CreateLocalBox(
                "Frame", new Vector3(0f, 0.23f, 0f),
                new Vector3(1.55f, 0.46f, 0.12f), frame, bench.transform);
            BoxCollider collider = bench.AddComponent<BoxCollider>();
            collider.center = new Vector3(0f, 0.48f, 0f);
            collider.size = new Vector3(2.15f, 0.96f, 0.82f);
        }

        private static void CreateTreePlanter(
            Transform parent,
            Vector3 position,
            int index,
            CityVisualSet visuals,
            Material planter,
            Material rim)
        {
            GameObject root = new GameObject($"PlazaTree_{index}");
            root.transform.SetParent(parent, false);
            root.transform.position = position;
            EditorBuildUtility.CreateLocalCylinder(
                "Planter", new Vector3(0f, 0.25f, 0f),
                new Vector3(1.8f, 0.25f, 1.8f), planter, root.transform);
            EditorBuildUtility.CreateLocalCylinder(
                "PlanterRim", new Vector3(0f, 0.53f, 0f),
                new Vector3(1.95f, 0.07f, 1.95f), rim, root.transform);

            if (visuals != null && visuals.TreePrefabs != null && visuals.TreePrefabs.Length > 0)
            {
                GameObject prefab = visuals.TreePrefabs[index % visuals.TreePrefabs.Length];
                GameObject tree = PrefabUtility.InstantiatePrefab(prefab, root.transform) as GameObject;
                if (tree != null)
                {
                    tree.transform.localPosition = new Vector3(0f, 0.55f, 0f);
                    tree.transform.localRotation = Quaternion.Euler(0f, index * 83f, 0f);
                    tree.transform.localScale = Vector3.one * 0.62f;
                }
            }
        }

        private static void AssignNamedRenderer(
            Transform root,
            string objectName,
            Material material)
        {
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                if (renderer.gameObject.name == objectName)
                {
                    renderer.sharedMaterial = material;
                }
            }
        }

        private static Material Material(string name, Color color, float smoothness)
        {
            float metallic = name.Contains("Accent") ? 0.45f : 0.15f;
            float adjustedSmoothness = name.Contains("Accent") ? 0.7f : smoothness;
            return EditorBuildUtility.GetOrCreateMaterial(name, color, adjustedSmoothness, metallic);
        }
    }
}
