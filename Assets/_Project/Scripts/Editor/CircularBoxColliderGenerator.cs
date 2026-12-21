using UnityEditor;
using UnityEngine;

namespace Colosseum.EditorTools
{
    /// <summary>
    /// Editor window to generate a seamless circular ring of BoxColliders around an arena
    /// with live SceneView wireframe preview. Excluded from runtime builds (Editor folder).
    /// </summary>
    public class CircularBoxColliderGenerator : EditorWindow
    {
        private Transform _parentContainer;
        private Vector3 _center = Vector3.zero;
        private float _radius = 20f;
        private int _segments = 24;
        private float _wallHeight = 8f;
        private float _wallThickness = 1.5f;
        private float _overlap = 0.4f;
        private bool _markStatic = true;
        private bool _showPreview = true;

        [MenuItem("Tools/Colosseum/Circular BoxCollider Ring")]
        public static void ShowWindow()
        {
            GetWindow<CircularBoxColliderGenerator>("Circular Collider Ring");
        }

        private void OnEnable()
        {
            SceneView.duringSceneGui += OnSceneGUI;
        }

        private void OnDisable()
        {
            SceneView.duringSceneGui -= OnSceneGUI;
        }

        private void OnGUI()
        {
            EditorGUILayout.LabelField("Circular BoxCollider Ring Generator", EditorStyles.boldLabel);
            EditorGUILayout.Space(4);

            _parentContainer = (Transform)EditorGUILayout.ObjectField("Parent Container (Optional)", _parentContainer, typeof(Transform), true);

            if (GUILayout.Button("Fit Center & Radius From Selected Object"))
            {
                FitFromSelection();
            }

            EditorGUILayout.Space(6);
            _center = EditorGUILayout.Vector3Field("Ring Center (Bottom Y)", _center);
            _radius = EditorGUILayout.Slider("Radius", _radius, 1f, 150f);
            _segments = EditorGUILayout.IntSlider("Segments", _segments, 6, 64);
            _wallHeight = EditorGUILayout.Slider("Wall Height", _wallHeight, 1f, 30f);
            _wallThickness = EditorGUILayout.Slider("Wall Thickness", _wallThickness, 0.2f, 10f);
            _overlap = EditorGUILayout.Slider("Corner Overlap", _overlap, 0f, 2f);
            _markStatic = EditorGUILayout.Toggle("Mark Static (NavMesh)", _markStatic);
            _showPreview = EditorGUILayout.Toggle("Live Scene Preview", _showPreview);

            EditorGUILayout.Space(10);

            if (GUILayout.Button("Generate / Replace Collider Ring", GUILayout.Height(34)))
            {
                GenerateRing();
            }

            if (GUI.changed)
            {
                SceneView.RepaintAll();
            }
        }

        private void FitFromSelection()
        {
            GameObject selected = Selection.activeGameObject;
            if (selected == null)
            {
                EditorUtility.DisplayDialog("No Selection", "Please select the arena wall/arches object in the Scene or Hierarchy first.", "OK");
                return;
            }

            Renderer[] renderers = selected.GetComponentsInChildren<Renderer>();
            if (renderers.Length > 0)
            {
                Bounds bounds = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                {
                    bounds.Encapsulate(renderers[i].bounds);
                }

                _center = new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
                _radius = Mathf.Max(2f, Mathf.Min(bounds.extents.x, bounds.extents.z) * 0.88f);
                _wallHeight = Mathf.Max(4f, bounds.size.y);
            }
            else
            {
                _center = selected.transform.position;
            }

            SceneView.RepaintAll();
        }

        private void GenerateRing()
        {
            GameObject containerObj;
            if (_parentContainer != null)
            {
                containerObj = _parentContainer.gameObject;
                for (int i = containerObj.transform.childCount - 1; i >= 0; i--)
                {
                    Transform child = containerObj.transform.GetChild(i);
                    if (child.name.StartsWith("WallSeg_"))
                    {
                        Undo.DestroyObjectImmediate(child.gameObject);
                    }
                }
            }
            else
            {
                containerObj = new GameObject("Wall_Colliders");
                Undo.RegisterCreatedObjectUndo(containerObj, "Create Wall_Colliders Ring");
                containerObj.transform.position = _center;
                _parentContainer = containerObj.transform;
            }

            float angleStep = 360f / _segments;
            float segmentWidth = 2f * _radius * Mathf.Tan(Mathf.PI / _segments) + _overlap;
            float centerY = _center.y + _wallHeight * 0.5f;

            for (int i = 0; i < _segments; i++)
            {
                float angleDeg = i * angleStep;
                float angleRad = angleDeg * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(angleRad), 0f, Mathf.Cos(angleRad));

                GameObject seg = new GameObject($"WallSeg_{i + 1:00}");
                Undo.RegisterCreatedObjectUndo(seg, "Create Wall Segment");
                seg.transform.SetParent(containerObj.transform, true);
                seg.transform.position = new Vector3(_center.x, centerY, _center.z) + dir * (_radius + _wallThickness * 0.5f);
                seg.transform.rotation = Quaternion.LookRotation(dir, Vector3.up);

                if (_markStatic)
                {
                    seg.isStatic = true;
                }

                BoxCollider box = seg.AddComponent<BoxCollider>();
                box.size = new Vector3(segmentWidth, _wallHeight, _wallThickness);
            }

            Selection.activeGameObject = containerObj;
        }

        private void OnSceneGUI(SceneView sceneView)
        {
            if (!_showPreview) return;

            Handles.color = new Color(0.2f, 1f, 0.35f, 0.9f);
            float angleStep = 360f / _segments;
            float segmentWidth = 2f * _radius * Mathf.Tan(Mathf.PI / _segments) + _overlap;
            float centerY = _center.y + _wallHeight * 0.5f;

            for (int i = 0; i < _segments; i++)
            {
                float angleRad = i * angleStep * Mathf.Deg2Rad;
                Vector3 dir = new Vector3(Mathf.Sin(angleRad), 0f, Mathf.Cos(angleRad));
                Vector3 pos = new Vector3(_center.x, centerY, _center.z) + dir * (_radius + _wallThickness * 0.5f);
                Quaternion rot = Quaternion.LookRotation(dir, Vector3.up);

                Matrix4x4 oldMatrix = Handles.matrix;
                Handles.matrix = Matrix4x4.TRS(pos, rot, Vector3.one);
                Handles.DrawWireCube(Vector3.zero, new Vector3(segmentWidth, _wallHeight, _wallThickness));
                Handles.matrix = oldMatrix;
            }
        }
    }
}
