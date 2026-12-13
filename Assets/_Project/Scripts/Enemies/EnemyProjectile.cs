using Colosseum.Core;
using Colosseum.Player;
using Colosseum.Weapons;
using UnityEngine;

namespace Colosseum.Enemies
{
    /// <summary>
    /// Physical ranged projectile (arrow / heavy bolt) fired by RangedArcher and Boss enemies.
    /// Supports anti-tunneling SphereCast and Shortsword Parry deflection.
    /// </summary>
    public class EnemyProjectile : MonoBehaviour
    {
        [SerializeField] private float radius = 0.16f;
        [SerializeField] private float gravity = 3.5f;
        [SerializeField] private float lifeTime = 5f;
        [SerializeField] private LayerMask hitMask = ~0;

        private Vector3 _velocity;
        private float _damage;
        private GameObject _owner;
        private float _spawnTime;
        private bool _launched;

        public void Launch(Vector3 direction, float speed, float damage, GameObject owner)
        {
            _velocity = direction.normalized * speed;
            _damage = damage;
            _owner = owner;
            _spawnTime = Time.time;
            _launched = true;

            if (direction.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(direction.normalized);
            }
        }

        private void Update()
        {
            if (!_launched) return;

            if (Time.time - _spawnTime >= lifeTime)
            {
                Destroy(gameObject);
                return;
            }

            float dt = Time.deltaTime;
            _velocity += Vector3.down * (gravity * dt);
            Vector3 step = _velocity * dt;
            float dist = step.magnitude;

            if (_velocity.sqrMagnitude > 0.01f)
            {
                transform.rotation = Quaternion.LookRotation(_velocity.normalized);
            }

            if (dist > 0.0001f && Physics.SphereCast(transform.position, radius, step / dist, out RaycastHit hit, dist, hitMask, QueryTriggerInteraction.Ignore))
            {
                if (_owner != null && hit.collider.transform.IsChildOf(_owner.transform))
                {
                    transform.position += step;
                    return;
                }

                bool ownedByPlayer = _owner != null && _owner.CompareTag("Player");
                if (!ownedByPlayer && hit.collider.GetComponentInParent<EnemyBase>() != null)
                {
                    transform.position += step;
                    return;
                }

                PlayerMovement hitPlayer = hit.collider.GetComponentInParent<PlayerMovement>();
                if (!ownedByPlayer && hitPlayer != null)
                {
                    // Check Shortsword Parry
                    if (hitPlayer.TryGetComponent(out WeaponController wc) &&
                        wc.ActiveWeaponBehaviour is ShortswordWeapon shortsword &&
                        shortsword.TryParry(_owner))
                    {
                        // Deflect projectile back toward owner
                        _velocity = -_velocity * 1.25f;
                        _owner = hitPlayer.gameObject;
                        transform.position = hit.point + _velocity.normalized * 0.3f;
                        return;
                    }

                    IDamageable damageable = hitPlayer.GetComponent<IDamageable>();
                    if (damageable != null && damageable.IsAlive)
                    {
                        damageable.TakeDamage(_damage, hit.point, _velocity.normalized);
                    }
                }
                else if (ownedByPlayer && hitPlayer == null)
                {
                    IDamageable enemyDamageable = hit.collider.GetComponentInParent<IDamageable>();
                    if (enemyDamageable != null && enemyDamageable.IsAlive)
                    {
                        enemyDamageable.TakeDamage(_damage * 1.5f, hit.point, _velocity.normalized);
                    }
                }

                Destroy(gameObject);
                return;
            }

            transform.position += step;
        }
    }
}
