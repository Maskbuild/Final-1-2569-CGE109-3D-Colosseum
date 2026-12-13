using System.Collections.Generic;
using UnityEngine;

namespace Colosseum.Enemies
{
    /// <summary>
    /// Coordinates enemy squads so they fight naturally instead of dogpiling the player:
    /// - Attack Token system limits simultaneous melee rushers and archer volleys.
    /// - Flanking slot assignment spreads waiting melee enemies around the player.
    /// - Inter-AI communication: threat alerts, ally stagger/death handoffs, and bomber danger zones.
    /// - Soft separation steering prevents enemies from stacking into one blob.
    /// Auto-creates a singleton instance if none is placed in the scene.
    /// </summary>
    public class EnemySquadCoordinator : MonoBehaviour
    {
        private struct DangerZone
        {
            public EnemyBase Source;
            public Vector3 Center;
            public float Radius;
            public float ExpireTime;
        }

        [Header("Squad Limits (Fairness Tuning)")]
        [SerializeField] private int maxSimultaneousMeleeAttackers = 2;
        [SerializeField] private int maxSimultaneousRangedAttackers = 2;
        [SerializeField] private float tokenTimeoutSeconds = 5.5f;

        [Header("Flanking Ring")]
        [SerializeField] private float flankMinRadius = 3.8f;
        [SerializeField] private float flankMaxRadius = 5.6f;
        [SerializeField] private float flankOrbitSpeed = 0.55f;

        [Header("Separation & Communication")]
        [SerializeField] private float separationRadius = 1.65f;
        [SerializeField] private float separationWeight = 1.4f;
        [SerializeField] private float alertBroadcastRadius = 18f;
        [SerializeField] private bool debugLogs = false;

        private static EnemySquadCoordinator _instance;
        public static bool HasInstance => _instance != null;
        public static EnemySquadCoordinator Instance
        {
            get
            {
                if (_instance == null)
                {
                    GameObject go = new GameObject("EnemySquadCoordinator");
                    _instance = go.AddComponent<EnemySquadCoordinator>();
                }
                return _instance;
            }
        }

        private readonly Dictionary<EnemyBase, float> _meleeTokens = new();
        private readonly Dictionary<EnemyBase, float> _rangedTokens = new();
        private readonly List<DangerZone> _dangerZones = new();
        private readonly List<EnemyBase> _cleanupBuffer = new();
        private readonly List<EnemyBase> _flankersBuffer = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            _instance = null;
        }

        private void Awake()
        {
            if (_instance != null && _instance != this)
            {
                Destroy(gameObject);
                return;
            }
            _instance = this;
        }

        private void Update()
        {
            PruneExpiredTokens(_meleeTokens);
            PruneExpiredTokens(_rangedTokens);
            PruneExpiredDangerZones();
        }

        public bool HasMeleeToken(EnemyBase enemy)
        {
            return enemy != null && _meleeTokens.ContainsKey(enemy);
        }

        public bool TryRequestMeleeToken(EnemyBase enemy)
        {
            if (enemy == null || !enemy.IsAlive) return false;

            PruneExpiredTokens(_meleeTokens);

            if (_meleeTokens.ContainsKey(enemy))
            {
                _meleeTokens[enemy] = Time.time + tokenTimeoutSeconds;
                return true;
            }

            if (_meleeTokens.Count < Mathf.Max(1, maxSimultaneousMeleeAttackers))
            {
                _meleeTokens[enemy] = Time.time + tokenTimeoutSeconds;
                if (debugLogs) Debug.Log($"[Squad] Granted MELEE token to {enemy.name} ({_meleeTokens.Count}/{maxSimultaneousMeleeAttackers})");
                return true;
            }

            return false;
        }

        public void ReleaseMeleeToken(EnemyBase enemy)
        {
            if (enemy != null && _meleeTokens.Remove(enemy) && debugLogs)
            {
                Debug.Log($"[Squad] Released MELEE token from {enemy.name}");
            }
        }

