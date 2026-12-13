using Colosseum.Enemies;
using Colosseum.Player;
using UnityEngine;
using UnityEngine.Events;

namespace Colosseum.Core
{
    /// <summary>
    /// Door / Portal that warps the player to a WarpDestination (e.g., Lobby -> Arena).
    /// Supports automatic Walk-In trigger or Look-At Interact (with white outline highlight + UI prompt),
    /// optional enemy-clear lock, and Scene Gizmos linking source to destination.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    public class WarpPortal : MonoBehaviour, IInteractable
    {
        public enum TriggerMode
        {
            WalkIn = 0,
            InteractKey = 1
        }

        [Header("Warp Target")]
        [SerializeField] private WarpDestination destination;
        [SerializeField] private string portalLabel = "Enter Arena";
        [SerializeField] private TriggerMode triggerMode = TriggerMode.WalkIn;

        [Header("Rules")]
        [SerializeField] private bool requireNoLivingEnemies = false;
        [SerializeField] private float cooldownSeconds = 1.5f;
        [SerializeField] private Color gizmoColor = new Color(0.2f, 0.7f, 1f, 0.85f);
        [SerializeField] private bool debugLogs = true;

        [Header("Highlight")]
        [SerializeField] private InteractHighlight highlight;

        [Header("Events")]
        [SerializeField] private UnityEvent onWarpTriggered;

        private BoxCollider _box;
        private float _nextAllowedTime;

        public string InteractPrompt
        {
            get
            {
                if (requireNoLivingEnemies && EnemyBase.ActiveEnemies.Count > 0)
                {
                    return $"{portalLabel} (Clear {EnemyBase.ActiveEnemies.Count} Enemies)";
                }
                return portalLabel;
            }
        }

        public bool CanInteract => triggerMode == TriggerMode.InteractKey && !PlayerTeleporter.Instance.IsWarping;

        private void Reset()
        {
            ConfigureCollider();
            if (highlight == null) highlight = GetComponent<InteractHighlight>();
        }

        private void Awake()
        {
            ConfigureCollider();
            if (highlight == null)
            {
                highlight = GetComponent<InteractHighlight>();
                if (highlight == null && triggerMode == TriggerMode.InteractKey)
                {
                    highlight = gameObject.AddComponent<InteractHighlight>();
                }
            }
        }

        private void Start()
        {
            if (triggerMode == TriggerMode.InteractKey)
            {
                GameObject player = GameObject.FindGameObjectWithTag("Player");
                if (player != null && player.GetComponent<PlayerInteractor>() == null)
                {
                    player.AddComponent<PlayerInteractor>();
                }
            }
        }

        public void OnFocusChanged(bool isFocused)
        {
            if (highlight != null)
            {
                highlight.SetHighlighted(isFocused);
            }
        }

        public void Interact(GameObject interactor)
        {
            TryTriggerWarp();
        }

        private void OnTriggerEnter(Collider other)
        {
            if (triggerMode != TriggerMode.WalkIn) return;
            if (!IsPlayerCollider(other)) return;

            TryTriggerWarp();
        }

        private static bool IsPlayerCollider(Collider other)
        {
            return other.CompareTag("Player") || other.GetComponentInParent<PlayerMovement>() != null;
        }

        public void TryTriggerWarp()
        {
            if (Time.time < _nextAllowedTime) return;
            if (PlayerTeleporter.Instance.IsWarping) return;

            if (destination == null)
            {
                Debug.LogWarning($"[WarpPortal] '{name}' has no WarpDestination assigned!", this);
                return;
            }

            if (requireNoLivingEnemies && EnemyBase.ActiveEnemies.Count > 0)
            {
                if (debugLogs)
                {
                    Debug.Log($"[WarpPortal] '{portalLabel}' is locked! Defeat {EnemyBase.ActiveEnemies.Count} remaining enemies.", this);
                }
                return;
            }

            _nextAllowedTime = Time.time + cooldownSeconds;
            PlayerTeleporter.Instance.WarpTo(destination, () => onWarpTriggered?.Invoke());
        }

        private void ConfigureCollider()
        {
            _box = GetComponent<BoxCollider>();
            if (_box != null && triggerMode == TriggerMode.WalkIn)
            {
                _box.isTrigger = true;
            }
        }

        private void OnDrawGizmos()
        {
            BoxCollider box = _box != null ? _box : GetComponent<BoxCollider>();
            if (box == null) return;

            Gizmos.color = gizmoColor;
            Matrix4x4 oldMatrix = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(box.center, box.size);

            Color fill = gizmoColor;
            fill.a = 0.18f;
            Gizmos.color = fill;
            Gizmos.DrawCube(box.center, box.size);
            Gizmos.matrix = oldMatrix;

            if (destination != null)
            {
                Gizmos.color = gizmoColor;
                Gizmos.DrawLine(transform.TransformPoint(box.center), destination.transform.position + Vector3.up);
            }
        }
    }
}
