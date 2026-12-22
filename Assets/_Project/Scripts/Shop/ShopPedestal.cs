using Colosseum.Core;
using Colosseum.Core.Run;
using Colosseum.Player;
using UnityEngine;

namespace Colosseum.Shop
{
    /// <summary>
    /// World-space buyable Shop item/pedestal placed directly in the Lobby.
    /// Look at it to highlight white + see "[E] Item (Price G)", press E to buy immediately with no popup UI.
    /// Supports either a fixed ShopItemSO or a dynamic slot (0-3) from ShopManager.
    /// </summary>
    public class ShopPedestal : MonoBehaviour, IInteractable
    {
        [Header("Item Source")]
        [Tooltip("Assign a specific ShopItemSO here, OR leave empty to pull from ShopManager slot index.")]
        [SerializeField] private ShopItemSO fixedItem;
        [SerializeField] [Range(0, 7)] private int shopSlotIndex = 0;
        [SerializeField] private ShopManager shopManager;

        [Header("Visuals & Highlight")]
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private bool hideVisualWhenUnavailable = true;
        [SerializeField] private float rotateSpeed = 35f;
        [SerializeField] private InteractHighlight[] highlights;

        private bool _fixedSold;
        private int _fixedPurchasesThisRun;
        private Vector3 _visualBaseLocalPos;

        public string InteractPrompt
        {
            get
            {
                ShopItemSO item = GetActiveItem(out bool isSold);
                if (item == null) return "Empty";
                if (isSold) return $"{item.DisplayName} (SOLD)";

                ShopContext ctx = EnsureContext(null);
                int bought = fixedItem != null ? _fixedPurchasesThisRun : shopManager.GetPurchasedCount(item);
                int price = item.GetPrice(ctx, bought);

                if (!item.CanPurchase(ctx, bought, out string blockReason))
                {
                    return $"{item.DisplayName} ({blockReason})";
                }

                if (ctx.Wallet != null && ctx.Wallet.Gold < price)
                {
                    return $"{item.DisplayName} - {price} G (Need Gold)";
                }

                return price > 0 ? $"Buy {item.DisplayName} ({price} G)" : $"Take {item.DisplayName}";
            }
        }

        public bool CanInteract => GetActiveItem(out bool isSold) != null && !isSold;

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

            if (visualRoot != null)
            {
                _visualBaseLocalPos = visualRoot.transform.localPosition;
            }
        }

        private void OnEnable()
        {
            if (shopManager != null)
            {
                shopManager.OnOffersUpdated += RefreshVisualState;
            }

            if (RunManager.HasInstance)
            {
                RunManager.Instance.OnRunReset += HandleRunReset;
            }

            RefreshVisualState();
        }

        private void Start()
        {
            if (RunManager.HasInstance)
            {
                RunManager.Instance.OnRunReset -= HandleRunReset;
                RunManager.Instance.OnRunReset += HandleRunReset;
            }

            RefreshVisualState();
        }

        private void OnDisable()
        {
            if (shopManager != null)
            {
                shopManager.OnOffersUpdated -= RefreshVisualState;
            }

            if (RunManager.HasInstance)
            {
                RunManager.Instance.OnRunReset -= HandleRunReset;
            }
        }

        private void Update()
        {
            if (visualRoot != null && visualRoot.activeSelf && rotateSpeed != 0f)
            {
                visualRoot.transform.Rotate(Vector3.up, rotateSpeed * Time.deltaTime, Space.World);
                visualRoot.transform.localPosition = _visualBaseLocalPos + Vector3.up * (Mathf.Sin(Time.time * 2.4f) * 0.05f);
            }
        }

        public void OnFocusChanged(bool isFocused)
        {
            if (highlights == null) return;
            foreach (InteractHighlight h in highlights)
            {
                if (h != null) h.SetHighlighted(isFocused);
            }
        }

        public void Interact(GameObject interactor)
        {
            if (fixedItem == null)
            {
                if (shopManager != null && shopManager.TryBuyOffer(shopSlotIndex, out _))
                {
                    RefreshVisualState();
                }
                return;
            }

            if (_fixedSold) return;

            ShopContext ctx = EnsureContext(interactor);
            int price = fixedItem.GetPrice(ctx, _fixedPurchasesThisRun);

            if (!fixedItem.CanPurchase(ctx, _fixedPurchasesThisRun, out _)) return;
            if (ctx.Wallet == null || !ctx.Wallet.TrySpendGold(price)) return;

            if (!fixedItem.ApplyPurchase(ctx))
            {
                ctx.Wallet.AddGold(price);
                return;
            }

            _fixedPurchasesThisRun++;
            if (fixedItem.MaxPurchasesPerRun > 0 && _fixedPurchasesThisRun >= fixedItem.MaxPurchasesPerRun)
            {
                _fixedSold = true;
            }

            RefreshVisualState();
        }

        private void HandleRunReset()
        {
            _fixedSold = false;
            _fixedPurchasesThisRun = 0;
            RefreshVisualState();
        }

        private void RefreshVisualState()
        {
            if (visualRoot == null) return;
            ShopItemSO item = GetActiveItem(out bool isSold);
            bool visible = item != null && (!hideVisualWhenUnavailable || !isSold);
            visualRoot.SetActive(visible);
        }

        private ShopItemSO GetActiveItem(out bool isSold)
        {
            if (fixedItem != null)
            {
                isSold = _fixedSold;
                return fixedItem;
            }

            if (shopManager != null &&
                shopSlotIndex >= 0 &&
                shopSlotIndex < shopManager.CurrentOffers.Count)
            {
                ShopManager.ShopOffer offer = shopManager.CurrentOffers[shopSlotIndex];
                if (offer != null)
                {
                    isSold = offer.IsSold;
                    return offer.Item;
                }
            }

            isSold = false;
            return null;
        }

        private ShopContext EnsureContext(GameObject interactor)
        {
            if (shopManager != null && shopManager.Context != null)
            {
                return shopManager.Context;
            }

            PlayerMovement pm = interactor != null
                ? (interactor.GetComponentInParent<PlayerMovement>() ?? FindAnyObjectByType<PlayerMovement>())
                : FindAnyObjectByType<PlayerMovement>();

            GameObject player = pm != null ? pm.gameObject : interactor;
            PlayerWallet wallet = player != null ? player.GetComponentInChildren<PlayerWallet>() : null;
            PlayerHealth health = player != null ? player.GetComponentInChildren<PlayerHealth>() : null;
            Weapons.WeaponInventory inv = player != null ? player.GetComponentInChildren<Weapons.WeaponInventory>() : null;
            return new ShopContext(player, wallet, health, inv, FindAnyObjectByType<Core.Wave.WaveManager>(), shopManager);
        }
    }
}
