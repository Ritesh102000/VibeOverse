using UnityEditor;
using UnityEngine;

namespace ObliteratusAI.EditorTools
{
    /// <summary>
    /// Generates restrained, tileable ground detail for the stylized scene.
    /// The textures add scale and material separation without introducing a
    /// noisy photoreal surface language.
    /// </summary>
    internal static class StylizedSurfaceBuilder
    {
        private const int TextureSize = 256;
        private const string TextureFolder = "Assets/_Project/Art/Textures/Stylized";
        private const string AsphaltPath = TextureFolder + "/T_StylizedAsphalt.asset";
        private const string SidewalkPath = TextureFolder + "/T_StylizedSidewalk.asset";

        public static void Configure(
            Material asphalt,
            Material sidewalk,
            Material roadPaint)
        {
            EditorBuildUtility.EnsureFolder(TextureFolder);
            Texture2D asphaltTexture = EnsureAsphaltTexture();
            Texture2D sidewalkTexture = EnsureSidewalkTexture();

            ConfigureMaterial(
                asphalt,
                asphaltTexture,
                new Color(0.16f, 0.205f, 0.285f),
                0.10f);
            ConfigureMaterial(
                sidewalk,
                sidewalkTexture,
                new Color(0.76f, 0.82f, 0.80f),
                0.16f);

            if (roadPaint != null)
            {
                roadPaint.SetColor("_BaseColor", new Color(0.92f, 0.92f, 0.86f));
                roadPaint.SetColor("_Color", new Color(0.92f, 0.92f, 0.86f));
                roadPaint.SetFloat("_Smoothness", 0.18f);
                roadPaint.enableInstancing = true;
                EditorUtility.SetDirty(roadPaint);
            }
        }

        public static void ConfigureBlockPaver(Material material)
        {
            EditorBuildUtility.EnsureFolder(TextureFolder);
            ConfigureMaterial(
                material,
                EnsureSidewalkTexture(),
                new Color(0.55f, 0.62f, 0.63f),
                0.12f);
        }

        private static void ConfigureMaterial(
            Material material,
            Texture2D texture,
            Color tint,
            float smoothness)
        {
            if (material == null)
            {
                return;
            }

            material.SetTexture("_BaseMap", texture);
            material.SetTexture("_MainTex", texture);
            material.SetColor("_BaseColor", tint);
            material.SetColor("_Color", tint);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", smoothness);
            material.enableInstancing = true;
            EditorUtility.SetDirty(material);
        }

        private static Texture2D EnsureAsphaltTexture()
        {
            Texture2D texture = LoadOrCreate(AsphaltPath, "T_StylizedAsphalt");
            Color32[] pixels = new Color32[TextureSize * TextureSize];
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    float broad = Mathf.PerlinNoise(x * 0.018f + 13.7f, y * 0.018f + 4.1f);
                    float fine = Mathf.PerlinNoise(x * 0.083f + 3.2f, y * 0.083f + 19.4f);
                    float value = 0.86f + broad * 0.10f + fine * 0.035f;
                    if (Hash(x, y, 17) > 0.992f)
                    {
                        value += 0.06f;
                    }
                    byte channel = ToByte(value);
                    pixels[y * TextureSize + x] = new Color32(channel, channel, channel, 255);
                }
            }

            Apply(texture, pixels);
            return texture;
        }

        private static Texture2D EnsureSidewalkTexture()
        {
            Texture2D texture = LoadOrCreate(SidewalkPath, "T_StylizedSidewalk");
            Color32[] pixels = new Color32[TextureSize * TextureSize];
            for (int y = 0; y < TextureSize; y++)
            {
                for (int x = 0; x < TextureSize; x++)
                {
                    int edgeDistance = Mathf.Min(
                        Mathf.Min(x, TextureSize - 1 - x),
                        Mathf.Min(y, TextureSize - 1 - y));
                    float variation = Mathf.PerlinNoise(x * 0.026f + 8.2f, y * 0.026f + 2.6f);
                    float value = 0.90f + variation * 0.075f;
                    if (edgeDistance == 0)
                    {
                        value *= 0.82f;
                    }
                    else if (edgeDistance <= 3)
                    {
                        value *= Mathf.Lerp(0.94f, 1.01f, edgeDistance / 3f);
                    }
                    byte channel = ToByte(value);
                    pixels[y * TextureSize + x] = new Color32(channel, channel, channel, 255);
                }
            }

            Apply(texture, pixels);
            return texture;
        }

        private static Texture2D LoadOrCreate(string path, string name)
        {
            Texture2D texture = AssetDatabase.LoadAssetAtPath<Texture2D>(path);
            if (texture != null)
            {
                return texture;
            }

            texture = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, true)
            {
                name = name,
                wrapMode = TextureWrapMode.Repeat,
                filterMode = FilterMode.Trilinear,
                anisoLevel = 2
            };
            AssetDatabase.CreateAsset(texture, path);
            return texture;
        }

        private static void Apply(Texture2D texture, Color32[] pixels)
        {
            texture.SetPixels32(pixels);
            texture.Apply(true, false);
            EditorUtility.SetDirty(texture);
        }

        private static float Hash(int x, int y, int seed)
        {
            uint value = unchecked((uint)(x * 374761393 + y * 668265263 + seed * 1442695041));
            value = (value ^ (value >> 13)) * 1274126177u;
            return (value ^ (value >> 16)) / (float)uint.MaxValue;
        }

        private static byte ToByte(float value)
        {
            return (byte)Mathf.RoundToInt(Mathf.Clamp01(value) * 255f);
        }
    }
}
