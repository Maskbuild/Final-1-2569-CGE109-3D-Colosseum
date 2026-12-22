using System.IO;
using Colosseum.Weapons;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Colosseum.EditorTools
{
    /// <summary>
    /// One-click Editor setup for the 5 imported Weapon FBXs + Texture.
    /// </summary>
    public static class WeaponAndBossSetupTool
    {
        private struct WeaponMap
        {
            public string FbxName;
            public string PrefabName;
            public string DataAssetName;
            public float TargetSize;
            public Vector3 VisualEuler;
            public Vector3 RootLocalPos;
        }

        private static readonly WeaponMap[] WeaponMaps =
        {
            new WeaponMap
            {
                FbxName = "sword.fbx", PrefabName = "VM_Shortsword.prefab", DataAssetName = "Wep_Shortsword.asset",
                TargetSize = 0.65f, VisualEuler = new Vector3(-32f, 82f, 10f), RootLocalPos = new Vector3(0.36f, -0.28f, 0.52f)
            },
            new WeaponMap
            {
                FbxName = "greatsword.fbx", PrefabName = "VM_Longsword.prefab", DataAssetName = "Wep_Longsword.asset",
                TargetSize = 0.85f, VisualEuler = new Vector3(-38f, 80f, 12f), RootLocalPos = new Vector3(0.38f, -0.30f, 0.55f)
            },
            new WeaponMap
            {
                FbxName = "dagger.fbx", PrefabName = "VM_Dagger.prefab", DataAssetName = "Wep_Dagger.asset",
                TargetSize = 0.45f, VisualEuler = new Vector3(-28f, 84f, 8f), RootLocalPos = new Vector3(0.34f, -0.26f, 0.48f)
            },
            new WeaponMap
            {
                FbxName = "axe.fbx", PrefabName = "VM_Axe.prefab", DataAssetName = "Wep_Axe.asset",
                TargetSize = 0.65f, VisualEuler = new Vector3(-30f, 82f, 10f), RootLocalPos = new Vector3(0.36f, -0.28f, 0.52f)
            },
            new WeaponMap
            {
                FbxName = "bow.fbx", PrefabName = "VM_Bow.prefab", DataAssetName = "Wep_Bow.asset",
                TargetSize = 0.75f, VisualEuler = new Vector3(0f, 90f, 15f), RootLocalPos = new Vector3(0.30f, -0.18f, 0.52f)
            }
        };

        [MenuItem("Tools/Colosseum/Setup Weapons From Models")]
        public static void SetupAll()
        {
            int weaponCount = SetupWeapons();
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[WeaponAndBossSetupTool] Done! Configured {weaponCount} weapon(s).");
        }

        private static int SetupWeapons()
        {
            EnsureFolder("Assets/_Project/Art/Materials/Weapons");
            EnsureFolder("Assets/_Project/Prefabs/Weapons");

            Material weaponMat = GetOrCreateUrpLitMaterial(
                "Assets/_Project/Art/Materials/Weapons/matWeapon.mat",
                "Assets/_Project/Art/Textures/Weapon_lambert2_BaseColor.png");

            int count = 0;
            foreach (WeaponMap map in WeaponMaps)
            {
                string fbxPath = $"Assets/_Project/Art/Models/Weapons/{map.FbxName}";
                GameObject modelAsset = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (modelAsset == null)
                {
                    Debug.LogWarning($"[WeaponAndBossSetupTool] Missing weapon model: {fbxPath}");
                    continue;
                }

                GameObject root = new GameObject(Path.GetFileNameWithoutExtension(map.PrefabName));
                root.transform.localPosition = map.RootLocalPos;

                GameObject visual = (GameObject)PrefabUtility.InstantiatePrefab(modelAsset);
                visual.transform.SetParent(root.transform, false);
                visual.transform.localRotation = Quaternion.Euler(map.VisualEuler);

                // Strip colliders & apply material / shadow-off
                foreach (Collider col in visual.GetComponentsInChildren<Collider>(true))
                {
                    Object.DestroyImmediate(col);
                }

                Bounds bounds = CalculateWorldBounds(visual);
                float maxDim = Mathf.Max(bounds.size.x, Mathf.Max(bounds.size.y, bounds.size.z));
                if (maxDim > 0.0001f)
                {
                    float scaleFactor = map.TargetSize / maxDim;
                    visual.transform.localScale *= scaleFactor;
                }

                // Re-center visual on root origin after scaling
                bounds = CalculateWorldBounds(visual);
                visual.transform.position -= bounds.center;

                foreach (Renderer rend in visual.GetComponentsInChildren<Renderer>(true))
                {
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                    if (weaponMat != null)
                    {
                        Material[] mats = new Material[rend.sharedMaterials.Length];
                        for (int i = 0; i < mats.Length; i++) mats[i] = weaponMat;
                        rend.sharedMaterials = mats;
                    }
                }

                string prefabPath = $"Assets/_Project/Prefabs/Weapons/{map.PrefabName}";
                GameObject savedPrefab = PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                Object.DestroyImmediate(root);

                string dataPath = $"Assets/_Project/Data/Weapons/{map.DataAssetName}";
                WeaponDataSO data = AssetDatabase.LoadAssetAtPath<WeaponDataSO>(dataPath);
                if (data != null && savedPrefab != null)
                {
                    SerializedObject so = new SerializedObject(data);
                    so.FindProperty("viewmodelPrefab").objectReferenceValue = savedPrefab;
                    so.ApplyModifiedPropertiesWithoutUndo();
                    EditorUtility.SetDirty(data);
                    count++;
                }
            }

            return count;
        }

        private static Material GetOrCreateUrpLitMaterial(string matPath, string texPath)
        {
            Material mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null)
            {
                Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
                if (urpLit == null) urpLit = Shader.Find("Standard");
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, matPath);
            }

            Texture2D tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
            if (tex != null)
            {
                mat.SetTexture("_BaseMap", tex);
                mat.color = Color.white;
                EditorUtility.SetDirty(mat);
            }

            return mat;
        }

        private static Bounds CalculateWorldBounds(GameObject go)
        {
            Renderer[] rends = go.GetComponentsInChildren<Renderer>(true);
            if (rends.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
            Bounds b = rends[0].bounds;
            for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
            return b;
        }

        private static void EnsureFolder(string path)
        {
            string[] parts = path.Split('/');
            string current = parts[0];
            for (int i = 1; i < parts.Length; i++)
            {
                string next = $"{current}/{parts[i]}";
                if (!AssetDatabase.IsValidFolder(next))
                {
                    AssetDatabase.CreateFolder(current, parts[i]);
                }
                current = next;
            }
        }
    }
}
