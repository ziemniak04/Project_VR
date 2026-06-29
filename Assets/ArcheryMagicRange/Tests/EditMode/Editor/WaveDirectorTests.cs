using NUnit.Framework;

public class WaveDirectorTests
{
    [TestCase(1, 6, 1.09f, 15)]
    [TestCase(4, 12, 0.91f, 60)]
    [TestCase(20, 44, 0.45f, 300)]
    public void CreatePlan_UsesExpectedWaveCountsIntervalsAndRewards(int waveNumber, int expectedEnemies, float expectedInterval, int expectedBonus)
    {
        WaveDirector director = new WaveDirector();

        WaveDirector.WavePlan plan = director.CreatePlan(waveNumber);

        Assert.That(plan.WaveNumber, Is.EqualTo(waveNumber));
        Assert.That(plan.EnemyCount, Is.EqualTo(expectedEnemies));
        Assert.That(plan.SpawnInterval, Is.EqualTo(expectedInterval).Within(0.0001f));
        Assert.That(plan.ClearBonus, Is.EqualTo(expectedBonus));
    }

    [Test]
    public void CreatePlan_ClampsInvalidWaveToFirstWave()
    {
        WaveDirector director = new WaveDirector();

        WaveDirector.WavePlan plan = director.CreatePlan(0);

        Assert.That(plan.WaveNumber, Is.EqualTo(1));
        Assert.That(plan.EnemyCount, Is.EqualTo(6));
    }
}
