using System;
using UnityEngine;

namespace ObliteratusAI.Vehicles
{
    /// <summary>
    /// Project-owned WheelCollider backend based on the architecture and tuning
    /// guidance in Mena's PROMETEO controller. Input remains owned by
    /// ArcadeVehicleController so enter/exit and deterministic tests stay safe.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DisallowMultipleComponent]
    public sealed class PrometeoWheelVehiclePhysics : MonoBehaviour
    {
        [SerializeField] private WheelCollider frontLeft;
        [SerializeField] private WheelCollider frontRight;
        [SerializeField] private WheelCollider rearLeft;
        [SerializeField] private WheelCollider rearRight;
        [SerializeField, Range(10f, 45f)] private float maximumSteerAngle = 31f;
        [SerializeField, Min(1f)] private float steerDegreesPerSecond = 115f;
        [SerializeField, Min(0f)] private float motorTorqueScale = 46f;
        [SerializeField, Min(0f)] private float brakeTorqueScale = 82f;
        [SerializeField, Min(0f)] private float coastBrakeTorque = 34f;
        [SerializeField, Min(0f)] private float handbrakeTorque = 2300f;
        [SerializeField, Range(0.1f, 1f)] private float handbrakeRearGrip = 0.58f;
        [SerializeField, Min(0f)] private float groundedDownforce = 0.42f;

        private Rigidbody vehicleBody;
        private WheelCollider[] wheels = Array.Empty<WheelCollider>();
        private float rearLeftGrip;
        private float rearRightGrip;
        private float currentSteerAngle;
        private bool initialized;

        public int ConfiguredWheelCount
        {
            get
            {
                EnsureInitialized();
                return wheels.Length;
            }
        }

        public WheelCollider[] WheelColliders
        {
            get
            {
                EnsureInitialized();
                return wheels;
            }
        }
        public float CurrentSteerAngle => currentSteerAngle;
        public float SignedSpeedMps => vehicleBody != null
            ? Vector3.Dot(vehicleBody.linearVelocity, transform.forward)
            : 0f;
        public float LastDriveAcceleration { get; private set; }

        public int GroundedWheelCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < wheels.Length; i++)
                {
                    if (wheels[i] != null && wheels[i].isGrounded)
                    {
                        count++;
                    }
                }
                return count;
            }
        }

        public void Configure(
            WheelCollider newFrontLeft,
            WheelCollider newFrontRight,
            WheelCollider newRearLeft,
            WheelCollider newRearRight)
        {
            frontLeft = newFrontLeft;
            frontRight = newFrontRight;
            rearLeft = newRearLeft;
            rearRight = newRearRight;
            initialized = false;
            EnsureInitialized();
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
            if (frontLeft == null
                || frontRight == null
                || rearLeft == null
                || rearRight == null)
            {
                wheels = Array.Empty<WheelCollider>();
                return;
            }

            wheels = new[] { frontLeft, frontRight, rearLeft, rearRight };
            rearLeftGrip = rearLeft.sidewaysFriction.stiffness;
            rearRightGrip = rearRight.sidewaysFriction.stiffness;
            frontLeft.ConfigureVehicleSubsteps(5f, 12, 15);
            initialized = true;
        }

        public void Simulate(
            float throttle,
            float steering,
            bool handbrake,
            VehicleDefinition definition,
            float deltaTime)
        {
            EnsureInitialized();
            LastDriveAcceleration = 0f;
            if (!initialized || definition == null || vehicleBody == null)
            {
                return;
            }

            deltaTime = Mathf.Max(0.0001f, deltaTime);
            float speed = SignedSpeedMps;
            float absoluteSpeed = Mathf.Abs(speed);
            currentSteerAngle = Mathf.MoveTowards(
                currentSteerAngle,
                steering * maximumSteerAngle,
                steerDegreesPerSecond * deltaTime);
            frontLeft.steerAngle = currentSteerAngle;
            frontRight.steerAngle = currentSteerAngle;

            float requestedDirection = Mathf.Abs(throttle) > 0.01f
                ? Mathf.Sign(throttle)
                : 0f;
            bool changingDirection = requestedDirection != 0f
                && absoluteSpeed > 0.55f
                && Mathf.Sign(speed) != requestedDirection;
            float speedLimit = requestedDirection < 0f
                ? definition.MaximumSpeed * 0.48f
                : definition.MaximumSpeed;
            float speedRatio = speedLimit > 0.01f
                ? Mathf.Clamp01(absoluteSpeed / speedLimit)
                : 1f;

            float motorTorque = 0f;
            float serviceBrake = 0f;
            if (handbrake)
            {
                serviceBrake = definition.Braking * brakeTorqueScale * 0.32f;
            }
            else if (changingDirection)
            {
                serviceBrake = definition.Braking * brakeTorqueScale;
            }
            else if (requestedDirection != 0f && absoluteSpeed < speedLimit)
            {
                float acceleration = requestedDirection > 0f
                    ? definition.Acceleration
                    : definition.ReverseAcceleration;
                float powerAtSpeed = Mathf.Lerp(1f, 0.12f, speedRatio * speedRatio);
                motorTorque = requestedDirection
                    * acceleration
                    * motorTorqueScale
                    * powerAtSpeed
                    * Mathf.Abs(throttle);
                LastDriveAcceleration = requestedDirection * acceleration * powerAtSpeed;
            }
            else if (requestedDirection == 0f)
            {
                serviceBrake = coastBrakeTorque;
            }

            for (int i = 0; i < wheels.Length; i++)
            {
                wheels[i].motorTorque = motorTorque;
                wheels[i].brakeTorque = serviceBrake;
            }
            if (handbrake)
            {
                rearLeft.motorTorque = 0f;
                rearRight.motorTorque = 0f;
                rearLeft.brakeTorque = handbrakeTorque;
                rearRight.brakeTorque = handbrakeTorque;
            }

            SetRearGrip(handbrake ? handbrakeRearGrip : 1f);
            if (GroundedWheelCount > 0)
            {
                vehicleBody.AddForce(
                    -transform.up * (absoluteSpeed * groundedDownforce),
                    ForceMode.Acceleration);
            }
        }

        public void StopDrive()
        {
            EnsureInitialized();
            for (int i = 0; i < wheels.Length; i++)
            {
                wheels[i].motorTorque = 0f;
                wheels[i].brakeTorque = coastBrakeTorque;
            }
            SetRearGrip(1f);
        }

        private void SetRearGrip(float multiplier)
        {
            if (rearLeft == null || rearRight == null)
            {
                return;
            }

            WheelFrictionCurve leftFriction = rearLeft.sidewaysFriction;
            leftFriction.stiffness = rearLeftGrip * multiplier;
            rearLeft.sidewaysFriction = leftFriction;

            WheelFrictionCurve rightFriction = rearRight.sidewaysFriction;
            rightFriction.stiffness = rearRightGrip * multiplier;
            rearRight.sidewaysFriction = rightFriction;
        }
    }
}
