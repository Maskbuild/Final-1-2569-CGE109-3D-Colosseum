using Colosseum.Core;
using Colosseum.Player;
using UnityEngine;

namespace Colosseum.Enemies
{
    /// <summary>
    /// Fast suicide rusher: sprints toward the player, primes a short fuse near the target,
    /// and detonates for AoE damage + knockback. Kicking it knocks it away and buys time.
    /// </summary>
    public class SuicideBomberEnemy : EnemyBase
    {
        [Header("Explosion Tuning")]
        [SerializeField] private float explosionRadius = 3.8f;
        [SerializeField] private float explosionKnockback = 10f;
        [SerializeField] private float pulseSpeed = 18f;

        private bool _isPrimed;
        private float _detonateTime;
        private Vector3 _baseScale;

        protected override void Awake()
        {
            base.Awake();
            _baseScale = transform.localScale;
        }

        public override void ConfigureAsMiniBoss(
            float healthMultiplier = 0.5f,
            float damageMultiplier = 0.75f,
            float scaleMultiplier = 0.8f,
            float goldMultiplier = 0.5f)
        {
            base.ConfigureAsMiniBoss(healthMultiplier, damageMultiplier, scaleMultiplier, goldMultiplier);
            _baseScale = transform.localScale;
        }

        protected override void OnStunned(float duration)
        {
            // Kicking a bomber resets its scale pulse slightly if knocked out of range,
            // though if already primed it still counts down unless killed.
            transform.localScale = _baseScale;
        }

        protected override void TickAI(float dt)
        {
            float dist = FlatDistanceToPlayer();
            float triggerDist = data != null ? data.AttackRange : 2.3f;

            if (!_isPrimed)
            {
                MoveToward(GetEffectiveTargetPosition());

                if (dist <= triggerDist)
                {
                    _isPrimed = true;
                    float fuse = data != null && data.AttackWindup > 0f ? data.AttackWindup : 0.65f;
                    _detonateTime = Time.time + fuse;
                    EnemySquadCoordinator.Instance.BroadcastDangerZone(this, transform.position, explosionRadius + 1.2f, fuse);
                }
                return;
            }

            // Primed: keep shuffling slowly + broadcast updated blast center + visible swell telegraph
            MoveToward(GetEffectiveTargetPosition(), 0.45f);
            float remainingFuse = Mathf.Max(0.1f, _detonateTime - Time.time);
            EnemySquadCoordinator.Instance.BroadcastDangerZone(this, transform.position, explosionRadius + 1.2f, remainingFuse);
            float pulse = 1f + Mathf.Abs(Mathf.Sin(Time.time * pulseSpeed)) * 0.22f;
            transform.localScale = _baseScale * pulse;

            if (Time.time >= _detonateTime)
            {
                Explode();
            }
        }

        private void Explode()
        {
            if (!IsAlive) return;

            transform.localScale = _baseScale;
            float dmg = GetAttackDamage(35f);

            Collider[] hits = Physics.OverlapSphere(transform.position + Vector3.up * 0.8f, explosionRadius, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < hits.Length; i++)
            {
                PlayerMovement pm = hits[i].GetComponentInParent<PlayerMovement>();
                if (pm != null)
                {
                    Vector3 pushDir = (pm.transform.position - transform.position).normalized;
                    pushDir.y = 0f;
                    if (pm.TryGetComponent(out IDamageable playerDmg) && playerDmg.IsAlive)
                    {
                        playerDmg.TakeDamage(dmg, pm.transform.position + Vector3.up, pushDir);
                    }
                    pm.AddKnockback(pushDir * explosionKnockback);
                    break;
                }
            }

            // Bomber self-destructs (leave charred corpse on floor)
            Die(Vector3.back);
        }

        protected override void OnDrawGizmosSelected()
        {
            base.OnDrawGizmosSelected();
            Gizmos.color = new Color(1f, 0.35f, 0f, 0.45f);
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.8f, explosionRadius);
        }
    }
}
