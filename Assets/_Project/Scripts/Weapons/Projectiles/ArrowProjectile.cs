using System.Collections.Generic;
using Colosseum.Core;
using Colosseum.Player;
using UnityEngine;

namespace Colosseum.Weapons
{
    /// <summary>
    /// Arrow projectile fired by BowWeapon with gravity arc, wall/floor sticking on miss,
    /// nearby-arrow merging to reduce clutter/lag, timed expiration, and walk-over pickup.
    /// </summary>
    public class ArrowProjectile : MonoBehaviour
    {
        private static readonly List<ArrowProjectile> StuckArrows = new();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ClearStaticCache()
        {
            StuckArrows.Clear();
        }

        [Header("Flight")]
        [SerializeField] private float gravity = 8f;

        [Header("Stuck, Merging & Auto-Pickup")]
        [SerializeField] private float stuckLifetime = 15f;
        [SerializeField] private float mergeRadius = 1.2f;
        [SerializeField] private float pickupRadius = 1.5f;
        [SerializeField] private float pickupDelay = 0.25f;

        private Vector3 _velocity;
        private float _damage;
        private float _lifestealRatio;
        private PlayerHealth _playerHealth;
        private Transform _ownerRoot;
        private WeaponInventory _inventory;

        private bool _isStuck;
        private float _stuckTime;
        private float _expireTime;
        private int _arrowCount = 1;

        public void Launch(
            Vector3 velocity,
            float damage,
            float lifestealRatio,
            PlayerHealth playerHealth,
            Transform ownerRoot,
            WeaponInventory inventory = null)
        {
            _velocity = velocity;
            _damage = damage;
            _lifestealRatio = lifestealRatio;
            _playerHealth = playerHealth;
            _ownerRoot = ownerRoot;
            _inventory = inventory;

            _expireTime = Time.time + stuckLifetime + 6f;
        }

        private void OnDestroy()
        {
            StuckArrows.Remove(this);
        }

        private void Update()
        {
            if (_isStuck)
            {
                if (Time.time >= _expireTime)
                {
                    Destroy(gameObject);
                    return;
                }

                CheckAutoPickup();
                return;
            }

            if (Time.time >= _expireTime)
            {
                Destroy(gameObject);
                return;
            }

            Vector3 prevPos = transform.position;
            _velocity += Vector3.down * (gravity * Time.deltaTime);
            Vector3 step = _velocity * Time.deltaTime;
            float dist = step.magnitude;

            if (dist > 0.0001f &&
                Physics.Raycast(prevPos, step / dist, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (_ownerRoot == null || !hit.transform.IsChildOf(_ownerRoot))
                {
                    HandleImpact(hit);
                    return;
                }
            }

            transform.position = prevPos + step;
            if (_velocity.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(_velocity);
            }
        }

        private void HandleImpact(RaycastHit hit)
        {
            IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
            if (damageable != null && damageable.IsAlive)
            {
                damageable.TakeDamage(_damage, hit.point, _velocity.normalized);
                _playerHealth?.ApplyLifesteal(_damage, _lifestealRatio);
                Debug.Log($"[Arrow] Hit {hit.collider.name} for {_damage:0.#} damage!", this);
                Destroy(gameObject);
                return;
            }

            StickAt(hit);
        }

        private void StickAt(RaycastHit hit)
        {
            Vector3 flightDir = _velocity.sqrMagnitude > 0.01f ? _velocity.normalized : transform.forward;
            Vector3 stickPos = hit.point - flightDir * 0.12f;

            // Merge with nearby stuck arrow to avoid clutter/lag
            float mergeRadiusSqr = mergeRadius * mergeRadius;
            for (int i = StuckArrows.Count - 1; i >= 0; i--)
            {
                ArrowProjectile other = StuckArrows[i];
                if (other == null)
                {
                    StuckArrows.RemoveAt(i);
                    continue;
                }

                if ((other.transform.position - stickPos).sqrMagnitude <= mergeRadiusSqr)
                {
                    other.AddMergedArrow(_arrowCount);
                    Destroy(gameObject);
                    return;
                }
            }

            _isStuck = true;
            _stuckTime = Time.time;
            _expireTime = Time.time + stuckLifetime;

            if (TryGetComponent(out Collider col))
            {
                col.enabled = false;
            }

            transform.position = stickPos;
            transform.rotation = Quaternion.LookRotation(flightDir);
            StuckArrows.Add(this);
        }

        private void AddMergedArrow(int amount)
        {
            _arrowCount += amount;
            _expireTime = Time.time + stuckLifetime;
        }

        private void CheckAutoPickup()
        {
            if (_ownerRoot == null || Time.time < _stuckTime + pickupDelay)
            {
                return;
            }

            Vector3 playerCenter = _ownerRoot.position + Vector3.up * 1f;
            if ((playerCenter - transform.position).sqrMagnitude <= pickupRadius * pickupRadius)
            {
                _inventory?.AddArrows(_arrowCount);
                Destroy(gameObject);
            }
        }
    }
}
