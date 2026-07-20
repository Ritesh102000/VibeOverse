using UnityEngine;
using UnityEngine.InputSystem;

namespace ObliteratusAI.Vehicles
{
    [RequireComponent(typeof(Rigidbody))]
    public sealed class ArcadeVehicleController : MonoBehaviour
    {
        [SerializeField] private VehicleDefinition definition;
        [SerializeField, Range(0.25f, 0.75f)] private float reverseSpeedRatio = 0.48f;
        [SerializeField, Min(0f)] private float rollingResistance = 0.85f;
        [SerializeField, Min(0f)] private float aerodynamicDrag = 0.018f;
        [SerializeField, Min(0f)] private float downforce = 0.75f;
        [SerializeField, Min(0.1f)] private float steeringResponse = 4.5f;
        [SerializeField] private PrometeoWheelVehiclePhysics wheelPhysics;

        private Rigidbody vehicleBody;
        private bool controlsEnabled;
        private bool inputOverride;
        private float throttleInput;
        private float steeringInput;
        private float smoothedSteering;
        private bool handbrakeInput;

        public VehicleDefinition Definition => definition;
        public bool ControlsEnabled => controlsEnabled;
        public float CurrentThrottleInput => throttleInput;
        public float CurrentSteeringInput => smoothedSteering;
        public float ForwardSpeed => vehicleBody != null
            ? Vector3.Dot(vehicleBody.linearVelocity, transform.forward)
            : 0f;
        public int ActivePhysicsSteps { get; private set; }
        public float LastDriveAcceleration { get; private set; }
        public PrometeoWheelVehiclePhysics WheelPhysics => wheelPhysics;

        public void Configure(VehicleDefinition vehicleDefinition)
        {
            Configure(vehicleDefinition, null);
        }

        public void Configure(
            VehicleDefinition vehicleDefinition,
            PrometeoWheelVehiclePhysics newWheelPhysics)
        {
            definition = vehicleDefinition;
            wheelPhysics = newWheelPhysics;
            EnsureVehicleBody();
            if (definition != null)
            {
                vehicleBody.mass = definition.Mass;
            }
        }

        public void SetControlsEnabled(bool enabled)
        {
            controlsEnabled = enabled;
            if (!enabled)
            {
                throttleInput = 0f;
                steeringInput = 0f;
                smoothedSteering = 0f;
                handbrakeInput = false;
                inputOverride = false;
                wheelPhysics?.StopDrive();
            }
        }

        /// <summary>Deterministic input hook used by the generated-scene smoke test.</summary>
        public void SetInputOverride(float throttle, float steering, bool handbrake)
        {
            inputOverride = true;
            throttleInput = Mathf.Clamp(throttle, -1f, 1f);
            steeringInput = Mathf.Clamp(steering, -1f, 1f);
            handbrakeInput = handbrake;
        }

        public void ClearInputOverride()
        {
            inputOverride = false;
            throttleInput = 0f;
            steeringInput = 0f;
            handbrakeInput = false;
        }

        private void Awake()
        {
            EnsureVehicleBody();
        }

        private void EnsureVehicleBody()
        {
            if (vehicleBody != null)
            {
                return;
            }

            vehicleBody = GetComponent<Rigidbody>();
            if (definition != null)
            {
                vehicleBody.mass = definition.Mass;
            }

            // The vehicle root is the wheel contact plane. Keep the center of
            // mass low in the visible chassis without placing it underground.
            vehicleBody.centerOfMass = new Vector3(0f, 0.38f, 0f);
        }

        private void Update()
        {
            if (!controlsEnabled || inputOverride)
            {
                return;
            }

            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                throttleInput = 0f;
                steeringInput = 0f;
                handbrakeInput = false;
                return;
            }

            throttleInput = ReadAxis(
                keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed,
                keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed);
            steeringInput = ReadAxis(
                keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed,
                keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed);
            handbrakeInput = keyboard.spaceKey.isPressed;
        }

        private void FixedUpdate()
        {
            SimulatePhysicsStep(Time.fixedDeltaTime);
        }

