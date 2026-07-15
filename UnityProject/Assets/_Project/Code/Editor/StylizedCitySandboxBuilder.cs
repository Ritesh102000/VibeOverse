using ObliteratusAI.City;
using UnityEditor;
using UnityEngine;

namespace ObliteratusAI.EditorTools
{
    /// <summary>
    /// Builds the stylized cartoon city sandbox: the same street grid,
    /// traffic, pedestrian, and interaction systems as the original player
    /// sandbox, rendered with the ITHappy Cartoon City Free and KayKit
    /// building/tree/vehicle packs plus the stylized lighting and
    /// post-processing grade. Saves to its own scene and asset paths, so
    /// the original PlayerSandbox scene stays exactly as it was.
    /// </summary>
    public static class StylizedCitySandboxBuilder
    {
        private const string ScenePath = "Assets/_Project/Scenes/Test/StylizedCitySandbox.unity";
        private const string PlayerModelPath =
            "Assets/ThirdParty/Quaternius/UltimateAnimatedCharacters/Models/Suit_Male.gltf";
        private const string PlayerControllerPath =
            "Assets/_Project/Art/Characters/Stylized/Player_SuitMale.controller";

        [MenuItem("OBLITERATUS AI/Build Stylized City Sandbox")]
        public static void Build()
        {
            CityVisualSet cityVisuals = StylizedCityAssetBuilder.EnsureAssets();
            if (cityVisuals == null)
            {
                Debug.LogError(
                    "Stylized city visuals are unavailable; import the ITHappy and KayKit "
                    + "packs under Assets/ThirdParty and retry.");
                return;
            }

            TrafficAssetBuilder.Result traffic = StylizedCityAssetBuilder.EnsureStylizedTraffic();
            GameObject playerCar = StylizedCityAssetBuilder.EnsurePlayerCarVisual();
            var pedestrians = PedestrianAssetBuilder.EnsureStylizedAssets();

            PlayerSandboxBuilder.BuildSandbox(new PlayerSandboxBuilder.SandboxOptions
            {
                ScenePath = ScenePath,
                CityVisuals = cityVisuals,
                TrafficAssets = traffic,
                PlayerCarVisual = playerCar,
                Stylized = true,
                VehicleDefinitionPath = "Assets/_Project/Data/Vehicles/Stylized_PrototypeSedan.asset",
                VehicleVisualPrefabPath = "Assets/_Project/Prefabs/Vehicles/Stylized_PrototypeSedanVisual.prefab",
                VehiclePrefabPath = "Assets/_Project/Prefabs/Vehicles/Stylized_PrototypeSedan.prefab",
                ReflectionProbePath = "Assets/_Project/Scenes/Lighting/StylizedCityReflectionProbe.exr",
                PostProfilePath = "Assets/_Project/Scenes/Lighting/StylizedCityPostProfile.asset",
                PlayerPrefabPath = "Assets/_Project/Prefabs/Characters/Stylized/PrototypePlayer.prefab",
                PlayerCharacterControllerPath = PlayerControllerPath,
                PlayerCharacterVisualPrefab = null,
                PlayerAnimationSourcePaths = new[] { PlayerModelPath },
                PedestrianDefinition = pedestrians,
                StylizedCharacters = true
            });
        }
    }
}
