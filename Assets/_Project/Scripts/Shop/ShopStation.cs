using Colosseum.Core;
using UnityEngine;

namespace Colosseum.Shop
{
    /// <summary>
    /// Interactable Lobby Shop counter/station.
    /// Highlights with a white silhouette when looked at and opens ShopManager on Interact [E].
    /// </summary>
    public class ShopStation : MonoBehaviour, IInteractable
    {
        [Header("Interaction")]
        [SerializeField] private string interactPrompt = "Open Shop";
        [SerializeField] private ShopManager shopManager;
        [SerializeField] private InteractHighlight[] highlights;

        public string InteractPrompt => interactPrompt;
        public bool CanInteract => shopManager != null && !shopManager.IsOpen;

        private void Awake()
        {
            if (shopManager == null)
            {
                shopManager = FindAnyObjectByType<ShopManager>();
            }

            if (highlights == null || highlights.Length == 0)
            {
                highlights = GetComponentsInChildren<InteractHighlight>(true);
            }
        }

        public void OnFocusChanged(bool isFocused)
        {
            if (highlights == null) return;
            foreach (InteractHighlight highlight in highlights)
            {
                if (highlight != null)
                {
                    highlight.SetHighlighted(isFocused);
                }
            }
        }

        public void Interact(GameObject interactor)
        {
            if (shopManager == null)
            {
                shopManager = FindAnyObjectByType<ShopManager>();
            }

            if (shopManager != null)
            {
                OnFocusChanged(false);
                shopManager.OpenShop(interactor);
            }
            else
            {
                Debug.LogWarning("[ShopStation] No ShopManager found in scene.", this);
            }
        }
    }
}
