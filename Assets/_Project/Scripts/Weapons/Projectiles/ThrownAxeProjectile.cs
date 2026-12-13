using Colosseum.Core;
using Colosseum.Player;
using UnityEngine;

namespace Colosseum.Weapons
{
    /// <summary>
    /// Gravity-arced thrown-axe projectile that sticks into walls/floors on impact
    /// and returns immediately to the player when walked over (auto-pickup on touch).
    /// </summary>
    public class ThrownAxeProjectile : MonoBehaviour
    {
        [Header("Flight & Physics")]
        [SerializeField] private float gravity = 18f;
        [SerializeField] private float spinSpeed = 720f;
        [SerializeField] private float hitRadius = 0.22f;

        [Header("Stuck & Auto-Pickup")]
        [SerializeField] private float stuckLifetime = 12f;
        [SerializeField] private float pickupRadius = 1.6f;
        [SerializeField] private float pickupDelay = 0.25f;

        private Vector3 _velocity;
        private float _damage;
        private float _lifestealRatio;
        private PlayerHealth _playerHealth;
        private Transform _ownerRoot;
        private AxeWeapon _axeWeapon;

        private bool _isStuck;
        private float _stuckTime;

        public void Launch(
            Vector3 velocity,
            float damage,
            float lifestealRatio,
            PlayerHealth playerHealth,
            Transform ownerRoot,
            AxeWeapon axeWeapon = null,
            float maxLifetime = -1f)
        {
            _velocity = velocity;
            _damage = damage;
            _lifestealRatio = lifestealRatio;
            _playerHealth = playerHealth;
            _ownerRoot = ownerRoot;
            _axeWeapon = axeWeapon;

            float life = maxLifetime > 0f ? maxLifetime : stuckLifetime + 5f;
            Destroy(gameObject, life);
        }

        private void Update()
        {
            if (_isStuck)
            {
                CheckAutoPickup();
                return;
            }

            Vector3 prevPos = transform.position;
            _velocity += Vector3.down * (gravity * Time.deltaTime);
            Vector3 step = _velocity * Time.deltaTime;
            float dist = step.magnitude;

            if (dist > 0.0001f &&
                Physics.SphereCast(prevPos, hitRadius, step / dist, out RaycastHit hit, dist, ~0, QueryTriggerInteraction.Ignore))
            {
                if (_ownerRoot == null || !hit.transform.IsChildOf(_ownerRoot))
                {
                    HandleImpact(hit);
                    return;
                }
            }

            transform.position = prevPos + step;
            transform.Rotate(Vector3.right, spinSpeed * Time.deltaTime, Space.Self);
        }

        private void HandleImpact(RaycastHit hit)
        {
            IDamageable damageable = hit.collider.GetComponentInParent<IDamageable>();
            if (damageable != null && damageable.IsAlive)
            {
                damageable.TakeDamage(_damage, hit.point, _velocity.normalized);
                _playerHealth?.ApplyLifesteal(_damage, _lifestealRatio);
                Debug.Log($"[ThrownAxe] Hit {hit.collider.name} for {_damage:0.#} damage!", this);
            }

            StickAt(hit);
        }

        private void StickAt(RaycastHit hit)
        {
            _isStuck = true;
            _stuckTime = Time.time;

            if (TryGetComponent(out Collider col))
            {
                col.enabled = false;
            }

            Vector3 flightDir = _velocity.sqrMagnitude > 0.01f ? _velocity.normalized : transform.forward;
            transform.position = hit.point - flightDir * 0.08f;
            transform.rotation = Quaternion.LookRotation(flightDir) * Quaternion.Euler(35f, 0f, 0f);

            if (hit.transform != null)
            {
                transform.SetParent(hit.transform, true);
            }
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
                _axeWeapon?.RecallAxeEarly();
                Destroy(gameObject);
            }
        }
    }
}
