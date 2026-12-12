using UnityEngine;

namespace Colosseum.Weapons
{
    /// <summary>
    /// Bow: hold Primary to draw/charge, release to shoot an arrow (consumes enemy-drop arrow ammo).
    /// </summary>
    public class BowWeapon : WeaponBase
    {
        [Header("Bow Charge & Projectile")]
        [SerializeField] private float fullChargeTime = 0.75f;
        [SerializeField] private float minArrowSpeed = 24f;
        [SerializeField] private float maxArrowSpeed = 48f;
        [SerializeField] private float minDamageMultiplier = 0.5f;
        [SerializeField] private float maxDamageMultiplier = 1.6f;
        [SerializeField] private GameObject arrowProjectilePrefab;

        protected override WeaponSwingStyle SwingStyle => WeaponSwingStyle.BowDraw;

        public float ChargeProgress => _isCharging
            ? Mathf.Clamp01((Time.time - _chargeStartTime) / Mathf.Max(0.05f, fullChargeTime))
            : 0f;

        private bool _isCharging;
        private float _chargeStartTime;

        protected override void Update()
        {
            base.Update();
            SetChargeVisual(_isCharging ? ChargeProgress : 0f);
        }

        public override void OnUnequip()
        {
            _isCharging = false;
            SetChargeVisual(0f);
            base.OnUnequip();
        }

        public override void OnPrimaryPressed()
        {
            if (!CanPrimaryAttack()) return;

            if (Inventory == null || Inventory.Arrows <= 0)
            {
                Debug.Log("[Bow] Out of arrows! Defeat enemies to collect arrows.", this);
                return;
            }

            _isCharging = true;
            _chargeStartTime = Time.time;
        }

        public override void OnPrimaryReleased()
        {
            if (!_isCharging) return;
            _isCharging = false;

            if (Inventory == null || !Inventory.TryConsumeArrow())
            {
                return;
            }

            float charge = Mathf.Clamp01((Time.time - _chargeStartTime) / Mathf.Max(0.05f, fullChargeTime));
            StartPrimaryCooldown();
            FireArrow(charge);
        }

        private void FireArrow(float charge)
        {
            Transform origin = Controller != null && Controller.AttackOrigin != null
                ? Controller.AttackOrigin
                : transform;

            Vector3 spawnPos = origin.position + origin.forward * 0.65f;
            GameObject projObj = arrowProjectilePrefab != null
                ? Instantiate(arrowProjectilePrefab, spawnPos, origin.rotation)
                : CreatePlaceholderArrow(spawnPos, origin.rotation);

            ArrowProjectile proj = projObj.GetComponent<ArrowProjectile>();
            if (proj == null) proj = projObj.AddComponent<ArrowProjectile>();

            float speed = Mathf.Lerp(minArrowSpeed, maxArrowSpeed, charge);
            float baseDmg = Data != null ? Data.Damage : 35f;
            float dmg = baseDmg * Mathf.Lerp(minDamageMultiplier, maxDamageMultiplier, charge);
            float lifesteal = Data != null ? Data.LifestealRatio : -1f;
            Transform ownerRoot = Controller != null ? Controller.transform : transform.root;

            proj.Launch(origin.forward * speed, dmg, lifesteal, PlayerHealth, ownerRoot, Inventory);
            Debug.Log($"[Bow] Fired arrow (Charge {charge * 100f:0}% | Damage {dmg:0.#} | Arrows left: {Inventory.Arrows})", this);
        }

        private static GameObject CreatePlaceholderArrow(Vector3 pos, Quaternion rot)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Arrow_Placeholder";
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = new Vector3(0.04f, 0.04f, 0.65f);

            if (go.TryGetComponent(out Collider col))
            {
                col.isTrigger = true;
            }

            if (go.TryGetComponent(out Renderer rend))
            {
                rend.material.color = new Color(1f, 0.85f, 0.25f);
            }

            return go;
        }
    }
}
