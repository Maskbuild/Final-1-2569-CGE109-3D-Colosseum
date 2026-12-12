using UnityEngine;

namespace Colosseum.Weapons
{
    /// <summary>
    /// Dagger: rapid attack speed with lower single-hit damage (high Lifesteal frequency).
    /// </summary>
    public class DaggerWeapon : WeaponBase
    {
        protected override WeaponSwingStyle SwingStyle => WeaponSwingStyle.RapidStab;

        public override void OnPrimaryPressed()
        {
            if (!CanPrimaryAttack()) return;

            StartPrimaryCooldown();
            int hits = PerformMeleeAttack(cleaveMultiple: false);
            if (hits > 0)
            {
                Debug.Log("[Dagger] Quick slash hit!", this);
            }
        }
    }
}
