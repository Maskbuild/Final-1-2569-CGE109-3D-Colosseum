using UnityEngine;

namespace Colosseum.Core
{
    /// <summary>
    /// Shared contract for all look-at interactable objects (WarpPortals, Shop counters, Doors, etc.).
    /// </summary>
    public interface IInteractable
    {
        string InteractPrompt { get; }
        bool CanInteract { get; }
        void OnFocusChanged(bool isFocused);
        void Interact(GameObject interactor);
    }
}
