/// <summary>
/// Implemented by any entity that can receive damage and be destroyed.
/// Tanks, turrets, and destructible blocks all implement this.
/// </summary>
namespace TankSandbox.Interfaces
{
    public interface IDamageable
    {
        void TakeDamage(float amount);
        void Die();
    }
}
