using System;
using UnityEngine;

namespace Colosseum.Core
{
    /// <summary>
    /// Allows dragging a Unity SceneAsset directly into an Inspector slot
    /// while storing its sceneName string safely for runtime SceneManager.LoadScene.
    /// </summary>
    [Serializable]
    public class SceneField
    {
        [SerializeField] private UnityEngine.Object sceneAsset;
        [SerializeField] private string sceneName = string.Empty;

        public string SceneName => sceneName;
        public bool IsValid => !string.IsNullOrWhiteSpace(sceneName);

        public SceneField() { }

        public SceneField(string defaultSceneName)
        {
            sceneName = defaultSceneName;
        }
    }
}
