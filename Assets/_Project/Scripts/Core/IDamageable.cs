using UnityEngine;

namespace Colosseum.Core
{
    /// <summary>
    /// Common damage contract for Player, Enemies, Boss, and destructible objects.
    /// </summary>
    public interface IDamageable
    {
        bool IsAlive { get; }
        void TakeDamage(float amount, Vector3 hitPoint, Vector3 hitDirection);
    }
}
