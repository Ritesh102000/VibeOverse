using System.Collections.Generic;
using ObliteratusAI.City;
using ObliteratusAI.Core;
using ObliteratusAI.World;
using UnityEditor;
using UnityEngine;

namespace ObliteratusAI.EditorTools
{
    /// <summary>
    /// Bakes the analytic terrain surround (hills, river, meadow), the water
    /// plane, and the seeded tree/rock scatter that replace the legacy
    /// OuterTerrain/WesternWater placeholder boxes. Chunk meshes get
    /// MeshColliders so the player can walk the hills. Everything is
    /// editor-baked; nothing here runs per-frame.
    /// </summary>
    internal static class LegacySurroundBuilder
    {
        public const int DefaultSeed = 20260702;

        private const int ChunksPerSide = 8;
        private const float ChunkSize = TerrainSampler.WorldSize / ChunksPerSide;
        private const string MeshFolder = "Assets/_Project/Art/City/Surround";
        private const string MaterialFolder = "Assets/_Project/Art/Materials";
        private const string TextureFolder = "Assets/_Project/Art/Textures";
        private const int SplatSize = 1024;
        private const int GroundDetailSize = 128;
        private const int MaxTrees = 1650;
        private const int MaxBushes = 1400;
        private const int MaxRocks = 260;

        private readonly struct GroveZone
        {
            public readonly Vector2 Center;
            public readonly float Radius;
            public readonly int TreeTarget;

            public GroveZone(float x, float z, float radius, int treeTarget)
            {
                Center = new Vector2(x, z);
                Radius = radius;
                TreeTarget = treeTarget;
            }
        }

        // Groves frame every major approach to the city without turning the
        // meadow and river into an undifferentiated forest carpet.
        private static readonly GroveZone[] GroveZones =
        {
            new GroveZone(-70f, -370f, 150f, 160),
            new GroveZone(-365f, 295f, 135f, 125),
            new GroveZone(300f, -285f, 130f, 95),
            new GroveZone(325f, 250f, 120f, 85),
            new GroveZone(55f, 365f, 115f, 65),
            new GroveZone(-350f, -170f, 105f, 50),
            new GroveZone(245f, 25f, 82f, 35),
            new GroveZone(-10f, 240f, 74f, 25),
            // The near-city greenbelt is deliberately composed as several
            // copses with sightline gaps, not a uniform perimeter wall.
            new GroveZone(215f, -92f, 62f, 74),
            new GroveZone(220f, 102f, 58f, 68),
            new GroveZone(-92f, 218f, 61f, 72),
            new GroveZone(98f, 224f, 56f, 62),
            new GroveZone(-96f, -222f, 64f, 76),
            new GroveZone(96f, -216f, 58f, 66),
            // Strong near-field masses make the landscape readable from the
            // east-side player spawn and the city ring road.
            new GroveZone(207f, 24f, 92f, 245),
            new GroveZone(30f, 205f, 82f, 175),
            new GroveZone(25f, -207f, 82f, 165)
        };

        // Deliberate silhouettes for the east-side city gateway. Broad
        // procedural scatter can leave an important camera view visually
        // empty even when the global instance count is high, so these anchors
        // are treated as authored composition rather than population data.
        private static readonly Vector2[] EastGatewayTreeAnchors =
        {
            EastGatewayAnchor(166f, 48f),
            EastGatewayAnchor(179f, 53f),
            EastGatewayAnchor(194f, 59f),
            EastGatewayAnchor(171f, 70f),
            EastGatewayAnchor(188f, 76f),
            EastGatewayAnchor(207f, 72f),
            EastGatewayAnchor(167f, 92f),
            EastGatewayAnchor(183f, 98f),
            EastGatewayAnchor(201f, 91f),
            EastGatewayAnchor(218f, 99f),
            EastGatewayAnchor(166f, 118f),
            EastGatewayAnchor(181f, 122f),
            EastGatewayAnchor(197f, 116f),
            EastGatewayAnchor(211f, 127f),
            EastGatewayAnchor(230f, 121f),
            EastGatewayAnchor(171f, 145f),
            EastGatewayAnchor(188f, 147f),
            EastGatewayAnchor(207f, 152f),
            EastGatewayAnchor(223f, 145f),
            EastGatewayAnchor(239f, 159f),
            EastGatewayAnchor(176f, 174f),
            EastGatewayAnchor(196f, 173f),
            EastGatewayAnchor(216f, 180f),
            EastGatewayAnchor(235f, 175f),
            EastGatewayAnchor(251f, 191f),
            EastGatewayAnchor(181f, 205f),
            EastGatewayAnchor(202f, 202f),
            EastGatewayAnchor(224f, 211f),
            EastGatewayAnchor(245f, 212f),
            EastGatewayAnchor(265f, 226f)
        };

        private static Vector2 EastGatewayAnchor(float legacyX, float z)
        {
            return new Vector2(legacyX + CityLayout.OuterStreet - 150f, z);
        }

