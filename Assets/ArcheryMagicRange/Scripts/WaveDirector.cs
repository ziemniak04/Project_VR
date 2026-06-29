using UnityEngine;

public sealed class WaveDirector
{
    public const int DefaultBaseEnemyCount = 4;
    public const int DefaultEnemiesPerWave = 2;
    public const float DefaultBaseSpawnInterval = 1.15f;
    public const float DefaultSpawnIntervalReductionPerWave = 0.06f;
    public const float DefaultMinSpawnInterval = 0.45f;
    public const int DefaultClearBonusPerWave = 15;

    private readonly int baseEnemyCount;
    private readonly int enemiesPerWave;
    private readonly float baseSpawnInterval;
    private readonly float spawnIntervalReductionPerWave;
    private readonly float minSpawnInterval;
    private readonly int clearBonusPerWave;

    public WaveDirector(
        int baseEnemyCount = DefaultBaseEnemyCount,
        int enemiesPerWave = DefaultEnemiesPerWave,
        float baseSpawnInterval = DefaultBaseSpawnInterval,
        float spawnIntervalReductionPerWave = DefaultSpawnIntervalReductionPerWave,
        float minSpawnInterval = DefaultMinSpawnInterval,
        int clearBonusPerWave = DefaultClearBonusPerWave)
    {
        this.baseEnemyCount = Mathf.Max(0, baseEnemyCount);
        this.enemiesPerWave = Mathf.Max(0, enemiesPerWave);
        this.baseSpawnInterval = Mathf.Max(0f, baseSpawnInterval);
        this.spawnIntervalReductionPerWave = Mathf.Max(0f, spawnIntervalReductionPerWave);
        this.minSpawnInterval = Mathf.Max(0f, minSpawnInterval);
        this.clearBonusPerWave = Mathf.Max(0, clearBonusPerWave);
    }

    public WavePlan CreatePlan(int waveNumber)
    {
        int normalizedWave = Mathf.Max(1, waveNumber);
        int enemyCount = baseEnemyCount + normalizedWave * enemiesPerWave;
        float interval = Mathf.Max(minSpawnInterval, baseSpawnInterval - normalizedWave * spawnIntervalReductionPerWave);
        int clearBonus = normalizedWave * clearBonusPerWave;

        return new WavePlan(normalizedWave, enemyCount, interval, clearBonus);
    }

    public readonly struct WavePlan
    {
        public readonly int WaveNumber;
        public readonly int EnemyCount;
        public readonly float SpawnInterval;
        public readonly int ClearBonus;

        public WavePlan(int waveNumber, int enemyCount, float spawnInterval, int clearBonus)
        {
            WaveNumber = waveNumber;
            EnemyCount = enemyCount;
            SpawnInterval = spawnInterval;
            ClearBonus = clearBonus;
        }
    }
}
