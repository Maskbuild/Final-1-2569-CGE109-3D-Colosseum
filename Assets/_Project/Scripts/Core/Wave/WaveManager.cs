using System;
using System.Collections;
using System.Collections.Generic;
using Colosseum.Core.Run;
using Colosseum.Enemies;
using Colosseum.Player;
using UnityEngine;
using UnityEngine.Events;

namespace Colosseum.Core.Wave
{
    /// <summary>
    /// Manages Colosseum combat waves, enemy spawning, Arena Clear detection,
    /// and delayed auto-return to Lobby/Shop. Run stats and death resets live in RunManager.
    /// </summary>
    public class WaveManager : MonoBehaviour
    {
        [Header("Wave Progression")]
        [SerializeField] private bool endlessRandomMode = true;
        [SerializeField] private int bossEveryNWaves = 5;
        [SerializeField] private int multiBossStartWave = 10;
        [SerializeField, Range(0f, 1f)] private float extraBossChance = 0.5f;
        [SerializeField] private int maxBossesPerWave = 3;
        [SerializeField] private int miniBossStartWave = 3;
        [SerializeField] private int baseEnemyCount = 3;
        [SerializeField] private float enemiesPerWaveGrowth = 1.4f;
        [SerializeField] private List<EnemyDataSO> endlessEnemyPool = new();
        [SerializeField] private List<EnemyDataSO> miniBossPool = new();
        [SerializeField] private List<EnemyDataSO> endlessBossPool = new();
        [SerializeField] private List<WaveConfigSO> waves = new();

        [Header("Spawn Locations")]
        [SerializeField] private List<WaveSpawnPoint> spawnPoints = new();
        [Tooltip("Fallback center if no WaveSpawnPoints are assigned.")]
        [SerializeField] private Transform arenaCenter;
        [SerializeField] private float fallbackSpawnRadius = 10f;

        [Header("Arena Clear & Lobby Return")]
        [SerializeField] private WarpDestination lobbyDestination;
        [SerializeField] private bool autoReturnToLobbyOnClear = true;
        [SerializeField] private float delayBeforeLobbyWarp = 2.5f;
        [SerializeField] private bool debugLogs = true;

        [Header("Auto Start")]
        [SerializeField] private bool startWaveOnGameStart = true;
        [Tooltip("Optional: if Player starts in Lobby in Edit Mode, assign Dest_Arena to place them in the Arena on Play.")]
        [SerializeField] private WarpDestination arenaStartDestination;

        [Header("Events")]
        [SerializeField] private UnityEvent onWaveStartedEvent;
        [SerializeField] private UnityEvent onArenaClearedEvent;

        public static WaveManager Instance { get; private set; }

        public int CurrentWaveNumber { get; private set; }
        public bool IsWaveActive { get; private set; }
        public int RemainingEnemies => EnemyBase.ActiveEnemies.Count + _pendingSpawns;
        public WarpDestination LobbyDestination => lobbyDestination;

        public event Action<int, string, int> OnWaveStarted;
        public event Action<int> OnWaveCleared;

        private int _pendingSpawns;
        private int _currentWaveBonusGold;
        private Coroutine _spawnRoutine;
        private Coroutine _clearWarpRoutine;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void Start()
        {
            AutoCollectSpawnPoints();
            _ = RunManager.Instance;

            if (startWaveOnGameStart)
            {
                if (arenaStartDestination != null)
                {
                    GameObject player = GameObject.FindGameObjectWithTag("Player");
                    if (player != null && player.TryGetComponent(out PlayerMovement movement))
                    {
                        movement.TeleportTo(arenaStartDestination.transform.position, arenaStartDestination.transform.rotation);
                    }
                }

                StartNextWave();
            }
        }

        private void OnEnable()
        {
            EnemyBase.OnAnyEnemyKilled += HandleEnemyKilled;
        }

        private void OnDisable()
        {
            EnemyBase.OnAnyEnemyKilled -= HandleEnemyKilled;
        }

