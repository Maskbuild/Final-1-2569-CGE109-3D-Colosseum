using Colosseum.Core.Run;
using Colosseum.Core.Wave;
using Colosseum.Enemies;
using Colosseum.Player;
using Colosseum.Weapons;
using UnityEngine;
using UnityEngine.UI;

namespace Colosseum.UI
{
    /// <summary>
    /// Retro Colosseum In-Game HUD: HP bar, Dash readiness, Gold, Arrow count,
    /// Wave/Kills counter, and Boss HP bar. Auto-builds its Canvas UI at runtime.
    /// </summary>
    public class HUDController : MonoBehaviour
    {
        [Header("Optional Scene References")]
        [SerializeField] private PlayerHealth playerHealth;
        [SerializeField] private PlayerMovement playerMovement;
        [SerializeField] private PlayerWallet playerWallet;
        [SerializeField] private WeaponInventory weaponInventory;
        [SerializeField] private WaveManager waveManager;

        private Font _font;
        private Image _hpFill;
        private Text _hpText;
        private Image _dashFill;
        private Text _dashText;

        private Text _waveText;
        private Text _goldText;
        private Text _arrowsText;
        private Text _killsText;

        private GameObject _bossBarRoot;
        private Image _bossHpFill;
        private Text _bossNameText;
        private BossEnemy _activeBoss;

        private void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            ResolveReferences();
            BuildRuntimeUI();
        }

        private void OnEnable()
        {
            ResolveReferences();
            BindEvents();
            RefreshAll();
        }

        private void OnDisable()
        {
            UnbindEvents();
        }

        private void Update()
        {
            if (playerMovement != null && _dashFill != null)
            {
                float norm = playerMovement.DashCooldownNormalized;
                _dashFill.fillAmount = norm;
                bool ready = norm >= 0.999f;
                _dashFill.color = ready ? new Color(0.28f, 0.75f, 0.95f) : new Color(0.25f, 0.35f, 0.45f);
                _dashText.text = ready ? "DASH READY" : $"DASH {playerMovement.DashCooldownRemaining:0.0}s";
            }

            if (waveManager != null && _waveText != null)
            {
                if (waveManager.IsWaveActive)
                {
                    _waveText.text = $"WAVE {waveManager.CurrentWaveNumber}  |  ENEMIES: {waveManager.RemainingEnemies}";
                }
                else
                {
                    _waveText.text = waveManager.CurrentWaveNumber > 0
                        ? $"LOBBY  (NEXT: WAVE {waveManager.CurrentWaveNumber + 1})"
                        : "LOBBY";
                }
            }
        }

        private void ResolveReferences()
        {
            if (playerMovement == null) playerMovement = FindAnyObjectByType<PlayerMovement>();
            if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();
            if (playerWallet == null) playerWallet = FindAnyObjectByType<PlayerWallet>();
            if (weaponInventory == null) weaponInventory = FindAnyObjectByType<WeaponInventory>();
            if (waveManager == null) waveManager = FindAnyObjectByType<WaveManager>();
        }

