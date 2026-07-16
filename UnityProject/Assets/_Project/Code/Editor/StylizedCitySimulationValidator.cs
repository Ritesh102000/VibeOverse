using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ObliteratusAI.EditorTools
{
    /// <summary>
    /// Composite smoke suite for the generated stylized city. It deliberately
    /// stays in Edit Mode: the large scene's Play Mode domain transition is
    /// unreliable under editor automation, while the production vehicle still
    /// runs against real Unity physics in an isolated scripted simulation.
    /// </summary>
    internal static class StylizedCitySimulationValidator
    {
        private const string ScenePath =
            "Assets/_Project/Scenes/Test/StylizedCitySandbox.unity";

        [MenuItem("OBLITERATUS AI/Validation/Run Stylized City Smoke Test")]
        public static void RunFromMenu()
        {
            Run(batchMode: false);
        }

        public static void RunBatch()
        {
            Run(batchMode: true);
        }

        private static void Run(bool batchMode)
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                const string playModeMessage =
                    "Stop Play Mode before running the stylized city smoke test.";
                Debug.LogError(playModeMessage);
                if (batchMode)
                {
                    EditorApplication.delayCall += () => EditorApplication.Exit(1);
                }
                return;
            }

            if (SceneManager.GetActiveScene().path != ScenePath)
            {
                EditorSceneManager.OpenScene(ScenePath);
            }

            bool cityPassed = StylizedCityStaticValidator.Validate(
                out string cityMessage);
            bool vehiclePassed;
            string vehicleMessage;
            if (cityPassed)
            {
                vehiclePassed = PlayerVehiclePhysicsValidator.Validate(out vehicleMessage);
            }
            else
            {
                vehicleMessage = "vehicle test skipped because scene validation failed";
                vehiclePassed = false;
            }

            bool passed = cityPassed && vehiclePassed;
            string result = $"city: {cityMessage} Vehicle: {vehicleMessage}";
            if (passed)
            {
                Debug.Log($"Stylized city smoke test passed: {result}");
            }
            else
            {
                Debug.LogError($"Stylized city smoke test failed: {result}");
            }

            if (batchMode)
            {
                EditorApplication.delayCall += () => EditorApplication.Exit(passed ? 0 : 1);
            }
        }
    }
}
