using Colosseum.Player;
using UnityEngine;

namespace Colosseum.Weapons
{
    /// <summary>
    /// Axe: heavy melee strike on Primary + cooldown-based Axe Throw on Secondary.
    /// While the Axe is on throw cooldown, switches to bare-hand Fist punches until it returns.
    /// </summary>
    public class AxeWeapon : WeaponBase
    {
        [Header("Axe Throw")]
        [SerializeField] private float throwSpeed = 26f;
        [SerializeField] private float throwDamageMultiplier = 1.4f;
        [SerializeField] private GameObject axeProjectilePrefab;

        [Header("Cooldown Fist Punch")]
        [SerializeField] private float fistPunchDamage = 12f;
        [SerializeField] private float fistPunchCooldown = 0.28f;
        [SerializeField] private float fistPunchRange = 2.2f;

        protected override WeaponSwingStyle SwingStyle =>
            IsWaitingForAxe ? WeaponSwingStyle.RapidStab : WeaponSwingStyle.HeavyChop;

        public bool IsWaitingForAxe => Time.time < NextSecondaryTime;

        public override float SecondaryCooldownNormalized
        {
            get
            {
                float cd = Data != null ? Data.SecondaryCooldown : 4f;
                return cd > 0f ? 1f - Mathf.Clamp01(Mathf.Max(0f, NextSecondaryTime - Time.time) / cd) : 1f;
            }
        }

        private GameObject _axeVisualRoot;
        private GameObject _fistVisualRoot;
        private ThrownAxeProjectile _activeProjectile;
        private bool _showingFist;

        public override void Initialize(
            WeaponDataSO data,
            WeaponController controller,
            PlayerHealth playerHealth,
            WeaponInventory inventory)
        {
            base.Initialize(data, controller, playerHealth, inventory);
            SetupVisuals();
        }

        public override void OnEquip()
        {
            base.OnEquip();
            RefreshVisualState(force: true);
        }

        public override void ResetWeaponState()
        {
            base.ResetWeaponState();
            if (_activeProjectile != null)
            {
                Destroy(_activeProjectile.gameObject);
                _activeProjectile = null;
            }
            RefreshVisualState(force: true);
        }

        protected override void Update()
        {
            base.Update();
            RefreshVisualState(force: false);
        }

        public override void OnPrimaryPressed()
        {
            if (IsWaitingForAxe)
            {
                if (!CanPrimaryAttack()) return;

                NextAttackTime = Time.time + fistPunchCooldown;
                PlaySwingVisual(0.16f);

                int fistHits = PerformMeleeAttack(
                    cleaveMultiple: false,
                    damageMultiplier: 1f,
                    overrideDamage: fistPunchDamage,
                    overrideRange: fistPunchRange);

                if (fistHits > 0)
                {
                    Debug.Log("[Axe -> Fist] Punch hit!", this);
                }
                return;
            }

            if (!CanPrimaryAttack()) return;

            StartPrimaryCooldown();
            int hits = PerformMeleeAttack(cleaveMultiple: false);
            if (hits > 0)
            {
                Debug.Log("[Axe] Heavy chop hit!", this);
            }
        }

        public override void OnSecondaryPressed()
        {
            if (IsWaitingForAxe) return;

            float cd = Data != null ? Data.SecondaryCooldown : 4f;
            NextSecondaryTime = Time.time + cd;
            PlaySwingVisual(0.2f);
            RefreshVisualState(force: true);

            Transform origin = Controller != null && Controller.AttackOrigin != null
                ? Controller.AttackOrigin
                : transform;

            if (_activeProjectile != null)
            {
                Destroy(_activeProjectile.gameObject);
                _activeProjectile = null;
            }

            Vector3 spawnPos = origin.position + origin.forward * 0.7f;
            GameObject projObj = CreateThrownAxeObject(spawnPos, origin.rotation);

            ThrownAxeProjectile proj = projObj.GetComponent<ThrownAxeProjectile>();
            if (proj == null) proj = projObj.AddComponent<ThrownAxeProjectile>();
            _activeProjectile = proj;

            float dmg = (Data != null ? Data.Damage : 30f) * throwDamageMultiplier;
            float lifesteal = Data != null ? Data.LifestealRatio : -1f;
            Transform ownerRoot = Controller != null ? Controller.transform : transform.root;

            proj.Launch(origin.forward * throwSpeed, dmg, lifesteal, PlayerHealth, ownerRoot, this, cd);
            Debug.Log($"[Axe] Threw axe! Switched to bare-hand punch for {cd:0.#}s.", this);
        }

