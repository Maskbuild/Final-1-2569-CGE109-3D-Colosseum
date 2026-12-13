using UnityEngine;
using UnityEngine.UI;

namespace Colosseum.Core
{
    /// <summary>
    /// Minimal HUD prompt shown near center-bottom when looking at an IInteractable
    /// (e.g., "[E] Enter Arena" or "[E] Open Shop"). Auto-creates its Canvas if none exists.
    /// </summary>
    public class InteractPromptUI : MonoBehaviour
    {
        private static InteractPromptUI _instance;
        public static bool HasInstance => _instance != null;
        public static InteractPromptUI Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject go = new GameObject("InteractPromptUI");
                    _instance = go.AddComponent<InteractPromptUI>();
                }
                return _instance;
            }
        }

        private GameObject _panel;
        private Text _promptText;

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
            BuildUI();
            Hide();
        }

        public void Show(string keyLabel, string actionLabel)
        {
            if (_panel == null) BuildUI();
            _promptText.text = $"[{keyLabel}]  {actionLabel}";
            _panel.SetActive(true);
        }

        public void Hide()
        {
            if (_panel != null)
            {
                _panel.SetActive(false);
            }
        }

        private void BuildUI()
        {
            Canvas canvas = gameObject.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 100;

            CanvasScaler scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);

            _panel = new GameObject("PromptPanel");
            _panel.transform.SetParent(transform, false);

            Image bg = _panel.AddComponent<Image>();
            bg.color = new Color(0.06f, 0.06f, 0.08f, 0.82f);
            bg.raycastTarget = false;

            RectTransform panelRt = _panel.GetComponent<RectTransform>();
            panelRt.anchorMin = new Vector2(0.5f, 0.38f);
            panelRt.anchorMax = new Vector2(0.5f, 0.38f);
            panelRt.pivot = new Vector2(0.5f, 0.5f);
            panelRt.sizeDelta = new Vector2(360f, 48f);

            GameObject textGo = new GameObject("PromptText");
            textGo.transform.SetParent(_panel.transform, false);

            _promptText = textGo.AddComponent<Text>();
            _promptText.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            _promptText.fontSize = 22;
            _promptText.fontStyle = FontStyle.Bold;
            _promptText.color = Color.white;
            _promptText.alignment = TextAnchor.MiddleCenter;
            _promptText.raycastTarget = false;

            RectTransform textRt = _promptText.rectTransform;
            textRt.anchorMin = Vector2.zero;
            textRt.anchorMax = Vector2.one;
            textRt.offsetMin = new Vector2(12f, 4f);
            textRt.offsetMax = new Vector2(-12f, -4f);
        }
    }
}
