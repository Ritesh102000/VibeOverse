using System;
using System.Collections.Generic;
using ObliteratusAI.Core;
using UnityEngine;
using UnityEngine.Rendering;

namespace ObliteratusAI.World
{
    /// <summary>
    /// Deterministically scatters low ground cover over the analytic terrain
    /// and renders it in culled GPU-instanced cells. No grass GameObjects are
    /// created, so density does not inflate the scene hierarchy or Transform
    /// update cost.
    /// </summary>
    [ExecuteAlways]
    [DisallowMultipleComponent]
    public sealed class GroundCoverRenderer : MonoBehaviour
    {
        private const int MaxInstancesPerDraw = 1023;

        [SerializeField] private GameObject[] grassPrefabs = Array.Empty<GameObject>();
        [SerializeField] private GameObject[] accentPrefabs = Array.Empty<GameObject>();
        [SerializeField] private int seed = 20260702;
        [SerializeField, Min(0)] private int targetInstanceCount = 76000;
        [SerializeField, Min(16f)] private float cellSize = 56f;
        [SerializeField, Min(32f)] private float drawDistance = 260f;

        private readonly List<DrawBatch> _batches = new List<DrawBatch>();
        private readonly Plane[] _frustumPlanes = new Plane[6];
        private Camera _gameCamera;
        private int _instanceCount;
        private bool _reportedBuild;

        public int InstanceCount => _instanceCount;
        public int BatchCount => _batches.Count;
        public int VisibleBatchCount { get; private set; }
        public int VisibleInstanceCount { get; private set; }

        public void Configure(
            GameObject[] grass,
            GameObject[] accents,
            int worldSeed,
            int targetCount = 76000,
            float spatialCellSize = 56f,
            float maximumDrawDistance = 260f)
        {
            grassPrefabs = grass ?? Array.Empty<GameObject>();
            accentPrefabs = accents ?? Array.Empty<GameObject>();
            seed = worldSeed;
            targetInstanceCount = Mathf.Max(0, targetCount);
            cellSize = Mathf.Max(16f, spatialCellSize);
            drawDistance = Mathf.Max(32f, maximumDrawDistance);
            RebuildBatches();
        }

        private void OnEnable()
        {
            RebuildBatches();
        }

        private void OnDisable()
        {
            _batches.Clear();
            _instanceCount = 0;
            _gameCamera = null;
            VisibleBatchCount = 0;
            VisibleInstanceCount = 0;
        }

        private void LateUpdate()
        {
            if (!Application.isPlaying)
            {
                return;
            }

            if (_gameCamera == null || !_gameCamera.isActiveAndEnabled)
            {
                _gameCamera = Camera.main;
            }

            DrawForCamera(_gameCamera);
        }

        private void OnRenderObject()
        {
            if (!Application.isPlaying)
            {
                DrawForCamera(Camera.current);
            }
        }

        private void OnValidate()
        {
            targetInstanceCount = Mathf.Max(0, targetInstanceCount);
            cellSize = Mathf.Max(16f, cellSize);
            drawDistance = Mathf.Max(32f, drawDistance);
            if (isActiveAndEnabled)
            {
                RebuildBatches();
            }
        }

