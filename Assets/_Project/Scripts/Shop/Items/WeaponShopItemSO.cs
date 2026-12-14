using Colosseum.Weapons;
using UnityEngine;

namespace Colosseum.Shop
{
    /// <summary>
    /// Shop item that grants a WeaponDataSO to the player's WeaponInventory.
    /// Automatically pulls name, icon, description, and price from WeaponDataSO unless overridden.
    /// </summary>
    [CreateAssetMenu(fileName = "ShopItem_Weapon", menuName = "Colosseum/Shop/Weapon Item")]
    public class WeaponShopItemSO : ShopItemSO
    {
        [Header("Weapon Target")]
        [SerializeField] private WeaponDataSO weaponData;
        [SerializeField] private bool autoEquipOnPurchase = true;
        [SerializeField] private bool useWeaponDataPrice = true;

        public WeaponDataSO WeaponData => weaponData;

        public override string ItemId =>
            weaponData != null ? $"wep_{weaponData.WeaponId}" : base.ItemId;

        public override string DisplayName =>
            weaponData != null && !string.IsNullOrWhiteSpace(weaponData.DisplayName)
                ? weaponData.DisplayName
                : base.DisplayName;

        public override string Description =>
            weaponData != null && !string.IsNullOrWhiteSpace(weaponData.Description)
                ? weaponData.Description
                : base.Description;

        public override Sprite Icon =>
            weaponData != null && weaponData.Icon != null ? weaponData.Icon : base.Icon;

        public override string CategoryLabel => "WEAPON";

        public override int GetPrice(ShopContext context, int purchasedCountThisRun)
        {
            if (useWeaponDataPrice && weaponData != null)
            {
                return Mathf.Max(0, weaponData.ShopPrice);
            }

            return base.GetPrice(context, purchasedCountThisRun);
        }

        public override bool CanAppearInShop(ShopContext context, int purchasedCountThisRun)
        {
            if (weaponData == null) return false;
            if (context != null && context.WeaponInventory != null && context.WeaponInventory.HasWeapon(weaponData))
            {
                return false;
            }

            return base.CanAppearInShop(context, purchasedCountThisRun);
        }

        public override bool CanPurchase(ShopContext context, int purchasedCountThisRun, out string blockReason)
        {
            if (!base.CanPurchase(context, purchasedCountThisRun, out blockReason))
            {
                return false;
            }

            if (weaponData == null || context.WeaponInventory == null)
            {
                blockReason = "UNAVAILABLE";
                return false;
            }

            if (context.WeaponInventory.HasWeapon(weaponData))
            {
                blockReason = "OWNED";
                return false;
            }

            return true;
        }

        public override bool ApplyPurchase(ShopContext context)
        {
            if (weaponData == null || context?.WeaponInventory == null)
            {
                return false;
            }

            return context.WeaponInventory.AddWeapon(weaponData, autoEquipOnPurchase);
        }
    }
}
