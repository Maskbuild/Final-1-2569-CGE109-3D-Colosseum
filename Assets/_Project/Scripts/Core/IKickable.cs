using UnityEngine;

namespace Colosseum.Core
{
    /// <summary>
    /// Contract for targets (Enemies, Boss, props) that can be knocked back and stunned by PlayerKick.
    /// </summary>
    public interface IKickable
    {
        void ApplyKick(Vector3 direction, float force, float stunDuration);
    }
}
