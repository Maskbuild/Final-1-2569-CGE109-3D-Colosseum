using Colosseum.Core.Run;
using Colosseum.Core.Wave;
using Colosseum.Enemies;
using Colosseum.Player;
using Colosseum.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

namespace Colosseum.UI
{
    /// <summary>
    /// Minimal HUD controller for TextMeshProUGUI.
    /// Syncs HP, Wave text, and Boss HP bar using explicit Inspector references.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("Scene References (Drag in Inspector)")]
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private PlayerWallet playerWallet;
        [SerializeField] private WeaponInventory weaponInventory;
        [SerializeField] private WaveManager waveManager;

        [Header("HUD Texts (TMP_Text)")]
        [SerializeField] private GameObject hudRoot;
        [SerializeField] private TMP_Text hpText;
        [SerializeField] private TMP_Text waveText;
        [SerializeField] private TMP_Text coinText;
        [SerializeField] private TMP_Text arrowText;

        [Header("Boss HP (Optional)")]
        [SerializeField] private GameObject bossBarRoot;
        [SerializeField] private Image bossHpFill;
        [SerializeField] private TMP_Text bossNameText;

        private BossEnemy _activeBoss;
        private bool _isGameOver;
        private bool _isPaused;

        private void Awake()
        {
            if (bossBarRoot != null)
            {
                bossBarRoot.SetActive(false);
            }
        }

        private void OnEnable()
        {
            BindEvents();
            RefreshAll();
        }

        private void OnDisable()
        {
            UnbindEvents();
        }

        private void Update()
        {
            if (waveManager != null && waveText != null)
            {
                waveText.text = waveManager.IsWaveActive
                    ? $"WAVE {waveManager.CurrentWaveNumber}"
                    : "LOBBY";
            }
        }

        private void BindEvents()
        {
            if (playerHealth != null) playerHealth.OnHealthChanged += HandleHealthChanged;
            if (playerWallet != null) playerWallet.OnGoldChanged += HandleGoldChanged;
            if (weaponInventory != null) weaponInventory.OnArrowsChanged += HandleArrowsChanged;

            if (RunManager.HasInstance)
            {
                RunManager.Instance.OnRunEnded += HandleRunEnded;
                RunManager.Instance.OnRunReset += HandleRunReset;
            }

            if (waveManager != null)
            {
                waveManager.OnWaveCleared += HandleWaveCleared;
            }

            BossEnemy.OnBossHealthUpdated += HandleBossHealthUpdated;
            BossEnemy.OnBossDefeated += HandleBossDefeated;
            PauseMenuUI.OnPauseStateChanged += HandlePauseChanged;
        }

        private void UnbindEvents()
        {
            if (playerHealth != null) playerHealth.OnHealthChanged -= HandleHealthChanged;
            if (playerWallet != null) playerWallet.OnGoldChanged -= HandleGoldChanged;
            if (weaponInventory != null) weaponInventory.OnArrowsChanged -= HandleArrowsChanged;

            if (RunManager.HasInstance)
            {
                RunManager.Instance.OnRunEnded -= HandleRunEnded;
                RunManager.Instance.OnRunReset -= HandleRunReset;
            }

            if (waveManager != null)
            {
                waveManager.OnWaveCleared -= HandleWaveCleared;
            }

            BossEnemy.OnBossHealthUpdated -= HandleBossHealthUpdated;
            BossEnemy.OnBossDefeated -= HandleBossDefeated;
            PauseMenuUI.OnPauseStateChanged -= HandlePauseChanged;
        }

        private void RefreshAll()
        {
            if (playerHealth != null) HandleHealthChanged(playerHealth.CurrentHealth, playerHealth.MaxHealth);
            if (playerWallet != null) HandleGoldChanged(playerWallet.Gold);
            if (weaponInventory != null) HandleArrowsChanged(weaponInventory.Arrows);
            HideBossBar();
        }

        private void HandleHealthChanged(float current, float max)
        {
            if (hpText != null)
            {
                hpText.text = Mathf.CeilToInt(current).ToString();
            }
        }

        private void HandleGoldChanged(int gold)
        {
            if (coinText != null)
            {
                coinText.text = $"Coin {gold}";
            }
        }

        private void HandleArrowsChanged(int arrows)
        {
            if (arrowText != null)
            {
                arrowText.text = $"Arrow {arrows}";
            }
        }

        private void HandleWaveCleared(int _) => HideBossBar();

        private void HandlePauseChanged(bool paused)
        {
            _isPaused = paused;
            if (_isGameOver) return;
            SetHudVisible(!paused);
            if (bossBarRoot != null && paused) bossBarRoot.SetActive(false);
        }

        private void HandleRunEnded(RunManager.RunSummary _)
        {
            _isGameOver = true;
            HideBossBar();
            SetHudVisible(false);
        }

        private void HandleRunReset()
        {
            _isGameOver = false;
            SetHudVisible(!_isPaused);
            HideBossBar();
            RefreshAll();
        }

        private void SetHudVisible(bool visible)
        {
            if (hudRoot != null)
            {
                hudRoot.SetActive(visible);
            }

            if (hpText != null) hpText.gameObject.SetActive(visible);
            if (waveText != null) waveText.gameObject.SetActive(visible);
            if (coinText != null) coinText.gameObject.SetActive(visible);
            if (arrowText != null) arrowText.gameObject.SetActive(visible);
        }

        private void HandleBossHealthUpdated(BossEnemy boss, float current, float max)
        {
            if (bossBarRoot == null || boss == null) return;

            _activeBoss = boss;
            bossBarRoot.SetActive(current > 0f);
            if (bossHpFill != null) bossHpFill.fillAmount = max > 0f ? Mathf.Clamp01(current / max) : 0f;

            if (bossNameText != null)
            {
                string bossTitle = boss.Data != null && !string.IsNullOrWhiteSpace(boss.Data.EnemyName)
                    ? boss.Data.EnemyName.ToUpperInvariant()
                    : "COLOSSEUM BOSS";
                bossNameText.text = $"{bossTitle}  ({Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)})";
            }
        }

        private void HandleBossDefeated(BossEnemy boss)
        {
            if (boss == _activeBoss || _activeBoss == null) HideBossBar();
        }

        private void HideBossBar()
        {
            _activeBoss = null;
            if (bossBarRoot != null) bossBarRoot.SetActive(false);
        }
    }
}
