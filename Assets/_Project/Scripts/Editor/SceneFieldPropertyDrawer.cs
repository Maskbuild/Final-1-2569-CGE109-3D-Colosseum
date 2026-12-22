using Colosseum.Core;
using UnityEditor;
using UnityEngine;

namespace Colosseum.EditorTools
{
    [CustomPropertyDrawer(typeof(SceneField))]
    public class SceneFieldPropertyDrawer : PropertyDrawer
    {
        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            SerializedProperty sceneAssetProp = property.FindPropertyRelative("sceneAsset");
            SerializedProperty sceneNameProp = property.FindPropertyRelative("sceneName");

            position = EditorGUI.PrefixLabel(position, GUIUtility.GetControlID(FocusType.Passive), label);
            if (sceneAssetProp != null)
            {
                EditorGUI.BeginChangeCheck();
                Object newScene = EditorGUI.ObjectField(position, sceneAssetProp.objectReferenceValue, typeof(SceneAsset), false);
                if (EditorGUI.EndChangeCheck())
                {
                    sceneAssetProp.objectReferenceValue = newScene;
                    if (sceneNameProp != null)
                    {
                        sceneNameProp.stringValue = newScene != null ? newScene.name : string.Empty;
                    }
                }
            }

            EditorGUI.EndProperty();
        }
    }
}
