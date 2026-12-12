using System;
using System.Collections.Generic;
using Colosseum.Core;
using Colosseum.Player;
using UnityEngine;

namespace Colosseum.Weapons
{
    public enum WeaponSwingStyle
    {
        DiagonalCleave,
        FastSlash,
        RapidStab,
        HeavyChop,
        BowDraw
    }

    /// <summary>
    /// Base class for all 5 weapon behaviors. Provides shared melee hit detection,
    /// Lifesteal, cooldown tracking, and DUSK/DOOM-inspired procedural weapon animations.
    /// </summary>
    public abstract class WeaponBase : MonoBehaviour
    {
        protected WeaponDataSO Data { get; private set; }
        protected WeaponController Controller { get; private set; }
        protected PlayerHealth PlayerHealth { get; private set; }
        protected WeaponInventory Inventory { get; private set; }

        public virtual float SecondaryCooldownNormalized => 1f;
        protected virtual WeaponSwingStyle SwingStyle => WeaponSwingStyle.FastSlash;

        protected float NextAttackTime { get; set; }
        protected float NextSecondaryTime { get; set; }

        private Vector3 _baseLocalPos;
        private Quaternion _baseLocalRot;
        private bool _hasCachedTransform;

        private float _swingTimer;
        private float _swingDuration = 0.22f;
        private int _swingDirection = 1;
        private float _hitFreezeUntil;

        private float _equipTimer;
        private float _chargeAmount;
        private float _parryVisualUntil;

        private readonly HashSet<Transform> _meleeHitRoots = new();

        public virtual void Initialize(
            WeaponDataSO data,
            WeaponController controller,
            PlayerHealth playerHealth,
            WeaponInventory inventory)
        {
            Data = data;
            Controller = controller;
            PlayerHealth = playerHealth;
            Inventory = inventory;

            CacheBaseTransform();
        }

        public virtual void OnEquip()
        {
            gameObject.SetActive(true);
            CacheBaseTransform();
            _swingTimer = 0f;
            _chargeAmount = 0f;
            _equipTimer = 1f;
            ResetVisualTransform();
        }

        public virtual void OnUnequip()
        {
            _swingTimer = 0f;
            _chargeAmount = 0f;
            ResetVisualTransform();
            gameObject.SetActive(false);
        }

        /// <summary>
        /// Resets runtime cooldowns and transient states when starting a new Roguelike run.
        /// </summary>
        public virtual void ResetWeaponState()
        {
            NextAttackTime = 0f;
            NextSecondaryTime = 0f;
            _swingTimer = 0f;
            _hitFreezeUntil = 0f;
            _chargeAmount = 0f;
            _parryVisualUntil = 0f;
            ResetVisualTransform();
        }

        public virtual void OnPrimaryPressed() { }
        public virtual void OnPrimaryReleased() { }
        public virtual void OnSecondaryPressed() { }
        public virtual void OnSecondaryReleased() { }

        protected virtual void Update()
        {
            UpdateProceduralVisuals();
        }

        protected bool CanPrimaryAttack()
        {
            return Time.time >= NextAttackTime;
        }

        protected void StartPrimaryCooldown(float customAnimDuration = -1f)
        {
            float cd = Data != null ? Data.AttackCooldown : 0.5f;
            NextAttackTime = Time.time + cd;
            PlaySwingVisual(customAnimDuration > 0f ? customAnimDuration : Mathf.Clamp(cd * 0.75f, 0.14f, 0.34f));
        }

        /// <summary>
        /// Performs a forward FPP melee SphereCast from AttackOrigin, applying damage, Lifesteal,
        /// and visceral hit feedback (camera punch + weapon hit-stop).
        /// </summary>
        protected int PerformMeleeAttack(
            bool cleaveMultiple,
            float damageMultiplier = 1f,
            float overrideDamage = -1f,
            float overrideRange = -1f)
        {
            Transform origin = Controller != null && Controller.AttackOrigin != null
                ? Controller.AttackOrigin
                : transform;

            float range = overrideRange > 0f ? overrideRange : (Data != null ? Data.Range : 2.5f);
            float radius = Data != null ? Data.HitRadius : 0.45f;
            float baseDamage = overrideDamage > 0f ? overrideDamage : (Data != null ? Data.Damage : 20f);
            float damage = baseDamage * damageMultiplier;
            LayerMask mask = Controller != null ? Controller.HitMask : ~0;

            RaycastHit[] hits = Physics.SphereCastAll(
                origin.position,
                radius,
                origin.forward,
                range,
                mask,
                QueryTriggerInteraction.Ignore);

            if (hits.Length == 0)
            {
                return 0;
            }

            Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            _meleeHitRoots.Clear();

            Transform playerRoot = Controller != null ? Controller.transform : transform.root;
            int hitCount = 0;

            foreach (RaycastHit hit in hits)
            {
                if (hit.transform.IsChildOf(playerRoot))
                {
                    continue;
                }

                IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
                if (damageable == null || !damageable.IsAlive)
                {
                    continue;
                }

                Transform targetRoot = damageable is Component comp ? comp.transform : hit.transform;
                if (!_meleeHitRoots.Add(targetRoot))
                {
                    continue;
                }

                damageable.TakeDamage(damage, hit.point, origin.forward);
                PlayerHealth?.ApplyLifesteal(damage, Data != null ? Data.LifestealRatio : -1f);
                hitCount++;

                if (!cleaveMultiple)
                {
                    break;
                }
            }

            if (hitCount > 0)
            {
                TriggerHitFeedback(damage >= 30f ? 1.2f : 0.75f);
            }

            return hitCount;
        }

