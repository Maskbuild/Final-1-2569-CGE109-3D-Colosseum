using Colosseum.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Colosseum.Player
{
    /// <summary>
    /// Casts a ray from the center of the player's camera to detect IInteractable objects
    /// (doors, warp portals, shop counters), triggers their white highlight, shows the
    /// interact prompt, and invokes Interact() on E / Gamepad West.
    /// </summary>
    public class PlayerInteractor : MonoBehaviour
    {
        [Header("Detection")]
        [SerializeField] private Camera playerCamera;
        [SerializeField] private float interactRange = 4.2f;
        [SerializeField] private float castRadius = 0.14f;
        [SerializeField] private LayerMask interactMask = ~0;

        private IInteractable _currentTarget;
        private PlayerInput _playerInput;

        private void Awake()
        {
            if (playerCamera == null)
            {
                playerCamera = GetComponentInChildren<Camera>();
                if (playerCamera == null) playerCamera = Camera.main;
            }
            _playerInput = GetComponent<PlayerInput>();
        }

        private void OnDisable()
        {
            ClearFocus();
        }

        private void Update()
        {
            UpdateFocus();

            if (_currentTarget != null && _currentTarget.CanInteract && WasInteractPressedThisFrame())
            {
                _currentTarget.Interact(gameObject);
            }
        }

        private void UpdateFocus()
        {
            if (playerCamera == null)
            {
                playerCamera = Camera.main;
                if (playerCamera == null)
                {
                    ClearFocus();
                    return;
                }
            }

            Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
            IInteractable hitInteractable = null;

            RaycastHit[] hits = Physics.SphereCastAll(ray, castRadius, interactRange, interactMask, QueryTriggerInteraction.Collide);
            float bestDist = float.MaxValue;

            for (int i = 0; i < hits.Length; i++)
            {
                RaycastHit h = hits[i];
                if (h.collider.transform.IsChildOf(transform)) continue;

                IInteractable candidate = h.collider.GetComponentInParent<IInteractable>();
                if (candidate != null && candidate.CanInteract && h.distance < bestDist)
                {
                    // Ensure no solid wall blocks line of sight to the interactable
                    if (IsBlockedByWall(ray.origin, h.point, h.collider)) continue;

                    bestDist = h.distance;
                    hitInteractable = candidate;
                }
            }

            if (hitInteractable != _currentTarget)
            {
                if (_currentTarget != null)
                {
                    _currentTarget.OnFocusChanged(false);
                }

                _currentTarget = hitInteractable;

                if (_currentTarget != null)
                {
                    _currentTarget.OnFocusChanged(true);
                }
            }

            if (_currentTarget != null && _currentTarget.CanInteract)
            {
                string keyLabel = IsUsingGamepad() ? "X / Square" : "E";
                InteractPromptUI.Instance.Show(keyLabel, _currentTarget.InteractPrompt);
            }
            else if (InteractPromptUI.HasInstance)
            {
                InteractPromptUI.Instance.Hide();
            }
        }

        private bool IsBlockedByWall(Vector3 origin, Vector3 hitPoint, Collider targetCollider)
        {
            Vector3 toHit = hitPoint - origin;
            float dist = toHit.magnitude;
            if (dist < 0.05f) return false;

            if (Physics.Raycast(origin, toHit / dist, out RaycastHit wallHit, dist, interactMask, QueryTriggerInteraction.Ignore))
            {
                if (!wallHit.collider.transform.IsChildOf(transform) && wallHit.collider != targetCollider)
                {
                    return wallHit.collider.GetComponentInParent<IInteractable>() == null;
                }
            }
            return false;
        }

        private void ClearFocus()
        {
            if (_currentTarget != null)
            {
                _currentTarget.OnFocusChanged(false);
                _currentTarget = null;
            }
            if (InteractPromptUI.HasInstance)
            {
                InteractPromptUI.Instance.Hide();
            }
        }

        private bool WasInteractPressedThisFrame()
        {
            bool key = Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
            bool pad = Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame;
            return key || pad;
        }

        private bool IsUsingGamepad()
        {
            return _playerInput != null && _playerInput.currentControlScheme == "Gamepad";
        }
    }
}
