using System.Collections.Generic;
using Colosseum.Player;
using Colosseum.Shop;
using Colosseum.Weapons;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Colosseum.UI
{
    /// <summary>
    /// ESC Pause Menu overlay: freezes Time.timeScale, unlocks cursor, disables player combat/look,
    /// and safely avoids conflicting with ShopManager or RunSummaryUI on the same ESC press.
    /// </summary>
    public class PauseMenuUI : MonoBehaviour
    {
        [Header("Navigation")]
        [SerializeField] private string mainMenuSceneName = "MainMenu";
        [SerializeField] private ShopManager shopManager;
        [SerializeField] private RunSummaryUI runSummaryUI;

        public bool IsPaused { get; private set; }

        private readonly List<MonoBehaviour> _disabledWhilePaused = new();
        private GameObject _panel;
        private Font _font;
        private bool _shopWasOpenLastFrame;

        private void Awake()
        {
            if (shopManager == null) shopManager = FindAnyObjectByType<ShopManager>();
            if (runSummaryUI == null) runSummaryUI = FindAnyObjectByType<RunSummaryUI>();

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureEventSystem();
            BuildRuntimeUI();
            SetPaused(false);
        }

        private void OnDisable()
        {
            if (IsPaused)
            {
                Time.timeScale = 1f;
                IsPaused = false;
            }
        }

        private void Update()
        {
            bool shopOpenNow = shopManager != null && shopManager.IsOpen;
            bool summaryOpenNow = runSummaryUI != null && runSummaryUI.IsOpen;

            if (Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (!shopOpenNow && !_shopWasOpenLastFrame && !summaryOpenNow)
                {
                    SetPaused(!IsPaused);
                }
            }

            _shopWasOpenLastFrame = shopOpenNow;
        }

        public void SetPaused(bool paused)
        {
            IsPaused = paused;
            if (_panel != null)
            {
                _panel.SetActive(paused);
            }

            Time.timeScale = paused ? 0f : 1f;
            SetGameplayInputEnabled(!paused);

            Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = paused;
        }

        private void OnResumeClicked()
        {
            SetPaused(false);
        }

        private void OnMainMenuClicked()
        {
            Time.timeScale = 1f;
            IsPaused = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            if (Application.CanStreamedLevelBeLoaded(mainMenuSceneName))
            {
                SceneManager.LoadScene(mainMenuSceneName);
            }
            else
            {
                Debug.LogWarning($"[PauseMenuUI] Scene '{mainMenuSceneName}' is not in Build Settings.", this);
            }
        }

        private void OnQuitClicked()
        {
            Time.timeScale = 1f;
            Application.Quit();
        }

        private void SetGameplayInputEnabled(bool enabled)
        {
            if (!enabled)
            {
                _disabledWhilePaused.Clear();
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
                foreach (MonoBehaviour comp in _disabledWhilePaused)
                {
                    if (comp != null) comp.enabled = true;
                }
                _disabledWhilePaused.Clear();
            }
        }

        private void DisableIfActive<T>(GameObject player) where T : MonoBehaviour
        {
            T comp = player.GetComponentInParent<T>();
            if (comp == null) comp = player.GetComponentInChildren<T>();
            if (comp != null && comp.enabled)
            {
                comp.enabled = false;
                _disabledWhilePaused.Add(comp);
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
            canvas.sortingOrder = 180;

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

            _panel = new GameObject("PauseOverlay", typeof(RectTransform));
            _panel.transform.SetParent(transform, false);
            StretchFull(_panel.GetComponent<RectTransform>());
            _panel.AddComponent<Image>().color = new Color(0.02f, 0.02f, 0.03f, 0.78f);

            GameObject box = new GameObject("PauseBox", typeof(RectTransform));
            box.transform.SetParent(_panel.transform, false);
            RectTransform boxRt = box.GetComponent<RectTransform>();
            boxRt.anchorMin = new Vector2(0.5f, 0.5f);
            boxRt.anchorMax = new Vector2(0.5f, 0.5f);
            boxRt.sizeDelta = new Vector2(420f, 360f);
            box.AddComponent<Image>().color = new Color(0.09f, 0.09f, 0.11f, 0.98f);

            Text title = CreateText("Title", box.transform, "PAUSED", 32, FontStyle.Bold, new Color(0.95f, 0.88f, 0.72f), new Vector2(0f, 118f), new Vector2(340f, 50f));
            _ = title;

            CreateButton("ResumeBtn", box.transform, "RESUME", new Color(0.65f, 0.22f, 0.14f), new Vector2(0f, 26f), new Vector2(280f, 52f), OnResumeClicked);
            CreateButton("MenuBtn", box.transform, "MAIN MENU", new Color(0.24f, 0.25f, 0.30f), new Vector2(0f, -44f), new Vector2(280f, 52f), OnMainMenuClicked);
            CreateButton("QuitBtn", box.transform, "QUIT GAME", new Color(0.18f, 0.18f, 0.20f), new Vector2(0f, -114f), new Vector2(280f, 52f), OnQuitClicked);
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

            Text txt = CreateText("Label", go.transform, label, 20, FontStyle.Bold, Color.white, Vector2.zero, size);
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
