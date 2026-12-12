using UnityEngine;

namespace Colosseum.Weapons
{
    /// <summary>
    /// Longsword: wide sweeping cleave that hits multiple enemies in front of the player.
    /// </summary>
    public class LongswordWeapon : WeaponBase
    {
        protected override WeaponSwingStyle SwingStyle => WeaponSwingStyle.DiagonalCleave;

        public override void OnPrimaryPressed()
        {
            if (!CanPrimaryAttack()) return;

            StartPrimaryCooldown();
            int hits = PerformMeleeAttack(cleaveMultiple: true);
            if (hits > 0)
            {
                Debug.Log($"[Longsword] Cleaved {hits} target(s)!", this);
            }
        }
    }
}
