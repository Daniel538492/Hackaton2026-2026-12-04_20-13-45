using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace SantaHeist
{
    /// Pieczenie NavMesha w trakcie gry dla aktualnie wczytanego domu.
    /// Własny typ agenta (promień 0,25 m), bo domyślny „Humanoid” (0,5 m) nie mieści się w drzwiach 1 m.
    public static class HouseNav
    {
        public const int IgnoreRaycastLayer = 2;

        static NavMeshBuildSettings settings;
        static bool hasSettings;
        static NavMeshDataInstance instance;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics()
        {
            hasSettings = false;
            instance = default;
        }

        public static int AgentTypeId
        {
            get
            {
                EnsureSettings();
                return settings.agentTypeID;
            }
        }

        public static NavMeshQueryFilter Filter => new NavMeshQueryFilter
        {
            agentTypeID = AgentTypeId,
            areaMask = NavMesh.AllAreas
        };

        static void EnsureSettings()
        {
            if (hasSettings) return;
            settings = NavMesh.CreateSettings();
            settings.agentRadius = 0.25f;
            settings.agentHeight = 1.6f;
            settings.agentClimb = 0.35f;
            settings.agentSlope = 45f;
            settings.overrideVoxelSize = true;
            settings.voxelSize = 0.08f;
            settings.minRegionArea = 0.5f;
            hasSettings = true;
        }

        public static void Build(Transform houseRoot)
        {
            EnsureSettings();
            Clear();

            var renderers = houseRoot.GetComponentsInChildren<Renderer>();
            var bounds = new Bounds(houseRoot.position, Vector3.one);
            foreach (var r in renderers) bounds.Encapsulate(r.bounds);
            bounds.Expand(2f);

            var sources = new List<NavMeshBuildSource>();
            NavMeshBuilder.CollectSources(bounds, ~(1 << IgnoreRaycastLayer), NavMeshCollectGeometry.PhysicsColliders,
                0, new List<NavMeshBuildMarkup>(), sources);

            var data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            instance = NavMesh.AddNavMeshData(data);
        }

        public static void Clear()
        {
            if (instance.valid) instance.Remove();
        }

        public static bool Sample(Vector3 position, float maxDistance, out Vector3 result)
        {
            if (NavMesh.SamplePosition(position, out var hit, maxDistance, Filter))
            {
                result = hit.position;
                return true;
            }
            result = position;
            return false;
        }
    }
}