        private void RebuildBatches()
        {
            _batches.Clear();
            _instanceCount = 0;

            if (targetInstanceCount <= 0 || !SystemInfo.supportsInstancing)
            {
                return;
            }

            List<SourceVariant> sources = new List<SourceVariant>();
            int grassSourceCount = AddSourceVariants(grassPrefabs, true, sources);
            int accentSourceCount = AddSourceVariants(accentPrefabs, false, sources);
            if (grassSourceCount == 0 && accentSourceCount == 0)
            {
                return;
            }

            TerrainSampler.SetSeed(seed);
            var matricesByBatch = new Dictionary<BatchKey, List<Matrix4x4>>();
            DeterministicRandom random = new DeterministicRandom(
                unchecked((uint)seed ^ 0x6a09e667u));
            int maxAttempts = Mathf.Max(targetInstanceCount * 8, 1000);

            for (int attempt = 0;
                 attempt < maxAttempts && _instanceCount < targetInstanceCount;
                 attempt++)
            {
                float margin = 18f;
                float x = random.Range(
                    -TerrainSampler.HalfWorld + margin,
                    TerrainSampler.HalfWorld - margin);
                float z = random.Range(
                    -TerrainSampler.HalfWorld + margin,
                    TerrainSampler.HalfWorld - margin);

                if (Mathf.Abs(x) <= TerrainSampler.CityEdge + 4f
                    && Mathf.Abs(z) <= TerrainSampler.CityEdge + 4f)
                {
                    continue;
                }

                TerrainSampler.TerrainSample sample = TerrainSampler.Sample(x, z);
                if (sample.Height < TerrainSampler.WaterLevel + 0.75f
                    || sample.RiverDist < 20f
                    || TerrainSampler.EastTrailMaskAt(x, z) > 0.12f)
                {
                    continue;
                }

                const float slopeSample = 1.5f;
                float slopeX = Mathf.Abs(
                    TerrainSampler.HeightAt(x + slopeSample, z)
                    - TerrainSampler.HeightAt(x - slopeSample, z))
                    / (slopeSample * 2f);
                float slopeZ = Mathf.Abs(
                    TerrainSampler.HeightAt(x, z + slopeSample)
                    - TerrainSampler.HeightAt(x, z - slopeSample))
                    / (slopeSample * 2f);
                float slope = Mathf.Max(slopeX, slopeZ);
                if (slope > 0.62f)
                {
                    continue;
                }

                float patchNoise = Noise.Fbm(
                    unchecked((uint)seed + 137u), x, z, 3, 1f / 34f) * 0.5f + 0.5f;
                float biomeDensity = 0.46f
                    + sample.MeadowMask * 0.36f
                    + sample.ForestMask * 0.20f
                    + sample.CityMask * 0.24f;
                float acceptance = Mathf.Clamp01(
                    biomeDensity * Mathf.Lerp(0.52f, 1.08f, patchNoise));
                if (random.NextFloat() > acceptance)
                {
                    continue;
                }

                float accentChance = Mathf.Lerp(
                    0.055f, 0.14f, Mathf.Clamp01(sample.MeadowMask + patchNoise * 0.35f));
                bool useAccent = accentSourceCount > 0
                    && (grassSourceCount == 0 || random.NextFloat() < accentChance);
                int sourceIndex = useAccent
                    ? grassSourceCount + random.NextInt(accentSourceCount)
                    : random.NextInt(grassSourceCount);
                SourceVariant source = sources[sourceIndex];

                float uniformScale = source.IsGrass
                    ? random.Range(0.78f, 1.34f)
                    : random.Range(0.82f, 1.22f);
                float heightScale = uniformScale * random.Range(0.90f, 1.14f);
                Vector3 surfaceNormal = TerrainSampler.SurfaceNormalAt(x, z);
                Quaternion surfaceRotation = Quaternion.FromToRotation(
                    Vector3.up,
                    Vector3.Slerp(Vector3.up, surfaceNormal, 0.90f).normalized);
                Matrix4x4 placement = Matrix4x4.TRS(
                    new Vector3(x, TerrainSampler.SurfaceHeightAt(x, z) - 0.012f, z),
                    surfaceRotation * Quaternion.Euler(0f, random.Range(0f, 360f), 0f),
                    new Vector3(uniformScale, heightScale, uniformScale));

                int cellX = Mathf.FloorToInt((x + TerrainSampler.HalfWorld) / cellSize);
                int cellZ = Mathf.FloorToInt((z + TerrainSampler.HalfWorld) / cellSize);
                for (int partIndex = 0; partIndex < source.Parts.Length; partIndex++)
                {
                    DrawPart part = source.Parts[partIndex];
                    BatchKey key = new BatchKey(cellX, cellZ, sourceIndex, partIndex);
                    if (!matricesByBatch.TryGetValue(key, out List<Matrix4x4> matrices))
                    {
                        matrices = new List<Matrix4x4>();
                        matricesByBatch.Add(key, matrices);
                    }
                    matrices.Add(placement * part.LocalMatrix);
                }

                _instanceCount++;
            }

            foreach (KeyValuePair<BatchKey, List<Matrix4x4>> pair in matricesByBatch)
            {
                SourceVariant source = sources[pair.Key.SourceIndex];
                DrawPart part = source.Parts[pair.Key.PartIndex];
                AddDrawBatches(part, pair.Value);
            }

            if (!_reportedBuild && _instanceCount > 0)
            {
                Debug.Log(
                    $"Ground cover prepared {_instanceCount} placements in "
                    + $"{_batches.Count} culled instancing batches.",
                    this);
                _reportedBuild = true;
            }
        }

        private int AddSourceVariants(
            GameObject[] prefabs,
            bool isGrass,
            List<SourceVariant> output)
        {
            int added = 0;
            if (prefabs == null)
            {
                return added;
            }

            foreach (GameObject prefab in prefabs)
            {
                if (prefab == null)
                {
                    continue;
                }

                List<DrawPart> parts = new List<DrawPart>();
                foreach (MeshFilter filter in prefab.GetComponentsInChildren<MeshFilter>(true))
                {
                    MeshRenderer renderer = filter.GetComponent<MeshRenderer>();
                    Mesh mesh = filter.sharedMesh;
                    if (renderer == null || mesh == null)
                    {
                        continue;
                    }

                    Material[] materials = renderer.sharedMaterials;
                    int partCount = Mathf.Min(mesh.subMeshCount, materials.Length);
                    Matrix4x4 localMatrix = RelativeMatrix(filter.transform, prefab.transform);
                    for (int subMesh = 0; subMesh < partCount; subMesh++)
                    {
                        Material material = materials[subMesh];
                        if (material == null)
                        {
                            continue;
                        }
                        material.enableInstancing = true;
                        parts.Add(new DrawPart(mesh, material, subMesh, localMatrix));
                    }
                }

                if (parts.Count == 0)
                {
                    continue;
                }

                output.Add(new SourceVariant(parts.ToArray(), isGrass));
                added++;
            }

            return added;
        }