        /// <summary>
        /// Runs one controller step. FixedUpdate uses this in game and the
        /// editor validator uses it with a private physics scene.
        /// </summary>
        public void SimulatePhysicsStep(float deltaTime)
        {
            EnsureVehicleBody();
            if (!controlsEnabled || definition == null || vehicleBody == null)
            {
                return;
            }

            deltaTime = Mathf.Max(0.0001f, deltaTime);

            ActivePhysicsSteps++;
            LastDriveAcceleration = 0f;

            smoothedSteering = Mathf.MoveTowards(
                smoothedSteering,
                steeringInput,
                steeringResponse * deltaTime);
            if (wheelPhysics != null)
            {
                wheelPhysics.Simulate(
                    throttleInput,
                    smoothedSteering,
                    handbrakeInput,
                    definition,
                    deltaTime);
                LastDriveAcceleration = wheelPhysics.LastDriveAcceleration;
                return;
            }

            Vector3 velocity = vehicleBody.linearVelocity;
            float forwardSpeed = Vector3.Dot(velocity, transform.forward);
            float absoluteForwardSpeed = Mathf.Abs(forwardSpeed);

            if (Mathf.Abs(throttleInput) > 0.01f)
            {
                float requestedDirection = Mathf.Sign(throttleInput);
                bool changingDirection = absoluteForwardSpeed > 0.35f
                    && Mathf.Sign(forwardSpeed) != requestedDirection;
                if (changingDirection)
                {
                    ApplyLongitudinalBraking(
                        definition.Braking * Mathf.Abs(throttleInput),
                        forwardSpeed,
                        deltaTime);
                }
                else
                {
                    float speedLimit = requestedDirection > 0f
                        ? definition.MaximumSpeed
                        : definition.MaximumSpeed * reverseSpeedRatio;
                    float acceleration = requestedDirection > 0f
                        ? definition.Acceleration
                        : definition.ReverseAcceleration;
                    float speedRatio = Mathf.Clamp01(absoluteForwardSpeed / speedLimit);
                    float powerAtSpeed = Mathf.Lerp(1f, 0.12f, speedRatio * speedRatio);
                    if (absoluteForwardSpeed < speedLimit || changingDirection)
                    {
                        LastDriveAcceleration = requestedDirection
                            * acceleration
                            * powerAtSpeed;
                        vehicleBody.AddForce(
                            transform.forward
                            * LastDriveAcceleration,
                            ForceMode.Acceleration);
                    }
                }
            }
            else
            {
                ApplyLongitudinalBraking(
                    Mathf.Min(rollingResistance, absoluteForwardSpeed / deltaTime),
                    forwardSpeed,
                    deltaTime);
            }

            if (Mathf.Abs(smoothedSteering) > 0.01f && absoluteForwardSpeed > 0.18f)
            {
                float lowSpeedAuthority = Mathf.InverseLerp(0.18f, 2.5f, absoluteForwardSpeed);
                float highSpeedStability = Mathf.Lerp(
                    1f,
                    0.56f,
                    Mathf.Clamp01(absoluteForwardSpeed / definition.MaximumSpeed));
                float direction = Mathf.Sign(forwardSpeed);
                float yaw = smoothedSteering
                    * direction
                    * definition.SteeringSpeed
                    * lowSpeedAuthority
                    * highSpeedStability
                    * deltaTime;
                vehicleBody.MoveRotation(
                    vehicleBody.rotation * Quaternion.Euler(0f, yaw, 0f));
            }

            Vector3 lateralVelocity = transform.right * Vector3.Dot(velocity, transform.right);
            float grip = handbrakeInput ? definition.LateralGrip * 0.28f : definition.LateralGrip;
            vehicleBody.AddForce(-lateralVelocity * grip, ForceMode.Acceleration);

            if (handbrakeInput)
            {
                Vector3 horizontalVelocity = Vector3.ProjectOnPlane(vehicleBody.linearVelocity, Vector3.up);
                float brakeAcceleration = Mathf.Min(
                    definition.Braking * 1.25f,
                    horizontalVelocity.magnitude / deltaTime);
                if (horizontalVelocity.sqrMagnitude > 0.0001f)
                {
                    vehicleBody.AddForce(
                        -horizontalVelocity.normalized * brakeAcceleration,
                        ForceMode.Acceleration);
                }
            }

            Vector3 horizontal = Vector3.ProjectOnPlane(vehicleBody.linearVelocity, Vector3.up);
            vehicleBody.AddForce(
                -horizontal * horizontal.magnitude * aerodynamicDrag,
                ForceMode.Acceleration);
            vehicleBody.AddForce(
                -transform.up * (absoluteForwardSpeed * downforce),
                ForceMode.Acceleration);
        }

        private void ApplyLongitudinalBraking(
            float brakingAcceleration,
            float forwardSpeed,
            float deltaTime)
        {
            if (Mathf.Abs(forwardSpeed) < 0.001f || brakingAcceleration <= 0f)
            {
                return;
            }

            float acceleration = Mathf.Min(
                brakingAcceleration,
                Mathf.Abs(forwardSpeed) / deltaTime);
            vehicleBody.AddForce(
                -transform.forward * (Mathf.Sign(forwardSpeed) * acceleration),
                ForceMode.Acceleration);
        }

        private static float ReadAxis(bool negative, bool positive)
        {
            return (positive ? 1f : 0f) - (negative ? 1f : 0f);
        }
    }
}
