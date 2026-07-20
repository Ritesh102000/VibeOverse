using ObliteratusAI.City;
using ObliteratusAI.Core;
using UnityEngine;

namespace ObliteratusAI.World
{
    /// <summary>
    /// Analytic heightfield for the terrain surrounding the downtown grid.
    /// Ported from the legacy village terrain.ts and re-centered on the Unity
    /// world: the city rectangle sits flat at y=0, the world is compressed
    /// from 2 km to 1 km, and the river hugs the city's west edge where the
    /// old WesternWater strip was. Pure function of (seed, x, z).
    /// </summary>
    public static class TerrainSampler
    {
        public const float WorldSize = 1024f;
        public const float HalfWorld = WorldSize * 0.5f;
        public const float WaterLevel = -2.5f;
        public const float SurfaceGridStep = 2f;

        /// <summary>Half-extent of the flat city plateau under the foundation.</summary>
        public const float CityEdge = CityLayout.FoundationHalfExtent;
        public const float CityBlendDistance = 32f;

        // Zone centers, compressed from the legacy village layout.
        private static readonly Vector2 HillZone = new Vector2(330f, -330f);
        private static readonly Vector2 MeadowZone = new Vector2(60f, 380f);
        private static readonly Vector2 ForestNorth = new Vector2(-60f, -370f);
        private static readonly Vector2 ForestSouthwest = new Vector2(-370f, 300f);

        // River runs north to south just west of the city plateau.
        private static readonly Vector2[] River =
        {
            new Vector2(-195f, -512f),
            new Vector2(-205f, -350f),
            new Vector2(-215f, -180f),
            new Vector2(-200f, 0f),
            new Vector2(-195f, 180f),
            new Vector2(-210f, 350f),
            new Vector2(-200f, 512f)
        };

        // A readable pedestrian trail starts at the east city gateway and
        // winds into the first greenbelt. It gives the outskirts purpose and
        // a clear invitation to leave the road grid.
        private static readonly Vector2[] EastTrail =
        {
            new Vector2(173f, 20f),
            new Vector2(186f, 42f),
            new Vector2(198f, 68f),
            new Vector2(196f, 96f),
            new Vector2(209f, 126f),
            new Vector2(222f, 155f),
            new Vector2(241f, 184f),
            new Vector2(253f, 216f),
            new Vector2(273f, 247f),
            new Vector2(295f, 272f)
        };

        private static uint _seed = 20260702;

        public static void SetSeed(int seed)
        {
            _seed = unchecked((uint)seed);
        }

        public struct TerrainSample
        {
            public float Height;
            public float HillMask;
            public float MeadowMask;
            public float ForestMask;
            public float CityMask;
            public float RiverDist;
        }

        public static float HeightAt(float x, float z)
        {
            return Sample(x, z).Height;
        }

        /// <summary>
        /// Height of the rendered terrain mesh, including the city-apron dip.
        /// Nature placement must use this instead of the analytic height so
        /// objects agree with the mesh's two-metre bilinear interpolation.
        /// </summary>
        public static float SurfaceHeightAt(float x, float z)
        {
            const int cellsPerSide = (int)(WorldSize / SurfaceGridStep);
            float gridX = (x + HalfWorld) / SurfaceGridStep;
            float gridZ = (z + HalfWorld) / SurfaceGridStep;
            int ix = Mathf.Clamp(Mathf.FloorToInt(gridX), 0, cellsPerSide - 1);
            int iz = Mathf.Clamp(Mathf.FloorToInt(gridZ), 0, cellsPerSide - 1);
            float x0 = -HalfWorld + ix * SurfaceGridStep;
            float z0 = -HalfWorld + iz * SurfaceGridStep;
            float x1 = x0 + SurfaceGridStep;
            float z1 = z0 + SurfaceGridStep;
            float tx = Mathf.Clamp01((x - x0) / SurfaceGridStep);
            float tz = Mathf.Clamp01((z - z0) / SurfaceGridStep);

            float h00 = SurfaceVertexHeight(x0, z0);
            float h10 = SurfaceVertexHeight(x1, z0);
            float h01 = SurfaceVertexHeight(x0, z1);
            float h11 = SurfaceVertexHeight(x1, z1);
            return Mathf.Lerp(
                Mathf.Lerp(h00, h10, tx),
                Mathf.Lerp(h01, h11, tx),
                tz);
        }

        public static Vector3 SurfaceNormalAt(float x, float z)
        {
            const float sampleDistance = 1f;
            float left = SurfaceHeightAt(x - sampleDistance, z);
            float right = SurfaceHeightAt(x + sampleDistance, z);
            float down = SurfaceHeightAt(x, z - sampleDistance);
            float up = SurfaceHeightAt(x, z + sampleDistance);
            return new Vector3(
                left - right,
                sampleDistance * 2f,
                down - up).normalized;
        }

