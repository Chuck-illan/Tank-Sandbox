/// <summary>
/// Reusable hit-point container for any damageable entity (player tank now, enemies in Stage 4).
/// Deliberately self-contained: it raises C# events but publishes NOTHING to the EventBus itself,
/// so the owning entity decides what (if anything) to broadcast. No player-specific logic here.
/// </summary>
using System;
using UnityEngine;

namespace TankSandbox.Entities
{
    public class HealthSystem : MonoBehaviour
    {
        [SerializeField] private float _maxHealth = 100f;

        public float CurrentHealth { get; private set; }
        public float MaxHealth => _maxHealth;
        public bool IsDead => CurrentHealth <= 0f;

        /// <summary>Raised whenever health changes. Args: (current, max).</summary>
        public event Action<float, float> OnHealthChanged;

        /// <summary>Raised once when health first reaches zero.</summary>
        public event Action OnDeath;

        private void Awake()
        {
            if (CurrentHealth <= 0f) CurrentHealth = _maxHealth;
        }

        /// <summary>Sets max + current health and notifies listeners. Call from the owning entity.</summary>
        public void Initialize(float maxHealth)
        {
            _maxHealth = Mathf.Max(1f, maxHealth);
            CurrentHealth = _maxHealth;
            OnHealthChanged?.Invoke(CurrentHealth, _maxHealth);
        }

        public void TakeDamage(float amount)
        {
            if (amount <= 0f || IsDead) return;
            CurrentHealth = Mathf.Max(0f, CurrentHealth - amount);
            OnHealthChanged?.Invoke(CurrentHealth, _maxHealth);
            if (CurrentHealth <= 0f) OnDeath?.Invoke();
        }

        public void Heal(float amount)
        {
            if (amount <= 0f || IsDead) return;
            CurrentHealth = Mathf.Min(_maxHealth, CurrentHealth + amount);
            OnHealthChanged?.Invoke(CurrentHealth, _maxHealth);
        }
    }
}