        /// <summary>
        /// Starts the next wave. Hook this to WarpPortal.onWarpTriggered or SpawnPoint_Arena.onPlayerArrived.
        /// </summary>
        public void StartNextWave()
        {
            if (IsWaveActive)
            {
                if (debugLogs) Debug.Log("[WaveManager] Wave is already active.", this);
                return;
            }

            if (!endlessRandomMode && waves.Count == 0)
            {
                Debug.LogWarning("[WaveManager] No WaveConfigSO assigned in Waves list!", this);
                return;
            }

            if (_clearWarpRoutine != null)
            {
                StopCoroutine(_clearWarpRoutine);
                _clearWarpRoutine = null;
            }

            CurrentWaveNumber++;
            IsWaveActive = true;
            RunManager.Instance.NotifyWaveStarted(CurrentWaveNumber);

            if (endlessRandomMode)
            {
                _spawnRoutine = StartCoroutine(SpawnEndlessWaveRoutine(CurrentWaveNumber));
            }
            else
            {
                int configIndex = Mathf.Clamp(CurrentWaveNumber - 1, 0, waves.Count - 1);
                _spawnRoutine = StartCoroutine(SpawnFixedWaveRoutine(waves[configIndex]));
            }
        }

        public void ResetForNewRun()
        {
            if (_spawnRoutine != null)
            {
                StopCoroutine(_spawnRoutine);
                _spawnRoutine = null;
            }
            if (_clearWarpRoutine != null)
            {
                StopCoroutine(_clearWarpRoutine);
                _clearWarpRoutine = null;
            }

            IsWaveActive = false;
            _pendingSpawns = 0;
            CurrentWaveNumber = 0;
            _currentWaveBonusGold = 0;
        }

        private IEnumerator SpawnEndlessWaveRoutine(int waveNum)
        {
            EndlessWaveSettings settings = new()
            {
                WaveNumber = waveNum,
                BossEveryNWaves = bossEveryNWaves,
                MultiBossStartWave = multiBossStartWave,
                ExtraBossChance = extraBossChance,
                MaxBossesPerWave = maxBossesPerWave,
                MiniBossStartWave = miniBossStartWave,
                BaseEnemyCount = baseEnemyCount,
                EnemiesPerWaveGrowth = enemiesPerWaveGrowth
            };

            List<WaveSpawnPlanItem> plan = EndlessWaveGenerator.BuildWavePlan(
                settings,
                endlessEnemyPool,
                miniBossPool,
                endlessBossPool,
                waves,
                out _,
                out string waveTitle,
                out float interval,
                out int bonusGold);

            _currentWaveBonusGold = bonusGold;
            _pendingSpawns = plan.Count;

            if (debugLogs) Debug.Log($"[WaveManager] Starting {waveTitle} ({plan.Count} enemies)", this);

            OnWaveStarted?.Invoke(waveNum, waveTitle, plan.Count);
            onWaveStartedEvent?.Invoke();

            int cursor = UnityEngine.Random.Range(0, Mathf.Max(1, spawnPoints.Count));
            for (int i = 0; i < plan.Count; i++)
            {
                if (!IsWaveActive) yield break;

                EnemyBase spawned = SpawnFromEnemyData(plan[i].Data, GetNextSpawnPosition(ref cursor));
                if (spawned != null && plan[i].ConvertBossToMiniBoss)
                {
                    spawned.ConfigureAsMiniBoss(0.5f, 0.75f, 0.8f, 0.5f);
                }
                _pendingSpawns = Mathf.Max(0, _pendingSpawns - 1);

                if (interval > 0f) yield return new WaitForSeconds(interval);
            }

            _pendingSpawns = 0;
            _spawnRoutine = null;
            CheckArenaCleared();
        }

        private IEnumerator SpawnFixedWaveRoutine(WaveConfigSO config)
        {
            _currentWaveBonusGold = config.bonusGoldOnClear;
            _pendingSpawns = config.TotalEnemyCount;

            if (debugLogs) Debug.Log($"[WaveManager] Starting Wave {CurrentWaveNumber}: {config.waveName} ({_pendingSpawns} enemies)", this);

            OnWaveStarted?.Invoke(CurrentWaveNumber, config.waveName, _pendingSpawns);
            onWaveStartedEvent?.Invoke();

            int cursor = 0;
            for (int i = 0; i < config.entries.Count; i++)
            {
                WaveSpawnEntry entry = config.entries[i];
                for (int c = 0; c < Mathf.Max(0, entry.count); c++)
                {
                    if (!IsWaveActive) yield break;

                    Vector3 pos = GetNextSpawnPosition(ref cursor);
                    if (entry.enemyPrefab != null) Instantiate(entry.enemyPrefab, pos, Quaternion.identity);
                    else SpawnFromEnemyData(entry.enemyData, pos);

                    _pendingSpawns = Mathf.Max(0, _pendingSpawns - 1);
                    if (config.spawnInterval > 0f) yield return new WaitForSeconds(config.spawnInterval);
                }
            }

            _pendingSpawns = 0;
            _spawnRoutine = null;
            CheckArenaCleared();
        }

