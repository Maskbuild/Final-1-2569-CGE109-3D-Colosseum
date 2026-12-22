using Colosseum.Core.Run;
using Colosseum.Core.Wave;
using Colosseum.Enemies;
using Colosseum.Player;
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
        [SerializeField] private WaveManager waveManager;

        [Header("HUD Texts (TMP_Text)")]
        [SerializeField] private GameObject hudRoot;
        [SerializeField] private TMP_Text hpText;
        [SerializeField] private TMP_Text waveText;

        [Header("Boss HP (Optional)")]
        [SerializeField] private GameObject bossBarRoot;
        [SerializeField] private Image bossHpFill;
        [SerializeField] private TMP_Text bossNameText;

        private BossEnemy _activeBoss;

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
                    ? $"WAVE {waveManager.CurrentWaveNumber}  ({waveManager.RemainingEnemies})"
                    : "LOBBY";
            }
        }

        private void BindEvents()
        {
            if (playerHealth != null) playerHealth.OnHealthChanged += HandleHealthChanged;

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
        }

        private void UnbindEvents()
        {
            if (playerHealth != null) playerHealth.OnHealthChanged -= HandleHealthChanged;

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
        }

        private void RefreshAll()
        {
            if (playerHealth != null) HandleHealthChanged(playerHealth.CurrentHealth, playerHealth.MaxHealth);
            HideBossBar();
        }

        private void HandleHealthChanged(float current, float max)
        {
            if (hpText != null)
            {
                hpText.text = Mathf.CeilToInt(current).ToString();
            }
        }

        private void HandleWaveCleared(int _) => HideBossBar();

        private void HandleRunEnded(RunManager.RunSummary _)
        {
            HideBossBar();
            SetHudVisible(false);
        }

        private void HandleRunReset()
        {
            SetHudVisible(true);
            HideBossBar();
            RefreshAll();
        }

        private void SetHudVisible(bool visible)
        {
            if (hudRoot != null)
            {
                hudRoot.SetActive(visible);
                return;
            }

            if (hpText != null) hpText.gameObject.SetActive(visible);
            if (waveText != null) waveText.gameObject.SetActive(visible);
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
