using Colosseum.Core;
using UnityEngine;

namespace Colosseum.Weapons
{
    /// <summary>
    /// Shortsword: fast single-target strike + timed Parry window on Secondary input.
    /// </summary>
    public class ShortswordWeapon : WeaponBase
    {
        [Header("Parry")]
        [SerializeField] private float parryWindowDuration = 0.35f;
        [SerializeField] private float parryStunDuration = 1.2f;

        protected override WeaponSwingStyle SwingStyle => WeaponSwingStyle.FastSlash;
        public bool IsParrying => Time.time <= _parryEndTime;
        public override float SecondaryCooldownNormalized
        {
            get
            {
                float cd = Data != null ? Data.SecondaryCooldown : 1.2f;
                return cd > 0f ? 1f - Mathf.Clamp01(Mathf.Max(0f, NextSecondaryTime - Time.time) / cd) : 1f;
            }
        }

        private float _parryEndTime;

        public override void OnPrimaryPressed()
        {
            if (!CanPrimaryAttack()) return;

            StartPrimaryCooldown();
            int hits = PerformMeleeAttack(cleaveMultiple: false);
            if (hits > 0)
            {
                Debug.Log("[Shortsword] Hit target!", this);
            }
        }

        public override void OnSecondaryPressed()
        {
            if (Time.time < NextSecondaryTime) return;

            float cd = Data != null ? Data.SecondaryCooldown : 1.2f;
            NextSecondaryTime = Time.time + cd;
            _parryEndTime = Time.time + parryWindowDuration;

            PlayParryVisual(parryWindowDuration);
            Debug.Log($"[Shortsword] Parry stance active ({parryWindowDuration:0.##}s)!", this);
        }

        /// <summary>
        /// Called by enemy attack logic when Player is holding a Shortsword; returns true if parried.
        /// </summary>
        public bool TryParry(GameObject attacker)
        {
            if (!IsParrying) return false;

            if (attacker != null && attacker.TryGetComponent(out IKickable kickable))
            {
                Vector3 pushDir = (attacker.transform.position - transform.root.position).normalized;
                kickable.ApplyKick(pushDir, 4f, parryStunDuration);
            }

            Debug.Log("[Shortsword] PARRY SUCCESS!", this);
            return true;
        }
    }
}
