using UnityEngine;

namespace Colosseum.Weapons
{
    /// <summary>
    /// Bare-hand unarmed punch used when no weapons are owned.
    /// </summary>
    public class UnarmedWeapon : WeaponBase
    {
        [Header("Unarmed Punch")]
        [SerializeField] private float punchDamage = 12f;
        [SerializeField] private float punchCooldown = 0.28f;
        [SerializeField] private float punchRange = 2.2f;

        protected override WeaponSwingStyle SwingStyle => WeaponSwingStyle.RapidStab;

        public override void OnPrimaryPressed()
        {
            if (!CanPrimaryAttack()) return;

            NextAttackTime = Time.time + punchCooldown;
            PlaySwingVisual(0.16f);

            int hits = PerformMeleeAttack(
                cleaveMultiple: false,
                damageMultiplier: 1f,
                overrideDamage: punchDamage,
                overrideRange: punchRange);

            if (hits > 0)
            {
                Debug.Log("[Unarmed] Punch hit!", this);
            }
        }
    }
}
