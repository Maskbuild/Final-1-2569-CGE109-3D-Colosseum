using System;
using System.Collections.Generic;
using Colosseum.Core.Settings;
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
    /// ESC Pause Menu with Resume, Main Menu, Quit, and a full Settings screen:
    /// Music Volume, VFX/SFX Volume, Mouse Sensitivity, Resolution/Fullscreen, FPS Cap,
    /// and separate Keyboard & Controller interactive keybinding.
    /// </summary>
    public class PauseMenuUI : MonoBehaviour
    {
        [Serializable]
        public sealed class BindingSlot
        {
            public string ActionName;
            public bool IsController;
            public Button BindButton;
            public Text ButtonLabel;
        }

        private sealed class BindingRow
        {
            public InputAction Action;
            public int BindingIndex;
            public Text ButtonLabel;
        }

        private static readonly string[] RebindableActions =
        {
            "Attack", "Secondary", "Kick", "Dash", "Interact"
        };

        [Header("Navigation")]
        [SerializeField] private string mainMenuSceneName = "MainMenu";
        [SerializeField] private ShopManager shopManager;
        [SerializeField] private RunSummaryUI runSummaryUI;

        [Header("Hierarchy UI References (Auto-built if empty)")]
        [SerializeField] private GameObject _overlay;
        [SerializeField] private GameObject _mainBox;
        [SerializeField] private GameObject _settingsBox;
        [SerializeField] private GameObject _generalTabPanel;
        [SerializeField] private GameObject _controlsTabPanel;

        [SerializeField] private Button _resumeBtn;
        [SerializeField] private Button _settingsBtn;
        [SerializeField] private Button _mainMenuBtn;
        [SerializeField] private Button _quitBtn;

        [SerializeField] private Button _generalTabBtn;
        [SerializeField] private Button _controlsTabBtn;
        [SerializeField] private Button _backBtn;

        [SerializeField] private Slider _musicSlider;
        [SerializeField] private Text _musicValText;
        [SerializeField] private Slider _sfxSlider;
        [SerializeField] private Text _sfxValText;
        [SerializeField] private Slider _sensSlider;
        [SerializeField] private Text _sensValText;

        [SerializeField] private Button _resBtn;
        [SerializeField] private Text _resBtnText;
        [SerializeField] private Button _fullscreenBtn;
        [SerializeField] private Text _fullscreenBtnText;
        [SerializeField] private Button _fpsBtn;
        [SerializeField] private Text _fpsBtnText;
        [SerializeField] private Button _resetKeysBtn;
        [SerializeField] private List<BindingSlot> _hierarchyBindingSlots = new();

        public bool IsPaused { get; private set; }

        private readonly List<MonoBehaviour> _disabledWhilePaused = new();
        private readonly List<BindingRow> _bindingRows = new();

        private Font _font;
        private bool _shopWasOpenLastFrame;
        private InputActionRebindingExtensions.RebindingOperation _activeRebind;
        private InputActionAsset _cachedInputAsset;

        private void Awake()
        {
            if (shopManager == null) shopManager = FindAnyObjectByType<ShopManager>();
            if (runSummaryUI == null) runSummaryUI = FindAnyObjectByType<RunSummaryUI>();

            _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            EnsureEventSystem();
            ResolveInputAsset();

            if (_overlay == null)
            {
                BuildRuntimeUI();
            }
            else
            {
                BindHierarchyUI();
            }

            SetPaused(false);
        }

        private void BindHierarchyUI()
        {
            if (_resumeBtn != null) _resumeBtn.onClick.AddListener(OnResumeClicked);
            if (_settingsBtn != null) _settingsBtn.onClick.AddListener(ShowSettingsView);
            if (_mainMenuBtn != null) _mainMenuBtn.onClick.AddListener(OnMainMenuClicked);
            if (_quitBtn != null) _quitBtn.onClick.AddListener(OnQuitClicked);

            if (_generalTabBtn != null) _generalTabBtn.onClick.AddListener(() => SelectSettingsTab(false));
            if (_controlsTabBtn != null) _controlsTabBtn.onClick.AddListener(() => SelectSettingsTab(true));
            if (_backBtn != null) _backBtn.onClick.AddListener(ShowMainPauseView);

            if (_musicSlider != null)
            {
                _musicSlider.onValueChanged.AddListener(v =>
                {
                    GameSettingsService.SetMusicVolume(v);
                    if (_musicValText != null) _musicValText.text = $"{Mathf.RoundToInt(v * 100f)}%";
                });
            }

            if (_sfxSlider != null)
            {
                _sfxSlider.onValueChanged.AddListener(v =>
                {
                    GameSettingsService.SetSfxVolume(v);
                    if (_sfxValText != null) _sfxValText.text = $"{Mathf.RoundToInt(v * 100f)}%";
                });
            }

            if (_sensSlider != null)
            {
                _sensSlider.onValueChanged.AddListener(v =>
                {
                    GameSettingsService.SetMouseSensitivity(v);
                    if (_sensValText != null) _sensValText.text = $"{v:0.00}";
                });
            }

            if (_resBtn != null) _resBtn.onClick.AddListener(OnCycleResolutionClicked);
            if (_fullscreenBtn != null) _fullscreenBtn.onClick.AddListener(OnToggleFullscreenClicked);
            if (_fpsBtn != null) _fpsBtn.onClick.AddListener(OnCycleFpsClicked);
            if (_resetKeysBtn != null) _resetKeysBtn.onClick.AddListener(OnResetBindingsClicked);

            _bindingRows.Clear();
            InputActionMap playerMap = _cachedInputAsset != null ? _cachedInputAsset.FindActionMap("Player") : null;
            for (int i = 0; i < _hierarchyBindingSlots.Count; i++)
            {
                BindingSlot slot = _hierarchyBindingSlots[i];
                if (slot == null || slot.BindButton == null) continue;

                InputAction action = playerMap != null ? playerMap.FindAction(slot.ActionName) : null;
                int idx = FindBindingIndex(action, slot.IsController);
                BindingRow row = new BindingRow
                {
                    Action = action,
                    BindingIndex = idx,
                    ButtonLabel = slot.ButtonLabel
                };
                _bindingRows.Add(row);

                slot.BindButton.interactable = idx >= 0;
                bool isPad = slot.IsController;
                slot.BindButton.onClick.AddListener(() => StartRebind(row, isPad));
            }
        }

        private void OnDisable()
        {
            CancelActiveRebind();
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

            if (_activeRebind == null && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            {
                if (!shopOpenNow && !_shopWasOpenLastFrame && !summaryOpenNow)
                {
                    if (IsPaused && _settingsBox != null && _settingsBox.activeSelf)
                    {
                        ShowMainPauseView();
                    }
                    else
                    {
                        SetPaused(!IsPaused);
                    }
                }
            }

            _shopWasOpenLastFrame = shopOpenNow;
        }

        public void SetPaused(bool paused)
        {
            CancelActiveRebind();
            IsPaused = paused;

            if (_overlay != null)
            {
                _overlay.SetActive(paused);
            }

            if (paused)
            {
                ShowMainPauseView();
            }

            Time.timeScale = paused ? 0f : 1f;
            SetGameplayInputEnabled(!paused);

            Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = paused;
        }

        private void ShowMainPauseView()
        {
            CancelActiveRebind();
            if (_mainBox != null) _mainBox.SetActive(true);
            if (_settingsBox != null) _settingsBox.SetActive(false);
        }

        private void ShowSettingsView()
        {
            ResolveInputAsset();
            SyncSettingsUI();
            if (_mainBox != null) _mainBox.SetActive(false);
            if (_settingsBox != null) _settingsBox.SetActive(true);
            SelectSettingsTab(showControls: false);
        }

        private void SelectSettingsTab(bool showControls)
        {
            CancelActiveRebind();
            if (_generalTabPanel != null) _generalTabPanel.SetActive(!showControls);
            if (_controlsTabPanel != null) _controlsTabPanel.SetActive(showControls);

            if (_generalTabBtn != null)
            {
                _generalTabBtn.GetComponent<Image>().color = !showControls
                    ? new Color(0.65f, 0.22f, 0.14f)
                    : new Color(0.20f, 0.20f, 0.25f);
            }

            if (_controlsTabBtn != null)
            {
                _controlsTabBtn.GetComponent<Image>().color = showControls
                    ? new Color(0.65f, 0.22f, 0.14f)
                    : new Color(0.20f, 0.20f, 0.25f);
            }

            if (showControls)
            {
                RefreshBindingLabels();
            }
        }

        private void SyncSettingsUI()
        {
            if (_musicSlider != null) _musicSlider.SetValueWithoutNotify(GameSettingsService.MusicVolume);
            if (_musicValText != null) _musicValText.text = $"{Mathf.RoundToInt(GameSettingsService.MusicVolume * 100f)}%";

            if (_sfxSlider != null) _sfxSlider.SetValueWithoutNotify(GameSettingsService.SfxVolume);
            if (_sfxValText != null) _sfxValText.text = $"{Mathf.RoundToInt(GameSettingsService.SfxVolume * 100f)}%";

            if (_sensSlider != null) _sensSlider.SetValueWithoutNotify(GameSettingsService.MouseSensitivity);
            if (_sensValText != null) _sensValText.text = $"{GameSettingsService.MouseSensitivity:0.00}";

            if (_resBtnText != null)
            {
                Vector2Int res = GameSettingsService.ResolutionPresets[GameSettingsService.ResolutionIndex];
                _resBtnText.text = $"{res.x} x {res.y}";
            }

            if (_fullscreenBtnText != null)
            {
                _fullscreenBtnText.text = GameSettingsService.IsFullscreen ? "FULLSCREEN" : "WINDOWED";
            }

            if (_fpsBtnText != null)
            {
                int fps = GameSettingsService.FpsPresets[GameSettingsService.FpsIndex];
                _fpsBtnText.text = fps > 0 ? $"{fps} FPS" : "UNLIMITED";
            }
        }

        private void OnCycleResolutionClicked()
        {
            int next = (GameSettingsService.ResolutionIndex + 1) % GameSettingsService.ResolutionPresets.Length;
            GameSettingsService.SetResolution(next, GameSettingsService.IsFullscreen);
            SyncSettingsUI();
        }

        private void OnToggleFullscreenClicked()
        {
            GameSettingsService.SetResolution(GameSettingsService.ResolutionIndex, !GameSettingsService.IsFullscreen);
            SyncSettingsUI();
        }

        private void OnCycleFpsClicked()
        {
            int next = (GameSettingsService.FpsIndex + 1) % GameSettingsService.FpsPresets.Length;
            GameSettingsService.SetTargetFpsIndex(next);
            SyncSettingsUI();
        }

        private void OnResetBindingsClicked()
        {
            CancelActiveRebind();
            ResolveInputAsset();
            GameSettingsService.ResetBindingOverrides(_cachedInputAsset);
            RefreshBindingLabels();
        }

        private void StartRebind(BindingRow row, bool isController)
        {
            if (row == null || row.Action == null || row.BindingIndex < 0) return;

            CancelActiveRebind();
            row.Action.Disable();
            row.ButtonLabel.text = isController ? "PRESS BUTTON..." : "PRESS KEY...";

            _activeRebind = row.Action.PerformInteractiveRebinding(row.BindingIndex)
                .WithCancelingThrough("<Keyboard>/escape")
                .WithControlsExcluding(isController ? "Mouse" : "Gamepad")
                .WithControlsExcluding(isController ? "Keyboard" : "Joystick")
                .OnMatchWaitForAnother(0.1f)
                .OnComplete(op =>
                {
                    op.Dispose();
                    _activeRebind = null;
                    row.Action.Enable();
                    GameSettingsService.SaveBindingOverrides(_cachedInputAsset);
                    RefreshBindingLabels();
                })
                .OnCancel(op =>
                {
                    op.Dispose();
                    _activeRebind = null;
                    row.Action.Enable();
                    RefreshBindingLabels();
                });

            _activeRebind.Start();
        }

        private void CancelActiveRebind()
        {
            if (_activeRebind != null)
            {
                _activeRebind.Cancel();
                _activeRebind.Dispose();
                _activeRebind = null;
            }
        }

        private void RefreshBindingLabels()
        {
            for (int i = 0; i < _bindingRows.Count; i++)
            {
                BindingRow row = _bindingRows[i];
                if (row.Action != null && row.BindingIndex >= 0 && row.ButtonLabel != null)
                {
                    row.ButtonLabel.text = row.Action.GetBindingDisplayString(row.BindingIndex);
                }
            }
        }

        private void ResolveInputAsset()
        {
            if (_cachedInputAsset != null) return;
            PlayerInput pi = FindAnyObjectByType<PlayerInput>();
            if (pi != null)
            {
                _cachedInputAsset = pi.actions;
                GameSettingsService.LoadBindingOverrides(_cachedInputAsset);
            }
        }

        private static int FindBindingIndex(InputAction action, bool wantController)
        {
            if (action == null) return -1;

            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding b = action.bindings[i];
                if (b.isComposite || b.isPartOfComposite) continue;

                string path = b.effectivePath;
                if (string.IsNullOrEmpty(path)) continue;

                bool isGamepad = path.IndexOf("Gamepad", StringComparison.OrdinalIgnoreCase) >= 0;
                if (wantController && isGamepad) return i;
                if (!wantController && !isGamepad) return i;
            }

            return -1;
        }

        private void OnResumeClicked() => SetPaused(false);

        private void OnMainMenuClicked()
        {
            CancelActiveRebind();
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

            _overlay = new GameObject("PauseOverlay", typeof(RectTransform));
            _overlay.transform.SetParent(transform, false);
            StretchFull(_overlay.GetComponent<RectTransform>());
            _overlay.AddComponent<Image>().color = new Color(0.02f, 0.02f, 0.03f, 0.80f);

            BuildMainBox();
            BuildSettingsBox();
        }

        private void BuildMainBox()
        {
            _mainBox = new GameObject("PauseBox", typeof(RectTransform));
            _mainBox.transform.SetParent(_overlay.transform, false);
            RectTransform boxRt = _mainBox.GetComponent<RectTransform>();
            boxRt.anchorMin = new Vector2(0.5f, 0.5f);
            boxRt.anchorMax = new Vector2(0.5f, 0.5f);
            boxRt.sizeDelta = new Vector2(420f, 430f);
            _mainBox.AddComponent<Image>().color = new Color(0.09f, 0.09f, 0.11f, 0.98f);

            CreateText("Title", _mainBox.transform, "PAUSED", 32, FontStyle.Bold, new Color(0.95f, 0.88f, 0.72f), new Vector2(0f, 150f), new Vector2(340f, 50f));

            CreateButton("ResumeBtn", _mainBox.transform, "RESUME", new Color(0.65f, 0.22f, 0.14f), new Vector2(0f, 68f), new Vector2(280f, 52f), OnResumeClicked, out _);
            CreateButton("SettingsBtn", _mainBox.transform, "SETTINGS", new Color(0.28f, 0.28f, 0.34f), new Vector2(0f, -2f), new Vector2(280f, 52f), ShowSettingsView, out _);
            CreateButton("MenuBtn", _mainBox.transform, "MAIN MENU", new Color(0.22f, 0.23f, 0.28f), new Vector2(0f, -72f), new Vector2(280f, 52f), OnMainMenuClicked, out _);
            CreateButton("QuitBtn", _mainBox.transform, "QUIT GAME", new Color(0.16f, 0.16f, 0.19f), new Vector2(0f, -142f), new Vector2(280f, 52f), OnQuitClicked, out _);
        }

        private void BuildSettingsBox()
        {
            _settingsBox = new GameObject("SettingsBox", typeof(RectTransform));
            _settingsBox.transform.SetParent(_overlay.transform, false);
            RectTransform rt = _settingsBox.GetComponent<RectTransform>();
            rt.anchorMin = new Vector2(0.5f, 0.5f);
            rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(920f, 620f);
            _settingsBox.AddComponent<Image>().color = new Color(0.09f, 0.09f, 0.11f, 0.98f);

            CreateText("SettingsTitle", _settingsBox.transform, "SETTINGS", 28, FontStyle.Bold, new Color(0.95f, 0.88f, 0.72f), new Vector2(0f, 266f), new Vector2(400f, 44f));

            _generalTabBtn = CreateButton("AudioDisplayTabBtn", _settingsBox.transform, "AUDIO & DISPLAY", new Color(0.65f, 0.22f, 0.14f), new Vector2(-140f, 210f), new Vector2(240f, 42f), () => SelectSettingsTab(false), out _);
            _controlsTabBtn = CreateButton("ControlsTabBtn", _settingsBox.transform, "CONTROLS (KB / PAD)", new Color(0.20f, 0.20f, 0.25f), new Vector2(140f, 210f), new Vector2(240f, 42f), () => SelectSettingsTab(true), out _);

            BuildGeneralTab();
            BuildControlsTab();

            CreateButton("BackBtn", _settingsBox.transform, "BACK", new Color(0.45f, 0.16f, 0.16f), new Vector2(0f, -264f), new Vector2(200f, 44f), ShowMainPauseView, out _);
            _settingsBox.SetActive(false);
        }

        private void BuildGeneralTab()
        {
            _generalTabPanel = new GameObject("GeneralTab", typeof(RectTransform));
            _generalTabPanel.transform.SetParent(_settingsBox.transform, false);
            StretchFull(_generalTabPanel.GetComponent<RectTransform>());

            (_musicSlider, _musicValText) = CreateSliderRow(_generalTabPanel.transform, "MUSIC VOLUME", 120f, 0f, 1f, v =>
            {
                GameSettingsService.SetMusicVolume(v);
                _musicValText.text = $"{Mathf.RoundToInt(v * 100f)}%";
            });

            (_sfxSlider, _sfxValText) = CreateSliderRow(_generalTabPanel.transform, "SFX / VFX VOLUME", 56f, 0f, 1f, v =>
            {
                GameSettingsService.SetSfxVolume(v);
                _sfxValText.text = $"{Mathf.RoundToInt(v * 100f)}%";
            });

            (_sensSlider, _sensValText) = CreateSliderRow(_generalTabPanel.transform, "MOUSE SENSITIVITY", -8f, 0.02f, 1.0f, v =>
            {
                GameSettingsService.SetMouseSensitivity(v);
                _sensValText.text = $"{v:0.00}";
            });

            CreateText("ResLabel", _generalTabPanel.transform, "SCREEN RESOLUTION", 18, FontStyle.Bold, Color.white, new Vector2(-210f, -76f), new Vector2(280f, 36f), TextAnchor.MiddleLeft);
            CreateButton("ResBtn", _generalTabPanel.transform, "1920 x 1080", new Color(0.22f, 0.24f, 0.30f), new Vector2(70f, -76f), new Vector2(210f, 40f), OnCycleResolutionClicked, out _resBtnText, 16);
            CreateButton("FullscreenBtn", _generalTabPanel.transform, "FULLSCREEN", new Color(0.24f, 0.30f, 0.28f), new Vector2(286f, -76f), new Vector2(180f, 40f), OnToggleFullscreenClicked, out _fullscreenBtnText, 16);

            CreateText("FpsLabel", _generalTabPanel.transform, "MAX FPS", 18, FontStyle.Bold, Color.white, new Vector2(-210f, -138f), new Vector2(280f, 36f), TextAnchor.MiddleLeft);
            CreateButton("FpsBtn", _generalTabPanel.transform, "120 FPS", new Color(0.22f, 0.24f, 0.30f), new Vector2(70f, -138f), new Vector2(210f, 40f), OnCycleFpsClicked, out _fpsBtnText, 16);
        }

        private void BuildControlsTab()
        {
            _controlsTabPanel = new GameObject("ControlsTab", typeof(RectTransform));
            _controlsTabPanel.transform.SetParent(_settingsBox.transform, false);
            StretchFull(_controlsTabPanel.GetComponent<RectTransform>());

            CreateText("KbHeader", _controlsTabPanel.transform, "KEYBOARD & MOUSE", 20, FontStyle.Bold, new Color(0.95f, 0.85f, 0.58f), new Vector2(-210f, 148f), new Vector2(360f, 32f));
            CreateText("PadHeader", _controlsTabPanel.transform, "CONTROLLER", 20, FontStyle.Bold, new Color(0.58f, 0.85f, 0.98f), new Vector2(210f, 148f), new Vector2(360f, 32f));

            _bindingRows.Clear();
            InputActionMap playerMap = _cachedInputAsset != null ? _cachedInputAsset.FindActionMap("Player") : null;

            float y = 96f;
            for (int i = 0; i < RebindableActions.Length; i++)
            {
                string actionName = RebindableActions[i];
                InputAction action = playerMap != null ? playerMap.FindAction(actionName) : null;

                // Keyboard column
                int kbIndex = FindBindingIndex(action, wantController: false);
                CreateText($"KbLbl_{actionName}", _controlsTabPanel.transform, actionName.ToUpperInvariant(), 16, FontStyle.Bold, Color.white, new Vector2(-315f, y), new Vector2(140f, 36f), TextAnchor.MiddleLeft);
                BindingRow kbRow = new BindingRow { Action = action, BindingIndex = kbIndex };
                Button kbBtn = CreateButton($"KbBtn_{actionName}", _controlsTabPanel.transform, kbIndex >= 0 ? "KEY" : "N/A", new Color(0.22f, 0.24f, 0.30f), new Vector2(-145f, y), new Vector2(170f, 36f), () => StartRebind(kbRow, false), out Text kbTxt, 15);
                kbBtn.interactable = kbIndex >= 0;
                kbRow.ButtonLabel = kbTxt;
                _bindingRows.Add(kbRow);

                // Controller column
                int padIndex = FindBindingIndex(action, wantController: true);
                CreateText($"PadLbl_{actionName}", _controlsTabPanel.transform, actionName.ToUpperInvariant(), 16, FontStyle.Bold, Color.white, new Vector2(105f, y), new Vector2(140f, 36f), TextAnchor.MiddleLeft);
                BindingRow padRow = new BindingRow { Action = action, BindingIndex = padIndex };
                Button padBtn = CreateButton($"PadBtn_{actionName}", _controlsTabPanel.transform, padIndex >= 0 ? "BTN" : "N/A", new Color(0.20f, 0.25f, 0.32f), new Vector2(275f, y), new Vector2(170f, 36f), () => StartRebind(padRow, true), out Text padTxt, 15);
                padBtn.interactable = padIndex >= 0;
                padRow.ButtonLabel = padTxt;
                _bindingRows.Add(padRow);

                y -= 50f;
            }

            CreateButton("ResetKeysBtn", _controlsTabPanel.transform, "RESET DEFAULTS", new Color(0.32f, 0.22f, 0.22f), new Vector2(0f, -196f), new Vector2(220f, 40f), OnResetBindingsClicked, out _, 16);
            _controlsTabPanel.SetActive(false);
        }

        private (Slider slider, Text valueText) CreateSliderRow(
            Transform parent, string label, float yPos, float min, float max, UnityEngine.Events.UnityAction<float> onChanged)
        {
            CreateText(label + "_Lbl", parent, label, 18, FontStyle.Bold, Color.white, new Vector2(-210f, yPos), new Vector2(280f, 36f), TextAnchor.MiddleLeft);

            GameObject sliderGo = new GameObject(label + "_Slider", typeof(RectTransform));
            sliderGo.transform.SetParent(parent, false);
            RectTransform rt = sliderGo.GetComponent<RectTransform>();
            rt.anchoredPosition = new Vector2(95f, yPos);
            rt.sizeDelta = new Vector2(280f, 24f);

            Image bg = sliderGo.AddComponent<Image>();
            bg.color = new Color(0.18f, 0.18f, 0.22f);

            GameObject fillArea = new GameObject("Fill Area", typeof(RectTransform));
            fillArea.transform.SetParent(sliderGo.transform, false);
            StretchFull(fillArea.GetComponent<RectTransform>());

            GameObject fill = new GameObject("Fill", typeof(RectTransform));
            fill.transform.SetParent(fillArea.transform, false);
            StretchFull(fill.GetComponent<RectTransform>());
            fill.AddComponent<Image>().color = new Color(0.75f, 0.26f, 0.18f);

            GameObject handleArea = new GameObject("Handle Slide Area", typeof(RectTransform));
            handleArea.transform.SetParent(sliderGo.transform, false);
            StretchFull(handleArea.GetComponent<RectTransform>());

            GameObject handle = new GameObject("Handle", typeof(RectTransform));
            handle.transform.SetParent(handleArea.transform, false);
            RectTransform handleRt = handle.GetComponent<RectTransform>();
            handleRt.sizeDelta = new Vector2(18f, 28f);
            Image handleImg = handle.AddComponent<Image>();
            handleImg.color = Color.white;

            Slider slider = sliderGo.AddComponent<Slider>();
            slider.fillRect = fill.GetComponent<RectTransform>();
            slider.handleRect = handleRt;
            slider.targetGraphic = handleImg;
            slider.minValue = min;
            slider.maxValue = max;
            slider.onValueChanged.AddListener(onChanged);

            Text valText = CreateText(label + "_Val", parent, "", 18, FontStyle.Bold, new Color(0.9f, 0.9f, 0.94f), new Vector2(290f, yPos), new Vector2(90f, 36f));
            return (slider, valText);
        }

        private Text CreateText(string objName, Transform parent, string text, int size, FontStyle style, Color color, Vector2 pos, Vector2 rectSize, TextAnchor align = TextAnchor.MiddleCenter)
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
            txt.alignment = align;
            txt.color = color;
            txt.raycastTarget = false;
            return txt;
        }

        private Button CreateButton(string objName, Transform parent, string label, Color bgColor, Vector2 pos, Vector2 size, UnityEngine.Events.UnityAction onClick, out Text labelText, int fontSize = 20)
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

            labelText = CreateText("Label", go.transform, label, fontSize, FontStyle.Bold, Color.white, Vector2.zero, size);
            StretchFull(labelText.GetComponent<RectTransform>());
            return btn;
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