        public static void Build(Transform parent, int seed)
        {
            Build(parent, seed, null, null, null, null, null);
        }

        public static void Build(
            Transform parent,
            int seed,
            GameObject[] preferredTrees,
            GameObject[] preferredBushes,
            GameObject[] preferredRocks,
            GameObject[] preferredGrass,
            GameObject[] preferredAccents)
        {
            TerrainSampler.SetSeed(seed);
            EditorBuildUtility.EnsureFolder(MeshFolder);

            GameObject root = new GameObject("Surround");
            root.transform.SetParent(parent, false);

            Material terrain = CreateTerrainMaterial(seed);
            BuildChunks(root.transform, terrain);
            BuildWater(root.transform);
            ScatterVegetation(
                root.transform,
                seed,
                preferredTrees,
                preferredBushes,
                preferredRocks,
                preferredGrass,
                preferredAccents);
        }

        private static void BuildChunks(Transform parent, Material terrainMaterial)
        {
            for (int cx = 0; cx < ChunksPerSide; cx++)
            {
                for (int cz = 0; cz < ChunksPerSide; cz++)
                {
                    float originX = -TerrainSampler.HalfWorld + cx * ChunkSize;
                    float originZ = -TerrainSampler.HalfWorld + cz * ChunkSize;

                    // Chunks fully under the city plateau are covered by the
                    // foundation slab; skip their geometry entirely.
                    if (IsInsideCity(originX, originZ)
                        && IsInsideCity(originX + ChunkSize, originZ + ChunkSize))
                    {
                        continue;
                    }

                    // Two-metre vertices retain the medium-scale berms and
                    // rolling ground instead of visually flattening them.
                    const int resolution = 65;

                    Mesh mesh = BuildChunkMesh(originX, originZ, resolution);
                    mesh = SaveMesh(mesh, $"{MeshFolder}/Chunk_{cx}_{cz}.asset");

                    GameObject chunk = new GameObject(
                        $"TerrainChunk_{cx}_{cz}", typeof(MeshFilter), typeof(MeshRenderer), typeof(MeshCollider));
                    chunk.transform.SetParent(parent, false);
                    chunk.GetComponent<MeshFilter>().sharedMesh = mesh;
                    chunk.GetComponent<MeshRenderer>().sharedMaterial = terrainMaterial;
                    chunk.GetComponent<MeshCollider>().sharedMesh = mesh;
                }
            }
        }

        private static bool IsInsideCity(float x, float z)
        {
            return Mathf.Abs(x) <= TerrainSampler.CityEdge && Mathf.Abs(z) <= TerrainSampler.CityEdge;
        }

        private static Mesh BuildChunkMesh(float originX, float originZ, int resolution)
        {
            float step = ChunkSize / (resolution - 1);
            Vector3[] vertices = new Vector3[resolution * resolution];
            Vector3[] normals = new Vector3[resolution * resolution];
            Vector2[] uvs = new Vector2[resolution * resolution];
            const float e = 1.5f;

            for (int iz = 0; iz < resolution; iz++)
            {
                for (int ix = 0; ix < resolution; ix++)
                {
                    float x = originX + ix * step;
                    float z = originZ + iz * step;
                    TerrainSampler.TerrainSample sample = TerrainSampler.Sample(x, z);
                    // Dip the apron slightly under the foundation slab so the
                    // co-planar region cannot z-fight with it.
                    float height = sample.Height - sample.CityMask * 0.2f;
                    int index = iz * resolution + ix;
                    vertices[index] = new Vector3(x, height, z);
                    float hl = TerrainSampler.HeightAt(x - e, z);
                    float hr = TerrainSampler.HeightAt(x + e, z);
                    float hd = TerrainSampler.HeightAt(x, z - e);
                    float hu = TerrainSampler.HeightAt(x, z + e);
                    normals[index] = new Vector3(hl - hr, 2f * e, hd - hu).normalized;
                    uvs[index] = new Vector2(
                        x / TerrainSampler.WorldSize + 0.5f,
                        z / TerrainSampler.WorldSize + 0.5f);
                }
            }

            int quads = (resolution - 1) * (resolution - 1);
            int[] triangles = new int[quads * 6];
            int t = 0;
            for (int iz = 0; iz < resolution - 1; iz++)
            {
                for (int ix = 0; ix < resolution - 1; ix++)
                {
                    int i00 = iz * resolution + ix;
                    int i10 = i00 + 1;
                    int i01 = i00 + resolution;
                    int i11 = i01 + 1;
                    triangles[t++] = i00;
                    triangles[t++] = i01;
                    triangles[t++] = i11;
                    triangles[t++] = i00;
                    triangles[t++] = i11;
                    triangles[t++] = i10;
                }
            }

            Mesh mesh = new Mesh { name = "TerrainChunk" };
            mesh.vertices = vertices;
            mesh.normals = normals;
            mesh.uv = uvs;
            mesh.triangles = triangles;
            mesh.RecalculateBounds();
            return mesh;
        }