        private void HandleEnemyKilled(EnemyBase killed)
        {
            if (IsWaveActive) CheckArenaCleared();
        }

        private void CheckArenaCleared()
        {
            if (!IsWaveActive || _pendingSpawns > 0 || EnemyBase.ActiveEnemies.Count > 0) return;

            IsWaveActive = false;

            if (_currentWaveBonusGold > 0)
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null)
                {
                    if (!player.TryGetComponent(out PlayerWallet wallet)) wallet = player.AddComponent<PlayerWallet>();
                    wallet.AddGold(_currentWaveBonusGold);
                }
            }

            if (debugLogs) Debug.Log($"[WaveManager] ARENA CLEARED! Wave {CurrentWaveNumber} complete (+{_currentWaveBonusGold} Bonus Gold).", this);

            OnWaveCleared?.Invoke(CurrentWaveNumber);
            onArenaClearedEvent?.Invoke();

            if (autoReturnToLobbyOnClear && lobbyDestination != null)
            {
                _clearWarpRoutine = StartCoroutine(DelayedReturnToLobby());
            }
        }

        private IEnumerator DelayedReturnToLobby()
        {
            if (debugLogs) Debug.Log($"[WaveManager] Returning to Lobby in {delayBeforeLobbyWarp:0.0}s...", this);

            yield return new WaitForSeconds(delayBeforeLobbyWarp);

            if (IsWaveActive || EnemyBase.ActiveEnemies.Count > 0)
            {
                _clearWarpRoutine = null;
                yield break;
            }

            PlayerTeleporter.Instance.WarpTo(lobbyDestination, () =>
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null && player.TryGetComponent(out PlayerHealth health))
                {
                    health.ResetHealth();
                }
            });
            _clearWarpRoutine = null;
        }

        private static EnemyBase SpawnFromEnemyData(EnemyDataSO enemyData, Vector3 position)
        {
            if (enemyData == null) return null;

            if (enemyData.EnemyPrefab != null)
            {
                if (enemyData.EnemyPrefab.GetComponent<EnemyBase>() != null)
                {
                    GameObject fullInstance = Instantiate(enemyData.EnemyPrefab, position, Quaternion.identity);
                    EnemyBase existingEnemy = fullInstance.GetComponent<EnemyBase>();
                    existingEnemy.InitializeData(enemyData);
                    return existingEnemy;
                }

                // Raw 3D model prefab: wrap in a root Enemy object so Awake sees the child model
                // and skips building the prototype capsule.
                GameObject modelWrapper = new GameObject(enemyData.EnemyName);
                modelWrapper.transform.position = position;
                GameObject visual = Instantiate(enemyData.EnemyPrefab, modelWrapper.transform);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;

                EnemyBase wrappedEnemy = AttachEnemyComponent(modelWrapper, enemyData.Archetype);
                wrappedEnemy.InitializeData(enemyData);
                return wrappedEnemy;
            }

            GameObject go = new GameObject(enemyData.EnemyName);
            go.transform.position = position;

            EnemyBase enemy = AttachEnemyComponent(go, enemyData.Archetype);
            enemy.InitializeData(enemyData);
            return enemy;
        }

        private static EnemyBase AttachEnemyComponent(GameObject go, EnemyArchetype archetype)
        {
            return archetype switch
            {
                EnemyArchetype.Melee => go.AddComponent<MeleeEnemy>(),
                EnemyArchetype.RangedArcher => go.AddComponent<RangedArcherEnemy>(),
                EnemyArchetype.SuicideBomber => go.AddComponent<SuicideBomberEnemy>(),
                EnemyArchetype.Boss => go.AddComponent<BossEnemy>(),
                _ => go.AddComponent<MeleeEnemy>()
            };
        }

        private Vector3 GetNextSpawnPosition(ref int cursor)
        {
            if (spawnPoints.Count > 0)
            {
                WaveSpawnPoint sp = spawnPoints[cursor % spawnPoints.Count];
                cursor++;
                if (sp != null) return sp.GetSpawnPosition();
            }

            Vector3 center = arenaCenter != null ? arenaCenter.position : transform.position;
            float angle = cursor * 2.39996f;
            cursor++;
            return center + new Vector3(Mathf.Cos(angle), 0f, Mathf.Sin(angle)) * fallbackSpawnRadius;
        }

        private void AutoCollectSpawnPoints()
        {
            if (spawnPoints.Count > 0) return;
            WaveSpawnPoint[] found = FindObjectsByType<WaveSpawnPoint>(FindObjectsSortMode.None);
            if (found.Length > 0) spawnPoints.AddRange(found);
        }
    }
}