        protected void TriggerHitFeedback(float intensity = 1f)
        {
            _hitFreezeUntil = Time.time + (0.035f * Mathf.Clamp(intensity, 0.5f, 1.5f));
            Controller?.NotifyWeaponHit(intensity, _swingDirection);
        }

        protected void PlaySwingVisual(float duration = 0.22f)
        {
            _swingDuration = Mathf.Max(0.1f, duration);
            _swingTimer = 1f;
            _swingDirection *= -1;
            Controller?.ApplyViewPunch(new Vector2(1.2f, 0.8f * _swingDirection));
        }

        protected void SetChargeVisual(float normalizedCharge)
        {
            _chargeAmount = Mathf.Clamp01(normalizedCharge);
        }

        protected void PlayParryVisual(float duration)
        {
            _parryVisualUntil = Time.time + duration;
            Controller?.ApplyViewPunch(new Vector2(-1.5f, 0f));
        }

        private void CacheBaseTransform()
        {
            if (_hasCachedTransform) return;
            _baseLocalPos = transform.localPosition;
            _baseLocalRot = transform.localRotation;
            _hasCachedTransform = true;
        }

        private void ResetVisualTransform()
        {
            if (!_hasCachedTransform) return;
            transform.localPosition = _baseLocalPos;
            transform.localRotation = _baseLocalRot;
        }

        private void UpdateProceduralVisuals()
        {
            if (!_hasCachedTransform) return;

            Vector3 posOffset = Vector3.zero;
            Vector3 rotOffset = Vector3.zero;

            // Fast DUSK-style equip snap from bottom
            if (_equipTimer > 0f)
            {
                _equipTimer = Mathf.Max(0f, _equipTimer - Time.deltaTime * 6.5f);
                float ease = _equipTimer * _equipTimer;
                posOffset += new Vector3(0f, -0.32f * ease, -0.15f * ease);
                rotOffset += new Vector3(25f * ease, 0f, -12f * ease);
            }

            // Parry raised-blade guard stance
            if (Time.time < _parryVisualUntil)
            {
                posOffset += new Vector3(-0.22f, 0.08f, 0.14f);
                rotOffset += new Vector3(-15f, -35f, 68f);
            }

            // Bow draw-charge tension
            if (_chargeAmount > 0.001f)
            {
                float shake = _chargeAmount > 0.9f ? Mathf.Sin(Time.time * 55f) * 0.005f : 0f;
                posOffset += new Vector3(-0.08f * _chargeAmount + shake, 0.03f * _chargeAmount + shake, -0.18f * _chargeAmount);
                rotOffset += new Vector3(-6f * _chargeAmount, 10f * _chargeAmount, 12f * _chargeAmount);
            }

            // Active swing curve (with brief weapon hit-freeze for meaty impact)
            if (_swingTimer > 0f)
            {
                if (Time.time >= _hitFreezeUntil)
                {
                    _swingTimer = Mathf.Max(0f, _swingTimer - Time.deltaTime / _swingDuration);
                }

                float progress = 1f - _swingTimer;
                float snap = Mathf.Sin(progress * Mathf.PI);
                float follow = Mathf.Sin(Mathf.Min(1f, progress * 1.35f) * Mathf.PI * 0.5f);

                switch (SwingStyle)
                {
                    case WeaponSwingStyle.DiagonalCleave:
                        posOffset += new Vector3(-0.26f * _swingDirection * snap, -0.1f * snap, 0.34f * snap);
                        rotOffset += new Vector3(42f * snap, -58f * _swingDirection * follow, 35f * _swingDirection * snap);
                        break;

                    case WeaponSwingStyle.RapidStab:
                        posOffset += new Vector3(-0.06f * _swingDirection * snap, 0.02f * snap, 0.42f * snap);
                        rotOffset += new Vector3(16f * snap, -14f * _swingDirection * snap, 18f * _swingDirection * snap);
                        break;

                    case WeaponSwingStyle.HeavyChop:
                        posOffset += new Vector3(-0.1f * snap, -0.22f * snap, 0.32f * snap);
                        rotOffset += new Vector3(72f * snap, -18f * snap, 12f * snap);
                        break;

                    case WeaponSwingStyle.BowDraw:
                        posOffset += new Vector3(0f, 0f, -0.14f * snap);
                        rotOffset += new Vector3(-10f * snap, 0f, 0f);
                        break;

                    default: // FastSlash
                        posOffset += new Vector3(-0.18f * _swingDirection * snap, -0.06f * snap, 0.28f * snap);
                        rotOffset += new Vector3(36f * snap, -42f * _swingDirection * snap, 25f * _swingDirection * snap);
                        break;
                }
            }

            transform.localPosition = _baseLocalPos + posOffset;
            transform.localRotation = _baseLocalRot * Quaternion.Euler(rotOffset);
        }
    }
}
