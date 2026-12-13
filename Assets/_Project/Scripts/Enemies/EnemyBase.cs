using System;
using System.Collections.Generic;
using Colosseum.Core;
using Colosseum.Player;
using Colosseum.Weapons;
using UnityEngine;
using UnityEngine.AI;

namespace Colosseum.Enemies
{
    /// <summary>
    /// Shared enemy foundation implementing IDamageable and IKickable, supporting NavMeshAgent
    /// with automatic CharacterController/Transform fallback, hit flash, knockback/stun,
    /// arrow drops, and persistent corpses (cleared on stage/shop transition).
    /// </summary>
    public abstract class EnemyBase : MonoBehaviour, IDamageable, IKickable
    {
        [Header("Data & References")]
        [SerializeField] protected EnemyDataSO data;
        [SerializeField] private float hitFlashDuration = 0.1f;
        [SerializeField] private float knockbackDamping = 9f;
        [SerializeField] private float rotationSpeed = 10f;
        [SerializeField] private bool debugLogs = false;

        [Header("Smart Navigation & Sensing")]
        [SerializeField] private float obstacleLookAhead = 2.6f;
        [SerializeField] private float obstacleProbeRadius = 0.36f;
        [SerializeField] private bool showAIDebugGizmos = true;

        public static readonly List<EnemyBase> ActiveEnemies = new();
        public static readonly List<GameObject> ActiveCorpses = new();
        public static event Action<EnemyBase> OnAnyEnemyKilled;

        public EnemyDataSO Data => data;
        public float CurrentHealth { get; protected set; }
        public float MaxHealth => (data != null ? data.MaxHealth : 60f) * _healthMultiplier;
        public bool IsAlive { get; protected set; } = true;
        public bool IsStunned => Time.time < _stunEndTime;
        public bool IsMiniBoss { get; private set; }

        public event Action<float, float> OnHealthChanged;
        public event Action<EnemyBase> OnDied;

        protected Transform PlayerTarget { get; private set; }
        protected NavMeshAgent NavAgent { get; private set; }
        protected CharacterController CharController { get; private set; }

        private Renderer[] _renderers;
        private Color[] _originalColors;
        private float _hitFlashUntil;
        private Vector3 _knockbackVelocity;
        private float _stunEndTime;
        private float _verticalVelocity;
        private bool _movedHorizontallyThisFrame;
        private bool _isFlashing;

        // Smart steering & squad communication state
        private static readonly float[] SteeringAngles = { 0f, 28f, -28f, 56f, -56f, 88f, -88f, 125f, -125f, 155f, -155f, 180f };
        private int _wallFollowSign = 1;
        private float _wallFollowCommitUntil;
        private float _escapeModeUntil;
        private Vector3 _escapeDirection;
        private Vector3 _lastSteerDir;
        private Vector3 _lastProgressPos;
        private float _stuckCheckTimer;
        private float _nextAlertBroadcastTime;

        private float _healthMultiplier = 1f;
        private float _damageMultiplier = 1f;
        private float _goldMultiplier = 1f;

        protected Vector3 LastKnownPlayerPosition { get; private set; }
        protected bool HasPlayerMemory { get; private set; }
        protected float AlertBoostUntil { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            ActiveEnemies.Clear();
            ActiveCorpses.Clear();
            OnAnyEnemyKilled = null;
        }

        public static void ClearAllCorpses()
        {
            for (int i = ActiveCorpses.Count - 1; i >= 0; i--)
            {
                if (ActiveCorpses[i] != null)
                {
                    Destroy(ActiveCorpses[i]);
                }
            }
            ActiveCorpses.Clear();
        }

        protected virtual void Awake()
        {
            NavAgent = GetComponent<NavMeshAgent>();
            CharController = GetComponent<CharacterController>();

            if (transform.childCount == 0)
            {
                BuildPlaceholderVisual();
            }

            if (NavAgent == null && CharController == null)
            {
                CharController = gameObject.AddComponent<CharacterController>();
                CharController.center = new Vector3(0f, 1f, 0f);
                CharController.radius = 0.45f;
                CharController.height = 2f;
                CharController.stepOffset = 0.45f;
                CharController.slopeLimit = 50f;
                CharController.skinWidth = 0.05f;
            }
            else if (GetComponent<Collider>() == null)
            {
                CapsuleCollider cap = gameObject.AddComponent<CapsuleCollider>();
                cap.center = new Vector3(0f, 1f, 0f);
                cap.radius = 0.45f;
                cap.height = 2f;
            }

            CacheRenderers();
            CurrentHealth = MaxHealth;
            IsAlive = true;
        }