        public bool HasRangedToken(EnemyBase enemy)
        {
            return enemy != null && _rangedTokens.ContainsKey(enemy);
        }

        public bool TryRequestRangedToken(EnemyBase enemy)
        {
            if (enemy == null || !enemy.IsAlive) return false;

            PruneExpiredTokens(_rangedTokens);

            if (_rangedTokens.ContainsKey(enemy))
            {
                _rangedTokens[enemy] = Time.time + tokenTimeoutSeconds;
                return true;
            }

            if (_rangedTokens.Count < Mathf.Max(1, maxSimultaneousRangedAttackers))
            {
                _rangedTokens[enemy] = Time.time + tokenTimeoutSeconds;
                if (debugLogs) Debug.Log($"[Squad] Granted RANGED token to {enemy.name} ({_rangedTokens.Count}/{maxSimultaneousRangedAttackers})");
                return true;
            }

            return false;
        }

        public void ReleaseRangedToken(EnemyBase enemy)
        {
            if (enemy != null && _rangedTokens.Remove(enemy) && debugLogs)
            {
                Debug.Log($"[Squad] Released RANGED token from {enemy.name}");
            }
        }

        /// <summary>
        /// Assigns a spread-out tactical holding position around the player for melee enemies
        /// waiting for an attack token, preventing clumping.
        /// </summary>
        public Vector3 GetFlankPosition(EnemyBase enemy, Transform player)
        {
            if (enemy == null || player == null) return enemy != null ? enemy.transform.position : Vector3.zero;

            _flankersBuffer.Clear();
            List<EnemyBase> all = EnemyBase.ActiveEnemies;
            for (int i = 0; i < all.Count; i++)
            {
                EnemyBase e = all[i];
                if (e != null && e.IsAlive && e is MeleeEnemy && !_meleeTokens.ContainsKey(e))
                {
                    _flankersBuffer.Add(e);
                }
            }

            int index = _flankersBuffer.IndexOf(enemy);
            if (index < 0)
            {
                index = 0;
            }
            int count = Mathf.Max(1, _flankersBuffer.Count);

            // Spread flankers evenly across a semicircle/ring facing the player's general side
            Vector3 playerToEnemy = enemy.transform.position - player.position;
            playerToEnemy.y = 0f;
            float baseAngle = Mathf.Atan2(playerToEnemy.z, playerToEnemy.x);

            // Deterministic slot offset + gentle time-based orbit so flankers feel alive
            float slotStep = (Mathf.PI * 2f) / Mathf.Max(count, 3);
            float orbitSign = (index % 2 == 0) ? 1f : -1f;
            float orbitWobble = Mathf.Sin(Time.time * flankOrbitSpeed + index * 1.3f) * 0.45f * orbitSign;
            float targetAngle = baseAngle * 0.25f + index * slotStep + orbitWobble;

            float radius = Mathf.Lerp(flankMinRadius, flankMaxRadius, (index % 3) * 0.5f);
            Vector3 offset = new Vector3(Mathf.Cos(targetAngle), 0f, Mathf.Sin(targetAngle)) * radius;
            return player.position + offset;
        }

        /// <summary>
        /// Broadcasts a threat position to nearby allies so they wake up and coordinate.
        /// </summary>
        public void BroadcastAlert(EnemyBase sender, Vector3 threatPosition)
        {
            if (sender == null) return;

            List<EnemyBase> all = EnemyBase.ActiveEnemies;
            float sqrRange = alertBroadcastRadius * alertBroadcastRadius;

            for (int i = 0; i < all.Count; i++)
            {
                EnemyBase ally = all[i];
                if (ally == null || ally == sender || !ally.IsAlive) continue;

                Vector3 diff = ally.transform.position - sender.transform.position;
                diff.y = 0f;
                if (diff.sqrMagnitude <= sqrRange)
                {
                    ally.ReceiveSquadAlert(sender, threatPosition);
                }
            }
        }

