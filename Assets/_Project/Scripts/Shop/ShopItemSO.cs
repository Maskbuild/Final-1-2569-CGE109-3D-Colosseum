using UnityEngine;

namespace Colosseum.Shop
{
    /// <summary>
    /// Extensible base ScriptableObject for any item sold in the Colosseum Shop.
    /// Subclass this to add new item types (weapons, consumables, stat upgrades, perks, etc.).
    /// </summary>
    public abstract class ShopItemSO : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string itemId = "item_id";
        [SerializeField] private string displayName = "New Item";
        [SerializeField] [TextArea(2, 3)] private string description = "Item effect description.";
        [SerializeField] private Sprite icon;
        [SerializeField] private string categoryLabel = "ITEM";
        [SerializeField] private Color accentColor = new Color(0.85f, 0.65f, 0.25f, 1f);

        [Header("Pricing & Availability")]
        [SerializeField] [Min(0)] private int basePrice = 25;
        [Tooltip("0 = unlimited purchases per run. 1 = unique/one-time per run.")]
        [SerializeField] [Min(0)] private int maxPurchasesPerRun = 0;
        [Tooltip("Minimum wave reached before this item can appear in the shop (0 = available from start).")]
        [SerializeField] [Min(0)] private int minWaveRequired = 0;

        public virtual string ItemId => string.IsNullOrWhiteSpace(itemId) ? name : itemId;
        public virtual string DisplayName => displayName;
        public virtual string Description => description;
        public virtual Sprite Icon => icon;
        public virtual string CategoryLabel => categoryLabel;
        public virtual Color AccentColor => accentColor;
        public int BasePrice => basePrice;
        public int MaxPurchasesPerRun => maxPurchasesPerRun;
        public int MinWaveRequired => minWaveRequired;

        /// <summary>
        /// Returns the Gold cost for this item (override for wave-scaling or repeat-purchase scaling).
        /// </summary>
        public virtual int GetPrice(ShopContext context, int purchasedCountThisRun)
        {
            return Mathf.Max(0, basePrice);
        }

        /// <summary>
        /// Controls whether this item is eligible to be rolled into the shop's current 4-card stock.
        /// </summary>
        public virtual bool CanAppearInShop(ShopContext context, int purchasedCountThisRun)
        {
            if (maxPurchasesPerRun > 0 && purchasedCountThisRun >= maxPurchasesPerRun)
            {
                return false;
            }

            if (context != null && context.CurrentWave < minWaveRequired)
            {
                return false;
            }

            return true;
        }

        /// <summary>
        /// Validates item-specific purchase rules (excluding Gold check, which ShopManager handles).
        /// Return false and provide a short UI reason (e.g. "OWNED", "HP FULL") to block purchase.
        /// </summary>
        public virtual bool CanPurchase(ShopContext context, int purchasedCountThisRun, out string blockReason)
        {
            if (maxPurchasesPerRun > 0 && purchasedCountThisRun >= maxPurchasesPerRun)
            {
                blockReason = "MAXED";
                return false;
            }

            blockReason = string.Empty;
            return context != null;
        }

        /// <summary>
        /// Applies the item's effect to the player. Return true if the effect succeeded.
        /// </summary>
        public abstract bool ApplyPurchase(ShopContext context);
    }
}