        /// <summary>
        /// Assigns EnemyDataSO at runtime (used when spawning enemies without pre-built prefabs).
        /// </summary>
        /// <summary>
        /// Configures this enemy as a Mini-Boss (either scaling up a standard enemy or scaling down a Boss).
        /// </summary>
        public virtual void ConfigureAsMiniBoss(
            float healthMultiplier = 0.5f,
            float damageMultiplier = 0.75f,
            float scaleMultiplier = 0.8f,
            float goldMultiplier = 0.5f)
        {
            if (IsMiniBoss) return;
            IsMiniBoss = true;
            _healthMultiplier = Mathf.Max(0.1f, healthMultiplier);
            _damageMultiplier = Mathf.Max(0.1f, damageMultiplier);
            _goldMultiplier = Mathf.Max(0.1f, goldMultiplier);

            CurrentHealth = MaxHealth;
            transform.localScale *= scaleMultiplier;

            OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
        }

        protected float GetAttackDamage(float fallbackDamage = 15f)
        {
            float baseDmg = data != null ? data.AttackDamage : fallbackDamage;
            return baseDmg * _damageMultiplier;
        }

        public void InitializeData(EnemyDataSO dataSO)
        {
            data = dataSO;
            CurrentHealth = MaxHealth;

            Transform oldPlaceholder = transform.Find("PlaceholderModel");
            if (oldPlaceholder != null)
            {
                DestroyImmediate(oldPlaceholder.gameObject);
                BuildPlaceholderVisual();
                CacheRenderers();
            }

            OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
        }

        protected virtual void OnEnable()
        {
            if (IsAlive && !ActiveEnemies.Contains(this))
            {
                ActiveEnemies.Add(this);
            }
        }

        protected virtual void OnDisable()
        {
            ActiveEnemies.Remove(this);
            ReleaseSquadTokens();
        }

        protected virtual void Start()
        {
            SnapToGroundIfOverlapping();
            ResolvePlayerTarget();
            _lastProgressPos = transform.position;
            _wallFollowSign = UnityEngine.Random.value < 0.5f ? 1 : -1;
            OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);
        }

        protected virtual void Update()
        {
            UpdateHitFlash();

            if (!IsAlive) return;

            if (PlayerTarget == null)
            {
                ResolvePlayerTarget();
                if (PlayerTarget == null) return;
            }

            UpdatePlayerSensing();

            _movedHorizontallyThisFrame = false;
            UpdateKnockback();

            if (IsStunned)
            {
                PauseNavAgent(true);
                ApplyIdleGravity();
                return;
            }

            TickAI(Time.deltaTime);
            ApplyIdleGravity();
        }

        protected abstract void TickAI(float dt);