        private void AddDrawBatches(DrawPart part, List<Matrix4x4> matrices)
        {
            for (int offset = 0; offset < matrices.Count; offset += MaxInstancesPerDraw)
            {
                int count = Mathf.Min(MaxInstancesPerDraw, matrices.Count - offset);
                Matrix4x4[] chunk = new Matrix4x4[count];
                matrices.CopyTo(offset, chunk, 0, count);

                Vector3 first = chunk[0].GetColumn(3);
                Bounds bounds = new Bounds(first, Vector3.one * 3f);
                for (int i = 1; i < count; i++)
                {
                    bounds.Encapsulate((Vector3)chunk[i].GetColumn(3));
                }
                bounds.Expand(4f);
                _batches.Add(new DrawBatch(
                    part.Mesh, part.Material, part.SubMeshIndex, chunk, count, bounds));
            }
        }

        private void DrawForCamera(Camera cameraToDraw)
        {
            if (cameraToDraw == null || _batches.Count == 0)
            {
                return;
            }

            GeometryUtility.CalculateFrustumPlanes(cameraToDraw, _frustumPlanes);
            Vector3 cameraPosition = cameraToDraw.transform.position;
            float maximumDistanceSq = drawDistance * drawDistance;
            int visibleBatches = 0;
            int visibleInstances = 0;

            foreach (DrawBatch batch in _batches)
            {
                if (batch.Bounds.SqrDistance(cameraPosition) > maximumDistanceSq
                    || !GeometryUtility.TestPlanesAABB(_frustumPlanes, batch.Bounds))
                {
                    continue;
                }

                Graphics.DrawMeshInstanced(
                    batch.Mesh,
                    batch.SubMeshIndex,
                    batch.Material,
                    batch.Matrices,
                    batch.Count,
                    null,
                    ShadowCastingMode.Off,
                    true,
                    gameObject.layer,
                    cameraToDraw,
                    LightProbeUsage.Off,
                    null);
                visibleBatches++;
                visibleInstances += batch.Count;
            }

            if (Application.isPlaying && cameraToDraw == _gameCamera)
            {
                VisibleBatchCount = visibleBatches;
                VisibleInstanceCount = visibleInstances;
            }
        }

        private static Matrix4x4 RelativeMatrix(Transform child, Transform root)
        {
            Matrix4x4 result = Matrix4x4.identity;
            Transform current = child;
            while (current != null && current != root)
            {
                result = Matrix4x4.TRS(
                    current.localPosition, current.localRotation, current.localScale) * result;
                current = current.parent;
            }
            return result;
        }

        private readonly struct SourceVariant
        {
            public readonly DrawPart[] Parts;
            public readonly bool IsGrass;

            public SourceVariant(DrawPart[] parts, bool isGrass)
            {
                Parts = parts;
                IsGrass = isGrass;
            }
        }

        private readonly struct DrawPart
        {
            public readonly Mesh Mesh;
            public readonly Material Material;
            public readonly int SubMeshIndex;
            public readonly Matrix4x4 LocalMatrix;

            public DrawPart(
                Mesh mesh,
                Material material,
                int subMeshIndex,
                Matrix4x4 localMatrix)
            {
                Mesh = mesh;
                Material = material;
                SubMeshIndex = subMeshIndex;
                LocalMatrix = localMatrix;
            }
        }

        private readonly struct BatchKey : IEquatable<BatchKey>
        {
            public readonly int CellX;
            public readonly int CellZ;
            public readonly int SourceIndex;
            public readonly int PartIndex;

            public BatchKey(int cellX, int cellZ, int sourceIndex, int partIndex)
            {
                CellX = cellX;
                CellZ = cellZ;
                SourceIndex = sourceIndex;
                PartIndex = partIndex;
            }

            public bool Equals(BatchKey other)
            {
                return CellX == other.CellX
                    && CellZ == other.CellZ
                    && SourceIndex == other.SourceIndex
                    && PartIndex == other.PartIndex;
            }

            public override bool Equals(object obj)
            {
                return obj is BatchKey other && Equals(other);
            }

            public override int GetHashCode()
            {
                unchecked
                {
                    int hash = CellX;
                    hash = (hash * 397) ^ CellZ;
                    hash = (hash * 397) ^ SourceIndex;
                    return (hash * 397) ^ PartIndex;
                }
            }
        }

        private sealed class DrawBatch
        {
            public readonly Mesh Mesh;
            public readonly Material Material;
            public readonly int SubMeshIndex;
            public readonly Matrix4x4[] Matrices;
            public readonly int Count;
            public readonly Bounds Bounds;

            public DrawBatch(
                Mesh mesh,
                Material material,
                int subMeshIndex,
                Matrix4x4[] matrices,
                int count,
                Bounds bounds)
            {
                Mesh = mesh;
                Material = material;
                SubMeshIndex = subMeshIndex;
                Matrices = matrices;
                Count = count;
                Bounds = bounds;
            }
        }
    }
}