        private static float SurfaceVertexHeight(float x, float z)
        {
            TerrainSample sample = Sample(x, z);
            return sample.Height - sample.CityMask * 0.2f;
        }

        public static TerrainSample Sample(float x, float z)
        {
            float hillMask = RadialMask(x, z, HillZone, 180f, 340f);
            float meadowMask = RadialMask(x, z, MeadowZone, 200f, 360f);
            float forestMask = Mathf.Max(
                RadialMask(x, z, ForestNorth, 150f, 240f),
                RadialMask(x, z, ForestSouthwest, 140f, 220f));
            float cityMask = CityMaskAt(x, z);
            float riverDist = DistToPolyline(River, x, z);

            // Keep the broad terrain above its water floor. The previous
            // signed 20 m displacement pushed much of the world into the
            // floor clamp, which created large, visibly planar shelves.
            float broadNoise = Noise.Fbm(_seed + 11u, x, z, 4, 1f / 360f) * 0.5f + 0.5f;
            float h = -0.55f + broadNoise * 12.5f;
            // Meadow stays gentler but still has readable rolling relief.
            float meadowNoise = Noise.Fbm(_seed + 17u, x, z, 3, 1f / 300f) * 0.5f + 0.5f;
            h = Noise.Mix(h, -0.25f + meadowNoise * 5.2f, meadowMask * 0.74f);
            // Hill zone in the northeast rises to ~45 m.
            if (hillMask > 0.001f)
            {
                float hillNoise = Noise.Fbm(_seed + 23u, x, z, 3, 1f / 150f) * 0.5f + 0.55f;
                h += hillMask * hillNoise * 45f;
            }
            // Fine landform undulation is geometry, not just painted color.
            h += Noise.Fbm(_seed + 37u, x, z, 3, 1f / 48f) * 2.1f * (1f - cityMask);
            // Flatten the downtown plateau.
            if (cityMask > 0.001f)
            {
                h = Noise.Mix(h, 0f, cityMask);
            }

            // A low landscaped greenbelt breaks the hard visual transition
            // between the foundation and the wilderness. It fades in away
            // from the slab edge so roads and player movement remain clean.
            float outsideCity = DistanceOutsideCity(x, z);
            float greenbelt = Noise.Smoothstep(5f, 20f, outsideCity)
                * (1f - Noise.Smoothstep(78f, 145f, outsideCity));
            if (greenbelt > 0.001f)
            {
                float moundNoise = Noise.Fbm(
                    _seed + 43u, x, z, 3, 1f / 31f) * 0.5f + 0.5f;
                h += greenbelt * (0.45f + moundNoise * 2.35f);
            }
            h -= EastTrailMaskAt(x, z) * 0.10f * (1f - cityMask);
            // Soft floor keeps open land above water; only the river dips under.
            float floor = WaterLevel + 1.4f;
            if (h < floor)
            {
                h = floor - (floor - h) * 0.06f;
            }
            // Gentle rim at the world edge to signal the boundary.
            float edge = Noise.Smoothstep(430f, 500f, Mathf.Max(Mathf.Abs(x), Mathf.Abs(z)));
            h += edge * edge * 30f;

            // Carve the river channel below water level.
            float riverHalfWidth = 12f + Noise.Fbm(_seed + 53u, x, z, 2, 1f / 140f) * 4f;
            float bank = 1f - Noise.Smoothstep(riverHalfWidth, riverHalfWidth + 34f, riverDist);
            if (bank > 0.001f)
            {
                float bed = WaterLevel - 3.6f + Noise.Fbm(_seed + 61u, x, z, 2, 1f / 40f) * 0.5f;
                h = Noise.Mix(h, Mathf.Min(h, bed), bank);
            }

            return new TerrainSample
            {
                Height = h,
                HillMask = hillMask,
                MeadowMask = meadowMask,
                ForestMask = forestMask,
                CityMask = cityMask,
                RiverDist = riverDist
            };
        }