        /// <summary>
        /// Immediately restores the Axe to the player's hand when picked up off the ground/wall.
        /// </summary>
        public void RecallAxeEarly()
        {
            NextSecondaryTime = Time.time;
            RefreshVisualState(force: true);
            Debug.Log("[Axe] Picked up thrown axe!", this);
        }

        private void SetupVisuals()
        {
            if (transform.childCount > 0)
            {
                _axeVisualRoot = transform.GetChild(0).gameObject;
            }

            _fistVisualRoot = GameObject.CreatePrimitive(PrimitiveType.Cube);
            _fistVisualRoot.name = "Fist_Placeholder";
            _fistVisualRoot.transform.SetParent(transform, false);
            _fistVisualRoot.transform.localPosition = new Vector3(-0.04f, -0.04f, -0.1f);
            _fistVisualRoot.transform.localScale = new Vector3(0.11f, 0.11f, 0.18f);
            Destroy(_fistVisualRoot.GetComponent<Collider>());

            if (_fistVisualRoot.TryGetComponent(out Renderer rend))
            {
                rend.material.color = new Color(0.92f, 0.75f, 0.62f);
            }

            _fistVisualRoot.SetActive(false);
        }

        private void RefreshVisualState(bool force)
        {
            bool shouldShowFist = IsWaitingForAxe;
            if (!force && shouldShowFist == _showingFist)
            {
                return;
            }

            _showingFist = shouldShowFist;
            if (_axeVisualRoot != null) _axeVisualRoot.SetActive(!shouldShowFist);
            if (_fistVisualRoot != null) _fistVisualRoot.SetActive(shouldShowFist);

            if (!shouldShowFist && _activeProjectile != null)
            {
                Destroy(_activeProjectile.gameObject);
                _activeProjectile = null;
            }
        }

        private GameObject CreateThrownAxeObject(Vector3 pos, Quaternion rot)
        {
            if (axeProjectilePrefab != null)
            {
                return Instantiate(axeProjectilePrefab, pos, rot);
            }

            if (Data != null && Data.ViewmodelPrefab != null)
            {
                GameObject projRoot = new GameObject("ThrownAxe_Model");
                projRoot.transform.SetPositionAndRotation(pos, rot);

                GameObject visual = Instantiate(Data.ViewmodelPrefab, projRoot.transform);
                visual.transform.localPosition = Vector3.zero;
                visual.transform.localRotation = Quaternion.identity;

                foreach (WeaponBase wb in visual.GetComponentsInChildren<WeaponBase>(true))
                {
                    Destroy(wb);
                }

                return projRoot;
            }

            return CreatePlaceholderAxe(pos, rot);
        }

        private static GameObject CreatePlaceholderAxe(Vector3 pos, Quaternion rot)
        {
            GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "ThrownAxe_Placeholder";
            go.transform.SetPositionAndRotation(pos, rot);
            go.transform.localScale = new Vector3(0.18f, 0.35f, 0.5f);

            if (go.TryGetComponent(out Collider col))
            {
                col.isTrigger = true;
            }

            if (go.TryGetComponent(out Renderer rend))
            {
                rend.material.color = new Color(0.85f, 0.35f, 0.2f);
            }

            return go;
        }
    }
}