        public virtual void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitDirection)
        {
            if (!IsAlive || amount <= 0f) return;

            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            TriggerHitFlash();
            OnHealthChanged?.Invoke(CurrentHealth, MaxHealth);

            if (PlayerTarget != null)
            {
                LastKnownPlayerPosition = PlayerTarget.position;
                HasPlayerMemory = true;
                TryBroadcastAlert(PlayerTarget.position);
            }

            if (debugLogs)
            {
                Debug.Log($"[{name}] Took {amount:0.#} dmg | HP: {CurrentHealth:0.#}/{MaxHealth:0.#}", this);
            }

            if (CurrentHealth <= 0f)
            {
                Die(hitDirection);
            }
        }

        public virtual void ApplyKick(Vector3 direction, float force, float stunDuration)
        {
            if (!IsAlive) return;

            float resistance = data != null ? data.KnockbackResistance : 0f;
            float effectiveForce = force * (1f - resistance);
            float effectiveStun = stunDuration * (1f - resistance * 0.6f);

            if (direction.sqrMagnitude > 0.001f)
            {
                _knockbackVelocity += direction.normalized * effectiveForce;
            }

            if (effectiveStun > 0f)
            {
                _stunEndTime = Mathf.Max(_stunEndTime, Time.time + effectiveStun);
                ReleaseSquadTokens();
                OnStunned(effectiveStun);
            }
        }

        protected virtual void OnStunned(float duration) { }

        protected void MoveToward(Vector3 worldDestination, float speedMultiplier = 1f)
        {
            float baseSpeed = (data != null ? data.MoveSpeed : 4.5f) * speedMultiplier;

            if (NavAgent != null && NavAgent.enabled && NavAgent.isOnNavMesh)
            {
                NavAgent.isStopped = false;
                NavAgent.speed = baseSpeed;
                NavAgent.SetDestination(worldDestination);
                return;
            }

            Vector3 toDest = worldDestination - transform.position;
            toDest.y = 0f;
            if (toDest.sqrMagnitude < 0.01f) return;

            Vector3 desiredDir = toDest.normalized;
            Vector3 smartDir = ComputeSmartSteerDirection(desiredDir);
            _lastSteerDir = smartDir;

            Vector3 step = smartDir * (baseSpeed * Time.deltaTime);
            ApplyTranslation(step);
            FaceDirection(smartDir);

            // Detect corner/pocket wedging and trigger an escape-out-of-pocket direction
            _stuckCheckTimer += Time.deltaTime;
            if (_stuckCheckTimer >= 0.45f)
            {
                float movedSqr = (new Vector3(transform.position.x, 0f, transform.position.z) -
                                  new Vector3(_lastProgressPos.x, 0f, _lastProgressPos.z)).sqrMagnitude;
                if (movedSqr < 0.06f)
                {
                    _wallFollowSign = -_wallFollowSign;
                    _wallFollowCommitUntil = Time.time + 1.0f;
                    _escapeDirection = FindMostOpenEscapeDirection(desiredDir);
                    _escapeModeUntil = Time.time + 1.15f;
                }
                _lastProgressPos = transform.position;
                _stuckCheckTimer = 0f;
            }
        }

        protected void StopMoving()
        {
            PauseNavAgent(true);
        }

        protected void FacePlayer()
        {
            if (PlayerTarget == null) return;
            Vector3 toPlayer = PlayerTarget.position - transform.position;
            toPlayer.y = 0f;
            FaceDirection(toPlayer);
        }

        protected void FaceDirection(Vector3 flatDirection)
        {
            flatDirection.y = 0f;
            if (flatDirection.sqrMagnitude < 0.001f) return;

            Quaternion targetRot = Quaternion.LookRotation(flatDirection.normalized);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
        }

        protected float FlatDistanceToPlayer()
        {
            if (PlayerTarget == null) return float.MaxValue;
            Vector3 diff = PlayerTarget.position - transform.position;
            diff.y = 0f;
            return diff.magnitude;
        }

        protected Vector3 DirectionToPlayerAimPoint()
        {
            if (PlayerTarget == null) return transform.forward;
            Vector3 aimPoint = PlayerTarget.position + Vector3.up * 1.1f;
            Vector3 origin = transform.position + Vector3.up * 1.2f;
            return (aimPoint - origin).normalized;
        }

        protected bool TryDealMeleeDamageToPlayer(float damage, float knockbackForce = 0f)
        {
            if (PlayerTarget == null) return false;

            // Check Shortsword Parry first
            if (PlayerTarget.TryGetComponent(out WeaponController wc) &&
                wc.ActiveWeaponBehaviour is ShortswordWeapon shortsword &&
                shortsword.TryParry(gameObject))
            {
                return false;
            }

            if (PlayerTarget.TryGetComponent(out IDamageable playerDmg) && playerDmg.IsAlive)
            {
                Vector3 hitDir = (PlayerTarget.position - transform.position).normalized;
                playerDmg.TakeDamage(damage, PlayerTarget.position + Vector3.up, hitDir);

                if (knockbackForce > 0f && PlayerTarget.TryGetComponent(out PlayerMovement pm))
                {
                    pm.AddKnockback(hitDir * knockbackForce);
                }

                return true;
            }

            return false;
        }

        public virtual void ReceiveSquadAlert(EnemyBase sender, Vector3 threatPosition)
        {
            if (!IsAlive) return;
            LastKnownPlayerPosition = threatPosition;
            HasPlayerMemory = true;
            AlertBoostUntil = Time.time + 2.5f;
        }

        protected Vector3 GetEffectiveTargetPosition()
        {
            if (PlayerTarget == null) return transform.position;
            if (HasLineOfSightToPlayer() || !HasPlayerMemory)
            {
                LastKnownPlayerPosition = PlayerTarget.position;
                HasPlayerMemory = true;
                return PlayerTarget.position;
            }
            return LastKnownPlayerPosition;
        }

        protected bool HasLineOfSightToPlayer()
        {
            if (PlayerTarget == null) return false;
            Vector3 origin = transform.position + Vector3.up * 1.35f;
            Vector3 target = PlayerTarget.position + Vector3.up * 1.1f;
            Vector3 toTarget = target - origin;
            float dist = toTarget.magnitude;
            if (dist < 0.1f) return true;

            RaycastHit[] hits = Physics.RaycastAll(origin, toTarget / dist, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitRoot = hits[i].collider.transform.root;
                if (hitRoot == transform.root || hitRoot == PlayerTarget.root) continue;
                if (hits[i].collider.GetComponentInParent<EnemyBase>() != null) continue;
                return false;
            }
            return true;
        }

        protected bool HasClearShotToPlayer(out bool blockedByAlly)
        {
            blockedByAlly = false;
            if (PlayerTarget == null) return false;

            Vector3 origin = transform.position + Vector3.up * 1.4f;
            Vector3 target = PlayerTarget.position + Vector3.up * 1.1f;
            Vector3 toTarget = target - origin;
            float dist = toTarget.magnitude;
            if (dist < 0.1f) return true;

            RaycastHit[] hits = Physics.SphereCastAll(origin, 0.18f, toTarget / dist, dist, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitRoot = hits[i].collider.transform.root;
                if (hitRoot == transform.root || hitRoot == PlayerTarget.root) continue;

                EnemyBase ally = hits[i].collider.GetComponentInParent<EnemyBase>();
                if (ally != null && ally.IsAlive)
                {
                    blockedByAlly = true;
                    return false;
                }
                if (ally == null)
                {
                    return false;
                }
            }
            return true;
        }

        protected bool TryEscapeDangerZone(float speedMultiplier = 1.15f)
        {
            if (EnemySquadCoordinator.Instance.IsInDangerZone(this, out Vector3 escapeDir))
            {
                MoveToward(transform.position + escapeDir * 3.5f, speedMultiplier);
                return true;
            }
            return false;
        }

        protected void ReleaseSquadTokens()
        {
            if (!EnemySquadCoordinator.HasInstance) return;
            EnemySquadCoordinator.Instance.ReleaseMeleeToken(this);
            EnemySquadCoordinator.Instance.ReleaseRangedToken(this);
        }

        private void UpdatePlayerSensing()
        {
            if (PlayerTarget == null) return;
            if (HasLineOfSightToPlayer())
            {
                LastKnownPlayerPosition = PlayerTarget.position;
                HasPlayerMemory = true;
                if (FlatDistanceToPlayer() <= 16f)
                {
                    TryBroadcastAlert(PlayerTarget.position);
                }
            }
        }

        private void TryBroadcastAlert(Vector3 threatPos)
        {
            if (Time.time < _nextAlertBroadcastTime) return;
            _nextAlertBroadcastTime = Time.time + 2.0f;
            EnemySquadCoordinator.Instance.BroadcastAlert(this, threatPos);
        }

        private Vector3 ComputeSmartSteerDirection(Vector3 desiredDir)
        {
            if (Time.time < _escapeModeUntil && _escapeDirection.sqrMagnitude > 0.01f)
            {
                Vector3 originEsc = transform.position + Vector3.up * 0.85f;
                if (!IsDirectionBlocked(originEsc, _escapeDirection, 1.1f, out _))
                {
                    return _escapeDirection;
                }
                _escapeModeUntil = 0f;
            }

            Vector3 squadAvoidance = EnemySquadCoordinator.Instance.GetSeparationAndDangerVector(this);
            Vector3 combinedDesired = (desiredDir + squadAvoidance * 0.65f);
            combinedDesired.y = 0f;
            if (combinedDesired.sqrMagnitude > 0.001f)
            {
                combinedDesired.Normalize();
            }
            else
            {
                combinedDesired = desiredDir;
            }

            Vector3 origin = transform.position + Vector3.up * 0.85f;
            bool centerBlocked = IsDirectionBlocked(origin, combinedDesired, obstacleLookAhead, out _);

            if (!centerBlocked)
            {
                if (Time.time > _wallFollowCommitUntil)
                {
                    _wallFollowCommitUntil = 0f;
                }
                return combinedDesired;
            }

            // Pick and commit to a side when hitting a wall so the enemy walks smoothly around corners
            if (Time.time >= _wallFollowCommitUntil)
            {
                float rightClear = MeasureClearance(origin, Quaternion.Euler(0f, 65f, 0f) * combinedDesired);
                float leftClear = MeasureClearance(origin, Quaternion.Euler(0f, -65f, 0f) * combinedDesired);
                if (Mathf.Abs(rightClear - leftClear) > 0.25f)
                {
                    _wallFollowSign = rightClear > leftClear ? 1 : -1;
                }
                _wallFollowCommitUntil = Time.time + 0.95f;
            }

            Vector3 bestDir = combinedDesired;
            float bestScore = float.NegativeInfinity;

            for (int i = 0; i < SteeringAngles.Length; i++)
            {
                float angle = SteeringAngles[i];
                Vector3 candidate = Quaternion.Euler(0f, angle, 0f) * combinedDesired;
                candidate.y = 0f;
                candidate.Normalize();

                float alignment = Vector3.Dot(candidate, combinedDesired);
                float clearance = MeasureClearance(origin, candidate);
                float blockedPenalty = clearance < obstacleLookAhead
                    ? (1f - clearance / obstacleLookAhead) * 4.0f
                    : 0f;

                float sideBias = 0f;
                if (Mathf.Abs(angle) > 5f && Mathf.Sign(angle) == _wallFollowSign)
                {
                    sideBias = 0.45f;
                }

                float score = alignment + sideBias - blockedPenalty;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestDir = candidate;
                }
            }

            return bestDir.sqrMagnitude > 0.001f ? bestDir : combinedDesired;
        }

        private Vector3 FindMostOpenEscapeDirection(Vector3 desiredDir)
        {
            Vector3 origin = transform.position + Vector3.up * 0.85f;
            Vector3 bestDir = -desiredDir;
            float bestScore = float.NegativeInfinity;

            for (int i = 0; i < SteeringAngles.Length; i++)
            {
                float angle = SteeringAngles[i];
                if (Mathf.Abs(angle) < 75f) continue;

                Vector3 candidate = Quaternion.Euler(0f, angle, 0f) * desiredDir;
                candidate.y = 0f;
                candidate.Normalize();

                float clearance = MeasureClearance(origin, candidate);
                float sideBias = Mathf.Sign(angle) == _wallFollowSign ? 0.3f : 0f;
                float score = clearance + sideBias;
                if (score > bestScore)
                {
                    bestScore = score;
                    bestDir = candidate;
                }
            }

            return bestDir;
        }

        private bool IsDirectionBlocked(Vector3 origin, Vector3 dir, float distance, out float hitDistance)
        {
            hitDistance = distance;
            RaycastHit[] hits = Physics.SphereCastAll(origin, obstacleProbeRadius, dir, distance, ~0, QueryTriggerInteraction.Ignore);
            bool blocked = false;
            for (int i = 0; i < hits.Length; i++)
            {
                Transform hitRoot = hits[i].collider.transform.root;
                if (hitRoot == transform.root) continue;
                if (PlayerTarget != null && hitRoot == PlayerTarget.root) continue;
                if (hits[i].collider.GetComponentInParent<EnemyBase>() != null) continue;

                if (hits[i].distance < hitDistance)
                {
                    hitDistance = hits[i].distance;
                    blocked = true;
                }
            }
            return blocked;
        }

        private float MeasureClearance(Vector3 origin, Vector3 dir)
        {
            IsDirectionBlocked(origin, dir, obstacleLookAhead, out float hitDist);
            return hitDist;
        }

        protected virtual void OnDrawGizmosSelected()
        {
            if (!showAIDebugGizmos) return;

            if (_lastSteerDir.sqrMagnitude > 0.01f)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawRay(transform.position + Vector3.up * 0.9f, _lastSteerDir * obstacleLookAhead);
            }

            if (Application.isPlaying)
            {
                if (EnemySquadCoordinator.Instance.HasMeleeToken(this))
                {
                    Gizmos.color = Color.red;
                    Gizmos.DrawWireSphere(transform.position + Vector3.up * 2.2f, 0.25f);
                }
                else if (EnemySquadCoordinator.Instance.HasRangedToken(this))
                {
                    Gizmos.color = Color.magenta;
                    Gizmos.DrawWireSphere(transform.position + Vector3.up * 2.2f, 0.25f);
                }
            }
        }

        protected virtual void Die(Vector3 hitDirection)
        {
            if (!IsAlive) return;
            IsAlive = false;
            ActiveEnemies.Remove(this);
            ReleaseSquadTokens();

            PauseNavAgent(true);
            if (NavAgent != null) NavAgent.enabled = false;
            if (CharController != null) CharController.enabled = false;

            foreach (Collider col in GetComponentsInChildren<Collider>())
            {
                col.enabled = false;
            }

            GrantKillRewardsToPlayer();

            // Leave persistent corpse on the arena floor until stage/shop transition (DEC-009)
            Vector3 fallDir = hitDirection.sqrMagnitude > 0.01f ? hitDirection.normalized : -transform.forward;
            fallDir.y = 0f;
            if (fallDir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(fallDir) * Quaternion.Euler(85f, 0f, 0f);
            }
            else
            {
                transform.Rotate(85f, 0f, 0f);
            }
            transform.position += Vector3.up * 0.15f;

            if (!ActiveCorpses.Contains(gameObject))
            {
                ActiveCorpses.Add(gameObject);
            }

            OnDied?.Invoke(this);
            OnAnyEnemyKilled?.Invoke(this);

            if (debugLogs)
            {
                Debug.Log($"[{name}] Died (corpse persisted).", this);
            }
        }

        private void GrantKillRewardsToPlayer()
        {
            if (PlayerTarget == null)
            {
                ResolvePlayerTarget();
                if (PlayerTarget == null) return;
            }

            // Grant Gold directly to player
            int baseGold = data != null ? data.GoldReward : 10;
            int goldReward = Mathf.RoundToInt(baseGold * _goldMultiplier);
            if (goldReward > 0)
            {
                if (!PlayerTarget.TryGetComponent(out PlayerWallet wallet))
                {
                    wallet = PlayerTarget.gameObject.AddComponent<PlayerWallet>();
                }
                wallet.AddGold(goldReward);
            }

            // Grant Arrows directly to player's inventory (no ground drop)
            if (data != null && data.ArrowDropChance > 0f && data.MaxArrowDrop > 0 &&
                UnityEngine.Random.value <= data.ArrowDropChance)
            {
                int count = UnityEngine.Random.Range(data.MinArrowDrop, data.MaxArrowDrop + 1);
                if (count > 0 && PlayerTarget.TryGetComponent(out WeaponInventory inventory))
                {
                    inventory.AddArrows(count);
                    if (debugLogs)
                    {
                        Debug.Log($"[{name}] Granted +{count} Arrows directly to {PlayerTarget.name}.", this);
                    }
                }
            }
        }

        private void UpdateKnockback()
        {
            if (_knockbackVelocity.sqrMagnitude < 0.001f)
            {
                _knockbackVelocity = Vector3.zero;
                return;
            }

            ApplyTranslation(_knockbackVelocity * Time.deltaTime);
            _knockbackVelocity = Vector3.MoveTowards(_knockbackVelocity, Vector3.zero, knockbackDamping * Time.deltaTime);
        }

        private void ApplyTranslation(Vector3 delta)
        {
            if (CharController != null && CharController.enabled)
            {
                UpdateVerticalVelocity();
                _movedHorizontallyThisFrame = true;
                CharController.Move(delta + Vector3.up * (_verticalVelocity * Time.deltaTime));
            }
            else if (NavAgent != null && NavAgent.enabled && NavAgent.isOnNavMesh)
            {
                NavAgent.Move(delta);
            }
            else
            {
                transform.position += delta;
            }
        }

        private void ApplyIdleGravity()
        {
            if (_movedHorizontallyThisFrame || CharController == null || !CharController.enabled)
            {
                return;
            }

            UpdateVerticalVelocity();
            CharController.Move(Vector3.up * (_verticalVelocity * Time.deltaTime));
        }

        private void UpdateVerticalVelocity()
        {
            if (CharController.isGrounded && _verticalVelocity < 0f)
            {
                _verticalVelocity = -2f;
            }
            else
            {
                _verticalVelocity -= 25f * Time.deltaTime;
            }
        }

        private void SnapToGroundIfOverlapping()
        {
            if (CharController == null || !CharController.enabled) return;

            Vector3 probeOrigin = transform.position + Vector3.up * 2.2f;
            if (Physics.Raycast(probeOrigin, Vector3.down, out RaycastHit hit, 4f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (hit.collider.transform.root != transform.root && hit.point.y > transform.position.y)
                {
                    CharController.enabled = false;
                    transform.position = new Vector3(transform.position.x, hit.point.y + 0.05f, transform.position.z);
                    CharController.enabled = true;
                }
            }
        }

        private void PauseNavAgent(bool paused)
        {
            if (NavAgent != null && NavAgent.enabled && NavAgent.isOnNavMesh)
            {
                NavAgent.isStopped = paused;
            }
        }

        private void ResolvePlayerTarget()
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                PlayerTarget = player.transform;
            }
        }

        private void CacheRenderers()
        {
            _renderers = GetComponentsInChildren<Renderer>(true);
            _originalColors = new Color[_renderers.Length];
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i].material != null && _renderers[i].material.HasProperty("_Color"))
                {
                    _originalColors[i] = _renderers[i].material.color;
                }
                else
                {
                    _originalColors[i] = Color.white;
                }
            }
        }

        private void TriggerHitFlash()
        {
            _hitFlashUntil = Time.time + hitFlashDuration;
            _isFlashing = true;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null && _renderers[i].material.HasProperty("_Color"))
                {
                    _renderers[i].material.color = Color.white;
                }
            }
        }

        private void UpdateHitFlash()
        {
            if (!_isFlashing || Time.time < _hitFlashUntil) return;

            _isFlashing = false;
            for (int i = 0; i < _renderers.Length; i++)
            {
                if (_renderers[i] != null && _renderers[i].material.HasProperty("_Color"))
                {
                    _renderers[i].material.color = _originalColors[i];
                }
            }
        }

        private void BuildPlaceholderVisual()
        {
            Color color = data != null ? data.PlaceholderColor : new Color(0.75f, 0.2f, 0.2f);
            Vector3 scale = data != null ? data.PlaceholderScale : Vector3.one;

            GameObject root = new GameObject("PlaceholderModel");
            root.transform.SetParent(transform, false);
            root.transform.localScale = scale;

            GameObject body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            body.name = "Body";
            body.transform.SetParent(root.transform, false);
            body.transform.localPosition = new Vector3(0f, 1f, 0f);
            if (body.TryGetComponent(out Collider bodyCol)) Destroy(bodyCol);
            if (body.TryGetComponent(out Renderer bodyRend)) bodyRend.material.color = color;

            GameObject visor = GameObject.CreatePrimitive(PrimitiveType.Cube);
            visor.name = "Visor";
            visor.transform.SetParent(root.transform, false);
            visor.transform.localPosition = new Vector3(0f, 1.55f, 0.35f);
            visor.transform.localScale = new Vector3(0.45f, 0.16f, 0.2f);
            if (visor.TryGetComponent(out Collider visorCol)) Destroy(visorCol);
            if (visor.TryGetComponent(out Renderer visorRend)) visorRend.material.color = Color.black;
        }
    }
}
