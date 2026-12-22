using UnityEngine;

namespace Colosseum.Enemies
{
    /// <summary>
    /// Aggressive close-quarters enemy: rushes the player, winds up briefly, and strikes.
    /// Interrupted if kicked/stunned or parried by Shortsword.
    /// </summary>
    public class MeleeEnemy : EnemyBase
    {
        [Header("Melee Tuning")]
        [SerializeField] private float attackKnockback = 2.5f;

        private static readonly int AttackHash = Animator.StringToHash("Attack");

        private Animator _animator;
        private bool _isWindingUp;
        private float _windupEndTime;
        private float _nextAttackTime;

        protected override void Awake()
        {
            base.Awake();
            _animator = GetComponentInChildren<Animator>();
        }

        protected override void OnStunned(float duration)
        {
            _isWindingUp = false;
            EnemySquadCoordinator.Instance.ReleaseMeleeToken(this);
        }

        protected override void TickAI(float dt)
        {
            float dist = FlatDistanceToPlayer();
            float stopDist = data != null ? data.StoppingDistance : 1.6f;
            float attackRange = data != null ? data.AttackRange : 2.1f;

            if (_isWindingUp)
            {
                StopMoving();
                FacePlayer();

                if (Time.time >= _windupEndTime)
                {
                    _isWindingUp = false;
                    float cooldown = data != null ? data.AttackCooldown : 1.2f;
                    _nextAttackTime = Time.time + cooldown;

                    if (dist <= attackRange + 0.35f)
                    {
                        TryDealMeleeDamageToPlayer(GetAttackDamage(15f), attackKnockback);
                    }

                    // Hand off pressure to a flanking ally after striking
                    EnemySquadCoordinator.Instance.ReleaseMeleeToken(this);
                }
                return;
            }

            // Scatter away if a Suicide Bomber is about to detonate nearby
            if (TryEscapeDangerZone(1.2f))
            {
                EnemySquadCoordinator.Instance.ReleaseMeleeToken(this);
                return;
            }

            bool hasToken = EnemySquadCoordinator.Instance.TryRequestMeleeToken(this);
            bool playerTooClose = dist <= attackRange + 0.5f;

            if (hasToken || playerTooClose)
            {
                if (dist > stopDist)
                {
                    MoveToward(GetEffectiveTargetPosition());
                }
                else
                {
                    StopMoving();
                    FacePlayer();
                }

                if (dist <= attackRange && Time.time >= _nextAttackTime)
                {
                    _isWindingUp = true;
                    float windup = data != null ? data.AttackWindup : 0.28f;
                    _windupEndTime = Time.time + windup;
                    StopMoving();

                    if (_animator == null) _animator = GetComponentInChildren<Animator>();
                    if (_animator != null) _animator.SetTrigger(AttackHash);
                }
            }
            else
            {
                // No attack token: orbit/flank around the player so enemies surround naturally
                Vector3 flankPos = EnemySquadCoordinator.Instance.GetFlankPosition(this, PlayerTarget);
                float distToFlank = Vector3.Distance(
                    new Vector3(transform.position.x, 0f, transform.position.z),
                    new Vector3(flankPos.x, 0f, flankPos.z));

                if (distToFlank > 0.75f)
                {
                    MoveToward(flankPos, 0.9f);
                }
                else
                {
                    StopMoving();
                    FacePlayer();
                }
            }
        }
    }
}
