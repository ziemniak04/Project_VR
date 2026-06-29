using UnityEngine;

public static class ProjectileBallistics
{
    public const float DefaultGravityScale = 0.35f;
    public const float MinSweepDistance = 0.0001f;

    public static Vector3 ApplyGravity(Vector3 velocity, Vector3 gravity, float deltaTime, float gravityScale = DefaultGravityScale)
    {
        float safeDeltaTime = Mathf.Max(0f, deltaTime);
        float safeGravityScale = Mathf.Max(0f, gravityScale);
        return velocity + gravity * safeGravityScale * safeDeltaTime;
    }

    public static Vector3 CalculateMovement(Vector3 velocity, float deltaTime)
    {
        return velocity * Mathf.Max(0f, deltaTime);
    }

    public static bool TryBuildSweep(Vector3 origin, Vector3 velocity, float deltaTime, out Sweep sweep)
    {
        return TryBuildSweepFromMovement(origin, CalculateMovement(velocity, deltaTime), out sweep);
    }

    public static bool TryBuildSweepFromMovement(Vector3 origin, Vector3 movement, out Sweep sweep)
    {
        float distance = movement.magnitude;
        if (distance <= MinSweepDistance)
        {
            sweep = new Sweep(origin, movement, Vector3.forward, distance);
            return false;
        }

        sweep = new Sweep(origin, movement, movement / distance, distance);
        return true;
    }

    public readonly struct Sweep
    {
        public readonly Vector3 Origin;
        public readonly Vector3 Movement;
        public readonly Vector3 Direction;
        public readonly float Distance;

        public Sweep(Vector3 origin, Vector3 movement, Vector3 direction, float distance)
        {
            Origin = origin;
            Movement = movement;
            Direction = direction;
            Distance = distance;
        }

        public Vector3 EndPoint => Origin + Movement;
    }
}
