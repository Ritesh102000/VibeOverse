using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace ObliteratusAI.EditorTools
{
    /// <summary>
    /// Converts Mena's raw AFRC FBX into a project-owned, URP-ready player-car
    /// visual. Gameplay code references only the generated wrapper.
    /// </summary>
    internal static class AfrcPlayerCarAssetBuilder
    {
        private const string SourceModelPath =
            "Assets/ThirdParty/Mena/ArcadeFreeRacingCar/Models/ArcadeFreeRacingCar.fbx";
        private const string SourceTextureFolder =
            "Assets/ThirdParty/Mena/ArcadeFreeRacingCar/Textures";
        private const string PrefabPath =
            "Assets/_Project/Prefabs/Vehicles/AFRC_PlayerCarVisual.prefab";
        private const string MaterialFolder =
            "Assets/_Project/Art/Materials/Stylized/Vehicles/AFRC";
        private const float TargetWidth = 2.05f;

        private static readonly string[] WheelNames =
        {
            "FrontLeftWheel",
            "FrontRightWheel",
            "RearLeftWheel",
            "RearRightWheel"
        };

        [MenuItem("OBLITERATUS AI/Assets/Rebuild AFRC Player Car")]
        public static void BuildMenu()
        {
            GameObject prefab = EnsureAssets();
            AssetDatabase.SaveAssets();
            Debug.Log(prefab != null
                ? $"AFRC player-car visual rebuilt at {PrefabPath}."
                : "AFRC player-car visual could not be built; inspect the import log.");
        }

        public static GameObject EnsureAssets()
        {
            GameObject source = AssetDatabase.LoadAssetAtPath<GameObject>(SourceModelPath);
            if (source == null)
            {
                Debug.LogWarning($"AFRC source model is not imported: {SourceModelPath}");
                return null;
            }

            Texture2D bodyTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(
                $"{SourceTextureFolder}/ColorVariations/AFRC_Tex_Col1.png");
            Texture2D emissionTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(
                $"{SourceTextureFolder}/AFRC_Tex_Emission.png");
            if (bodyTexture == null || emissionTexture == null)
            {
                Debug.LogWarning("AFRC body or emission texture is missing.");
                return null;
            }

            EditorBuildUtility.EnsureFolder(Path.GetDirectoryName(PrefabPath));
            EditorBuildUtility.EnsureFolder(MaterialFolder);
            Material body = EnsureBodyMaterial(bodyTexture);
            Material lights = EnsureEmissionMaterial(emissionTexture);

            GameObject sourceInstance = PrefabUtility.InstantiatePrefab(source) as GameObject;
            if (sourceInstance == null)
            {
                return null;
            }
            PrefabUtility.UnpackPrefabInstance(
                sourceInstance,
                PrefabUnpackMode.Completely,
                InteractionMode.AutomatedAction);

            GameObject wrapper = new GameObject("AFRC_PlayerCarVisual");
            Transform model = new GameObject("Model").transform;
            model.SetParent(wrapper.transform, false);
            sourceInstance.name = "AFRC_Source";
            sourceInstance.transform.SetParent(model, true);

            if (!EditorBuildUtility.TryGetCombinedBounds(wrapper, out Bounds bounds)
                || bounds.size.sqrMagnitude < 0.001f)
            {
                Debug.LogWarning("AFRC source has no measurable renderer bounds.");
                UnityEngine.Object.DestroyImmediate(wrapper);
                return null;
            }

            if (bounds.size.x > bounds.size.z)
            {
                model.localRotation = Quaternion.Euler(0f, 90f, 0f);
                EditorBuildUtility.TryGetCombinedBounds(wrapper, out bounds);
            }

            float sourceWidth = Mathf.Min(bounds.size.x, bounds.size.z);
            model.localScale = Vector3.one * (TargetWidth / sourceWidth);
            EditorBuildUtility.TryGetCombinedBounds(wrapper, out bounds);
            model.position += new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);

            RemapMaterials(wrapper, body, lights);
            List<Transform> wheelPivots = CreateWheelPivots(wrapper.transform, model);
            if (wheelPivots.Count != 4)
            {
                Debug.LogError(
                    $"AFRC requires four independent wheel meshes; found {wheelPivots.Count}.");
                UnityEngine.Object.DestroyImmediate(wrapper);
                return null;
            }

            foreach (Renderer renderer in wrapper.GetComponentsInChildren<Renderer>(true))
            {
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
                renderer.receiveShadows = true;
                renderer.allowOcclusionWhenDynamic = true;
            }

            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(wrapper, PrefabPath);
            UnityEngine.Object.DestroyImmediate(wrapper);
            return prefab;
        }

        private static Material EnsureBodyMaterial(Texture2D texture)
        {
            Material material = EnsureMaterial("M_AFRC_PlayerBody");
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetFloat("_Metallic", 0.08f);
            material.SetFloat("_Smoothness", 0.38f);
            if (material.HasProperty("_SmoothnessTextureChannel"))
            {
                material.SetFloat("_SmoothnessTextureChannel", 1f);
            }
            material.DisableKeyword("_EMISSION");
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material EnsureEmissionMaterial(Texture2D texture)
        {
            Material material = EnsureMaterial("M_AFRC_PlayerLights");
            material.SetTexture("_BaseMap", texture);
            material.SetColor("_BaseColor", Color.white);
            material.SetTexture("_EmissionMap", texture);
            material.SetColor("_EmissionColor", Color.white * 1.65f);
            material.SetFloat("_Metallic", 0f);
            material.SetFloat("_Smoothness", 0.22f);
            material.EnableKeyword("_EMISSION");
            material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material EnsureMaterial(string name)
        {
            string path = $"{MaterialFolder}/{name}.mat";
            Material material = AssetDatabase.LoadAssetAtPath<Material>(path);
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            if (material == null)
            {
                material = new Material(shader) { name = name };
                AssetDatabase.CreateAsset(material, path);
            }
            else if (material.shader != shader)
            {
                material.shader = shader;
            }
            return material;
        }

        private static void RemapMaterials(
            GameObject wrapper,
            Material body,
            Material lights)
        {
            foreach (Renderer renderer in wrapper.GetComponentsInChildren<Renderer>(true))
            {
                Material[] replacements = renderer.sharedMaterials;
                for (int i = 0; i < replacements.Length; i++)
                {
                    string importedName = replacements[i] != null
                        ? replacements[i].name
                        : string.Empty;
                    bool emissionSlot = importedName.IndexOf(
                            "emission", StringComparison.OrdinalIgnoreCase) >= 0
                        || (renderer.name.Equals("Body", StringComparison.OrdinalIgnoreCase)
                            && i == 1);
                    replacements[i] = emissionSlot ? lights : body;
                }
                renderer.sharedMaterials = replacements;
            }
        }

        private static List<Transform> CreateWheelPivots(
            Transform wrapper,
            Transform model)
        {
            List<Transform> pivots = new List<Transform>(4);
            foreach (string wheelName in WheelNames)
            {
                Transform wheel = FindDescendant(model, wheelName);
                if (wheel == null
                    || !EditorBuildUtility.TryGetCombinedBounds(wheel.gameObject, out Bounds bounds))
                {
                    continue;
                }

                Transform pivot = new GameObject($"WheelPivot_{wheelName}").transform;
                pivot.SetParent(wrapper, false);
                pivot.position = bounds.center;
                wheel.SetParent(pivot, true);
                pivots.Add(pivot);
            }
            return pivots;
        }

        private static Transform FindDescendant(Transform root, string name)
        {
            foreach (Transform child in root.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.Equals(name, StringComparison.OrdinalIgnoreCase))
                {
                    return child;
                }
            }
            return null;
        }
    }
}