        /// <summary>
        /// The legacy terrain used per-vertex colors; URP/Lit has no vertex
        /// color path, so the same color ramp is baked into one world-space
        /// splat texture (2 m/texel) shared by every chunk.
        /// </summary>
        private static Material CreateTerrainMaterial(int seed)
        {
            EditorBuildUtility.EnsureFolder(TextureFolder);
            string texturePath = $"{TextureFolder}/T_SurroundSplat.asset";
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(texturePath);
            if (texture != null
                && (texture.width != SplatSize || texture.height != SplatSize))
            {
                AssetDatabase.DeleteAsset(texturePath);
                texture = null;
            }
            bool created = texture == null;
            if (created)
            {
                texture = new Texture2D(SplatSize, SplatSize, TextureFormat.RGBA32, true)
                {
                    name = "T_SurroundSplat",
                    wrapMode = TextureWrapMode.Clamp,
                    filterMode = FilterMode.Trilinear,
                    anisoLevel = 2
                };
            }

            const float e = 1.5f;
            Color32[] pixels = new Color32[SplatSize * SplatSize];
            for (int pz = 0; pz < SplatSize; pz++)
            {
                for (int px = 0; px < SplatSize; px++)
                {
                    float x = (px / (float)(SplatSize - 1) - 0.5f) * TerrainSampler.WorldSize;
                    float z = (pz / (float)(SplatSize - 1) - 0.5f) * TerrainSampler.WorldSize;
                    TerrainSampler.TerrainSample sample = TerrainSampler.Sample(x, z);
                    float slope = Mathf.Max(
                        Mathf.Abs(TerrainSampler.HeightAt(x + e, z) - TerrainSampler.HeightAt(x - e, z)),
                        Mathf.Abs(TerrainSampler.HeightAt(x, z + e) - TerrainSampler.HeightAt(x, z - e)))
                        / (2f * e);
                    pixels[pz * SplatSize + px] = TerrainSampler.ColorAt(sample, x, z, slope);
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply(true, false);
            if (created)
            {
                AssetDatabase.CreateAsset(texture, texturePath);
            }
            else
            {
                EditorUtility.SetDirty(texture);
            }

            Texture2D detail = CreateGroundDetailTexture(seed);
            EditorBuildUtility.EnsureFolder(MaterialFolder);
            string materialPath = $"{MaterialFolder}/M_SurroundTerrain.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
            Shader shader = Shader.Find("OBLITERATUS AI/Stylized Terrain Lit");
            if (shader == null)
            {
                shader = Shader.Find("Universal Render Pipeline/Lit");
                Debug.LogWarning(
                    "Stylized terrain shader is unavailable; using URP Lit fallback.");
            }
            if (material == null)
            {
                material = new Material(shader) { name = "M_SurroundTerrain" };
                AssetDatabase.CreateAsset(material, materialPath);
            }
            else
            {
                material.shader = shader;
            }
            material.SetTexture("_BaseMap", texture);
            if (material.HasProperty("_DetailMap"))
            {
                material.SetTexture("_DetailMap", detail);
                material.SetFloat("_DetailTiling", 128f);
                material.SetFloat("_DetailStrength", 0.15f);
                material.SetFloat("_NormalStrength", 0.32f);
            }
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Smoothness", 0.07f);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Texture2D CreateGroundDetailTexture(int seed)
        {
            string path = $"{TextureFolder}/T_StylizedGroundDetail.asset";
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture != null
                && (texture.width != GroundDetailSize || texture.height != GroundDetailSize))
            {
                AssetDatabase.DeleteAsset(path);
                texture = null;
            }

            bool created = texture == null;
            if (created)
            {
                texture = new Texture2D(
                    GroundDetailSize, GroundDetailSize, TextureFormat.RGB24, true)
                {
                    name = "T_StylizedGroundDetail",
                    wrapMode = TextureWrapMode.Repeat,
                    filterMode = FilterMode.Trilinear,
                    anisoLevel = 2
                };
            }

            Color32[] pixels = new Color32[GroundDetailSize * GroundDetailSize];
            uint baseSeed = unchecked((uint)seed ^ 0x85ebca6bu);
            for (int y = 0; y < GroundDetailSize; y++)
            {
                float v = y / (float)(GroundDetailSize - 1);
                for (int x = 0; x < GroundDetailSize; x++)
                {
                    float u = x / (float)(GroundDetailSize - 1);
                    float red = PeriodicDetail(baseSeed, u, v, 16, 5);
                    float green = PeriodicDetail(baseSeed + 101u, u, v, 11, 4);
                    float blue = PeriodicDetail(baseSeed + 307u, u, v, 23, 6);
                    pixels[y * GroundDetailSize + x] = new Color(
                        red * 0.5f + 0.5f,
                        green * 0.5f + 0.5f,
                        blue * 0.5f + 0.5f,
                        1f);
                }
            }

            texture.SetPixels32(pixels);
            texture.Apply(true, false);
            if (created)
            {
                AssetDatabase.CreateAsset(texture, path);
            }
            else
            {
                EditorUtility.SetDirty(texture);
            }
            return texture;
        }

        private static float PeriodicDetail(
            uint seed,
            float u,
            float v,
            int coarsePeriod,
            int finePeriod)
        {
            float coarse = PeriodicValueNoise(
                seed, u * coarsePeriod, v * coarsePeriod, coarsePeriod);
            float fine = PeriodicValueNoise(
                seed + 47u, u * finePeriod, v * finePeriod, finePeriod);
            return coarse * 0.7f + fine * 0.3f;
        }

        private static float PeriodicValueNoise(
            uint seed,
            float x,
            float z,
            int period)
        {
            int ix = Mathf.FloorToInt(x);
            int iz = Mathf.FloorToInt(z);
            int ix0 = PositiveModulo(ix, period);
            int iz0 = PositiveModulo(iz, period);
            int ix1 = PositiveModulo(ix + 1, period);
            int iz1 = PositiveModulo(iz + 1, period);
            float fx = SmoothFade(x - ix);
            float fz = SmoothFade(z - iz);
            float a = Noise.Hash2(seed, ix0, iz0);
            float b = Noise.Hash2(seed, ix1, iz0);
            float c = Noise.Hash2(seed, ix0, iz1);
            float d = Noise.Hash2(seed, ix1, iz1);
            float value = a + (b - a) * fx + (c - a) * fz
                + (a - b - c + d) * fx * fz;
            return value * 2f - 1f;
        }

        private static int PositiveModulo(int value, int modulus)
        {
            int result = value % modulus;
            return result < 0 ? result + modulus : result;
        }

        private static float SmoothFade(float value)
        {
            return value * value * (3f - 2f * value);
        }

        private static void BuildWater(Transform parent)
        {
            Material water = EditorBuildUtility.GetOrCreateMaterial(
                "M_LegacyWater", new Color(0.24f, 0.49f, 0.65f, 0.72f), 0.85f);
            water.SetFloat("_Surface", 1f);
            water.SetFloat("_ZWrite", 0f);
            water.renderQueue = 3000;
            EditorUtility.SetDirty(water);

            GameObject plane = GameObject.CreatePrimitive(PrimitiveType.Cube);
            plane.name = "Water";
            plane.transform.SetParent(parent, false);
            plane.transform.localPosition = new Vector3(0f, TerrainSampler.WaterLevel - 0.04f, 0f);
            plane.transform.localScale = new Vector3(
                TerrainSampler.WorldSize, 0.08f, TerrainSampler.WorldSize);
            plane.GetComponent<Renderer>().sharedMaterial = water;
            Object.DestroyImmediate(plane.GetComponent<Collider>());
        }

        private static void ScatterVegetation(
            Transform parent,
            int seed,
            GameObject[] preferredTrees,
            GameObject[] preferredBushes,
            GameObject[] preferredRocks,
            GameObject[] preferredGrass,
            GameObject[] preferredAccents)
        {
            GameObject[] treePrefabs = HasPrefabs(preferredTrees)
                ? preferredTrees
                : TreeMeshBaker.EnsureTreePrefabs(seed);
            GameObject[] rockPrefabs = HasPrefabs(preferredRocks)
                ? preferredRocks
                : new[] { TreeMeshBaker.EnsureRockPrefab() };

            Transform trees = new GameObject("Trees").transform;
            trees.SetParent(parent, false);
            List<Placement> treePlacements = ScatterTrees(seed);
            for (int i = 0; i < treePlacements.Count; i++)
            {
                PlaceInstance(treePrefabs[i % treePrefabs.Length], trees, treePlacements[i], $"Tree_{i}");
            }

            int bushCount = 0;
            if (HasPrefabs(preferredBushes))
            {
                Transform bushes = new GameObject("Bushes").transform;
                bushes.SetParent(parent, false);
                List<Placement> bushPlacements = ScatterBushes(seed);
                bushCount = bushPlacements.Count;
                for (int i = 0; i < bushPlacements.Count; i++)
                {
                    PlaceInstance(
                        preferredBushes[i % preferredBushes.Length],
                        bushes,
                        bushPlacements[i],
                        $"Bush_{i}");
                }
            }

            Transform rocks = new GameObject("Rocks").transform;
            rocks.SetParent(parent, false);
            List<Placement> rockPlacements = ScatterRocks(seed);
            for (int i = 0; i < rockPlacements.Count; i++)
            {
                PlaceInstance(rockPrefabs[i % rockPrefabs.Length], rocks, rockPlacements[i], $"Rock_{i}");
            }

            if (HasPrefabs(preferredGrass))
            {
                GameObject groundCover = new GameObject("GroundCover");
                groundCover.transform.SetParent(parent, false);
                groundCover.AddComponent<GroundCoverRenderer>().Configure(
                    preferredGrass,
                    preferredAccents,
                    seed,
                    targetCount: 76000,
                    spatialCellSize: 56f,
                    maximumDrawDistance: 260f);
            }

            GatewayCounts gateway = BuildEastGatewayNature(
                parent,
                seed,
                treePrefabs,
                preferredBushes,
                rockPrefabs,
                preferredGrass,
                preferredAccents);

            Debug.Log(
                $"Outskirts vegetation placed {treePlacements.Count} trees, "
                + $"{bushCount} bushes, "
                + $"and {rockPlacements.Count} rocks; east gateway composed with "
                + $"{gateway.Trees} trees, {gateway.Bushes} bushes, "
                + $"{gateway.Rocks} rocks, and {gateway.Cover} visible cover clumps.");
        }

        private static bool HasPrefabs(GameObject[] prefabs)
        {
            return prefabs != null && prefabs.Length > 0;
        }

        private struct Placement
        {
            public Vector3 Position;
            public float Yaw;
            public float Scale;
            public Vector3 SurfaceNormal;
        }

        private readonly struct GatewayCounts
        {
            public readonly int Trees;
            public readonly int Bushes;
            public readonly int Rocks;
            public readonly int Cover;

            public GatewayCounts(int trees, int bushes, int rocks, int cover)
            {
                Trees = trees;
                Bushes = bushes;
                Rocks = rocks;
                Cover = cover;
            }
        }

        private static void PlaceInstance(GameObject prefab, Transform parent, Placement p, string name)
        {
            GameObject instance = PrefabUtility.InstantiatePrefab(prefab, parent) as GameObject;
            if (instance == null)
            {
                return;
            }
            instance.name = name;
            Quaternion yaw = Quaternion.Euler(0f, p.Yaw * Mathf.Rad2Deg, 0f);
            Quaternion rotation = p.SurfaceNormal.sqrMagnitude > 0.5f
                ? Quaternion.FromToRotation(Vector3.up, p.SurfaceNormal.normalized) * yaw
                : yaw;
            instance.transform.SetPositionAndRotation(
                p.Position, rotation);
            instance.transform.localScale = Vector3.one * p.Scale;
        }

        private static Vector3 SurfacePosition(float x, float z, float sink)
        {
            return new Vector3(x, TerrainSampler.SurfaceHeightAt(x, z) - sink, z);
        }

        private static Vector3 SurfaceNormal(float x, float z, float alignment)
        {
            return Vector3.Slerp(
                Vector3.up,
                TerrainSampler.SurfaceNormalAt(x, z),
                Mathf.Clamp01(alignment)).normalized;
        }

        private static GatewayCounts BuildEastGatewayNature(
            Transform parent,
            int seed,
            GameObject[] treePrefabs,
            GameObject[] bushPrefabs,
            GameObject[] rockPrefabs,
            GameObject[] grassPrefabs,
            GameObject[] accentPrefabs)
        {
            Transform root = new GameObject("EastGatewayNature").transform;
            root.SetParent(parent, false);

            Transform treeRoot = new GameObject("Trees").transform;
            treeRoot.SetParent(root, false);
            Transform bushRoot = new GameObject("Bushes").transform;
            bushRoot.SetParent(root, false);
            Transform rockRoot = new GameObject("Rocks").transform;
            rockRoot.SetParent(root, false);
            Transform coverRoot = new GameObject("NearFieldCover").transform;
            coverRoot.SetParent(root, false);

            DeterministicRandom random = new DeterministicRandom(
                unchecked((uint)seed ^ 0xe4516a7u));
            int treeCount = 0;
            for (int i = 0; i < EastGatewayTreeAnchors.Length; i++)
            {
                Vector2 anchor = EastGatewayTreeAnchors[i];
                if (TerrainSampler.EastTrailMaskAt(anchor.x, anchor.y) > 0.16f)
                {
                    anchor.x += 9f;
                }
                PlaceInstance(
                    treePrefabs[i % treePrefabs.Length],
                    treeRoot,
                    new Placement
                    {
                        Position = SurfacePosition(anchor.x, anchor.y, 0.045f),
                        Yaw = random.NextFloat() * Mathf.PI * 2f,
                        Scale = 0.88f + random.NextFloat() * 0.30f
                    },
                    $"GatewayTree_{i}");
                treeCount++;
            }

            List<Placement> bushPlacements = new List<Placement>();
            if (HasPrefabs(bushPrefabs))
            {
                const int targetBushes = 180;
                for (int attempt = 0;
                     attempt < targetBushes * 18 && bushPlacements.Count < targetBushes;
                     attempt++)
                {
                    Vector2 anchor = EastGatewayTreeAnchors[
                        random.NextInt(EastGatewayTreeAnchors.Length)];
                    float angle = random.NextFloat() * Mathf.PI * 2f;
                    float radius = 2.5f + Mathf.Sqrt(random.NextFloat()) * 11f;
                    float x = anchor.x + Mathf.Cos(angle) * radius;
                    float z = anchor.y + Mathf.Sin(angle) * radius;
                    TerrainSampler.TerrainSample sample = TerrainSampler.Sample(x, z);
                    if (!IsOutsideCityFootprint(x, z, 6f)
                        || sample.Height < TerrainSampler.WaterLevel + 0.8f
                        || TerrainSampler.EastTrailMaskAt(x, z) > 0.18f
                        || TerrainSlopeAt(x, z) > 0.85f
                        || !IsFarEnough(bushPlacements, x, z, 1.35f))
                    {
                        continue;
                    }
                    bushPlacements.Add(new Placement
                    {
                        Position = SurfacePosition(x, z, 0.018f),
                        Yaw = random.NextFloat() * Mathf.PI * 2f,
                        Scale = 0.72f + random.NextFloat() * 0.58f,
                        SurfaceNormal = SurfaceNormal(x, z, 0.35f)
                    });
                }

                for (int i = 0; i < bushPlacements.Count; i++)
                {
                    PlaceInstance(
                        bushPrefabs[i % bushPrefabs.Length],
                        bushRoot,
                        bushPlacements[i],
                        $"GatewayBush_{i}");
                }
            }

            List<Placement> rockPlacements = new List<Placement>();
            if (HasPrefabs(rockPrefabs))
            {
                const int targetRocks = 36;
                for (int attempt = 0;
                     attempt < targetRocks * 24 && rockPlacements.Count < targetRocks;
                     attempt++)
                {
                    Vector2 anchor = EastGatewayTreeAnchors[
                        random.NextInt(EastGatewayTreeAnchors.Length)];
                    float angle = random.NextFloat() * Mathf.PI * 2f;
                    float radius = 4f + Mathf.Sqrt(random.NextFloat()) * 16f;
                    float x = anchor.x + Mathf.Cos(angle) * radius;
                    float z = anchor.y + Mathf.Sin(angle) * radius;
                    TerrainSampler.TerrainSample sample = TerrainSampler.Sample(x, z);
                    if (!IsOutsideCityFootprint(x, z, 6f)
                        || sample.Height < TerrainSampler.WaterLevel + 0.8f
                        || TerrainSampler.EastTrailMaskAt(x, z) > 0.22f
                        || TerrainSlopeAt(x, z) > 0.95f
                        || !IsFarEnough(rockPlacements, x, z, 4.2f))
                    {
                        continue;
                    }
                    rockPlacements.Add(new Placement
                    {
                        Position = SurfacePosition(x, z, 0.10f),
                        Yaw = random.NextFloat() * Mathf.PI * 2f,
                        Scale = 0.55f + random.NextFloat() * 0.82f,
                        SurfaceNormal = SurfaceNormal(x, z, 0.82f)
                    });
                }

                for (int i = 0; i < rockPlacements.Count; i++)
                {
                    PlaceInstance(
                        rockPrefabs[i % rockPrefabs.Length],
                        rockRoot,
                        rockPlacements[i],
                        $"GatewayRock_{i}");
                }
            }

            int coverCount = 0;
            if (HasPrefabs(grassPrefabs))
            {
                const int targetCover = 1200;
                int grassCount = grassPrefabs.Length;
                int accentCount = HasPrefabs(accentPrefabs) ? accentPrefabs.Length : 0;
                for (int attempt = 0; attempt < targetCover * 14 && coverCount < targetCover; attempt++)
                {
                    Vector2 anchor = EastGatewayTreeAnchors[
                        random.NextInt(EastGatewayTreeAnchors.Length)];
                    float angle = random.NextFloat() * Mathf.PI * 2f;
                    float radius = Mathf.Sqrt(random.NextFloat()) * 18f;
                    float x = anchor.x + Mathf.Cos(angle) * radius;
                    float z = anchor.y + Mathf.Sin(angle) * radius;
                    TerrainSampler.TerrainSample sample = TerrainSampler.Sample(x, z);
                    if (!IsOutsideCityFootprint(x, z, 5f)
                        || sample.Height < TerrainSampler.WaterLevel + 0.65f
                        || TerrainSampler.EastTrailMaskAt(x, z) > 0.12f
                        || TerrainSlopeAt(x, z) > 0.78f)
                    {
                        continue;
                    }

                    bool useAccent = accentCount > 0 && random.NextFloat() < 0.13f;
                    GameObject[] source = useAccent ? accentPrefabs : grassPrefabs;
                    int variant = random.NextInt(useAccent ? accentCount : grassCount);
                    PlaceInstance(
                        source[variant],
                        coverRoot,
                        new Placement
                        {
                            Position = SurfacePosition(x, z, 0.012f),
                            Yaw = random.NextFloat() * Mathf.PI * 2f,
                            Scale = useAccent
                                ? 0.78f + random.NextFloat() * 0.55f
                                : 0.92f + random.NextFloat() * 0.66f,
                            SurfaceNormal = SurfaceNormal(x, z, 0.90f)
                        },
                        useAccent
                            ? $"GatewayAccent_{coverCount}"
                            : $"GatewayGrass_{coverCount}");
                    coverCount++;
                }
            }

            return new GatewayCounts(
                treeCount,
                bushPlacements.Count,
                rockPlacements.Count,
                coverCount);
        }

        private static List<Placement> ScatterTrees(int seed)
        {
            List<Placement> output = new List<Placement>();
            DeterministicRandom rand = new DeterministicRandom(unchecked((uint)seed ^ 0x51ab3eu));
            foreach (GroveZone zone in GroveZones)
            {
                int placedInZone = 0;
                int attempts = zone.TreeTarget * 22;
                for (int i = 0;
                     i < attempts
                     && placedInZone < zone.TreeTarget
                     && output.Count < MaxTrees;
                     i++)
                {
                    float ang = rand.NextFloat() * Mathf.PI * 2f;
                    float rad = Mathf.Sqrt(rand.NextFloat()) * zone.Radius;
                    float x = zone.Center.x + Mathf.Cos(ang) * rad;
                    float z = zone.Center.y + Mathf.Sin(ang) * rad;
                    if (Mathf.Abs(x) > TerrainSampler.HalfWorld - 30f
                        || Mathf.Abs(z) > TerrainSampler.HalfWorld - 30f)
                    {
                        continue;
                    }
                    TerrainSampler.TerrainSample s = TerrainSampler.Sample(x, z);
                    if (!IsOutsideCityFootprint(x, z, 10f)
                        || s.RiverDist < 22f
                        || TerrainSampler.EastTrailMaskAt(x, z) > 0.16f
                        || s.Height < TerrainSampler.WaterLevel + 1.2f
                        || s.Height > 62f
                        || TerrainSlopeAt(x, z) > 0.92f)
                    {
                        continue;
                    }

                    float clusterNoise = Noise.Fbm(
                        unchecked((uint)seed + 211u), x, z, 3, 1f / 42f) * 0.5f + 0.5f;
                    float centerDensity = 1f - Mathf.Clamp01(rad / zone.Radius);
                    float acceptance = Mathf.Lerp(0.46f, 0.92f, centerDensity)
                        * Mathf.Lerp(0.62f, 1.08f, clusterNoise);
                    if (rand.NextFloat() > acceptance
                        || !IsFarEnough(output, x, z, 3.75f))
                    {
                        continue;
                    }

                    output.Add(new Placement
                    {
                        Position = SurfacePosition(x, z, 0.045f),
                        Yaw = rand.NextFloat() * Mathf.PI * 2f,
                        Scale = 0.84f + rand.NextFloat() * 0.48f
                    });
                    placedInZone++;
                }
            }

            // A small number of lone trees gives the open meadow readable
            // landmarks without undoing the grove/clearing composition.
            for (int i = 0; i < 2600 && output.Count < MaxTrees; i++)
            {
                float x = (rand.NextFloat() * 2f - 1f) * (TerrainSampler.HalfWorld - 60f);
                float z = (rand.NextFloat() * 2f - 1f) * (TerrainSampler.HalfWorld - 60f);
                if (GroveInfluence(x, z) > 0.16f
                    || Noise.ValueNoise2(
                        unchecked((uint)seed ^ 0x77f1u), x / 150f, z / 150f) < 0.30f)
                {
                    continue;
                }
                TerrainSampler.TerrainSample s = TerrainSampler.Sample(x, z);
                if (!IsOutsideCityFootprint(x, z, 12f) || s.RiverDist < 24f)
                {
                    continue;
                }
                if (s.Height < TerrainSampler.WaterLevel + 1.2f
                    || TerrainSampler.EastTrailMaskAt(x, z) > 0.16f
                    || s.Height > 52f
                    || TerrainSlopeAt(x, z) > 0.72f)
                {
                    continue;
                }
                if (rand.NextFloat() > 0.30f || !IsFarEnough(output, x, z, 9f))
                {
                    continue;
                }
                output.Add(new Placement
                {
                    Position = SurfacePosition(x, z, 0.045f),
                    Yaw = rand.NextFloat() * Mathf.PI * 2f,
                    Scale = 0.90f + rand.NextFloat() * 0.42f
                });
            }
            return output;
        }

        private static List<Placement> ScatterRocks(int seed)
        {
            List<Placement> output = new List<Placement>();
            DeterministicRandom rand = new DeterministicRandom(unchecked((uint)seed ^ 0x0dd5c4u));
            for (int i = 0; i < 2800 && output.Count < MaxRocks; i++)
            {
                float x = (rand.NextFloat() * 2f - 1f) * (TerrainSampler.HalfWorld - 40f);
                float z = (rand.NextFloat() * 2f - 1f) * (TerrainSampler.HalfWorld - 40f);
                TerrainSampler.TerrainSample s = TerrainSampler.Sample(x, z);
                bool nearRiver = s.RiverDist < 55f;
                float placementWeight = s.HillMask * 0.62f
                    + (nearRiver ? 0.48f : 0f)
                    + GroveInfluence(x, z) * 0.18f;
                if (placementWeight < 0.18f)
                {
                    continue;
                }
                if (!IsOutsideCityFootprint(x, z, 9f)
                    || s.Height < TerrainSampler.WaterLevel - 1.5f
                    || TerrainSampler.EastTrailMaskAt(x, z) > 0.20f
                    || s.RiverDist < 10f)
                {
                    continue;
                }
                if (rand.NextFloat() > Mathf.Clamp01(placementWeight)
                    || !IsFarEnough(output, x, z, 2.6f))
                {
                    continue;
                }
                output.Add(new Placement
                {
                    Position = SurfacePosition(x, z, 0.10f),
                    Yaw = rand.NextFloat() * Mathf.PI * 2f,
                    Scale = 0.55f + rand.NextFloat() * 1.18f,
                    SurfaceNormal = SurfaceNormal(x, z, 0.82f)
                });
            }
            return output;
        }

        private static List<Placement> ScatterBushes(int seed)
        {
            List<Placement> output = new List<Placement>();
            DeterministicRandom rand = new DeterministicRandom(unchecked((uint)seed ^ 0xb45a91u));
            for (int i = 0; i < 9800 && output.Count < MaxBushes; i++)
            {
                float x = (rand.NextFloat() * 2f - 1f) * (TerrainSampler.HalfWorld - 35f);
                float z = (rand.NextFloat() * 2f - 1f) * (TerrainSampler.HalfWorld - 35f);
                TerrainSampler.TerrainSample sample = TerrainSampler.Sample(x, z);
                float vegetationMask = Mathf.Max(sample.ForestMask, GroveInfluence(x, z));
                if (vegetationMask < 0.10f || !IsOutsideCityFootprint(x, z, 7f))
                {
                    continue;
                }
                if (sample.Height < TerrainSampler.WaterLevel + 0.8f
                    || sample.Height > 58f
                    || sample.RiverDist < 17f
                    || TerrainSampler.EastTrailMaskAt(x, z) > 0.16f
                    || TerrainSlopeAt(x, z) > 0.82f)
                {
                    continue;
                }
                if (rand.NextFloat() > vegetationMask * 0.78f
                    || !IsFarEnough(output, x, z, 1.45f))
                {
                    continue;
                }

                output.Add(new Placement
                {
                    Position = SurfacePosition(x, z, 0.018f),
                    Yaw = rand.NextFloat() * Mathf.PI * 2f,
                    Scale = 0.66f + rand.NextFloat() * 0.62f,
                    SurfaceNormal = SurfaceNormal(x, z, 0.35f)
                });
            }
            return output;
        }

        private static float GroveInfluence(float x, float z)
        {
            float strongest = 0f;
            foreach (GroveZone zone in GroveZones)
            {
                float distance = Vector2.Distance(new Vector2(x, z), zone.Center);
                float influence = 1f - Noise.Smoothstep(
                    zone.Radius * 0.58f, zone.Radius * 1.08f, distance);
                strongest = Mathf.Max(strongest, influence);
            }
            return strongest;
        }

        private static bool IsOutsideCityFootprint(float x, float z, float margin)
        {
            float edge = TerrainSampler.CityEdge + margin;
            return Mathf.Abs(x) > edge || Mathf.Abs(z) > edge;
        }

        private static bool IsFarEnough(
            List<Placement> placements,
            float x,
            float z,
            float minimumDistance)
        {
            float minimumDistanceSq = minimumDistance * minimumDistance;
            for (int i = 0; i < placements.Count; i++)
            {
                float dx = placements[i].Position.x - x;
                float dz = placements[i].Position.z - z;
                if (dx * dx + dz * dz < minimumDistanceSq)
                {
                    return false;
                }
            }
            return true;
        }

        private static float TerrainSlopeAt(float x, float z)
        {
            const float sampleDistance = 1.5f;
            float slopeX = Mathf.Abs(
                TerrainSampler.HeightAt(x + sampleDistance, z)
                - TerrainSampler.HeightAt(x - sampleDistance, z))
                / (sampleDistance * 2f);
            float slopeZ = Mathf.Abs(
                TerrainSampler.HeightAt(x, z + sampleDistance)
                - TerrainSampler.HeightAt(x, z - sampleDistance))
                / (sampleDistance * 2f);
            return Mathf.Max(slopeX, slopeZ);
        }

        private static Mesh SaveMesh(Mesh mesh, string path)
        {
            Mesh existing = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (existing == null)
            {
                AssetDatabase.CreateAsset(mesh, path);
                return mesh;
            }
            EditorUtility.CopySerialized(mesh, existing);
            Object.DestroyImmediate(mesh);
            return existing;
        }
    }
}
