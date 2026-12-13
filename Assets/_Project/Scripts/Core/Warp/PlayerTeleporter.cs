using System;
using System.Collections;
using Colosseum.Enemies;
using Colosseum.Player;
using Colosseum.Weapons;
using UnityEngine;

namespace Colosseum.Core
{
    /// <summary>
    /// Handles smooth fade-to-black player teleportation between Arena and Lobby/Shop zones.
    /// Safely moves CharacterController, resets camera pitch/velocity, and clears corpses on arrival.
    /// </summary>
    public class PlayerTeleporter : MonoBehaviour
    {
        [Header("Default Transition Timing")]
        [SerializeField] private float fadeOutDuration = 0.25f;
        [SerializeField] private float holdBlackDuration = 0.12f;
        [SerializeField] private float fadeInDuration = 0.30f;
        [SerializeField] private bool debugLogs = true;

        private static PlayerTeleporter _instance;
        public static PlayerTeleporter Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject player = GameObject.FindGameObjectWithTag("Player");
                    if (player != null)
                    {
                        _instance = player.GetComponent<PlayerTeleporter>();
                        if (_instance == null)
                        {
                            _instance = player.AddComponent<PlayerTeleporter>();
                        }
                    }
                    else
                    {
                        GameObject go = new GameObject("PlayerTeleporter");
                        _instance = go.AddComponent<PlayerTeleporter>();
                    }
                }
                return _instance;
            }
        }

        public bool IsWarping { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(this);
                return;
            }
            _instance = this;
        }

        public void WarpTo(WarpDestination destination, Action onMidFade = null)
        {
            if (destination == null)
            {
                Debug.LogWarning("[PlayerTeleporter] WarpTo called with null destination.", this);
                return;
            }

            if (IsWarping) return;
            StartCoroutine(WarpRoutine(destination, onMidFade));
        }

        private IEnumerator WarpRoutine(WarpDestination destination, Action onMidFade)
        {
            IsWarping = true;

            GameObject playerObj = ResolvePlayerObject();
            PlayerMovement movement = playerObj != null ? playerObj.GetComponent<PlayerMovement>() : null;
            if (movement != null)
            {
                movement.enabled = false;
            }

            if (debugLogs)
            {
                Debug.Log($"[PlayerTeleporter] Warping to '{destination.ZoneLabel}'...", this);
            }

            yield return ScreenFader.Instance.FadeToBlack(fadeOutDuration);

            if (playerObj != null)
            {
                if (movement != null)
                {
                    movement.TeleportTo(destination.transform.position, destination.transform.rotation);
                }
                else
                {
                    playerObj.transform.SetPositionAndRotation(destination.transform.position, destination.transform.rotation);
                }
            }

            if (destination.ClearCorpsesOnArrive)
            {
                EnemyBase.ClearAllCorpses();
            }

            if (destination.ResetProjectilesOnArrive)
            {
                ClearWorldProjectilesAndRecallAxe(playerObj);
            }

            if (destination.HealPlayerOnArrive && playerObj != null && playerObj.TryGetComponent(out PlayerHealth health))
            {
                health.ResetHealth();
            }

            onMidFade?.Invoke();
            destination.NotifyArrived();

            if (holdBlackDuration > 0f)
            {
                yield return new WaitForSecondsRealtime(holdBlackDuration);
            }

            if (movement != null)
            {
                movement.enabled = true;
            }

            yield return ScreenFader.Instance.FadeFromBlack(fadeInDuration);

            IsWarping = false;
        }

        private GameObject ResolvePlayerObject()
        {
            if (CompareTag("Player")) return gameObject;
            return GameObject.FindGameObjectWithTag("Player");
        }

        private static void ClearWorldProjectilesAndRecallAxe(GameObject playerObj)
        {
            ArrowProjectile[] arrows = FindObjectsByType<ArrowProjectile>(FindObjectsSortMode.None);
            for (int i = 0; i < arrows.Length; i++)
            {
                if (arrows[i] != null) Destroy(arrows[i].gameObject);
            }

            ThrownAxeProjectile[] axes = FindObjectsByType<ThrownAxeProjectile>(FindObjectsSortMode.None);
            for (int i = 0; i < axes.Length; i++)
            {
                if (axes[i] != null) Destroy(axes[i].gameObject);
            }

            EnemyProjectile[] enemyProjectiles = FindObjectsByType<EnemyProjectile>(FindObjectsSortMode.None);
            for (int i = 0; i < enemyProjectiles.Length; i++)
            {
                if (enemyProjectiles[i] != null) Destroy(enemyProjectiles[i].gameObject);
            }

            if (playerObj != null)
            {
                AxeWeapon[] axeWeapons = playerObj.GetComponentsInChildren<AxeWeapon>(true);
                for (int i = 0; i < axeWeapons.Length; i++)
                {
                    if (axeWeapons[i] != null) axeWeapons[i].ResetWeaponState();
                }
            }
        }
    }
}
