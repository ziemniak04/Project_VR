using NUnit.Framework;

public class BowChargeModelTests
{
    [Test]
    public void Evaluate_RequiresMinimumDrawBeforeFire()
    {
        BowChargeModel model = new BowChargeModel();

        BowChargeModel.ChargeResult belowThreshold = model.Evaluate(BowChargeModel.DefaultMinFireDraw - 0.001f);
        BowChargeModel.ChargeResult atThreshold = model.Evaluate(BowChargeModel.DefaultMinFireDraw);

        Assert.That(belowThreshold.CanFire, Is.False);
        Assert.That(atThreshold.CanFire, Is.True);
    }

    [Test]
    public void Evaluate_ClampsChargeSpeedAndDamageAtFullDraw()
    {
        BowChargeModel model = new BowChargeModel();

        BowChargeModel.ChargeResult result = model.Evaluate(BowChargeModel.DefaultMaxDrawDistance * 4f);

        Assert.That(result.DrawDistance, Is.EqualTo(BowChargeModel.DefaultMaxDrawDistance).Within(0.0001f));
        Assert.That(result.ChargePercent, Is.EqualTo(1f).Within(0.0001f));
        Assert.That(result.ArrowSpeed, Is.EqualTo(BowChargeModel.DefaultMaxArrowSpeed).Within(0.0001f));
        Assert.That(result.Damage, Is.EqualTo(BowChargeModel.DefaultMaxDamage));
    }

    [Test]
    public void Evaluate_MapsPartialChargeToCurrentProjectileFormula()
    {
        BowChargeModel model = new BowChargeModel();
        float halfDraw = BowChargeModel.DefaultMaxDrawDistance * 0.5f;

        BowChargeModel.ChargeResult result = model.Evaluate(halfDraw);

        Assert.That(result.ChargePercent, Is.EqualTo(0.5f).Within(0.0001f));
        Assert.That(result.ArrowSpeed, Is.EqualTo(21.5f).Within(0.0001f));
        Assert.That(result.Damage, Is.EqualTo(2));
    }
}
