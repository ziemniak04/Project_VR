using System.Collections.Generic;
using UnityEngine;

public sealed class EnemySpawnPlanner
{
    public const int DefaultMaxAttemptsPerSpawn = 48;

    public List<Vector3> PlanSpawns(int count, SpawnSettings settings, int seed)
    {
        int spawnCount = Mathf.Max(0, count);
        List<Vector3> spawns = new List<Vector3>(spawnCount);
        if (spawnCount == 0)
        {
            return spawns;
        }

        System.Random random = new System.Random(seed);
        for (int i = 0; i < spawnCount; i++)
        {
            spawns.Add(ChooseSpawn(spawns, settings, random));
        }

        return spawns;
    }

    public static Vector3 PointOnRing(float angleRadians, float radius, float height)
    {
        return new Vector3(Mathf.Cos(angleRadians) * radius, height, Mathf.Sin(angleRadians) * radius);
    }

    public static bool HasMinimumSeparation(Vector3 candidate, IList<Vector3> existingSpawns, float minSeparation)
    {
        if (existingSpawns == null || existingSpawns.Count == 0)
        {
            return true;
        }

        float requiredSqrDistance = Mathf.Max(0f, minSeparation);
        requiredSqrDistance *= requiredSqrDistance;
        for (int i = 0; i < existingSpawns.Count; i++)
        {
            if ((candidate - existingSpawns[i]).sqrMagnitude < requiredSqrDistance)
            {
                return false;
            }
        }

        return true;
    }

    private static Vector3 ChooseSpawn(IList<Vector3> existingSpawns, SpawnSettings settings, System.Random random)
    {
        Vector3 bestCandidate = Vector3.zero;
        float bestNearestDistance = -1f;

        for (int attempt = 0; attempt < settings.MaxAttemptsPerSpawn; attempt++)
        {
            Vector3 candidate = CreateCandidate(settings, random);
            if (HasMinimumSeparation(candidate, existingSpawns, settings.MinSeparation))
            {
                return candidate;
            }

            float nearestDistance = GetNearestDistance(candidate, existingSpawns);
            if (nearestDistance > bestNearestDistance)
            {
                bestNearestDistance = nearestDistance;
                bestCandidate = candidate;
            }
        }

        return bestCandidate;
    }

    private static Vector3 CreateCandidate(SpawnSettings settings, System.Random random)
    {
        float angle = NextFloat(random, 0f, Mathf.PI * 2f);
        float height = NextFloat(random, settings.MinHeight, settings.MaxHeight);
        return PointOnRing(angle, settings.Radius, height);
    }

    private static float GetNearestDistance(Vector3 candidate, IList<Vector3> existingSpawns)
    {
        if (existingSpawns == null || existingSpawns.Count == 0)
        {
            return float.PositiveInfinity;
        }

        float nearestSqrDistance = float.PositiveInfinity;
        for (int i = 0; i < existingSpawns.Count; i++)
        {
            nearestSqrDistance = Mathf.Min(nearestSqrDistance, (candidate - existingSpawns[i]).sqrMagnitude);
        }

        return Mathf.Sqrt(nearestSqrDistance);
    }

    private static float NextFloat(System.Random random, float minInclusive, float maxInclusive)
    {
        if (Mathf.Approximately(minInclusive, maxInclusive))
        {
            return minInclusive;
        }

        return minInclusive + (float)random.NextDouble() * (maxInclusive - minInclusive);
    }

    public readonly struct SpawnSettings
    {
        public readonly float Radius;
        public readonly float MinHeight;
        public readonly float MaxHeight;
        public readonly float MinSeparation;
        public readonly int MaxAttemptsPerSpawn;

        public SpawnSettings(
            float radius,
            float minHeight,
            float maxHeight,
            float minSeparation = 0f,
            int maxAttemptsPerSpawn = DefaultMaxAttemptsPerSpawn)
        {
            Radius = Mathf.Max(0f, radius);
            MinHeight = Mathf.Min(minHeight, maxHeight);
            MaxHeight = Mathf.Max(minHeight, maxHeight);
            MinSeparation = Mathf.Max(0f, minSeparation);
            MaxAttemptsPerSpawn = Mathf.Max(1, maxAttemptsPerSpawn);
        }
    }
}
