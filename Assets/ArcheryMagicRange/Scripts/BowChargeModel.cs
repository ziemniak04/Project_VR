using UnityEngine;

public sealed class BowChargeModel
{
    public const float DefaultMaxDrawDistance = 0.72f;
    public const float DefaultMinFireDraw = 0.04f;
    public const float DefaultMinArrowSpeed = 9f;
    public const float DefaultMaxArrowSpeed = 34f;
    public const int DefaultMinDamage = 1;
    public const int DefaultMaxDamage = 3;

    private readonly float maxDrawDistance;
    private readonly float minFireDraw;
    private readonly float minArrowSpeed;
    private readonly float maxArrowSpeed;
    private readonly int minDamage;
    private readonly int maxDamage;

    public BowChargeModel(
        float maxDrawDistance = DefaultMaxDrawDistance,
        float minFireDraw = DefaultMinFireDraw,
        float minArrowSpeed = DefaultMinArrowSpeed,
        float maxArrowSpeed = DefaultMaxArrowSpeed,
        int minDamage = DefaultMinDamage,
        int maxDamage = DefaultMaxDamage)
    {
        this.maxDrawDistance = Mathf.Max(0.001f, maxDrawDistance);
        this.minFireDraw = Mathf.Clamp(minFireDraw, 0f, this.maxDrawDistance);
        this.minArrowSpeed = Mathf.Min(minArrowSpeed, maxArrowSpeed);
        this.maxArrowSpeed = Mathf.Max(minArrowSpeed, maxArrowSpeed);
        this.minDamage = Mathf.Min(minDamage, maxDamage);
        this.maxDamage = Mathf.Max(minDamage, maxDamage);
    }

    public float ClampDraw(float drawDistance)
    {
        return Mathf.Clamp(drawDistance, 0f, maxDrawDistance);
    }

    public float GetChargePercent(float drawDistance)
    {
        return ClampDraw(drawDistance) / maxDrawDistance;
    }

    public bool CanFire(float drawDistance)
    {
        return ClampDraw(drawDistance) >= minFireDraw;
    }

    public ChargeResult Evaluate(float drawDistance)
    {
        float clampedDraw = ClampDraw(drawDistance);
        float chargePercent = clampedDraw / maxDrawDistance;
        float speed = Mathf.Lerp(minArrowSpeed, maxArrowSpeed, chargePercent);
        int damage = Mathf.CeilToInt(Mathf.Lerp(minDamage, maxDamage, chargePercent));

        return new ChargeResult(clampedDraw, chargePercent, clampedDraw >= minFireDraw, speed, damage);
    }

    public readonly struct ChargeResult
    {
        public readonly float DrawDistance;
        public readonly float ChargePercent;
        public readonly bool CanFire;
        public readonly float ArrowSpeed;
        public readonly int Damage;

        public ChargeResult(float drawDistance, float chargePercent, bool canFire, float arrowSpeed, int damage)
        {
            DrawDistance = drawDistance;
            ChargePercent = chargePercent;
            CanFire = canFire;
            ArrowSpeed = arrowSpeed;
            Damage = damage;
        }
    }
}