        /// <summary>
        /// Registers a temporary danger zone (e.g. primed Suicide Bomber) so allies scatter away from it.
        /// </summary>
        public void BroadcastDangerZone(EnemyBase source, Vector3 center, float radius, float duration)
        {
            if (source == null) return;

            for (int i = 0; i < _dangerZones.Count; i++)
            {
                if (_dangerZones[i].Source == source)
                {
                    _dangerZones[i] = new DangerZone
                    {
                        Source = source,
                        Center = center,
                        Radius = radius,
                        ExpireTime = Time.time + duration
                    };
                    return;
                }
            }

            _dangerZones.Add(new DangerZone
            {
                Source = source,
                Center = center,
                Radius = radius,
                ExpireTime = Time.time + duration
            });

            if (debugLogs) Debug.Log($"[Squad] {source.name} broadcast DANGER ZONE (r={radius:0.0}m)");
        }

        public Vector3 GetSeparationAndDangerVector(EnemyBase enemy)
        {
            if (enemy == null) return Vector3.zero;

            Vector3 force = Vector3.zero;
            Vector3 pos = enemy.transform.position;

            // 1. Soft separation from other living enemies
            List<EnemyBase> all = EnemyBase.ActiveEnemies;
            float sepSqr = separationRadius * separationRadius;
            for (int i = 0; i < all.Count; i++)
            {
                EnemyBase other = all[i];
                if (other == null || other == enemy || !other.IsAlive) continue;

                Vector3 away = pos - other.transform.position;
                away.y = 0f;
                float sqr = away.sqrMagnitude;
                if (sqr > 0.0001f && sqr < sepSqr)
                {
                    float dist = Mathf.Sqrt(sqr);
                    float strength = 1f - (dist / separationRadius);
                    force += (away / dist) * (strength * separationWeight);
                }
            }

            // 2. Scatter away from primed Suicide Bombers (unless this enemy IS that bomber)
            for (int i = 0; i < _dangerZones.Count; i++)
            {
                DangerZone dz = _dangerZones[i];
                if (dz.Source == enemy || dz.Source == null || !dz.Source.IsAlive) continue;

                Vector3 away = pos - dz.Center;
                away.y = 0f;
                float dist = away.magnitude;
                if (dist < dz.Radius)
                {
                    Vector3 dir = dist > 0.01f ? away / dist : enemy.transform.right;
                    float urgency = 1f - (dist / Mathf.Max(0.1f, dz.Radius));
                    force += dir * (2.6f * urgency);
                }
            }

            return force;
        }

        public bool IsInDangerZone(EnemyBase enemy, out Vector3 escapeDirection)
        {
            escapeDirection = Vector3.zero;
            if (enemy == null) return false;

            for (int i = 0; i < _dangerZones.Count; i++)
            {
                DangerZone dz = _dangerZones[i];
                if (dz.Source == enemy || dz.Source == null || !dz.Source.IsAlive) continue;

                Vector3 away = enemy.transform.position - dz.Center;
                away.y = 0f;
                if (away.magnitude < dz.Radius)
                {
                    escapeDirection = away.sqrMagnitude > 0.001f ? away.normalized : enemy.transform.right;
                    return true;
                }
            }

            return false;
        }

        private void PruneExpiredTokens(Dictionary<EnemyBase, float> tokens)
        {
            _cleanupBuffer.Clear();
            foreach (KeyValuePair<EnemyBase, float> kvp in tokens)
            {
                if (kvp.Key == null || !kvp.Key.IsAlive || kvp.Key.IsStunned || Time.time >= kvp.Value)
                {
                    _cleanupBuffer.Add(kvp.Key);
                }
            }

            for (int i = 0; i < _cleanupBuffer.Count; i++)
            {
                tokens.Remove(_cleanupBuffer[i]);
            }
        }

        private void PruneExpiredDangerZones()
        {
            for (int i = _dangerZones.Count - 1; i >= 0; i--)
            {
                DangerZone dz = _dangerZones[i];
                if (dz.Source == null || !dz.Source.IsAlive || Time.time >= dz.ExpireTime)
                {
                    _dangerZones.RemoveAt(i);
                }
            }
        }
    }
}
