using System.Collections.Generic;
using Colosseum.Enemies;
using UnityEngine;

namespace Colosseum.Core.Wave
{
    public struct WaveSpawnPlanItem
    {
        public EnemyDataSO Data;
        public bool ConvertBossToMiniBoss;
    }

    public struct EndlessWaveSettings
    {
        public int WaveNumber;
        public int BossEveryNWaves;
        public int MultiBossStartWave;
        public float ExtraBossChance;
        public int MaxBossesPerWave;
        public int MiniBossStartWave;
        public int BaseEnemyCount;
        public float EnemiesPerWaveGrowth;
    }

    /// <summary>
    /// Pure C# helper that generates randomized wave compositions, Mini-Boss spawns,
    /// and Multi-Boss waves without cluttering WaveManager.
    /// </summary>
    internal static class EndlessWaveGenerator
    {
        public static List<WaveSpawnPlanItem> BuildWavePlan(
            EndlessWaveSettings settings,
            IReadOnlyList<EnemyDataSO> endlessEnemyPool,
            IReadOnlyList<EnemyDataSO> miniBossPool,
            IReadOnlyList<EnemyDataSO> endlessBossPool,
            IReadOnlyList<WaveConfigSO> fallbackWaves,
            out bool isBossWave,
            out string waveTitle,
            out float spawnInterval,
            out int bonusGold)
        {
            List<EnemyDataSO> normalPool = ResolveNormalPool(settings.WaveNumber, endlessEnemyPool, fallbackWaves);
            List<EnemyDataSO> bossPool = ResolveBossPool(endlessBossPool, fallbackWaves);

            isBossWave = settings.BossEveryNWaves > 0 && (settings.WaveNumber % settings.BossEveryNWaves == 0);
            List<WaveSpawnPlanItem> queue = new();

            if (isBossWave)
            {
                int bossCount = 1;
                if (settings.WaveNumber >= settings.MultiBossStartWave)
                {
                    int maxRoll = Mathf.Max(1, settings.MaxBossesPerWave);
                    for (int extra = 1; extra < maxRoll; extra++)
                    {
                        if (Random.value <= settings.ExtraBossChance)
                        {
                            bossCount++;
                        }
                    }
                }

                for (int b = 0; b < bossCount && bossPool.Count > 0; b++)
                {
                    queue.Add(new WaveSpawnPlanItem
                    {
                        Data = bossPool[Random.Range(0, bossPool.Count)],
                        ConvertBossToMiniBoss = false
                    });
                }

                int escortCount = Mathf.Clamp(2 + (settings.WaveNumber / settings.BossEveryNWaves), 2, 8);
                for (int i = 0; i < escortCount && normalPool.Count > 0; i++)
                {
                    queue.Add(new WaveSpawnPlanItem
                    {
                        Data = normalPool[Random.Range(0, normalPool.Count)],
                        ConvertBossToMiniBoss = false
                    });
                }
            }
            else
            {
                float avg = settings.BaseEnemyCount + (settings.WaveNumber - 1) * settings.EnemiesPerWaveGrowth;
                int jitter = settings.WaveNumber <= 1 ? 0 : Mathf.Clamp(Mathf.RoundToInt(avg * 0.18f), 1, 3);
                int rawCount = Mathf.RoundToInt(avg) + Random.Range(-jitter, jitter + 1);
                int totalEnemies = Mathf.Max(Mathf.Max(1, settings.BaseEnemyCount), rawCount);

                int miniBossCount = 0;
                if (settings.WaveNumber >= settings.MiniBossStartWave)
                {
                    miniBossCount = settings.WaveNumber >= 8 ? Random.Range(1, 3) : 1;
                    miniBossCount = Mathf.Min(miniBossCount, totalEnemies);
                }

                for (int m = 0; m < miniBossCount; m++)
                {
                    if (miniBossPool != null && miniBossPool.Count > 0)
                    {
                        queue.Add(new WaveSpawnPlanItem
                        {
                            Data = miniBossPool[Random.Range(0, miniBossPool.Count)],
                            ConvertBossToMiniBoss = false
                        });
                    }
                    else if (bossPool.Count > 0)
                    {
                        queue.Add(new WaveSpawnPlanItem
                        {
                            Data = bossPool[Random.Range(0, bossPool.Count)],
                            ConvertBossToMiniBoss = true
                        });
                    }
                }

                int normalCount = totalEnemies - miniBossCount;
                for (int i = 0; i < normalCount && normalPool.Count > 0; i++)
                {
                    queue.Add(new WaveSpawnPlanItem
                    {
                        Data = normalPool[Random.Range(0, normalPool.Count)],
                        ConvertBossToMiniBoss = false
                    });
                }
            }

            // Shuffle spawn order for natural mixed waves
            for (int i = queue.Count - 1; i > 0; i--)
            {
                int j = Random.Range(0, i + 1);
                (queue[i], queue[j]) = (queue[j], queue[i]);
            }

            waveTitle = isBossWave
                ? $"Wave {settings.WaveNumber} - BOSS FIGHT"
                : $"Wave {settings.WaveNumber}";
            spawnInterval = Mathf.Clamp(0.65f - settings.WaveNumber * 0.02f, 0.25f, 0.65f);
            bonusGold = isBossWave ? (50 + settings.WaveNumber * 15) : (20 + settings.WaveNumber * 10);

            return queue;
        }

