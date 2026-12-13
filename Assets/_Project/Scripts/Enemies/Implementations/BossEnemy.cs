using System;
using UnityEngine;

namespace Colosseum.Enemies
{
    /// <summary>
    /// Colosseum Boss: high HP, knockback resistance, alternates between Melee Cleave and
    /// 3-bolt/javelin spread volley, and enters Enrage below 50% HP. Broadcasts Boss HP events for HUD.
    /// </summary>
    public class BossEnemy : EnemyBase
    {
        [Header("Boss Tuning")]
        [SerializeField] private EnemyProjectile projectilePrefab;
        [SerializeField] private float meleeReach = 3.1f;
        [SerializeField] private float meleeKnockback = 6f;
        [SerializeField] private float volleyCooldown = 4.2f;
        [SerializeField] private float volleyProjectileSpeed = 20f;
        [SerializeField] private float volleySpreadAngle = 14f;
        [SerializeField] private Color bossBoltColor = new Color(0.75f, 0.75f, 0.8f);

        public static event Action<BossEnemy, float, float> OnBossHealthUpdated;
        public static event Action<BossEnemy> OnBossDefeated;

        private bool _isWindingUp;
        private bool _pendingVolley;
        private float _windupEndTime;
        private float _nextMeleeTime;
        private float _nextVolleyTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetBossStatics()
        {
            OnBossHealthUpdated = null;
            OnBossDefeated = null;
        }

        protected override void Start()
        {
            base.Start();
            _nextVolleyTime = Time.time + 2.5f;
            if (!IsMiniBoss) OnBossHealthUpdated?.Invoke(this, CurrentHealth, MaxHealth);
        }

        public override void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitDirection)
        {
            base.TakeDamage(amount, hitPoint, hitDirection);
            if (!IsMiniBoss) OnBossHealthUpdated?.Invoke(this, CurrentHealth, MaxHealth);
        }

        protected override void Die(Vector3 hitDirection)
        {
            base.Die(hitDirection);
            if (!IsMiniBoss) OnBossDefeated?.Invoke(this);
        }

        protected override void OnStunned(float duration)
        {
            _isWindingUp = false;
        }

        protected override void TickAI(float dt)
        {
            bool enraged = CurrentHealth <= MaxHealth * 0.5f;
            float speedMult = enraged ? 1.25f : 1f;
            float cdMult = enraged ? 0.72f : 1f;

            float dist = FlatDistanceToPlayer();
            float stopDist = data != null ? data.StoppingDistance : 2.3f;

            if (_isWindingUp)
            {
                StopMoving();
                FacePlayer();

                if (Time.time >= _windupEndTime)
                {
                    _isWindingUp = false;
                    if (_pendingVolley)
                    {
                        _nextVolleyTime = Time.time + volleyCooldown * cdMult;
                        FireVolley(enraged ? 5 : 3);
                    }
                    else
                    {
                        float meleeCd = (data != null ? data.AttackCooldown : 1.5f) * cdMult;
                        _nextMeleeTime = Time.time + meleeCd;
                        if (dist <= meleeReach + 0.5f)
                        {
                            TryDealMeleeDamageToPlayer(GetAttackDamage(24f), meleeKnockback);
                        }
                    }
                }
                return;
            }

            if (dist > stopDist)
            {
                MoveToward(GetEffectiveTargetPosition(), speedMult);
            }
            else
            {
                StopMoving();
                FacePlayer();
            }

            float windup = (data != null ? data.AttackWindup : 0.42f) * cdMult;

            if (dist <= meleeReach && Time.time >= _nextMeleeTime)
            {
                _isWindingUp = true;
                _pendingVolley = false;
                _windupEndTime = Time.time + windup;
                StopMoving();
            }
            else if (dist > meleeReach && Time.time >= _nextVolleyTime && HasLineOfSightToPlayer())
            {
                _isWindingUp = true;
                _pendingVolley = true;
                _windupEndTime = Time.time + windup;
                StopMoving();
            }
        }

        private void FireVolley(int count)
        {
            Vector3 centerDir = DirectionToPlayerAimPoint();
            float dmg = (data != null ? data.AttackDamage : 24f) * 0.65f;
            int half = count / 2;

            for (int i = 0; i < count; i++)
            {
                float angle = (i - half) * volleySpreadAngle;
                Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * centerDir;
                Vector3 spawnPos = transform.position + Vector3.up * 1.6f + dir * 0.8f;

                EnemyProjectile proj;
                if (projectilePrefab != null)
                {
                    proj = Instantiate(projectilePrefab, spawnPos, Quaternion.identity);
                }
                else
                {
                    GameObject bolt = new GameObject("BossHeavyBolt");
                    bolt.transform.position = spawnPos;

                    GameObject shaft = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                    shaft.transform.SetParent(bolt.transform, false);
                    shaft.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    shaft.transform.localScale = new Vector3(0.09f, 0.65f, 0.09f);
                    if (shaft.TryGetComponent(out Collider col)) Destroy(col);
                    if (shaft.TryGetComponent(out Renderer rend)) rend.material.color = bossBoltColor;

                    proj = bolt.AddComponent<EnemyProjectile>();
                }

                proj.Launch(dir, volleyProjectileSpeed, dmg, gameObject);
            }
        }
    }
}
