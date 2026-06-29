using NUnit.Framework;
using UnityEngine;

public class ProjectileBallisticsTests
{
    [Test]
    public void ApplyGravity_UsesConfiguredGravityScale()
    {
        Vector3 velocity = new Vector3(0f, 10f, 0f);
        Vector3 gravity = new Vector3(0f, -10f, 0f);

        Vector3 result = ProjectileBallistics.ApplyGravity(velocity, gravity, 0.5f, ProjectileBallistics.DefaultGravityScale);

        Assert.That(result.x, Is.EqualTo(0f).Within(0.0001f));
        Assert.That(result.y, Is.EqualTo(8.25f).Within(0.0001f));
        Assert.That(result.z, Is.EqualTo(0f).Within(0.0001f));
    }

    [Test]
    public void TryBuildSweep_ReturnsNormalizedDirectionDistanceAndEndPoint()
    {
        Vector3 origin = new Vector3(1f, 2f, 3f);
        Vector3 velocity = new Vector3(0f, 0f, 10f);

        bool hasSweep = ProjectileBallistics.TryBuildSweep(origin, velocity, 0.2f, out ProjectileBallistics.Sweep sweep);

        Assert.That(hasSweep, Is.True);
        Assert.That(sweep.Direction.x, Is.EqualTo(0f).Within(0.0001f));
        Assert.That(sweep.Direction.y, Is.EqualTo(0f).Within(0.0001f));
        Assert.That(sweep.Direction.z, Is.EqualTo(1f).Within(0.0001f));
        Assert.That(sweep.Distance, Is.EqualTo(2f).Within(0.0001f));
        Assert.That(sweep.EndPoint, Is.EqualTo(new Vector3(1f, 2f, 5f)));
    }

    [Test]
    public void TryBuildSweep_IgnoresTinyMovement()
    {
        bool hasSweep = ProjectileBallistics.TryBuildSweep(Vector3.zero, Vector3.one, 0.00001f, out ProjectileBallistics.Sweep sweep);

        Assert.That(hasSweep, Is.False);
        Assert.That(sweep.Distance, Is.LessThanOrEqualTo(ProjectileBallistics.MinSweepDistance));
    }
}