        /// <summary>Terrain color from the sample; slope is rise over run.</summary>
        public static Color ColorAt(in TerrainSample s, float x, float z, float slope)
        {
            float macro = Noise.Fbm(_seed + 71u, x, z, 3, 1f / 105f);
            float fine = Noise.Fbm(_seed + 73u, x, z, 2, 1f / 24f);
            float tint = macro * 0.055f + fine * 0.018f;
            float r = 0.36f;
            float g = 0.63f;
            float b = 0.29f;
            Lerp3(ref r, ref g, ref b, 0.51f, 0.77f, 0.35f, s.MeadowMask * 0.86f);
            Lerp3(ref r, ref g, ref b, 0.28f, 0.51f, 0.22f, s.ForestMask * 0.82f);

            // Irregular exposed-soil patches break the uninterrupted green
            // plane, especially under groves, without introducing realistic
            // high-frequency photo texture.
            float soilNoise = Noise.Fbm(_seed + 79u, x, z, 3, 1f / 38f);
            float soilPatch = Noise.Smoothstep(0.48f, 0.78f, soilNoise)
                * Mathf.Lerp(0.16f, 0.42f, s.ForestMask);
            Lerp3(ref r, ref g, ref b, 0.49f, 0.38f, 0.23f, soilPatch);

            float trailMask = EastTrailMaskAt(x, z);
            float trailVariation = Noise.Fbm(_seed + 83u, x, z, 2, 1f / 9f) * 0.5f + 0.5f;
            Lerp3(
                ref r,
                ref g,
                ref b,
                0.59f + trailVariation * 0.08f,
                0.43f + trailVariation * 0.06f,
                0.23f + trailVariation * 0.04f,
                trailMask * 0.96f);

            // Rock on steep slopes and high peaks.
            Lerp3(ref r, ref g, ref b, 0.53f, 0.54f, 0.52f,
                Noise.Smoothstep(0.68f, 1.08f, slope) * 0.88f);
            Lerp3(ref r, ref g, ref b, 0.52f, 0.54f, 0.55f,
                Noise.Smoothstep(35f, 55f, s.Height) * 0.62f);
            // Sand along the water margin.
            Lerp3(ref r, ref g, ref b, 0.78f, 0.70f, 0.49f,
                (1f - Noise.Smoothstep(WaterLevel - 0.6f, WaterLevel + 1.4f, s.Height)) * 0.9f);
            // The foundation already covers the city. Its surrounding blend
            // is maintained lawn, not the old forty-five-metre grey apron.
            Lerp3(ref r, ref g, ref b, 0.47f, 0.71f, 0.34f, s.CityMask * 0.82f);
            return new Color(
                Mathf.Clamp01(r + tint),
                Mathf.Clamp01(g + tint),
                Mathf.Clamp01(b + tint));
        }

        /// <summary>1 inside the city rectangle, smooth falloff outside it.</summary>
        public static float CityMaskAt(float x, float z)
        {
            float dx = Mathf.Max(Mathf.Max(-CityEdge - x, x - CityEdge), 0f);
            float dz = Mathf.Max(Mathf.Max(-CityEdge - z, z - CityEdge), 0f);
            return 1f - Noise.Smoothstep(0f, CityBlendDistance, Mathf.Sqrt(dx * dx + dz * dz));
        }

        public static float EastTrailMaskAt(float x, float z)
        {
            float distance = DistToPolyline(EastTrail, x, z);
            float edgeNoise = Noise.Fbm(_seed + 89u, x, z, 2, 1f / 18f) * 0.5f + 0.5f;
            float halfWidth = 3.2f + edgeNoise * 1.35f;
            return 1f - Noise.Smoothstep(halfWidth, halfWidth + 1.65f, distance);
        }

        private static float DistanceOutsideCity(float x, float z)
        {
            float dx = Mathf.Max(Mathf.Abs(x) - CityEdge, 0f);
            float dz = Mathf.Max(Mathf.Abs(z) - CityEdge, 0f);
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        private static float RadialMask(float x, float z, Vector2 center, float inner, float outer)
        {
            float dx = x - center.x;
            float dz = z - center.y;
            return 1f - Noise.Smoothstep(inner, outer, Mathf.Sqrt(dx * dx + dz * dz));
        }

        private static float DistToPolyline(Vector2[] points, float x, float z)
        {
            float best = float.PositiveInfinity;
            for (int i = 0; i < points.Length - 1; i++)
            {
                float d = DistSqToSegment(x, z, points[i], points[i + 1]);
                if (d < best)
                {
                    best = d;
                }
            }
            return Mathf.Sqrt(best);
        }

        private static float DistSqToSegment(float px, float pz, Vector2 a, Vector2 b)
        {
            float abx = b.x - a.x;
            float abz = b.y - a.y;
            float apx = px - a.x;
            float apz = pz - a.y;
            float len = abx * abx + abz * abz;
            float t = len > 0f ? Mathf.Clamp01((apx * abx + apz * abz) / len) : 0f;
            float dx = apx - abx * t;
            float dz = apz - abz * t;
            return dx * dx + dz * dz;
        }

        private static void Lerp3(
            ref float r, ref float g, ref float b,
            float cr, float cg, float cb, float t)
        {
            r = Noise.Mix(r, cr, t);
            g = Noise.Mix(g, cg, t);
            b = Noise.Mix(b, cb, t);
        }
    }
}
