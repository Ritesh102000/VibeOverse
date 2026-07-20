using ObliteratusAI.City;
using ObliteratusAI.Pedestrians;
using ObliteratusAI.Player;
using ObliteratusAI.Traffic;
using ObliteratusAI.Vehicles;
using ObliteratusAI.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace ObliteratusAI.EditorTools
{
    /// <summary>
    /// Fast scene validation that does not enter Play Mode. This catches
    /// generated-content regressions while keeping the editor responsive.
    /// </summary>
    internal static class StylizedCityStaticValidator
    {
        private const string ScenePath =
            "Assets/_Project/Scenes/Test/StylizedCitySandbox.unity";

        [MenuItem("OBLITERATUS AI/Validation/Run Stylized City Static Test")]
        public static void RunFromMenu()
        {
            if (EditorApplication.isPlayingOrWillChangePlaymode)
            {
                Debug.LogError("Stop Play Mode before running the static city test.");
                return;
            }

            if (SceneManager.GetActiveScene().path != ScenePath)
            {
                EditorSceneManager.OpenScene(ScenePath);
            }

            bool passed = Validate(out string message);
            if (passed)
            {
                Debug.Log($"Stylized city static test passed: {message}");
            }
            else
            {
                Debug.LogError($"Stylized city static test failed: {message}");
            }
        }

        internal static bool Validate(out string message)
        {
            PlayerMotor player = Object.FindFirstObjectByType<PlayerMotor>();
            TrafficSystem traffic = Object.FindFirstObjectByType<TrafficSystem>();
            PedestrianSystem pedestrians = Object.FindFirstObjectByType<PedestrianSystem>();
            GroundCoverRenderer groundCover =
                Object.FindFirstObjectByType<GroundCoverRenderer>();
            ArcadeVehicleController vehicle =
                Object.FindFirstObjectByType<ArcadeVehicleController>();
            GameObject surround = GameObject.Find("Surround");
            if (player == null
                || traffic == null
                || pedestrians == null
                || groundCover == null
                || vehicle == null
                || surround == null)
            {
                message = $"Required systems missing: player={player != null}, "
                    + $"traffic={traffic != null}, pedestrians={pedestrians != null}, "
                    + $"cover={groundCover != null}, vehicle={vehicle != null}, "
                    + $"surround={surround != null}.";
                return false;
            }
            if (traffic.ConfiguredCount != 24 || pedestrians.ConfiguredCount != 28)
            {
                message = $"Unexpected configured populations: traffic="
                    + $"{traffic.ConfiguredCount}/24, pedestrians="
                    + $"{pedestrians.ConfiguredCount}/28.";
                return false;
            }

            CityLayout.BlockRect factoryPlot = CityLayout.FactoryPlot;
            GameObject foundation = GameObject.Find("CityFoundation");
            BoxCollider foundationCollider = foundation != null
                ? foundation.GetComponent<BoxCollider>()
                : null;
            GameObject factorySlab = GameObject.Find("Block_2_2");
            MeshFilter factorySlabFilter = factorySlab != null
                ? factorySlab.GetComponent<MeshFilter>()
                : null;
            Vector3 renderedFactorySize = factorySlabFilter != null
                && factorySlabFilter.sharedMesh != null
                    ? factorySlabFilter.sharedMesh.bounds.size
                    : Vector3.zero;
            if (factoryPlot.Width < 90f
                || factoryPlot.Depth < 90f
                || foundationCollider == null
                || Mathf.Abs(foundationCollider.size.x - CityLayout.FoundationSize) > 0.01f
                || Mathf.Abs(foundationCollider.size.z - CityLayout.FoundationSize) > 0.01f
                || Mathf.Abs(renderedFactorySize.x - factoryPlot.Width) > 0.01f
                || Mathf.Abs(renderedFactorySize.z - factoryPlot.Depth) > 0.01f)
            {
                message = $"Expanded city layout is missing: factory plot="
                    + $"{factoryPlot.Width:F1}x{factoryPlot.Depth:F1} m, foundation="
                    + $"{(foundationCollider != null ? foundationCollider.size.ToString() : "missing")}, "
                    + $"rendered factory={renderedFactorySize}.";
                return false;
            }

            GameObject mobilityLanes = GameObject.Find("MobilityLanes");
            float expectedLaneOffset = CityLayout.RoadWidth * 0.40f;
            int misplacedLanes = 0;
            if (mobilityLanes != null)
            {
                foreach (Transform lane in mobilityLanes.transform)
                {
                    float actualOffset = lane.name.StartsWith("NorthSouth")
                        ? Mathf.Abs(lane.position.x - CityLayout.FactoryApproachStreet)
                        : Mathf.Abs(lane.position.z - CityLayout.FactoryApproachStreet);
                    if (Mathf.Abs(actualOffset - expectedLaneOffset) > 0.01f)
                    {
                        misplacedLanes++;
                    }
                }
            }
            if (mobilityLanes == null || misplacedLanes > 0)
            {
                message = $"Mobility lanes are not aligned to the factory approach road: "
                    + $"root={mobilityLanes != null}, misplaced={misplacedLanes}.";
                return false;
            }

            Transform trees = surround.transform.Find("Trees");
            Transform bushes = surround.transform.Find("Bushes");
            Transform rocks = surround.transform.Find("Rocks");
            Transform gateway = surround.transform.Find("EastGatewayNature");
            Transform gatewayTrees = gateway != null ? gateway.Find("Trees") : null;
            Transform gatewayBushes = gateway != null ? gateway.Find("Bushes") : null;
            Transform gatewayRocks = gateway != null ? gateway.Find("Rocks") : null;
            Transform gatewayCover = gateway != null ? gateway.Find("NearFieldCover") : null;
            if (!HasCount(trees, 1650)
                || !HasCount(bushes, 1400)
                || !HasCount(rocks, 260)
                || !HasCount(gatewayTrees, 30)
                || !HasCount(gatewayBushes, 180)
                || !HasCount(gatewayRocks, 36)
                || !HasCount(gatewayCover, 1200))
            {
                message = $"Unexpected vegetation hierarchy/counts: trees={Count(trees)}, "
                    + $"bushes={Count(bushes)}, rocks={Count(rocks)}, "
                    + $"gatewayTrees={Count(gatewayTrees)}, "
                    + $"gatewayBushes={Count(gatewayBushes)}, "
                    + $"gatewayRocks={Count(gatewayRocks)}, "
                    + $"gatewayCover={Count(gatewayCover)}.";
                return false;
            }

            int floatingRoots = CountFloatingRoots(trees, 0.04f, out float maximumFloat);
            floatingRoots += CountFloatingRoots(bushes, 0.04f, out float bushFloat);
            floatingRoots += CountFloatingRoots(rocks, 0.04f, out float rockFloat);
            floatingRoots += CountFloatingRoots(gatewayTrees, 0.04f, out float gatewayTreeFloat);
            floatingRoots += CountFloatingRoots(gatewayBushes, 0.04f, out float gatewayBushFloat);
            floatingRoots += CountFloatingRoots(gatewayRocks, 0.04f, out float gatewayRockFloat);
            maximumFloat = Mathf.Max(
                maximumFloat,
                bushFloat,
                rockFloat,
                gatewayTreeFloat,
                gatewayBushFloat,
                gatewayRockFloat);
            if (floatingRoots > 0)
            {
                message = $"Found {floatingRoots} vegetation roots above the rendered terrain "
                    + $"surface (maximum {maximumFloat:F3} m).";
                return false;
            }

            float maximumCoverError = 0f;
            for (int i = 0; i < gatewayCover.childCount; i++)
            {
                Transform cover = gatewayCover.GetChild(i);
                float expectedY = TerrainSampler.SurfaceHeightAt(
                    cover.position.x, cover.position.z) - 0.012f;
                maximumCoverError = Mathf.Max(
                    maximumCoverError,
                    Mathf.Abs(cover.position.y - expectedY));
            }
            if (maximumCoverError > 0.035f)
            {
                message = $"Near-field grass grounding error is {maximumCoverError:F3} m.";
                return false;
            }
            if (groundCover.InstanceCount != 76000 || groundCover.BatchCount == 0)
            {
                message = $"Ground cover is incomplete: instances={groundCover.InstanceCount}, "
                    + $"batches={groundCover.BatchCount}.";
                return false;
            }

            float minimumTerrainHeight = float.PositiveInfinity;
            float maximumTerrainHeight = float.NegativeInfinity;
            foreach (MeshFilter filter in surround.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.name.StartsWith("TerrainChunk") || filter.sharedMesh == null)
                {
                    continue;
                }

                Bounds bounds = TransformBounds(
                    filter.transform.localToWorldMatrix,
                    filter.sharedMesh.bounds);
                minimumTerrainHeight = Mathf.Min(minimumTerrainHeight, bounds.min.y);
                maximumTerrainHeight = Mathf.Max(maximumTerrainHeight, bounds.max.y);
            }
            float terrainRelief = maximumTerrainHeight - minimumTerrainHeight;
            if (!float.IsFinite(terrainRelief) || terrainRelief < 25f)
            {
                message = $"Terrain relief is invalid or too flat: {terrainRelief:F1} m.";
                return false;
            }

            BoxCollider chassis = vehicle.GetComponent<BoxCollider>();
            VehicleWheelAnimator wheelAnimator = vehicle.GetComponent<VehicleWheelAnimator>();
            PrometeoWheelVehiclePhysics wheelPhysics =
                vehicle.GetComponent<PrometeoWheelVehiclePhysics>();
            if (chassis == null || wheelAnimator == null || wheelPhysics == null)
            {
                message = "Player car is missing its chassis, wheel animator, or wheel physics.";
                return false;
            }
            float chassisBottomOffset = chassis.center.y - chassis.size.y * 0.5f;
            int wheelPivotCount = 0;
            foreach (Transform child in vehicle.GetComponentsInChildren<Transform>(true))
            {
                if (child.name.StartsWith("WheelPivot_"))
                {
                    wheelPivotCount++;
                }
            }
            float maximumWheelContactError = 0f;
            foreach (WheelCollider wheel in wheelPhysics.WheelColliders)
            {
                Vector3 localPosition = vehicle.transform.InverseTransformPoint(
                    wheel.transform.position);
                float contactOffset = localPosition.y + wheel.center.y - wheel.radius;
                maximumWheelContactError = Mathf.Max(
                    maximumWheelContactError,
                    Mathf.Abs(contactOffset));
            }
            bool usesAfrc = vehicle.Definition != null
                && vehicle.Definition.VisualPrefab != null
                && vehicle.Definition.VisualPrefab.name == "AFRC_PlayerCarVisual";
            if (chassisBottomOffset < 0.18f
                || Mathf.Abs(vehicle.transform.position.y - 0.052f) > 0.01f
                || wheelPivotCount != 4
                || wheelPhysics.ConfiguredWheelCount != 4
                || maximumWheelContactError > 0.12f
                || !usesAfrc)
            {
                message = $"Player car grounding/wheels invalid: contactOffset="
                    + $"{chassisBottomOffset:F3} m, parkedY={vehicle.transform.position.y:F3}, "
                    + $"wheelPivots={wheelPivotCount}, colliders="
                    + $"{wheelPhysics.ConfiguredWheelCount}, wheelError="
                    + $"{maximumWheelContactError:F3} m, AFRC={usesAfrc}.";
                return false;
            }

            message = $"all required systems, configured 24-car traffic and "
                + $"28-pedestrian pool, 1650 trees, 1400 bushes, 260 rocks, "
                + $"1200 near-field cover objects, {groundCover.InstanceCount} instanced cover "
                + $"placements, {terrainRelief:F1} m terrain relief, and grounded player car "
                + $"validated with AFRC visuals and Prometeo-inspired wheel physics "
                + $"(max cover error {maximumCoverError:F3} m).";
            return true;
        }

        private static int CountFloatingRoots(
            Transform parent,
            float tolerance,
            out float maximumFloat)
        {
            maximumFloat = 0f;
            int floating = 0;
            for (int i = 0; i < parent.childCount; i++)
            {
                Transform child = parent.GetChild(i);
                float heightAboveSurface = child.position.y
                    - TerrainSampler.SurfaceHeightAt(child.position.x, child.position.z);
                maximumFloat = Mathf.Max(maximumFloat, heightAboveSurface);
                if (heightAboveSurface > tolerance)
                {
                    floating++;
                }
            }
            return floating;
        }

        private static Bounds TransformBounds(Matrix4x4 matrix, Bounds localBounds)
        {
            Vector3 center = matrix.MultiplyPoint3x4(localBounds.center);
            Vector3 extents = localBounds.extents;
            Vector3 axisX = matrix.MultiplyVector(new Vector3(extents.x, 0f, 0f));
            Vector3 axisY = matrix.MultiplyVector(new Vector3(0f, extents.y, 0f));
            Vector3 axisZ = matrix.MultiplyVector(new Vector3(0f, 0f, extents.z));
            extents = new Vector3(
                Mathf.Abs(axisX.x) + Mathf.Abs(axisY.x) + Mathf.Abs(axisZ.x),
                Mathf.Abs(axisX.y) + Mathf.Abs(axisY.y) + Mathf.Abs(axisZ.y),
                Mathf.Abs(axisX.z) + Mathf.Abs(axisY.z) + Mathf.Abs(axisZ.z));
            return new Bounds(center, extents * 2f);
        }

        private static bool HasCount(Transform parent, int expected)
        {
            return parent != null && parent.childCount == expected;
        }

        private static int Count(Transform parent)
        {
            return parent != null ? parent.childCount : -1;
        }
    }
}
