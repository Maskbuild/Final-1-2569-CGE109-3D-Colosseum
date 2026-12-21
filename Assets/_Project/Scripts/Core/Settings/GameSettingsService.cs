using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Colosseum.Core.Settings
{
    /// <summary>
    /// Central persistent settings store (PlayerPrefs) for Audio (Music/SFX),
    /// Mouse Sensitivity, Screen Resolution, Target FPS, and Input Rebinding overrides.
    /// </summary>
    public static class GameSettingsService
    {
        private const string PrefMusicVol = "Colosseum_MusicVol";
        private const string PrefSfxVol = "Colosseum_SfxVol";
        private const string PrefMouseSens = "Colosseum_MouseSens";
        private const string PrefResWidth = "Colosseum_ResW";
        private const string PrefResHeight = "Colosseum_ResH";
        private const string PrefFullscreen = "Colosseum_Fullscreen";
        private const string PrefTargetFps = "Colosseum_TargetFps";
        private const string PrefBindings = "Colosseum_InputBindings";

        public static readonly Vector2Int[] ResolutionPresets =
        {
            new Vector2Int(1920, 1080),
            new Vector2Int(1600, 900),
            new Vector2Int(1280, 720)
        };

        public static readonly int[] FpsPresets = { 60, 120, 144, -1 };

        public static float MusicVolume { get; private set; } = 0.8f;
        public static float SfxVolume { get; private set; } = 0.9f;
        public static float MouseSensitivity { get; private set; } = 0.15f;
        public static int ResolutionIndex { get; private set; } = 0;
        public static bool IsFullscreen { get; private set; } = true;
        public static int FpsIndex { get; private set; } = 1; // 120 FPS default

        public static event Action<float> OnMusicVolumeChanged;
        public static event Action<float> OnSfxVolumeChanged;
        public static event Action<float> OnMouseSensitivityChanged;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Initialize()
        {
            LoadAndApplyAll();
        }

        public static void LoadAndApplyAll()
        {
            MusicVolume = PlayerPrefs.GetFloat(PrefMusicVol, 0.8f);
            SfxVolume = PlayerPrefs.GetFloat(PrefSfxVol, 0.9f);
            MouseSensitivity = PlayerPrefs.GetFloat(PrefMouseSens, 0.15f);

            int savedW = PlayerPrefs.GetInt(PrefResWidth, 1920);
            int savedH = PlayerPrefs.GetInt(PrefResHeight, 1080);
            ResolutionIndex = 0;
            for (int i = 0; i < ResolutionPresets.Length; i++)
            {
                if (ResolutionPresets[i].x == savedW && ResolutionPresets[i].y == savedH)
                {
                    ResolutionIndex = i;
                    break;
                }
            }

            IsFullscreen = PlayerPrefs.GetInt(PrefFullscreen, 1) == 1;

            int savedFps = PlayerPrefs.GetInt(PrefTargetFps, 120);
            FpsIndex = 1;
            for (int i = 0; i < FpsPresets.Length; i++)
            {
                if (FpsPresets[i] == savedFps)
                {
                    FpsIndex = i;
                    break;
                }
            }

            ApplyFps();
        }

        public static void SetMusicVolume(float value)
        {
            MusicVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(PrefMusicVol, MusicVolume);
            PlayerPrefs.Save();
            OnMusicVolumeChanged?.Invoke(MusicVolume);
        }

        public static void SetSfxVolume(float value)
        {
            SfxVolume = Mathf.Clamp01(value);
            PlayerPrefs.SetFloat(PrefSfxVol, SfxVolume);
            PlayerPrefs.Save();
            OnSfxVolumeChanged?.Invoke(SfxVolume);
        }

        public static void SetMouseSensitivity(float value)
        {
            MouseSensitivity = Mathf.Clamp(value, 0.02f, 1.0f);
            PlayerPrefs.SetFloat(PrefMouseSens, MouseSensitivity);
            PlayerPrefs.Save();
            OnMouseSensitivityChanged?.Invoke(MouseSensitivity);
        }

        public static void SetResolution(int index, bool fullscreen)
        {
            ResolutionIndex = Mathf.Clamp(index, 0, ResolutionPresets.Length - 1);
            IsFullscreen = fullscreen;
            Vector2Int res = ResolutionPresets[ResolutionIndex];

            PlayerPrefs.SetInt(PrefResWidth, res.x);
            PlayerPrefs.SetInt(PrefResHeight, res.y);
            PlayerPrefs.SetInt(PrefFullscreen, fullscreen ? 1 : 0);
            PlayerPrefs.Save();

            Screen.SetResolution(res.x, res.y, fullscreen ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);
        }

        public static void SetTargetFpsIndex(int index)
        {
            FpsIndex = Mathf.Clamp(index, 0, FpsPresets.Length - 1);
            PlayerPrefs.SetInt(PrefTargetFps, FpsPresets[FpsIndex]);
            PlayerPrefs.Save();
            ApplyFps();
        }

        private static void ApplyFps()
        {
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = FpsPresets[FpsIndex];
        }

        public static void SaveBindingOverrides(InputActionAsset asset)
        {
            if (asset == null) return;
            PlayerPrefs.SetString(PrefBindings, asset.SaveBindingOverridesAsJson());
            PlayerPrefs.Save();
        }

        public static void LoadBindingOverrides(InputActionAsset asset)
        {
            if (asset == null) return;
            string json = PlayerPrefs.GetString(PrefBindings, string.Empty);
            if (!string.IsNullOrEmpty(json))
            {
                asset.LoadBindingOverridesFromJson(json);
            }
        }

        public static void ResetBindingOverrides(InputActionAsset asset)
        {
            if (asset == null) return;
            asset.RemoveAllBindingOverrides();
            PlayerPrefs.DeleteKey(PrefBindings);
            PlayerPrefs.Save();
        }
    }
}
