using System;
using System.Collections.Generic;
using UnityEngine;

namespace ObliteratusAI.Vehicles
{
    /// <summary>
    /// Connects Rigidbody motion to the separately modelled sedan wheels.
    /// This is visual suspension/game-feel only; collision remains on the
    /// stable arcade chassis collider.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DisallowMultipleComponent]
    public sealed class VehicleWheelAnimator : MonoBehaviour
    {
        [SerializeField] private ArcadeVehicleController controller;
        [SerializeField] private Transform visualRoot;
        [SerializeField, Min(0.05f)] private float wheelRadius = 0.34f;
        [SerializeField, Range(5f, 45f)] private float maximumSteerAngle = 28f;
        [SerializeField, Min(0.1f)] private float visualResponse = 8f;

        private Rigidbody vehicleBody;
        private WheelVisual[] wheels = Array.Empty<WheelVisual>();
        private Quaternion visualBaseRotation;
        private float wheelSpinDegrees;
        private float visualSteerDegrees;
        private Vector2 bodyLean;
        private bool initialized;

        public int WheelCount => wheels.Length;
        public float AccumulatedSpinDegrees { get; private set; }
        public float CurrentVisualSteerDegrees => visualSteerDegrees;

        public void Configure(
            ArcadeVehicleController vehicleController,
            Transform newVisualRoot)
        {
            controller = vehicleController;
            visualRoot = newVisualRoot;
            initialized = false;
        }

        private void Awake()
        {
            EnsureInitialized();
        }

        private void EnsureInitialized()
        {
            if (initialized)
            {
                return;
            }

            vehicleBody = GetComponent<Rigidbody>();
            if (controller == null)
            {
                controller = GetComponent<ArcadeVehicleController>();
            }
            if (visualRoot == null)
            {
                visualRoot = FindVisualRoot();
            }

            visualBaseRotation = visualRoot != null
                ? visualRoot.localRotation
                : Quaternion.identity;
            RebuildWheelList();
            initialized = true;
        }

        private void LateUpdate()
        {
            SimulateVisualStep(Time.deltaTime);
        }

        /// <summary>Advances wheel and body visuals by one deterministic step.</summary>
        public void SimulateVisualStep(float deltaTime)
        {
            EnsureInitialized();
            if (vehicleBody == null || wheels.Length == 0)
            {
                return;
            }

            deltaTime = Mathf.Max(0f, deltaTime);

            float forwardSpeed = Vector3.Dot(
                vehicleBody.linearVelocity, transform.forward);
            float spinDelta = forwardSpeed / Mathf.Max(0.05f, wheelRadius)
                * Mathf.Rad2Deg
                * deltaTime;
            wheelSpinDegrees = Mathf.Repeat(wheelSpinDegrees + spinDelta, 360f);
            AccumulatedSpinDegrees += Mathf.Abs(spinDelta);

            float steering = controller != null ? controller.CurrentSteeringInput : 0f;
            visualSteerDegrees = Mathf.Lerp(
                visualSteerDegrees,
                steering * maximumSteerAngle,
                1f - Mathf.Exp(-visualResponse * deltaTime));

            for (int i = 0; i < wheels.Length; i++)
            {
                WheelVisual wheel = wheels[i];
                Quaternion steerRotation = wheel.IsFront
                    ? Quaternion.AngleAxis(visualSteerDegrees, Vector3.up)
                    : Quaternion.identity;
                Quaternion spinRotation = Quaternion.AngleAxis(
                    wheelSpinDegrees, Vector3.right);
                wheel.Pivot.localRotation = wheel.BaseRotation
                    * steerRotation
                    * spinRotation;
            }

            AnimateBodyLean(forwardSpeed, steering, deltaTime);
        }

        private void AnimateBodyLean(
            float forwardSpeed,
            float steering,
            float deltaTime)
        {
            if (visualRoot == null)
            {
                return;
            }

            float throttle = controller != null ? controller.CurrentThrottleInput : 0f;
            float speedRatio = controller != null && controller.Definition != null
                ? Mathf.Clamp01(Mathf.Abs(forwardSpeed) / controller.Definition.MaximumSpeed)
                : 0f;
            Vector2 target = new Vector2(
                -throttle * 1.15f,
                -steering * speedRatio * 2.25f);
            bodyLean = Vector2.Lerp(
                bodyLean,
                target,
                1f - Mathf.Exp(-5f * deltaTime));
            visualRoot.localRotation = visualBaseRotation
                * Quaternion.Euler(bodyLean.x, 0f, bodyLean.y);
        }

        private void RebuildWheelList()
        {
            Transform searchRoot = visualRoot != null ? visualRoot : transform;
            List<WheelVisual> found = new List<WheelVisual>(4);
            foreach (Transform candidate in searchRoot.GetComponentsInChildren<Transform>(true))
            {
                bool namedPivot = candidate.name.StartsWith(
                    "WheelPivot_", StringComparison.OrdinalIgnoreCase);
                bool fallbackWheel = candidate.name.StartsWith(
                        "Wheel_", StringComparison.OrdinalIgnoreCase)
                    && candidate.GetComponent<Renderer>() != null;
                if (!namedPivot && !fallbackWheel)
                {
                    continue;
                }

                bool isFront = candidate.localPosition.z > 0f;
                foreach (Transform child in candidate.GetComponentsInChildren<Transform>(true))
                {
                    if (child.name.IndexOf("front", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        isFront = true;
                        break;
                    }
                    if (child.name.IndexOf("rear", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        isFront = false;
                    }
                }
                found.Add(new WheelVisual(
                    candidate,
                    candidate.localRotation,
                    isFront));
            }
            wheels = found.ToArray();
        }

        private Transform FindVisualRoot()
        {
            foreach (Transform child in transform)
            {
                if (child.GetComponentInChildren<MeshRenderer>(true) != null)
                {
                    return child;
                }
            }
            return null;
        }

        private readonly struct WheelVisual
        {
            public readonly Transform Pivot;
            public readonly Quaternion BaseRotation;
            public readonly bool IsFront;

            public WheelVisual(
                Transform pivot,
                Quaternion baseRotation,
                bool isFront)
            {
                Pivot = pivot;
                BaseRotation = baseRotation;
                IsFront = isFront;
            }
        }
    }
}