        private void BindEvents()
        {
            if (playerHealth != null) playerHealth.OnHealthChanged += HandleHealthChanged;
            if (playerWallet != null) playerWallet.OnGoldChanged += HandleGoldChanged;
            if (weaponInventory != null) weaponInventory.OnArrowsChanged += HandleArrowsChanged;

            if (RunManager.HasInstance)
            {
                RunManager.Instance.OnKillsChanged += HandleKillsChanged;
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
            if (playerWallet != null) playerWallet.OnGoldChanged -= HandleGoldChanged;
            if (weaponInventory != null) weaponInventory.OnArrowsChanged -= HandleArrowsChanged;

            if (RunManager.HasInstance)
            {
                RunManager.Instance.OnKillsChanged -= HandleKillsChanged;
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
            if (playerWallet != null) HandleGoldChanged(playerWallet.Gold);
            if (weaponInventory != null) HandleArrowsChanged(weaponInventory.Arrows);
            HandleKillsChanged(RunManager.HasInstance ? RunManager.Instance.TotalKills : 0);
            HideBossBar();
        }

        private void HandleHealthChanged(float current, float max)
        {
            if (_hpFill == null || _hpText == null) return;
            float norm = max > 0f ? Mathf.Clamp01(current / max) : 0f;
            _hpFill.fillAmount = norm;
            _hpFill.color = norm > 0.35f
                ? new Color(0.78f, 0.18f, 0.16f)
                : new Color(0.95f, 0.32f, 0.12f);
            _hpText.text = $"HP  {Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)}";
        }

        private void HandleGoldChanged(int gold)
        {
            if (_goldText != null) _goldText.text = $"GOLD: {gold}";
        }

        private void HandleArrowsChanged(int arrows)
        {
            if (_arrowsText != null) _arrowsText.text = $"ARROWS: {arrows}";
        }

        private void HandleKillsChanged(int kills)
        {
            if (_killsText != null) _killsText.text = $"KILLS: {kills}";
        }

        private void HandleWaveCleared(int _)
        {
            HideBossBar();
        }

        private void HandleRunReset()
        {
            HideBossBar();
            RefreshAll();
        }

        private void HandleBossHealthUpdated(BossEnemy boss, float current, float max)
        {
            if (_bossBarRoot == null || boss == null) return;

            _activeBoss = boss;
            _bossBarRoot.SetActive(current > 0f);
            _bossHpFill.fillAmount = max > 0f ? Mathf.Clamp01(current / max) : 0f;

            string bossTitle = boss.Data != null && !string.IsNullOrWhiteSpace(boss.Data.EnemyName)
                ? boss.Data.EnemyName.ToUpperInvariant()
                : "COLOSSEUM BOSS";
            _bossNameText.text = $"{bossTitle}  ({Mathf.CeilToInt(current)} / {Mathf.CeilToInt(max)})";
        }

        private void HandleBossDefeated(BossEnemy boss)
        {
            if (boss == _activeBoss || _activeBoss == null)
            {
                HideBossBar();
            }
        }

        private void HideBossBar()
        {
            _activeBoss = null;
            if (_bossBarRoot != null)
            {
                _bossBarRoot.SetActive(false);
            }
        }

        private void BuildRuntimeUI()
        {
            Canvas canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 50;

            if (GetComponent<CanvasScaler>() == null)
            {
                CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
            }

            // Top-Left: HP + Dash
            GameObject topLeft = CreateRect("TopLeftStats", transform);
            RectTransform tlRt = topLeft.GetComponent<RectTransform>();
            tlRt.anchorMin = new Vector2(0f, 1f);
            tlRt.anchorMax = new Vector2(0f, 1f);
            tlRt.pivot = new Vector2(0f, 1f);
            tlRt.anchoredPosition = new Vector2(28f, -24f);
            tlRt.sizeDelta = new Vector2(340f, 84f);

            (_hpFill, _hpText) = CreateBar(topLeft.transform, "HPBar", new Vector2(0f, 0f), new Vector2(340f, 36f),
                new Color(0.12f, 0.08f, 0.08f, 0.85f), new Color(0.78f, 0.18f, 0.16f), 20, "HP 100 / 100");

            (_dashFill, _dashText) = CreateBar(topLeft.transform, "DashBar", new Vector2(0f, -44f), new Vector2(220f, 24f),
                new Color(0.08f, 0.1f, 0.14f, 0.8f), new Color(0.28f, 0.75f, 0.95f), 14, "DASH READY");

            // Top-Right: Wave, Gold, Arrows, Kills
            GameObject topRight = CreateRect("TopRightStats", transform);
            RectTransform trRt = topRight.GetComponent<RectTransform>();
            trRt.anchorMin = new Vector2(1f, 1f);
            trRt.anchorMax = new Vector2(1f, 1f);
            trRt.pivot = new Vector2(1f, 1f);
            trRt.anchoredPosition = new Vector2(-28f, -24f);
            trRt.sizeDelta = new Vector2(420f, 128f);
            topRight.AddComponent<Image>().color = new Color(0.05f, 0.05f, 0.07f, 0.65f);

            _waveText = CreateText("WaveText", topRight.transform, "LOBBY", 22, FontStyle.Bold, TextAnchor.MiddleRight, new Color(0.95f, 0.9f, 0.76f), new Vector2(-16f, -18f), new Vector2(388f, 30f));
            _goldText = CreateText("GoldText", topRight.transform, "GOLD: 0", 20, FontStyle.Bold, TextAnchor.MiddleRight, new Color(1f, 0.82f, 0.25f), new Vector2(-16f, -48f), new Vector2(388f, 26f));
            _arrowsText = CreateText("ArrowsText", topRight.transform, "ARROWS: 0", 18, FontStyle.Bold, TextAnchor.MiddleRight, new Color(0.76f, 0.88f, 0.96f), new Vector2(-16f, -76f), new Vector2(388f, 24f));
            _killsText = CreateText("KillsText", topRight.transform, "KILLS: 0", 17, FontStyle.Normal, TextAnchor.MiddleRight, new Color(0.8f, 0.8f, 0.84f), new Vector2(-16f, -102f), new Vector2(388f, 24f));

            // Top-Center: Boss HP Bar
            _bossBarRoot = CreateRect("BossHPBarRoot", transform);
            RectTransform bossRt = _bossBarRoot.GetComponent<RectTransform>();
            bossRt.anchorMin = new Vector2(0.5f, 1f);
            bossRt.anchorMax = new Vector2(0.5f, 1f);
            bossRt.pivot = new Vector2(0.5f, 1f);
            bossRt.anchoredPosition = new Vector2(0f, -24f);
            bossRt.sizeDelta = new Vector2(680f, 54f);

            (_bossHpFill, _bossNameText) = CreateBar(_bossBarRoot.transform, "BossHPBar", Vector2.zero, new Vector2(680f, 36f),
                new Color(0.12f, 0.05f, 0.05f, 0.9f), new Color(0.82f, 0.14f, 0.18f), 18, "COLOSSEUM BOSS");
            _bossBarRoot.SetActive(false);
        }

        private (Image fill, Text label) CreateBar(
            Transform parent, string barName, Vector2 anchoredPos, Vector2 size,
            Color bgColor, Color fillColor, int fontSize, string initialText)
        {
            GameObject root = CreateRect(barName, parent);
            RectTransform rt = root.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0f, 1f);
            rt.anchorMax = new Vector2(0f, 1f);
            rt.pivot = new Vector2(0f, 1f);
            rt.anchoredPosition = anchoredPos;
            rt.sizeDelta = size;
            Image bg = root.AddComponent<Image>();
            bg.color = bgColor;
            bg.raycastTarget = false;

            GameObject fillObj = CreateRect("Fill", root.transform);
            RectTransform fillRt = fillObj.GetComponent<RectTransform>();
            fillRt.anchorMin = Vector2.zero;
            fillRt.anchorMax = Vector2.one;
            fillRt.offsetMin = new Vector2(3f, 3f);
            fillRt.offsetMax = new Vector2(-3f, -3f);
            Image fillImg = fillObj.AddComponent<Image>();
            fillImg.color = fillColor;
            fillImg.type = Image.Type.Filled;
            fillImg.fillMethod = Image.FillMethod.Horizontal;
            fillImg.fillAmount = 1f;
            fillImg.raycastTarget = false;

            GameObject txtObj = CreateRect("Label", root.transform);
            RectTransform txtRt = txtObj.GetComponent<RectTransform>();
            txtRt.anchorMin = Vector2.zero;
            txtRt.anchorMax = Vector2.one;
            txtRt.offsetMin = Vector2.zero;
            txtRt.offsetMax = Vector2.zero;
            Text txt = txtObj.AddComponent<Text>();
            txt.font = _font;
            txt.fontSize = fontSize;
            txt.fontStyle = FontStyle.Bold;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = Color.white;
            txt.text = initialText;
            txt.raycastTarget = false;

            return (fillImg, txt);
        }

        private Text CreateText(
            string objName, Transform parent, string content, int fontSize, FontStyle style,
            TextAnchor align, Color color, Vector2 topRightPos, Vector2 size)
        {
            GameObject go = CreateRect(objName, parent);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(1f, 1f);
            rt.anchorMax = new Vector2(1f, 1f);
            rt.pivot = new Vector2(1f, 0.5f);
            rt.anchoredPosition = topRightPos;
            rt.sizeDelta = size;

            Text txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.text = content;
            txt.fontSize = fontSize;
            txt.fontStyle = style;
            txt.alignment = align;
            txt.color = color;
            txt.raycastTarget = false;
            return txt;
        }

        private static GameObject CreateRect(string objName, Transform parent)
        {
            GameObject go = new GameObject(objName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            return go;
        }
    }
}
