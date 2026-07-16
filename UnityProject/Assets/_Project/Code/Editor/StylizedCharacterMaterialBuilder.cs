using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace ObliteratusAI.EditorTools
{
    /// <summary>
    /// Copies imported character materials into project-owned matte URP
    /// materials. Imported package assets remain untouched and can be swapped
    /// later without changing the generated player or pedestrian prefabs.
    /// </summary>
    internal static class StylizedCharacterMaterialBuilder
    {
        private const string MaterialFolder =
            "Assets/_Project/Art/Materials/Stylized/Characters";

        public static void Apply(
            GameObject root,
            string characterId,
            Texture fallbackBaseMap = null)
        {
            EditorBuildUtility.EnsureFolder(MaterialFolder);
            Dictionary<Material, Material> cache = new Dictionary<Material, Material>();
            foreach (Renderer renderer in root.GetComponentsInChildren<Renderer>(true))
            {
                Material[] materials = renderer.sharedMaterials;
                for (int i = 0; i < materials.Length; i++)
                {
                    Material source = materials[i];
                    if (source == null)
                    {
                        continue;
                    }
                    if (!cache.TryGetValue(source, out Material wrapped))
                    {
                        wrapped = EnsureMaterial(
                            source, characterId, cache.Count, fallbackBaseMap);
                        cache.Add(source, wrapped);
                    }
                    materials[i] = wrapped;
                }
                renderer.sharedMaterials = materials;
                renderer.receiveShadows = true;
            }
        }

        private static Material EnsureMaterial(
            Material source,
            string characterId,
            int index,
            Texture fallbackBaseMap)
        {
            string safeCharacter = Sanitize(characterId);
            string safeSource = Sanitize(source.name);
            string path = $"{MaterialFolder}/M_Character_{safeCharacter}_{index}_{safeSource}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (material == null)
            {
                material = new Material(Shader.Find("Universal Render Pipeline/Lit"))
                {
                    name = $"M_Character_{safeCharacter}_{index}_{safeSource}"
                };
                AssetDatabase.CreateAsset(material, path);
            }

            Texture baseMap = GetTexture(source, "_BaseMap", "_MainTex", "baseColorTexture");
            bool isGlass = source.name.IndexOf(
                "glass", System.StringComparison.OrdinalIgnoreCase) >= 0;
            if (baseMap == null && !isGlass)
            {
                baseMap = fallbackBaseMap;
            }
            Color baseColor = GetColor(source);
            Color.RGBToHSV(baseColor, out float hue, out float saturation, out float value);
            baseColor = Color.HSVToRGB(
                hue,
                Mathf.Clamp01(saturation * 1.12f + 0.03f),
                Mathf.Clamp01(value * 1.04f));
            baseColor.a = GetColor(source).a;
            baseColor = ApplyPlayerPalette(characterId, source.name, baseColor);

            material.SetTexture("_BaseMap", baseMap);
            material.SetColor("_BaseColor", baseColor);
            material.SetFloat("_Smoothness", isGlass ? 0.88f : 0.58f);
            material.SetFloat("_Metallic", isGlass ? 0.75f : 0.3f);
            material.SetFloat("_Cull", 0f);
            material.doubleSidedGI = true;
            material.enableInstancing = true;

            if (isGlass)
            {
                baseColor.a = Mathf.Min(baseColor.a, 0.38f);
                material.SetColor("_BaseColor", baseColor);
                material.SetFloat("_Surface", 1f);
                material.SetFloat("_SrcBlend", (float)UnityEngine.Rendering.BlendMode.SrcAlpha);
                material.SetFloat("_DstBlend", (float)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                material.SetFloat("_ZWrite", 0f);
                material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", "Transparent");
                material.renderQueue = 3000;
            }
            else
            {
                material.SetFloat("_Surface", 0f);
                material.SetFloat("_ZWrite", 1f);
                material.DisableKeyword("_SURFACE_TYPE_TRANSPARENT");
                material.SetOverrideTag("RenderType", string.Empty);
                material.renderQueue = -1;
            }

            Texture normalMap = GetTexture(source, "_BumpMap", "_NormalMap", "normalTexture");
            if (normalMap != null)
            {
                material.SetTexture("_BumpMap", normalMap);
                material.EnableKeyword("_NORMALMAP");
            }
            else
            {
                material.SetTexture("_BumpMap", null);
                material.DisableKeyword("_NORMALMAP");
            }

            EditorUtility.SetDirty(material);
            return material;
        }

        private static Color ApplyPlayerPalette(
            string characterId,
            string sourceName,
            Color fallback)
        {
            if (characterId != "Player_SuitMale")
            {
                return fallback;
            }

            if (sourceName.IndexOf("Black", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return new Color(0.045f, 0.31f, 0.40f, fallback.a);
            }
            if (sourceName.IndexOf("Shirt", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return new Color(0.96f, 0.43f, 0.34f, fallback.a);
            }
            if (sourceName.IndexOf("Belt", System.StringComparison.OrdinalIgnoreCase) >= 0
                || sourceName.IndexOf("Details", System.StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return new Color(0.98f, 0.72f, 0.20f, fallback.a);
            }
            return fallback;
        }

        private static Texture GetTexture(
            Material material,
            string first,
            string second,
            string third)
        {
            if (material.HasProperty(first) && material.GetTexture(first) != null)
            {
                return material.GetTexture(first);
            }
            if (material.HasProperty(second) && material.GetTexture(second) != null)
            {
                return material.GetTexture(second);
            }
            return material.HasProperty(third) ? material.GetTexture(third) : null;
        }

        private static Color GetColor(Material material)
        {
            if (material.HasProperty("_BaseColor"))
            {
                return material.GetColor("_BaseColor");
            }
            if (material.HasProperty("_Color"))
            {
                return material.GetColor("_Color");
            }
            return material.HasProperty("baseColorFactor")
                ? material.GetColor("baseColorFactor")
                : Color.white;
        }

        private static string Sanitize(string value)
        {
            return value.Replace(' ', '_').Replace('/', '_').Replace('.', '_');
        }
    }
}
