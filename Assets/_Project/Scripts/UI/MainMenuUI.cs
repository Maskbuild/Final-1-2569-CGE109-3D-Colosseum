using Colosseum.Core.Run;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Colosseum.UI
{
    /// <summary>
    /// Main Menu controller for MainMenu.unity: displays Player Name#Tag (with Randomize),
    /// loads the Arena scene on Play, and quits on Quit. Auto-builds UI at runtime.
    /// </summary>
    public class MainMenuUI : MonoBehaviour
    {
        [Header("Scenes")]
        [SerializeField] private string playSceneName = "Colosseum_Arena";
        [SerializeField] private string fallbackSceneName = "Dev_TestSandbox";

        private Font _font;
        private Text _identityText;

        private void Awake()
        {
            Time.timeScale = 1f;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            PlayerIdentityService.LoadOrCreate();
            EnsureEventSystem();
            BuildRuntimeUI();
        }

        private void OnEnable()
        {
            PlayerIdentityService.OnIdentityChanged += HandleIdentityChanged;
        }

        private void OnDisable()
        {
            PlayerIdentityService.OnIdentityChanged -= HandleIdentityChanged;
        }

        private void HandleIdentityChanged(string fullId)
        {
            if (_identityText != null)
            {
                _identityText.text = $"GLADIATOR:  {fullId}";
            }
        }

        private void OnPlayClicked()
        {
            if (Application.CanStreamedLevelBeLoaded(playSceneName))
            {
                SceneManager.LoadScene(playSceneName);
            }
            else if (Application.CanStreamedLevelBeLoaded(fallbackSceneName))
            {
                SceneManager.LoadScene(fallbackSceneName);
            }
            else
            {
                Debug.LogWarning($"[MainMenuUI] Neither '{playSceneName}' nor '{fallbackSceneName}' is in Build Settings.", this);
            }
        }

        private void OnRandomizeIdentityClicked()
        {
            PlayerIdentityService.RandomizeIdentity();
        }

        private void OnQuitClicked()
        {
            Application.Quit();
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
            canvas.sortingOrder = 10;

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

            GameObject bg = new GameObject("Backdrop", typeof(RectTransform));
            bg.transform.SetParent(transform, false);
            StretchFull(bg.GetComponent<RectTransform>());
            bg.AddComponent<Image>().color = new Color(0.06f, 0.05f, 0.06f, 1f);

            CreateText("Title", bg.transform, "COLOSSEUM", 72, FontStyle.Bold, new Color(0.95f, 0.86f, 0.68f), new Vector2(0f, 180f), new Vector2(800f, 96f));
            CreateText("Subtitle", bg.transform, "ENDLESS RETRO ARENA", 22, FontStyle.Bold, new Color(0.75f, 0.30f, 0.22f), new Vector2(0f, 120f), new Vector2(600f, 36f));

            _identityText = CreateText("Identity", bg.transform, $"GLADIATOR:  {PlayerIdentityService.FullIdentity}", 22, FontStyle.Bold, Color.white, new Vector2(-60f, 44f), new Vector2(440f, 40f));
            CreateButton("RandomizeBtn", bg.transform, "REROLL ID", new Color(0.24f, 0.25f, 0.32f), new Vector2(210f, 44f), new Vector2(130f, 38f), OnRandomizeIdentityClicked, 15);

            CreateButton("PlayBtn", bg.transform, "PLAY", new Color(0.68f, 0.22f, 0.14f), new Vector2(0f, -48f), new Vector2(320f, 60f), OnPlayClicked, 24);
            CreateButton("QuitBtn", bg.transform, "QUIT", new Color(0.20f, 0.20f, 0.23f), new Vector2(0f, -124f), new Vector2(320f, 52f), OnQuitClicked, 20);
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

        private void CreateButton(string objName, Transform parent, string label, Color bgColor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, int fontSize)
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

            Text txt = CreateText("Label", go.transform, label, fontSize, FontStyle.Bold, Color.white, Vector2.zero, size);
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
