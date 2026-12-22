using System;
using System.Collections.Generic;
using Colosseum.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Colosseum.Player
{
    /// <summary>
    /// FPP Kick ability (Space / Gamepad South) using a narrow forward cone AoE
    /// that knocks back and stuns enemies in front of the player.
    /// </summary>
    [RequireComponent(typeof(PlayerInput))]
    public class PlayerKick : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform kickOrigin;

        [Header("Kick Cone Settings")]
        [SerializeField] private float kickRange = 2.8f;
        [SerializeField] [Range(10f, 150f)] private float kickAngle = 55f;
        [SerializeField] private float closeRangeRadius = 0.7f;
        [SerializeField] private float kickVerticalOffset = -0.6f;
        [SerializeField] private float maxHeightDifference = 1.2f;
        [SerializeField] private float kickForce = 14f;
        [SerializeField] [Range(0f, 1f)] private float kickUpwardLift = 0.15f;
        [SerializeField] private float kickDamage = 5f;
        [SerializeField] private float kickStunDuration = 0.6f;
        [SerializeField] private float kickCooldown = 0.75f;
        [SerializeField] private LayerMask hitMask = ~0;

        [Header("Debug & Gizmos")]
        [SerializeField] private bool debugLogs = true;
        [SerializeField] private bool showKickGizmos = true;
        [SerializeField] private bool alwaysShowGizmos = false;

        public event Action OnKickPerformed;
        public event Action<Collider> OnKickHit;

        public float CooldownRemaining => Mathf.Max(0f, _nextKickTime - Time.time);
        public float CooldownNormalized => kickCooldown > 0f ? 1f - Mathf.Clamp01(CooldownRemaining / kickCooldown) : 1f;

        private PlayerInput _playerInput;
        private InputAction _kickAction;
        private float _nextKickTime;
        private float _gizmoFlashUntil;
        private readonly HashSet<Transform> _hitRoots = new();

        private void Reset()
        {
            AutoAssignOrigin();
        }

        private void Awake()
        {
            _playerInput = GetComponent<PlayerInput>();
            AutoAssignOrigin();

            if (_playerInput != null && _playerInput.actions != null)
            {
                _kickAction = _playerInput.actions.FindAction("Kick");
            }
        }

        private void OnEnable()
        {
            if (_kickAction != null)
            {
                _kickAction.performed += HandleKickPerformed;
            }
        }

        private void OnDisable()
        {
            if (_kickAction != null)
            {
                _kickAction.performed -= HandleKickPerformed;
            }
        }

        private void HandleKickPerformed(InputAction.CallbackContext _)
        {
            if (Time.time < _nextKickTime)
            {
                return;
            }

            _nextKickTime = Time.time + kickCooldown;
            _gizmoFlashUntil = Time.time + 0.2f;
            OnKickPerformed?.Invoke();

            Transform origin = kickOrigin != null ? kickOrigin : transform;
            Vector3 originPos = GetKickOriginPosition(origin);
            Vector3 forward = origin.forward;
            Vector3 flatForward = new Vector3(forward.x, 0f, forward.z);
            if (flatForward.sqrMagnitude < 0.001f)
            {
                flatForward = transform.forward;
            }
            flatForward.Normalize();

            Collider[] candidates = Physics.OverlapSphere(originPos, kickRange, hitMask, QueryTriggerInteraction.Ignore);
            _hitRoots.Clear();

            float halfAngle = kickAngle * 0.5f;
            int kickedCount = 0;
            List<string> kickedNames = debugLogs ? new List<string>() : null;

            foreach (Collider col in candidates)
            {
                if (col.transform.IsChildOf(transform))
                {
                    continue;
                }

                IKickable kickable = col.GetComponentInParent<IKickable>();
                IDamageable damageable = col.GetComponentInParent<IDamageable>();
                Rigidbody rb = col.attachedRigidbody;

                bool hasKickEffect = kickable != null || damageable != null || (rb != null && !rb.isKinematic);
                if (!hasKickEffect)
                {
                    continue;
                }

                Transform targetRoot = ResolveTargetRoot(col, kickable, damageable, rb);
                if (!_hitRoots.Add(targetRoot))
                {
                    continue;
                }

                Vector3 closestPoint = col.ClosestPoint(originPos);
                if (Mathf.Abs(closestPoint.y - originPos.y) > maxHeightDifference)
                {
                    continue;
                }

                Vector3 toTarget = closestPoint - originPos;
                float distance = toTarget.magnitude;

                Vector3 flatToTarget = new Vector3(toTarget.x, 0f, toTarget.z);
                bool inCloseRange = distance <= closeRangeRadius;
                bool inConeAngle = flatToTarget.sqrMagnitude > 0.0001f &&
                                   Vector3.Angle(flatForward, flatToTarget.normalized) <= halfAngle;

                if (!inCloseRange && !inConeAngle)
                {
                    continue;
                }

                if (IsBlockedByWall(originPos, closestPoint, targetRoot))
                {
                    continue;
                }

                Vector3 awayDir = flatToTarget.sqrMagnitude > 0.0001f
                    ? Vector3.Slerp(flatForward, flatToTarget.normalized, 0.55f).normalized
                    : flatForward;
                Vector3 pushDir = new Vector3(awayDir.x, kickUpwardLift, awayDir.z).normalized;

                if (kickable != null)
                {
                    kickable.ApplyKick(pushDir, kickForce, kickStunDuration);
                }
                else if (rb != null && !rb.isKinematic)
                {
                    rb.AddForce(pushDir * kickForce, ForceMode.Impulse);
                }

                if (kickDamage > 0f && damageable != null)
                {
                    damageable.TakeDamage(kickDamage, closestPoint, flatForward);
                }

                kickedCount++;
                kickedNames?.Add(targetRoot.name);
                OnKickHit?.Invoke(col);
            }

            if (debugLogs)
            {
                if (kickedCount > 0)
                {
                    Debug.Log($"[PlayerKick] Kicked {kickedCount} target(s): {string.Join(", ", kickedNames)}", this);
                }
                else
                {
                    Debug.Log("[PlayerKick] Kick! (No target in cone)", this);
                }
            }
        }

        private bool IsBlockedByWall(Vector3 originPos, Vector3 targetPoint, Transform targetRoot)
        {
            if (Physics.Linecast(originPos, targetPoint, out RaycastHit hit, hitMask, QueryTriggerInteraction.Ignore))
            {
                Transform hitTransform = hit.transform;
                if (!hitTransform.IsChildOf(transform) && !hitTransform.IsChildOf(targetRoot) && hitTransform != targetRoot)
                {
                    return true;
                }
            }

            return false;
        }

        private static Transform ResolveTargetRoot(Collider col, IKickable kickable, IDamageable damageable, Rigidbody rb)
        {
            if (kickable is Component kickComp) return kickComp.transform;
            if (damageable is Component dmgComp) return dmgComp.transform;
            if (rb != null) return rb.transform;
            return col.transform;
        }

        private void AutoAssignOrigin()
        {
            if (kickOrigin == null)
            {
                Camera cam = GetComponentInChildren<Camera>();
                if (cam != null)
                {
                    kickOrigin = cam.transform;
                }
            }
        }

        private void OnDrawGizmos()
        {
            if (showKickGizmos && alwaysShowGizmos)
            {
                DrawKickConeGizmos();
            }
        }

        private void OnDrawGizmosSelected()
        {
            if (showKickGizmos && !alwaysShowGizmos)
            {
                DrawKickConeGizmos();
            }
        }

        private Vector3 GetKickOriginPosition(Transform origin)
        {
            return origin.position + Vector3.up * kickVerticalOffset;
        }

        private void DrawKickConeGizmos()
        {
            Transform origin = kickOrigin != null ? kickOrigin : transform;
            Vector3 originPos = GetKickOriginPosition(origin);
            Vector3 flatForward = new Vector3(origin.forward.x, 0f, origin.forward.z);
            if (flatForward.sqrMagnitude < 0.001f)
            {
                flatForward = transform.forward;
            }
            flatForward.Normalize();

            bool isFlashing = Application.isPlaying && Time.time <= _gizmoFlashUntil;
            Gizmos.color = isFlashing ? Color.red : new Color(1f, 0.55f, 0f, 0.85f);

            float halfAngle = kickAngle * 0.5f;
            Vector3 leftDir = Quaternion.AngleAxis(-halfAngle, Vector3.up) * flatForward;
            Vector3 rightDir = Quaternion.AngleAxis(halfAngle, Vector3.up) * flatForward;

            // Draw close-range sphere & outer cone edges
            Gizmos.DrawWireSphere(originPos, closeRangeRadius);
            Gizmos.DrawLine(originPos, originPos + leftDir * kickRange);
            Gizmos.DrawLine(originPos, originPos + rightDir * kickRange);
            Gizmos.DrawLine(originPos, originPos + flatForward * kickRange);

            // Draw vertical height limit marker at forward tip
            Vector3 forwardTip = originPos + flatForward * kickRange;
            Gizmos.DrawLine(forwardTip - Vector3.up * maxHeightDifference, forwardTip + Vector3.up * maxHeightDifference);

            // Draw front arc
            const int segments = 16;
            Vector3 prevPoint = originPos + leftDir * kickRange;
            for (int i = 1; i <= segments; i++)
            {
                float t = (float)i / segments;
                float angle = Mathf.Lerp(-halfAngle, halfAngle, t);
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * flatForward;
                Vector3 nextPoint = originPos + dir * kickRange;
                Gizmos.DrawLine(prevPoint, nextPoint);
                prevPoint = nextPoint;
            }
        }
    }
}
