using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

public class EnemySpawnPlannerTests
{
    [Test]
    public void PlanSpawns_StaysOnRingWithinHeightBoundsAndSeparation()
    {
        EnemySpawnPlanner planner = new EnemySpawnPlanner();
        EnemySpawnPlanner.SpawnSettings settings = new EnemySpawnPlanner.SpawnSettings(
            radius: 12f,
            minHeight: 0.7f,
            maxHeight: 3f,
            minSeparation: 2f,
            maxAttemptsPerSpawn: 96);

        List<Vector3> spawns = planner.PlanSpawns(10, settings, seed: 1337);

        Assert.That(spawns.Count, Is.EqualTo(10));
        for (int i = 0; i < spawns.Count; i++)
        {
            Vector3 spawn = spawns[i];
            float horizontalRadius = new Vector2(spawn.x, spawn.z).magnitude;
            Assert.That(horizontalRadius, Is.EqualTo(settings.Radius).Within(0.0001f));
            Assert.That(spawn.y, Is.InRange(settings.MinHeight, settings.MaxHeight));

            for (int j = i + 1; j < spawns.Count; j++)
            {
                Assert.That(Vector3.Distance(spawn, spawns[j]), Is.GreaterThanOrEqualTo(settings.MinSeparation));
            }
        }
    }

    [Test]
    public void PointOnRing_UsesAngleRadiusAndHeight()
    {
        Vector3 point = EnemySpawnPlanner.PointOnRing(Mathf.PI * 0.5f, 12f, 2.25f);

        Assert.That(point.x, Is.EqualTo(0f).Within(0.0001f));
        Assert.That(point.y, Is.EqualTo(2.25f).Within(0.0001f));
        Assert.That(point.z, Is.EqualTo(12f).Within(0.0001f));
    }
}
