using System.Collections.Generic;
using Colosseum.Core;
using Colosseum.Core.Run;
using Colosseum.Player;
using Colosseum.Weapons;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Colosseum.UI
{
    /// <summary>
    /// Displays the Roguelike Run Summary / Death screen when RunManager.OnRunEnded fires,
    /// showing Highest Wave, Total Kills, Survival Time, and Player Name#Tag.
    /// </summary>
    public class RunSummaryUI : MonoBehaviour
    {
        [SerializeField] private SceneField mainMenuScene = new("MainMenu");

        [Header("Hierarchy UI References (Auto-built if empty)")]
        [SerializeField] private GameObject _panel;
        [SerializeField] private TMP_Text _identityText;
        [SerializeField] private TMP_Text highestWaveText;
        [SerializeField] private TMP_Text totalKillsText;
        [SerializeField] private TMP_Text timeSurvivedText;
        [SerializeField] private bool includeLabels = false;
        [SerializeField] private Button continueButton;
        [SerializeField] private Button mainMenuButton;

        public bool IsOpen { get; private set; }

        private readonly List<MonoBehaviour> _disabledWhileOpen = new();
        private Font _font;

        private void Awake()
        {
            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureEventSystem();

            if (_panel == null)
            {
                BuildRuntimeUI();
            }
            else
            {
                if (continueButton != null)
                {
                    continueButton.onClick.RemoveListener(OnContinueClicked);
                    continueButton.onClick.AddListener(OnContinueClicked);
                }
                if (mainMenuButton != null)
                {
                    mainMenuButton.onClick.RemoveListener(OnMainMenuClicked);
                    mainMenuButton.onClick.AddListener(OnMainMenuClicked);
                }
            }

            Hide();
        }

        private void OnEnable()
        {
            if (RunManager.HasInstance)
            {
                RunManager.Instance.OnRunEnded += HandleRunEnded;
            }
        }

        private void Start()
        {
            if (RunManager.HasInstance)
            {
                RunManager.Instance.OnRunEnded -= HandleRunEnded;
                RunManager.Instance.OnRunEnded += HandleRunEnded;
            }
        }

        private void OnDisable()
        {
            if (RunManager.HasInstance)
            {
                RunManager.Instance.OnRunEnded -= HandleRunEnded;
            }
            if (IsOpen)
            {
                Time.timeScale = 1f;
                IsOpen = false;
            }
        }

        private void HandleRunEnded(RunManager.RunSummary summary)
        {
            IsOpen = true;
            if (_panel != null) _panel.SetActive(true);

            if (_identityText != null)
            {
                _identityText.text = includeLabels
                    ? $"GLADIATOR: {PlayerIdentityService.FullIdentity}"
                    : PlayerIdentityService.FullIdentity;
            }

            int mins = Mathf.FloorToInt(summary.DurationSeconds / 60f);
            int secs = Mathf.FloorToInt(summary.DurationSeconds % 60f);
            string timeFormatted = $"{mins:00}:{secs:00}";

            if (highestWaveText != null)
            {
                highestWaveText.text = includeLabels ? $"HIGHEST WAVE: {summary.WaveReached}" : summary.WaveReached.ToString();
            }

            if (totalKillsText != null)
            {
                totalKillsText.text = includeLabels ? $"TOTAL KILLS: {summary.TotalKills}" : summary.TotalKills.ToString();
            }

            if (timeSurvivedText != null)
            {
                timeSurvivedText.text = includeLabels ? $"TIME SURVIVED: {timeFormatted}" : timeFormatted;
            }

            Time.timeScale = 0f;
            SetGameplayInputEnabled(false);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }

        public void Hide()
        {
            IsOpen = false;
            Time.timeScale = 1f;
            if (_panel != null) _panel.SetActive(false);
            SetGameplayInputEnabled(true);
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }

        private void OnContinueClicked()
        {
            Hide();
            if (RunManager.HasInstance)
            {
                RunManager.Instance.RestartRunToLobby();
            }
        }

        private void OnMainMenuClicked()
        {
            IsOpen = false;
            Time.timeScale = 1f;
            SetGameplayInputEnabled(true);
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            string targetScene = mainMenuScene != null ? mainMenuScene.SceneName : string.Empty;
            if (!string.IsNullOrWhiteSpace(targetScene) && Application.CanStreamedLevelBeLoaded(targetScene))
            {
                SceneManager.LoadScene(targetScene);
            }
            else
            {
                Debug.LogWarning($"[RunSummaryUI] Scene '{targetScene}' is not assigned or not in Build Settings.", this);
            }
        }

        private void SetGameplayInputEnabled(bool enabled)
        {
            if (!enabled)
            {
                _disabledWhileOpen.Clear();
                PlayerMovement movement = FindAnyObjectByType<PlayerMovement>();
                if (movement == null) return;

                GameObject player = movement.gameObject;
                DisableIfActive<PlayerMovement>(player);
                DisableIfActive<PlayerInteractor>(player);
                DisableIfActive<WeaponController>(player);
                DisableIfActive<PlayerKick>(player);
            }
            else
            {
                foreach (MonoBehaviour comp in _disabledWhileOpen)
                {
                    if (comp != null) comp.enabled = true;
                }
                _disabledWhileOpen.Clear();
            }
        }

        private void DisableIfActive<T>(GameObject player) where T : MonoBehaviour
        {
            T comp = player.GetComponentInParent<T>();
            if (comp == null) comp = player.GetComponentInChildren<T>();
            if (comp != null && comp.enabled)
            {
                comp.enabled = false;
                _disabledWhileOpen.Add(comp);
            }
        }

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<InputSystemUIInputModule>();
        }

        private void BuildRuntimeUI()
        {
            Canvas canvas = GetComponent<Canvas>();
            if (canvas == null) canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 170;

            if (GetComponent<CanvasScaler>() == null)
            {
                CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
                scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
                scaler.referenceResolution = new Vector2(1920f, 1080f);
            }

            if (GetComponent<GraphicRaycaster>() == null)
            {
                gameObject.AddComponent<GraphicRaycaster>();
            }

            _panel = new GameObject("RunSummaryOverlay", typeof(RectTransform));
            _panel.transform.SetParent(transform, false);
            StretchFull(_panel.GetComponent<RectTransform>());
            _panel.AddComponent<Image>().color = new Color(0.05f, 0.01f, 0.01f, 0.86f);

            GameObject box = new GameObject("SummaryBox", typeof(RectTransform));
            box.transform.SetParent(_panel.transform, false);
            RectTransform boxRt = box.GetComponent<RectTransform>();
            boxRt.anchorMin = new Vector2(0.5f, 0.5f);
            boxRt.anchorMax = new Vector2(0.5f, 0.5f);
            boxRt.sizeDelta = new Vector2(540f, 430f);
            box.AddComponent<Image>().color = new Color(0.10f, 0.09f, 0.10f, 0.98f);

            CreateText("Title", box.transform, "YOU FELL IN THE ARENA", 30, FontStyle.Bold, new Color(0.92f, 0.28f, 0.22f), new Vector2(0f, 152f), new Vector2(480f, 46f));
            _identityText = CreateTMPText("Identity", box.transform, "GLADIATOR: ...", 18, new Color(0.95f, 0.86f, 0.65f), new Vector2(0f, 106f), new Vector2(480f, 30f));
            highestWaveText = CreateTMPText("HighestWave", box.transform, "0", 22, Color.white, new Vector2(0f, 52f), new Vector2(440f, 32f));
            totalKillsText = CreateTMPText("TotalKills", box.transform, "0", 22, Color.white, new Vector2(0f, 16f), new Vector2(440f, 32f));
            timeSurvivedText = CreateTMPText("TimeSurvived", box.transform, "00:00", 22, Color.white, new Vector2(0f, -20f), new Vector2(440f, 32f));
            includeLabels = true;

            CreateButton("ContinueBtn", box.transform, "NEW RUN (LOBBY)", new Color(0.68f, 0.22f, 0.14f), new Vector2(0f, -96f), new Vector2(300f, 52f), OnContinueClicked);
            CreateButton("MainMenuBtn", box.transform, "MAIN MENU", new Color(0.22f, 0.23f, 0.28f), new Vector2(0f, -162f), new Vector2(300f, 48f), OnMainMenuClicked);
        }

        private static TMP_Text CreateTMPText(string objName, Transform parent, string text, int size, Color color, Vector2 pos, Vector2 rectSize)
        {
            GameObject go = new GameObject(objName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = rectSize;

            TextMeshProUGUI txt = go.AddComponent<TextMeshProUGUI>();
            txt.text = text;
            txt.fontSize = size;
            txt.alignment = TextAlignmentOptions.Center;
            txt.color = color;
            txt.raycastTarget = false;
            return txt;
        }

        private Text CreateText(string objName, Transform parent, string text, int size, FontStyle style, Color color, Vector2 pos, Vector2 rectSize)
        {
            GameObject go = new GameObject(objName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = rectSize;

            Text txt = go.AddComponent<Text>();
            txt.font = _font;
            txt.text = text;
            txt.fontSize = size;
            txt.fontStyle = style;
            txt.alignment = TextAnchor.MiddleCenter;
            txt.color = color;
            txt.raycastTarget = false;
            return txt;
        }

        private void CreateButton(string objName, Transform parent, string label, Color bgColor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick)
        {
            GameObject go = new GameObject(objName, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            RectTransform rt = go.GetComponent<RectTransform>();
            rt.anchoredPosition = pos;
            rt.sizeDelta = size;

            Image img = go.AddComponent<Image>();
            img.color = bgColor;

            Button btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(onClick);

            Text txt = CreateText("Label", go.transform, label, 19, FontStyle.Bold, Color.white, Vector2.zero, size);
            StretchFull(txt.GetComponent<RectTransform>());
        }

        private static void StretchFull(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }
    }
}
