using UnityEngine;

public class XRArrowProjectile : MonoBehaviour
{
    [SerializeField] private float lifetime = 8f;
    [SerializeField] private float hitRadius = 0.14f;
    [SerializeField] private float armingDelay = 0.02f;

    private readonly RaycastHit[] sweepHits = new RaycastHit[32];
    private readonly Collider[] overlapHits = new Collider[32];
    private Vector3 velocity;
    private int damage;
    private MagicRangeGame game;
    private bool consumed;
    private float age;
    private Collider ignoredOwnerCollider;
    private Transform ignoredOwnerRoot;

    public void Launch(MagicRangeGame owner, Vector3 launchVelocity, int projectileDamage, float secondsToLive)
    {
        Launch(owner, launchVelocity, projectileDamage, secondsToLive, null, armingDelay);
    }

    public void Launch(MagicRangeGame owner, Vector3 launchVelocity, int projectileDamage, float secondsToLive, Collider ownerCollider, float projectileArmingDelay)
    {
        game = owner;
        velocity = launchVelocity;
        damage = Mathf.Max(1, projectileDamage);
        lifetime = Mathf.Max(0.01f, secondsToLive);
        armingDelay = Mathf.Max(0f, projectileArmingDelay);
        age = 0f;
        consumed = false;
        IgnoreOwner(ownerCollider);
    }

    public void IgnoreOwner(Collider ownerCollider)
    {
        ignoredOwnerCollider = ownerCollider;
        ignoredOwnerRoot = ownerCollider != null ? ownerCollider.transform : null;

        if (ownerCollider == null)
        {
            return;
        }

        Collider[] projectileColliders = GetComponentsInChildren<Collider>();
        for (int i = 0; i < projectileColliders.Length; i++)
        {
            if (projectileColliders[i] != null)
            {
                Physics.IgnoreCollision(projectileColliders[i], ownerCollider, true);
            }
        }
    }

    public void IgnoreOwner(Transform ownerRoot)
    {
        ignoredOwnerCollider = null;
        ignoredOwnerRoot = ownerRoot;
    }

    private void Update()
    {
        if (consumed)
        {
            return;
        }

        float deltaTime = Time.deltaTime;
        age += deltaTime;
        lifetime -= deltaTime;
        if (lifetime <= 0f)
        {
            Destroy(gameObject);
            return;
        }

        velocity = ProjectileBallistics.ApplyGravity(velocity, Physics.gravity, deltaTime);
        if (!ProjectileBallistics.TryBuildSweep(transform.position, velocity, deltaTime, out ProjectileBallistics.Sweep sweep))
        {
            return;
        }

        if (age >= armingDelay)
        {
            if (TryGetOverlapHit(out Collider overlapCollider))
            {
                Vector3 hitPoint = overlapCollider.ClosestPoint(transform.position);
                if (TryConsumeHit(overlapCollider, hitPoint, true))
                {
                    return;
                }
            }

            if (TryGetHit(sweep, out RaycastHit hit) && TryConsumeHit(hit.collider, hit.point, true))
            {
                return;
            }
        }

        transform.position = sweep.EndPoint;
        if (velocity.sqrMagnitude > 0.01f)
        {
            transform.rotation = Quaternion.LookRotation(velocity.normalized, Vector3.up);
        }
    }

    private bool TryConsumeHit(Collider hitCollider, Vector3 hitPoint, bool stickToSurface)
    {
        if (hitCollider == null)
        {
            return false;
        }

        RangeEnemy enemy = hitCollider.GetComponentInParent<RangeEnemy>();
        if (enemy != null)
        {
            consumed = true;
            enemy.TakeDamage(damage, hitPoint);
            if (game != null)
            {
                game.SpawnBurst(hitPoint, new Color(1f, 0.82f, 0.28f), 18, 4.5f);
            }
            Destroy(gameObject);
            return true;
        }

        if (!hitCollider.isTrigger && hitCollider.attachedRigidbody == null)
        {
            consumed = true;
            if (stickToSurface)
            {
                transform.position = hitPoint;
            }
            Destroy(gameObject, 2.0f);
            return true;
        }

        return false;
    }

    private bool TryGetOverlapHit(out Collider closestCollider)
    {
        int hitCount = Physics.OverlapSphereNonAlloc(transform.position, hitRadius, overlapHits, ~0, QueryTriggerInteraction.Collide);
        Collider fallbackCollider = null;
        float fallbackDistance = float.PositiveInfinity;

        for (int i = 0; i < hitCount; i++)
        {
            Collider candidate = overlapHits[i];
            if (IsIgnoredCollider(candidate))
            {
                continue;
            }

            if (candidate.GetComponentInParent<RangeEnemy>() != null)
            {
                closestCollider = candidate;
                return true;
            }

            if (candidate.isTrigger || candidate.attachedRigidbody != null)
            {
                continue;
            }

            Vector3 closestPoint = candidate.ClosestPoint(transform.position);
            float distance = (closestPoint - transform.position).sqrMagnitude;
            if (distance < fallbackDistance)
            {
                fallbackDistance = distance;
                fallbackCollider = candidate;
            }
        }

        closestCollider = fallbackCollider;
        return closestCollider != null;
    }

    private bool TryGetHit(ProjectileBallistics.Sweep sweep, out RaycastHit closestHit)
    {
        int hitCount = Physics.SphereCastNonAlloc(sweep.Origin, hitRadius, sweep.Direction, sweepHits, sweep.Distance, ~0, QueryTriggerInteraction.Collide);
        int closestEnemyIndex = -1;
        int closestWorldIndex = -1;
        float closestEnemyDistance = float.PositiveInfinity;
        float closestWorldDistance = float.PositiveInfinity;

        for (int i = 0; i < hitCount; i++)
        {
            RaycastHit hit = sweepHits[i];
            if (IsIgnoredCollider(hit.collider))
            {
                continue;
            }

            if (hit.collider.GetComponentInParent<RangeEnemy>() != null)
            {
                if (hit.distance < closestEnemyDistance)
                {
                    closestEnemyIndex = i;
                    closestEnemyDistance = hit.distance;
                }
                continue;
            }

            if (!hit.collider.isTrigger && hit.distance < closestWorldDistance)
            {
                closestWorldIndex = i;
                closestWorldDistance = hit.distance;
            }
        }

        if (closestEnemyIndex >= 0 && closestEnemyDistance <= closestWorldDistance + 0.05f)
        {
            closestHit = sweepHits[closestEnemyIndex];
            return true;
        }

        if (closestWorldIndex >= 0)
        {
            closestHit = sweepHits[closestWorldIndex];
            return true;
        }

        if (closestEnemyIndex >= 0)
        {
            closestHit = sweepHits[closestEnemyIndex];
            return true;
        }

        closestHit = default(RaycastHit);
        return false;
    }

    private bool IsIgnoredCollider(Collider candidate)
    {
        if (candidate == null)
        {
            return true;
        }

        Transform candidateTransform = candidate.transform;
        if (candidateTransform == transform || candidateTransform.IsChildOf(transform))
        {
            return true;
        }

        if (ignoredOwnerCollider != null && candidate == ignoredOwnerCollider)
        {
            return true;
        }

        return ignoredOwnerRoot != null && (candidateTransform == ignoredOwnerRoot || candidateTransform.IsChildOf(ignoredOwnerRoot));
    }
}
