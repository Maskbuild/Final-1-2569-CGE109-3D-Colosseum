using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Colosseum.Core
{
    /// <summary>
    /// Renders a clean white outline around a 3D object (door, warp pad, shop counter)
    /// when the player looks at it. Works in URP without requiring custom shader assets.
    /// </summary>
    public class InteractHighlight : MonoBehaviour
    {
        [Header("Highlight Target")]
        [Tooltip("Optional root containing meshes to outline. Defaults to this GameObject.")]
        [SerializeField] private Transform visualRoot;
        [SerializeField] private Color outlineColor = Color.white;
        [SerializeField] private float outlineScale = 1.035f;

        private readonly List<GameObject> _outlineObjects = new();
        private Material _outlineMaterial;
        private bool _initialized;

        public void SetHighlighted(bool highlighted)
        {
            if (!_initialized && highlighted)
            {
                BuildOutlines();
            }

            for (int i = 0; i < _outlineObjects.Count; i++)
            {
                if (_outlineObjects[i] != null)
                {
                    _outlineObjects[i].SetActive(highlighted);
                }
            }
        }

        private void OnDisable()
        {
            SetHighlighted(false);
        }

        private void OnDestroy()
        {
            if (_outlineMaterial != null)
            {
                Destroy(_outlineMaterial);
            }
        }

        private void BuildOutlines()
        {
            _initialized = true;
            Transform root = visualRoot != null ? visualRoot : transform;

            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null) shader = Shader.Find("Unlit/Color");
            if (shader == null) return;

            _outlineMaterial = new Material(shader);
            _outlineMaterial.color = outlineColor;
            if (_outlineMaterial.HasProperty("_BaseColor"))
            {
                _outlineMaterial.SetColor("_BaseColor", outlineColor);
            }
            // Front-face culling turns a slightly scaled duplicate into a crisp outer silhouette
            if (_outlineMaterial.HasProperty("_Cull"))
            {
                _outlineMaterial.SetFloat("_Cull", (float)CullMode.Front);
            }

            MeshFilter[] filters = root.GetComponentsInChildren<MeshFilter>(true);
            for (int i = 0; i < filters.Length; i++)
            {
                MeshFilter mf = filters[i];
                if (mf == null || mf.sharedMesh == null) continue;
                if (mf.gameObject.name.StartsWith("_Outline")) continue;

                MeshRenderer sourceRenderer = mf.GetComponent<MeshRenderer>();
                if (sourceRenderer == null || !sourceRenderer.enabled) continue;

                GameObject outlineGo = new GameObject($"_Outline_{mf.name}");
                outlineGo.transform.SetParent(mf.transform, false);
                outlineGo.transform.localPosition = Vector3.zero;
                outlineGo.transform.localRotation = Quaternion.identity;
                outlineGo.transform.localScale = Vector3.one * outlineScale;
                outlineGo.layer = mf.gameObject.layer;

                MeshFilter outFilter = outlineGo.AddComponent<MeshFilter>();
                outFilter.sharedMesh = mf.sharedMesh;

                MeshRenderer outRenderer = outlineGo.AddComponent<MeshRenderer>();
                outRenderer.sharedMaterial = _outlineMaterial;
                outRenderer.shadowCastingMode = ShadowCastingMode.Off;
                outRenderer.receiveShadows = false;

                outlineGo.SetActive(false);
                _outlineObjects.Add(outlineGo);
            }
        }
    }
}
