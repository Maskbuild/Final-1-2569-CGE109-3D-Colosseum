using UnityEngine;

namespace Colosseum.Core.Wave
{
    /// <summary>
    /// Marks an enemy spawn location inside the Arena with a random jitter radius
    /// so enemies don't stack on top of each other when spawning.
    /// </summary>
    public class WaveSpawnPoint : MonoBehaviour
    {
        [SerializeField] private float jitterRadius = 1.5f;
        [SerializeField] private Color gizmoColor = new Color(1f, 0.4f, 0.1f, 0.85f);

        public Vector3 GetSpawnPosition()
        {
            Vector2 offset = Random.insideUnitCircle * jitterRadius;
            return transform.position + new Vector3(offset.x, 0f, offset.y);
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = gizmoColor;
            Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.1f, Mathf.Max(0.4f, jitterRadius));
            Gizmos.DrawSphere(transform.position + Vector3.up * 0.5f, 0.3f);
        }
    }
}