        private static List<EnemyDataSO> ResolveNormalPool(
            int waveNum,
            IReadOnlyList<EnemyDataSO> endlessEnemyPool,
            IReadOnlyList<WaveConfigSO> fallbackWaves)
        {
            List<EnemyDataSO> source = new();
            if (endlessEnemyPool != null && endlessEnemyPool.Count > 0)
            {
                for (int i = 0; i < endlessEnemyPool.Count; i++)
                {
                    if (endlessEnemyPool[i] != null) source.Add(endlessEnemyPool[i]);
                }
            }
            else if (fallbackWaves != null)
            {
                for (int w = 0; w < fallbackWaves.Count; w++)
                {
                    if (fallbackWaves[w] == null) continue;
                    for (int e = 0; e < fallbackWaves[w].entries.Count; e++)
                    {
                        EnemyDataSO data = fallbackWaves[w].entries[e].enemyData;
                        if (data != null && !data.IsBoss && !source.Contains(data))
                        {
                            source.Add(data);
                        }
                    }
                }
            }

            List<EnemyDataSO> filtered = new();
            for (int i = 0; i < source.Count; i++)
            {
                EnemyDataSO e = source[i];
                if (e == null || e.IsBoss) continue;
                if (waveNum == 1 && e.Archetype == EnemyArchetype.SuicideBomber && source.Count > 1) continue;
                filtered.Add(e);
            }

            if (filtered.Count == 0 && source.Count > 0)
            {
                filtered.AddRange(source);
            }
            return filtered;
        }

        private static List<EnemyDataSO> ResolveBossPool(
            IReadOnlyList<EnemyDataSO> endlessBossPool,
            IReadOnlyList<WaveConfigSO> fallbackWaves)
        {
            List<EnemyDataSO> bosses = new();
            if (endlessBossPool != null)
            {
                for (int i = 0; i < endlessBossPool.Count; i++)
                {
                    if (endlessBossPool[i] != null && !bosses.Contains(endlessBossPool[i]))
                    {
                        bosses.Add(endlessBossPool[i]);
                    }
                }
            }

            if (bosses.Count == 0 && fallbackWaves != null)
            {
                for (int w = 0; w < fallbackWaves.Count; w++)
                {
                    if (fallbackWaves[w] == null) continue;
                    for (int e = 0; e < fallbackWaves[w].entries.Count; e++)
                    {
                        EnemyDataSO data = fallbackWaves[w].entries[e].enemyData;
                        if (data != null && data.IsBoss && !bosses.Contains(data))
                        {
                            bosses.Add(data);
                        }
                    }
                }
            }

            if (bosses.Count == 0)
            {
                EnemyDataSO fallbackBoss = ScriptableObject.CreateInstance<EnemyDataSO>();
                fallbackBoss.EnemyName = "Colosseum Champion";
                fallbackBoss.Archetype = EnemyArchetype.Boss;
                fallbackBoss.IsBoss = true;
                fallbackBoss.MaxHealth = 320f;
                fallbackBoss.MoveSpeed = 4.2f;
                fallbackBoss.AttackDamage = 24f;
                fallbackBoss.GoldReward = 100;
                fallbackBoss.PlaceholderColor = new Color(0.55f, 0.1f, 0.75f);
                fallbackBoss.PlaceholderScale = new Vector3(1.5f, 1.5f, 1.5f);
                bosses.Add(fallbackBoss);
            }

            return bosses;
        }
    }
}
