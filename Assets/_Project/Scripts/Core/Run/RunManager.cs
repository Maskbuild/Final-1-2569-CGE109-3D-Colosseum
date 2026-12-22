using System;
using Colosseum.Core.Wave;
using Colosseum.Enemies;
using Colosseum.Player;
using Colosseum.Weapons;
using UnityEngine;
using UnityEngine.Events;

namespace Colosseum.Core.Run
{
    /// <summary>
    /// Tracks overall Roguelike run stats (kills, survival timer, highest wave) and handles
    /// full run reset on player death (clearing enemies, resetting HP/Gold/Weapons, returning to Lobby).
    /// Auto-creates itself if not placed in the scene.
    /// </summary>
    public class RunManager : MonoBehaviour
    {
        [SerializeField] private WarpDestination lobbyDestinationOverride;
        [SerializeField] private bool debugLogs = true;
        [SerializeField] private UnityEvent onRunResetEvent;

        private static RunManager _instance;
        public static bool HasInstance => _instance != null;
        public static RunManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject go = new GameObject("RunManager");
                    _instance = go.AddComponent<RunManager>();
                }
                return _instance;
            }
        }

        public readonly struct RunSummary
        {
            public readonly int WaveReached;
            public readonly int TotalKills;
            public readonly float DurationSeconds;

            public RunSummary(int waveReached, int totalKills, float durationSeconds)
            {
                WaveReached = waveReached;
                TotalKills = totalKills;
                DurationSeconds = durationSeconds;
            }
        }

        public int TotalKills { get; private set; }
        public float RunElapsedSeconds { get; private set; }
        public int HighestWaveReached { get; private set; }
        public bool IsRunActive { get; private set; }
        public RunSummary LastRunSummary { get; private set; }

        public event Action<int> OnKillsChanged;
        public event Action<RunSummary> OnRunEnded;
        public event Action OnRunReset;

        private PlayerHealth _playerHealth;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
        }

        private void Start()
        {
            BindPlayerHealth();
        }

        private void OnEnable()
        {
            EnemyBase.OnAnyEnemyKilled += HandleEnemyKilled;
        }

        private void OnDisable()
        {
            EnemyBase.OnAnyEnemyKilled -= HandleEnemyKilled;
            if (_playerHealth != null)
            {
                _playerHealth.OnDied -= HandlePlayerDied;
            }
        }

        private void Update()
        {
            if (IsRunActive)
            {
                RunElapsedSeconds += Time.deltaTime;
            }
        }

        public void NotifyWaveStarted(int waveNumber)
        {
            IsRunActive = true;
            if (waveNumber > HighestWaveReached)
            {
                HighestWaveReached = waveNumber;
            }
        }

        private void HandleEnemyKilled(EnemyBase killed)
        {
            TotalKills++;
            OnKillsChanged?.Invoke(TotalKills);
        }

        private void HandlePlayerDied()
        {
            LastRunSummary = new RunSummary(HighestWaveReached, TotalKills, RunElapsedSeconds);

            if (debugLogs)
            {
                Debug.Log($"[RunManager] Player died at Wave {HighestWaveReached} (Kills: {TotalKills}, Time: {RunElapsedSeconds:0.0}s). Waiting on Game Over screen...", this);
            }

            IsRunActive = false;
            OnRunEnded?.Invoke(LastRunSummary);
        }

        /// <summary>
        /// Resets run stats, clears arena enemies, restores player HP/Gold/Weapons,
        /// and warps back to the Lobby (called when player clicks Continue/New Run on Game Over).
        /// </summary>
        public void RestartRunToLobby()
        {
            IsRunActive = false;
            TotalKills = 0;
            RunElapsedSeconds = 0f;
            HighestWaveReached = 0;
            OnKillsChanged?.Invoke(TotalKills);

            if (WaveManager.Instance != null)
            {
                WaveManager.Instance.ResetForNewRun();
            }

            // Destroy remaining living enemies
            for (int i = EnemyBase.ActiveEnemies.Count - 1; i >= 0; i--)
            {
                EnemyBase e = EnemyBase.ActiveEnemies[i];
                if (e != null) Destroy(e.gameObject);
            }
            EnemyBase.ActiveEnemies.Clear();

            // Reset Player HP, Gold, and Roguelike Weapon Inventory
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                if (player.TryGetComponent(out PlayerHealth health)) health.ResetHealth();
                if (player.TryGetComponent(out PlayerWallet wallet)) wallet.ResetGold();
                if (player.TryGetComponent(out WeaponInventory inv)) inv.ResetInventory();
            }

            OnRunReset?.Invoke();
            onRunResetEvent?.Invoke();

            WarpDestination lobby = lobbyDestinationOverride != null
                ? lobbyDestinationOverride
                : (WaveManager.Instance != null ? WaveManager.Instance.LobbyDestination : null);

            if (lobby != null)
            {
                PlayerTeleporter.Instance.WarpTo(lobby);
            }
        }

        private void BindPlayerHealth()
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null && player.TryGetComponent(out PlayerHealth health))
            {
                _playerHealth = health;
                _playerHealth.OnDied += HandlePlayerDied;
            }
        }
    }
}
