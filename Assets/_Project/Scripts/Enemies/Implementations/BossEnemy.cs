using System;
using UnityEngine;

namespace Colosseum.Enemies
{
    /// <summary>
    /// Colosseum Boss: high HP, knockback resistance, heavy melee strikes,
    /// and Enrage below 50% HP. Broadcasts Boss HP events for HUD and triggers Animator "Attack".
    /// </summary>
    public class BossEnemy : EnemyBase
    {
        [Header("Boss Tuning")]
        [SerializeField] private float meleeReach = 3.1f;
        [SerializeField] private float meleeKnockback = 6f;

        public static event Action<BossEnemy, float, float> OnBossHealthUpdated;
        public static event Action<BossEnemy> OnBossDefeated;

        private static readonly int AttackHash = Animator.StringToHash("Attack");

        private Animator _animator;
        private bool _isWindingUp;
        private float _windupEndTime;
        private float _nextMeleeTime;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetBossStatics()
        {
            OnBossHealthUpdated = null;
            OnBossDefeated = null;
        }

        protected override void Awake()
        {
            base.Awake();
            _animator = GetComponentInChildren<Animator>();
        }

        protected override void Start()
        {
            base.Start();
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
                    float meleeCd = (data != null ? data.AttackCooldown : 1.5f) * cdMult;
                    _nextMeleeTime = Time.time + meleeCd;

                    if (dist <= meleeReach + 0.5f)
                    {
                        TryDealMeleeDamageToPlayer(GetAttackDamage(24f), meleeKnockback);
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
                _windupEndTime = Time.time + windup;
                StopMoving();

                if (_animator == null) _animator = GetComponentInChildren<Animator>();
                if (_animator != null) _animator.SetTrigger(AttackHash);
            }
        }
    }
}
