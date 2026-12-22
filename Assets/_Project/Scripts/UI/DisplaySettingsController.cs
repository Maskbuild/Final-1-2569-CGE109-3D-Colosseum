using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace Colosseum.UI
{
    /// <summary>
    /// Controls Screen Resolution and Display Mode (Fullscreen / Borderless / Windowed)
    /// using TMP_Dropdowns in your Hierarchy Options UI and persists settings in PlayerPrefs.
    /// </summary>
    public class DisplaySettingsController : MonoBehaviour
    {
        private const string PrefWidth = "Colosseum_ResW";
        private const string PrefHeight = "Colosseum_ResH";
        private const string PrefDisplayMode = "Colosseum_DisplayMode";

        [Header("UI Dropdowns (TMP_Dropdown)")]
        [SerializeField] private TMP_Dropdown resolutionDropdown;
        [SerializeField] private TMP_Dropdown displayModeDropdown;

        private readonly List<Vector2Int> _resolutions = new();
        private int _currentResIndex;
        private int _currentModeIndex; // 0 = Fullscreen, 1 = Borderless, 2 = Windowed

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void ApplySavedOnBoot()
        {
            if (!PlayerPrefs.HasKey(PrefWidth)) return;
            int w = PlayerPrefs.GetInt(PrefWidth, Screen.currentResolution.width);
            int h = PlayerPrefs.GetInt(PrefHeight, Screen.currentResolution.height);
            int modeIdx = PlayerPrefs.GetInt(PrefDisplayMode, 1);
            Screen.SetResolution(w, h, IndexToFullScreenMode(modeIdx));
        }

        private void Awake()
        {
            PopulateResolutions();
            PopulateDisplayModes();
            LoadSavedSelection();
            BindEvents();
        }

        private void OnDestroy()
        {
            if (resolutionDropdown != null)
            {
                resolutionDropdown.onValueChanged.RemoveListener(OnResolutionChanged);
            }
            if (displayModeDropdown != null)
            {
                displayModeDropdown.onValueChanged.RemoveListener(OnDisplayModeChanged);
            }
        }

        private void PopulateResolutions()
        {
            _resolutions.Clear();
            HashSet<string> seen = new HashSet<string>();

            Resolution[] all = Screen.resolutions;
            for (int i = all.Length - 1; i >= 0; i--)
            {
                string key = $"{all[i].width}x{all[i].height}";
                if (seen.Add(key))
                {
                    _resolutions.Add(new Vector2Int(all[i].width, all[i].height));
                }
            }

            if (_resolutions.Count == 0)
            {
                _resolutions.Add(new Vector2Int(1920, 1080));
                _resolutions.Add(new Vector2Int(1600, 900));
                _resolutions.Add(new Vector2Int(1280, 720));
            }

            if (resolutionDropdown == null) return;

            resolutionDropdown.ClearOptions();
            List<string> labels = new List<string>(_resolutions.Count);
            foreach (Vector2Int res in _resolutions)
            {
                labels.Add($"{res.x} x {res.y}");
            }
            resolutionDropdown.AddOptions(labels);
        }

        private void PopulateDisplayModes()
        {
            if (displayModeDropdown == null) return;

            displayModeDropdown.ClearOptions();
            displayModeDropdown.AddOptions(new List<string>
            {
                "Fullscreen",
                "Borderless",
                "Windowed"
            });
        }

        private void LoadSavedSelection()
        {
            int savedW = PlayerPrefs.GetInt(PrefWidth, Screen.width);
            int savedH = PlayerPrefs.GetInt(PrefHeight, Screen.height);

            _currentResIndex = 0;
            for (int i = 0; i < _resolutions.Count; i++)
            {
                if (_resolutions[i].x == savedW && _resolutions[i].y == savedH)
                {
                    _currentResIndex = i;
                    break;
                }
            }

            _currentModeIndex = Mathf.Clamp(PlayerPrefs.GetInt(PrefDisplayMode, 1), 0, 2);

            if (resolutionDropdown != null)
            {
                resolutionDropdown.SetValueWithoutNotify(_currentResIndex);
                resolutionDropdown.RefreshShownValue();
            }

            if (displayModeDropdown != null)
            {
                displayModeDropdown.SetValueWithoutNotify(_currentModeIndex);
                displayModeDropdown.RefreshShownValue();
            }
        }

        private void BindEvents()
        {
            if (resolutionDropdown != null)
            {
                resolutionDropdown.onValueChanged.AddListener(OnResolutionChanged);
            }
            if (displayModeDropdown != null)
            {
                displayModeDropdown.onValueChanged.AddListener(OnDisplayModeChanged);
            }
        }

        public void OnResolutionChanged(int index)
        {
            if (index < 0 || index >= _resolutions.Count) return;
            _currentResIndex = index;
            ApplyAndSave();
        }

        public void OnDisplayModeChanged(int index)
        {
            _currentModeIndex = Mathf.Clamp(index, 0, 2);
            ApplyAndSave();
        }

        private void ApplyAndSave()
        {
            Vector2Int res = _resolutions[_currentResIndex];
            FullScreenMode mode = IndexToFullScreenMode(_currentModeIndex);

            Screen.SetResolution(res.x, res.y, mode);

            PlayerPrefs.SetInt(PrefWidth, res.x);
            PlayerPrefs.SetInt(PrefHeight, res.y);
            PlayerPrefs.SetInt(PrefDisplayMode, _currentModeIndex);
            PlayerPrefs.Save();
        }

        private static FullScreenMode IndexToFullScreenMode(int index)
        {
            return index switch
            {
                0 => FullScreenMode.ExclusiveFullScreen,
                1 => FullScreenMode.FullScreenWindow, // Borderless
                2 => FullScreenMode.Windowed,
                _ => FullScreenMode.FullScreenWindow
            };
        }
    }
}
