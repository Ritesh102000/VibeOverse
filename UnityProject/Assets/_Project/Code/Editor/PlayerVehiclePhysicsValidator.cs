using ObliteratusAI.Vehicles;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ObliteratusAI.EditorTools
{
    /// <summary>
    /// Deterministic edit-mode validation for the player car. Scripted physics
    /// in a temporary empty scene keeps it independent of the city's Play Mode
    /// load, then restores the editor's original scene setup.
    /// </summary>
    internal static class PlayerVehiclePhysicsValidator
    {
        private const string VehiclePrefabPath =
            "Assets/_Project/Prefabs/Vehicles/Stylized_PrototypeSedan.prefab";
        private const float Step = 0.02f;

        [MenuItem("OBLITERATUS AI/Validation/Run Player Vehicle Physics Test")]
        public static void RunFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("Stop Play Mode before running the player vehicle physics test.");
                return;
            }

            bool passed = Validate(out string message);
            if (passed)
            {
                Debug.Log($"Player vehicle physics test passed: {message}");
            }
            else
            {
                Debug.LogError($"Player vehicle physics test failed: {message}");
            }
        }

        internal static bool Validate(out string message)
        {
            GameObject vehiclePrefab = AssetDatabase.LoadAssetAtPath<GameObject>(
                VehiclePrefabPath);
            if (vehiclePrefab == null)
            {
                message = $"Vehicle prefab is missing at {VehiclePrefabPath}.";
                return false;
            }

            for (int i = 0; i < SceneManager.sceneCount; i++)
            {
                Scene openScene = SceneManager.GetSceneAt(i);
                if (openScene.isDirty)
                {
                    message = $"Save scene '{openScene.name}' before running the vehicle test.";
                    return false;
                }
            }

            Scene testScene = default;
            SceneSetup[] previousSceneSetup = EditorSceneManager.GetSceneManagerSetup();
            SimulationMode previousSimulationMode = Physics.simulationMode;
            ArcadeVehicleController controller = null;
            try
            {
                testScene = EditorSceneManager.NewScene(
                    NewSceneSetup.EmptyScene,
                    NewSceneMode.Single);
                testScene.name = "__PlayerVehiclePhysicsValidation";
                Physics.simulationMode = SimulationMode.Script;

                GameObject floor = GameObject.CreatePrimitive(PrimitiveType.Cube);
                floor.name = "ValidationFloor";
                floor.transform.SetPositionAndRotation(
                    new Vector3(0f, -0.25f, 0f), Quaternion.identity);
                floor.transform.localScale = new Vector3(120f, 0.5f, 120f);
                floor.GetComponent<Renderer>().enabled = false;

                GameObject vehicle = PrefabUtility.InstantiatePrefab(vehiclePrefab) as GameObject;
                if (vehicle == null)
                {
                    message = "Unity could not instantiate the player vehicle prefab.";
                    return false;
                }

                controller = vehicle.GetComponent<ArcadeVehicleController>();
                VehicleWheelAnimator wheelAnimator =
                    vehicle.GetComponent<VehicleWheelAnimator>();
                Rigidbody body = vehicle.GetComponent<Rigidbody>();
                BoxCollider chassis = vehicle.GetComponent<BoxCollider>();
                if (controller == null || wheelAnimator == null || body == null || chassis == null)
                {
                    message = "The player vehicle is missing its controller, wheel animator, "
                        + "Rigidbody, or chassis collider.";
                    return false;
                }

                float chassisBottomOffset = chassis.center.y - chassis.size.y * 0.5f;
                if (Mathf.Abs(chassisBottomOffset) > 0.01f)
                {
                    message = $"Chassis contact plane is {chassisBottomOffset:F3} m away "
                        + "from the visible wheel plane, so the car would float.";
                    return false;
                }
                if (chassis.sharedMaterial == null
                    || chassis.sharedMaterial.dynamicFriction > 0.05f
                    || chassis.sharedMaterial.staticFriction > 0.05f)
                {
                    message = "The arcade chassis requires its zero-friction physics material.";
                    return false;
                }

                vehicle.transform.SetPositionAndRotation(
                    new Vector3(0f, -chassisBottomOffset + 0.002f, 0f),
                    Quaternion.identity);
                body.position = vehicle.transform.position;
                body.rotation = vehicle.transform.rotation;
                body.linearVelocity = Vector3.zero;
                body.angularVelocity = Vector3.zero;
                // Auto Sync Transforms is intentionally disabled in project
                // settings. Register the resized floor and moved car before
                // the first scripted step so their colliders are not left at
                // their creation transforms.
                Physics.SyncTransforms();
                body.WakeUp();

                for (int i = 0; i < 12; i++)
                {
                    Physics.Simulate(Step);
                }

                controller.SetControlsEnabled(true);
                controller.SetInputOverride(1f, 0f, false);
                Vector3 forwardStart = body.position;
                Simulate(controller, wheelAnimator, 1.4f);
                float forwardSpeed = controller.ForwardSpeed;
                float forwardTravel = Vector3.Dot(
                    body.position - forwardStart, vehicle.transform.forward);
                float forwardSpin = wheelAnimator.AccumulatedSpinDegrees;
                if (forwardSpeed < 3f || forwardTravel < 2f)
                {
                    message = $"Forward drive failed: speed={forwardSpeed:F2} m/s, "
                        + $"travel={forwardTravel:F2} m, steps={controller.ActivePhysicsSteps}, "
                        + $"acceleration={controller.LastDriveAcceleration:F2}, "
                        + $"sleeping={body.IsSleeping()}, kinematic={body.isKinematic}, "
                        + $"constraints={body.constraints}, position={body.position}.";
                    return false;
                }
                if (wheelAnimator.WheelCount != 4 || forwardSpin < 90f)
                {
                    message = $"Wheel animation failed moving forward: "
                        + $"wheels={wheelAnimator.WheelCount}, spin={forwardSpin:F1} degrees.";
                    return false;
                }

                controller.SetInputOverride(-1f, 0.55f, false);
                float reverseSpinStart = wheelAnimator.AccumulatedSpinDegrees;
                Simulate(controller, wheelAnimator, 2.35f);
                float reverseSpeed = controller.ForwardSpeed;
                float reverseSpin = wheelAnimator.AccumulatedSpinDegrees - reverseSpinStart;
                if (reverseSpeed > -1.5f)
                {
                    message = $"Holding S did not brake and enter reverse: "
                        + $"speed={reverseSpeed:F2} m/s.";
                    return false;
                }
                if (reverseSpin < 90f
                    || Mathf.Abs(wheelAnimator.CurrentVisualSteerDegrees) < 5f)
                {
                    message = $"Reverse wheel animation failed: spin={reverseSpin:F1} degrees, "
                        + $"steer={wheelAnimator.CurrentVisualSteerDegrees:F1} degrees.";
                    return false;
                }

                message = $"ground contact offset={chassisBottomOffset:F3} m, "
                    + $"forward={forwardSpeed:F1} m/s, reverse={reverseSpeed:F1} m/s, "
                    + "four wheels spinning with front-wheel steering.";
                return true;
            }
            catch (System.Exception exception)
            {
                message = exception.ToString();
                return false;
            }
            finally
            {
                controller?.ClearInputOverride();
                controller?.SetControlsEnabled(false);
                Physics.simulationMode = previousSimulationMode;
                EditorSceneManager.RestoreSceneManagerSetup(previousSceneSetup);
            }
        }

        private static void Simulate(
            ArcadeVehicleController controller,
            VehicleWheelAnimator wheelAnimator,
            float seconds)
        {
            int stepCount = Mathf.CeilToInt(seconds / Step);
            for (int i = 0; i < stepCount; i++)
            {
                controller.SimulatePhysicsStep(Step);
                Physics.Simulate(Step);
                wheelAnimator.SimulateVisualStep(Step);
            }
        }
    }
}
