using System;
using Colosseum.Core;
using UnityEngine;

namespace Colosseum.Player
{
    /// <summary>
    /// Manages Player HP, damage intake, Lifesteal healing on hit, and death notification.
    /// </summary>
    public class PlayerHealth : MonoBehaviour, IDamageable
    {
        [Header("Health")]
        [SerializeField] private float maxHealth = 100f;
        [SerializeField] private float damageInvincibilityDuration = 0.25f;

        [Header("Lifesteal")]
        [SerializeField] [Range(0f, 1f)] private float defaultLifestealRatio = 0.15f;

        [Header("Debug")]
        [SerializeField] private bool debugLogs = true;

        public event Action<float, float> OnHealthChanged;
        public event Action<float> OnDamaged;
        public event Action<float> OnHealed;
        public event Action OnDied;

        public float MaxHealth => maxHealth;
        public float CurrentHealth { get; private set; }
        public float HealthNormalized => maxHealth > 0f ? Mathf.Clamp01(CurrentHealth / maxHealth) : 0f;
        public bool IsAlive => CurrentHealth > 0f;

        private float _baseMaxHealth;
        private float _invincibleUntil;

        private void Awake()
        {
            _baseMaxHealth = maxHealth;
            ResetHealth();
        }

        /// <summary>
        /// Restores HP and base max HP to full (called at the start of each Roguelike run).
        /// </summary>
        public void ResetHealth()
        {
            if (_baseMaxHealth > 0f)
            {
                maxHealth = _baseMaxHealth;
            }
            CurrentHealth = maxHealth;
            _invincibleUntil = 0f;
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);
        }

        /// <summary>
        /// Permanently increases MaxHealth for the current Roguelike run (e.g. from Shop upgrades).
        /// </summary>
        public void IncreaseMaxHealth(float amount, bool healAddedAmount = true)
        {
            if (amount <= 0f) return;

            maxHealth += amount;
            if (healAddedAmount && IsAlive)
            {
                CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            }

            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

            if (debugLogs)
            {
                Debug.Log($"[PlayerHealth] MaxHP +{amount:0.#} -> {CurrentHealth:0.#}/{maxHealth:0.#}", this);
            }
        }

        public void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitDirection)
        {
            if (!IsAlive || amount <= 0f || Time.time < _invincibleUntil)
            {
                return;
            }

            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            if (damageInvincibilityDuration > 0f)
            {
                _invincibleUntil = Time.time + damageInvincibilityDuration;
            }

            OnDamaged?.Invoke(amount);
            OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

            if (debugLogs)
            {
                Debug.Log($"[PlayerHealth] Took {amount:0.#} damage | HP: {CurrentHealth:0.#}/{maxHealth:0.#}", this);
            }

            if (CurrentHealth <= 0f)
            {
                if (debugLogs)
                {
                    Debug.Log("[PlayerHealth] Player died!", this);
                }

                OnDied?.Invoke();
            }
        }

        public void Heal(float amount)
        {
            if (!IsAlive || amount <= 0f || CurrentHealth >= maxHealth)
            {
                return;
            }

            float previous = CurrentHealth;
            CurrentHealth = Mathf.Min(maxHealth, CurrentHealth + amount);
            float actualHealed = CurrentHealth - previous;

            if (actualHealed > 0f)
            {
                OnHealed?.Invoke(actualHealed);
                OnHealthChanged?.Invoke(CurrentHealth, maxHealth);

                if (debugLogs)
                {
                    Debug.Log($"[PlayerHealth] Healed +{actualHealed:0.#} | HP: {CurrentHealth:0.#}/{maxHealth:0.#}", this);
                }
            }
        }

        /// <summary>
        /// Heals the player based on damage dealt to an enemy (Lifesteal mechanic).
        /// </summary>
        public void ApplyLifesteal(float damageDealt, float overrideRatio = -1f)
        {
            if (damageDealt <= 0f)
            {
                return;
            }

            float ratio = overrideRatio >= 0f ? overrideRatio : defaultLifestealRatio;
            Heal(damageDealt * ratio);
        }

        [ContextMenu("Test Take 20 Damage")]
        private void TestTakeDamage()
        {
            TakeDamage(20f, transform.position, -transform.forward);
        }

        [ContextMenu("Test Heal 20")]
        private void TestHeal()
        {
            Heal(20f);
        }
    }
}
