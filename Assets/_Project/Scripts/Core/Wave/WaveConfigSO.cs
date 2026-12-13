using System;
using System.Collections.Generic;
using Colosseum.Enemies;
using UnityEngine;

namespace Colosseum.Core.Wave
{
    [Serializable]
    public struct WaveSpawnEntry
    {
        [Tooltip("Optional custom enemy prefab. If null, a placeholder enemy is spawned using EnemyDataSO.")]
        public GameObject enemyPrefab;
        public EnemyDataSO enemyData;
        [Min(1)] public int count;
    }

    /// <summary>
    /// Defines the enemy composition, spawn cadence, and clear bonus for a single Colosseum wave.
    /// </summary>
    [CreateAssetMenu(fileName = "Wave_01", menuName = "Colosseum/Wave Config")]
    public class WaveConfigSO : ScriptableObject
    {
        [Header("Wave Info")]
        public string waveName = "Wave 1";
        [Min(0.05f)] public float spawnInterval = 0.6f;
        [Min(0)] public int bonusGoldOnClear = 25;

        [Header("Enemies")]
        public List<WaveSpawnEntry> entries = new();

        public int TotalEnemyCount
        {
            get
            {
                int total = 0;
                for (int i = 0; i < entries.Count; i++)
                {
                    total += Mathf.Max(0, entries[i].count);
                }
                return total;
            }
        }
    }
}
