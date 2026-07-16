using UnityEngine;

namespace ObliteratusAI.Vehicles
{
    [CreateAssetMenu(menuName = "OBLITERATUS AI/Vehicle Definition", fileName = "VehicleDefinition")]
    public sealed class VehicleDefinition : ScriptableObject
    {
        [SerializeField] private string vehicleId = "prototype-sedan";
        [SerializeField] private string displayName = "Prototype Sedan";
        [SerializeField] private GameObject visualPrefab;
        [SerializeField] private float mass = 1150f;
        [SerializeField] private float acceleration = 11.5f;
        [SerializeField] private float reverseAcceleration = 8f;
        [SerializeField] private float maximumSpeed = 22f;
        [SerializeField] private float steeringSpeed = 76f;
        [SerializeField] private float braking = 20f;
        [SerializeField] private float lateralGrip = 10f;

        public string VehicleId => vehicleId;
        public string DisplayName => displayName;
        public GameObject VisualPrefab => visualPrefab;
        public float Mass => mass;
        public float Acceleration => acceleration;
        public float ReverseAcceleration => reverseAcceleration;
        public float MaximumSpeed => maximumSpeed;
        public float SteeringSpeed => steeringSpeed;
        public float Braking => braking;
        public float LateralGrip => lateralGrip;

        public void ConfigurePrototype(GameObject newVisualPrefab)
        {
            visualPrefab = newVisualPrefab;
            mass = 1150f;
            acceleration = 11.5f;
            reverseAcceleration = 8f;
            maximumSpeed = 22f;
            steeringSpeed = 76f;
            braking = 20f;
            lateralGrip = 10f;
        }
    }
}
