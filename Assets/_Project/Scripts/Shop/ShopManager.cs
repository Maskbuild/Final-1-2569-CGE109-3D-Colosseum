using System;
using System.Collections.Generic;
using Colosseum.Core;
using Colosseum.Core.Run;
using Colosseum.Core.Wave;
using Colosseum.Player;
using Colosseum.Weapons;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Colosseum.Shop
{
    /// <summary>
    /// Manages the Lobby Shop stock (4-card offers), Gold transactions, rerolls,
    /// per-run purchase tracking, and player input/cursor state while browsing.
    /// </summary>
    public class ShopManager : MonoBehaviour
    {
        [Serializable]
        public sealed class ShopOffer
        {
            public ShopItemSO Item;
            public bool IsSold;
        }

        [Header("Catalog & Stock")]
        [SerializeField] private List<ShopItemSO> itemCatalog = new();
        [SerializeField] [Range(1, 8)] private int offersPerRefresh = 4;
        [SerializeField] [Min(0)] private int rerollCost = 15;
        [SerializeField] private bool autoRefreshOnWaveCleared = true;
        [SerializeField] private bool closeOnEscapeOrTab = true;

        [Header("Optional Scene References")]
        [SerializeField] private GameObject playerObject;
        [SerializeField] private WaveManager waveManager;

        [Header("Debug")]
        [SerializeField] private bool debugLogs = true;

        public event Action OnShopOpened;
        public event Action OnShopClosed;
        public event Action OnOffersUpdated;
        public event Action<ShopItemSO, int> OnItemPurchased;

        public bool IsOpen { get; private set; }
        public int RerollCost => rerollCost;
        public IReadOnlyList<ShopOffer> CurrentOffers => _currentOffers;
        public ShopContext Context => EnsureContext();

        private readonly List<ShopOffer> _currentOffers = new();
        private readonly Dictionary<ShopItemSO, int> _purchasedThisRun = new();
        private readonly List<MonoBehaviour> _disabledWhileOpen = new();

        private PlayerWallet _wallet;
        private PlayerHealth _health;
        private WeaponInventory _weaponInventory;
        private ShopContext _context;

        private void Awake()
        {
            ResolveReferences();
        }

        private void OnEnable()
        {
            ResolveReferences();

            if (waveManager != null)
            {
                waveManager.OnWaveCleared += HandleWaveCleared;
            }

            if (RunManager.HasInstance)
            {
                RunManager.Instance.OnRunReset += HandleRunReset;
            }
        }

        private void Start()
        {
            if (RunManager.HasInstance)
            {
                RunManager.Instance.OnRunReset -= HandleRunReset;
                RunManager.Instance.OnRunReset += HandleRunReset;
            }

            RefreshOffers();
        }

        private void OnDisable()
        {
            if (waveManager != null)
            {
                waveManager.OnWaveCleared -= HandleWaveCleared;
            }

            if (RunManager.HasInstance)
            {
                RunManager.Instance.OnRunReset -= HandleRunReset;
            }

            if (IsOpen)
            {
                CloseShop();
            }
        }

        private void Update()
        {
            if (!IsOpen || !closeOnEscapeOrTab || Keyboard.current == null)
            {
                return;
            }

            if (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.tabKey.wasPressedThisFrame)
            {
                CloseShop();
            }
        }

        public void OpenShop(GameObject interactor = null)
        {
            if (IsOpen) return;

            if (interactor != null)
            {
                playerObject = interactor;
                _context = null;
            }

            ResolveReferences();
            if (_currentOffers.Count == 0)
            {
                RefreshOffers();
            }

            IsOpen = true;
            SetGameplayInputEnabled(false);

            if (InteractPromptUI.HasInstance)
            {
                InteractPromptUI.Instance.Hide();
            }

            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;

            OnOffersUpdated?.Invoke();
            OnShopOpened?.Invoke();

            if (debugLogs)
            {
                Debug.Log("[ShopManager] Shop opened.", this);
            }
        }

        public void CloseShop()
        {
            if (!IsOpen) return;

            IsOpen = false;
            SetGameplayInputEnabled(true);

            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;

            OnShopClosed?.Invoke();

            if (debugLogs)
            {
                Debug.Log("[ShopManager] Shop closed.", this);
            }
        }

        public void RefreshOffers()
        {
            ShopContext ctx = EnsureContext();
            _currentOffers.Clear();

            List<ShopItemSO> eligible = new List<ShopItemSO>();
            foreach (ShopItemSO item in itemCatalog)
            {
                if (item == null) continue;
                int bought = GetPurchasedCount(item);
                if (item.CanAppearInShop(ctx, bought) && !eligible.Contains(item))
                {
                    eligible.Add(item);
                }
            }

            // Fisher-Yates shuffle
            for (int i = eligible.Count - 1; i > 0; i--)
            {
                int j = UnityEngine.Random.Range(0, i + 1);
                (eligible[i], eligible[j]) = (eligible[j], eligible[i]);
            }

            int count = Mathf.Min(offersPerRefresh, eligible.Count);
            for (int i = 0; i < count; i++)
            {
                _currentOffers.Add(new ShopOffer
                {
                    Item = eligible[i],
                    IsSold = false
                });
            }

            OnOffersUpdated?.Invoke();

            if (debugLogs)
            {
                Debug.Log($"[ShopManager] Refreshed {_currentOffers.Count} shop offer(s).", this);
            }
        }

        public bool TryReroll()
        {
            ShopContext ctx = EnsureContext();
            if (ctx.Wallet == null) return false;

            if (rerollCost > 0 && !ctx.Wallet.TrySpendGold(rerollCost))
            {
                if (debugLogs)
                {
                    Debug.Log($"[ShopManager] Reroll failed: need {rerollCost} Gold.", this);
                }
                return false;
            }

            RefreshOffers();
            return true;
        }

        public bool CanBuyOffer(int slotIndex, out int price, out string blockReason)
        {
            price = 0;
            blockReason = string.Empty;

            if (slotIndex < 0 || slotIndex >= _currentOffers.Count)
            {
                blockReason = "INVALID";
                return false;
            }

            ShopOffer offer = _currentOffers[slotIndex];
            if (offer == null || offer.Item == null)
            {
                blockReason = "EMPTY";
                return false;
            }

            if (offer.IsSold)
            {
                blockReason = "SOLD";
                return false;
            }

            ShopContext ctx = EnsureContext();
            int bought = GetPurchasedCount(offer.Item);
            price = offer.Item.GetPrice(ctx, bought);

            if (!offer.Item.CanPurchase(ctx, bought, out blockReason))
            {
                return false;
            }

            if (ctx.Wallet == null || ctx.Wallet.Gold < price)
            {
                blockReason = "NEED GOLD";
                return false;
            }

            return true;
        }

        public bool TryBuyOffer(int slotIndex, out string failReason)
        {
            if (!CanBuyOffer(slotIndex, out int price, out failReason))
            {
                return false;
            }

            ShopOffer offer = _currentOffers[slotIndex];
            ShopContext ctx = EnsureContext();

            if (!ctx.Wallet.TrySpendGold(price))
            {
                failReason = "NEED GOLD";
                return false;
            }

            if (!offer.Item.ApplyPurchase(ctx))
            {
                // Refund if item failed to apply
                ctx.Wallet.AddGold(price);
                failReason = "FAILED";
                return false;
            }

            offer.IsSold = true;
            _purchasedThisRun[offer.Item] = GetPurchasedCount(offer.Item) + 1;

            if (debugLogs)
            {
                Debug.Log($"[ShopManager] Purchased '{offer.Item.DisplayName}' for {price} Gold.", this);
            }

            OnItemPurchased?.Invoke(offer.Item, price);
            OnOffersUpdated?.Invoke();
            return true;
        }

        public int GetPurchasedCount(ShopItemSO item)
        {
            if (item == null) return 0;
            return _purchasedThisRun.TryGetValue(item, out int count) ? count : 0;
        }

        private void HandleWaveCleared(int clearedWave)
        {
            if (autoRefreshOnWaveCleared)
            {
                RefreshOffers();
            }
        }

        private void HandleRunReset()
        {
            _purchasedThisRun.Clear();
            if (IsOpen)
            {
                CloseShop();
            }
            RefreshOffers();
        }

        private ShopContext EnsureContext()
        {
            if (_context == null || _wallet == null)
            {
                ResolveReferences();
            }
            return _context;
        }

        private void ResolveReferences()
        {
            if (playerObject == null)
            {
                PlayerMovement movement = FindAnyObjectByType<PlayerMovement>();
                if (movement != null)
                {
                    playerObject = movement.gameObject;
                }
            }

            if (playerObject != null)
            {
                _wallet = FindPlayerComponent<PlayerWallet>(playerObject);
                _health = FindPlayerComponent<PlayerHealth>(playerObject);
                _weaponInventory = FindPlayerComponent<WeaponInventory>(playerObject);
            }

            if (waveManager == null)
            {
                waveManager = FindAnyObjectByType<WaveManager>();
            }

            _context = new ShopContext(playerObject, _wallet, _health, _weaponInventory, waveManager, this);
        }

        private void SetGameplayInputEnabled(bool enabled)
        {
            if (!enabled)
            {
                _disabledWhileOpen.Clear();
                if (playerObject == null) return;

                DisableIfActive<PlayerMovement>();
                DisableIfActive<PlayerInteractor>();
                DisableIfActive<WeaponController>();
                DisableIfActive<PlayerKick>();
            }
            else
            {
                foreach (MonoBehaviour comp in _disabledWhileOpen)
                {
                    if (comp != null)
                    {
                        comp.enabled = true;
                    }
                }
                _disabledWhileOpen.Clear();
            }
        }

        private void DisableIfActive<T>() where T : MonoBehaviour
        {
            if (playerObject == null) return;
            T comp = FindPlayerComponent<T>(playerObject);
            if (comp != null && comp.enabled)
            {
                comp.enabled = false;
                _disabledWhileOpen.Add(comp);
            }
        }

        private static T FindPlayerComponent<T>(GameObject player) where T : Component
        {
            T comp = player.GetComponentInParent<T>();
            if (comp == null) comp = player.GetComponentInChildren<T>();
            return comp;
        }
    }
}
