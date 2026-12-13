using UnityEngine;
using UnityEngine.Events;

namespace Colosseum.Core
{
    /// <summary>
    /// Marks a warp landing point (e.g., Arena Spawn or Lobby/Shop Spawn) with a Scene Gizmo
    /// showing player footprint and exact facing direction.
    /// </summary>
    public class WarpDestination : MonoBehaviour
    {
        [Header("Zone Info")]
        [SerializeField] private string zoneLabel = "Destination";
        [SerializeField] private bool clearCorpsesOnArrive = true;
        [SerializeField] private bool resetProjectilesOnArrive = true;
        [SerializeField] private bool healPlayerOnArrive = false;
        [SerializeField] private Color gizmoColor = new Color(0.2f, 0.95f, 0.45f, 0.85f);

        [Header("Events")]
        [SerializeField] private UnityEvent onPlayerArrived;

        public string ZoneLabel => zoneLabel;
        public bool ClearCorpsesOnArrive => clearCorpsesOnArrive;
        public bool ResetProjectilesOnArrive => resetProjectilesOnArrive;
        public bool HealPlayerOnArrive => healPlayerOnArrive;

        public void NotifyArrived()
        {
            onPlayerArrived?.Invoke();
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = gizmoColor;
            Matrix4x4 oldMatrix = Gizmos.matrix;
            Gizmos.matrix = Matrix4x4.TRS(transform.position, transform.rotation, Vector3.one);

            // Player footprint box (approx 0.9m x 1.9m x 0.9m)
            Vector3 center = new Vector3(0f, 0.95f, 0f);
            Vector3 size = new Vector3(0.9f, 1.9f, 0.9f);
            Gizmos.DrawWireCube(center, size);

            Color fill = gizmoColor;
            fill.a = 0.16f;
            Gizmos.color = fill;
            Gizmos.DrawCube(center, size);

            // Facing direction arrow
            Gizmos.color = Color.yellow;
            Vector3 arrowStart = new Vector3(0f, 1.0f, 0f);
            Vector3 arrowEnd = new Vector3(0f, 1.0f, 1.35f);
            Gizmos.DrawLine(arrowStart, arrowEnd);
            Gizmos.DrawLine(arrowEnd, arrowEnd + new Vector3(-0.22f, 0f, -0.25f));
            Gizmos.DrawLine(arrowEnd, arrowEnd + new Vector3(0.22f, 0f, -0.25f));

            Gizmos.matrix = oldMatrix;
        }
    }
}
