using System;
using System.Collections.Generic;
using Colosseum.Core;
using Colosseum.Player;
using Colosseum.Shop;
using Colosseum.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

namespace Colosseum.UI
{
    /// <summary>
    /// Minimal ESC Pause Menu controller (Resume, Main Menu, Quit — no Options).
    /// Binds to your Hierarchy Pause Panel and Buttons.
    /// </summary>
    public class PauseMenuUI : MonoBehaviour
    {
        [Header("Scene & References")]
        [SerializeField] private SceneField mainMenuScene = new("MainMenu");
        [SerializeField] private ShopManager shopManager;
        [SerializeField] private RunSummaryUI runSummaryUI;

        [Header("Hierarchy UI References")]
        [SerializeField] private GameObject pausePanel;
        [SerializeField] private GameObject optionPanel;
        [SerializeField] private Button resumeButton;
        [SerializeField] private Button optionButton;
        [SerializeField] private Button backButton;
        [SerializeField] private Button mainMenuButton;
        [SerializeField] private Button quitButton;

        public static event Action<bool> OnPauseStateChanged;

        public bool IsPaused { get; private set; }

        private readonly List<MonoBehaviour> _disabledWhilePaused = new();
        private bool _shopWasOpenLastFrame;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            OnPauseStateChanged = null;
        }

        private void Awake()
        {
            if (shopManager == null) shopManager = FindAnyObjectByType<ShopManager>();
            if (runSummaryUI == null) runSummaryUI = FindAnyObjectByType<RunSummaryUI>();

            if (resumeButton != null) resumeButton.onClick.AddListener(Resume);
            if (optionButton != null) optionButton.onClick.AddListener(OpenOptions);
            if (backButton != null) backButton.onClick.AddListener(CloseOptions);
            if (mainMenuButton != null) mainMenuButton.onClick.AddListener(OpenMainMenu);
            if (quitButton != null) quitButton.onClick.AddListener(QuitGame);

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
                    if (IsPaused && optionPanel != null && optionPanel.activeSelf)
                    {
                        CloseOptions();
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
            IsPaused = paused;
            if (pausePanel != null)
            {
                pausePanel.SetActive(paused);
            }
            if (optionPanel != null)
            {
                optionPanel.SetActive(false);
            }

            Time.timeScale = paused ? 0f : 1f;
            SetGameplayInputEnabled(!paused);

            Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = paused;

            OnPauseStateChanged?.Invoke(paused);
        }

        public void OpenOptions()
        {
            if (pausePanel != null) pausePanel.SetActive(false);
            if (optionPanel != null) optionPanel.SetActive(true);
        }

        public void CloseOptions()
        {
            if (optionPanel != null) optionPanel.SetActive(false);
            if (pausePanel != null) pausePanel.SetActive(true);
        }

        public void Resume() => SetPaused(false);

        public void OpenMainMenu()
        {
            Time.timeScale = 1f;
            IsPaused = false;
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            string targetScene = mainMenuScene != null ? mainMenuScene.SceneName : string.Empty;
            if (!string.IsNullOrWhiteSpace(targetScene) && Application.CanStreamedLevelBeLoaded(targetScene))
            {
                SceneManager.LoadScene(targetScene);
            }
            else
            {
                Debug.LogWarning($"[PauseMenuUI] Scene '{targetScene}' is not assigned or not in Build Settings.", this);
            }
        }

        public void QuitGame()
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
    }
}
