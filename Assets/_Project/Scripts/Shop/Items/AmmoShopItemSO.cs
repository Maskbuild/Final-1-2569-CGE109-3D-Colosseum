using Colosseum.Weapons;
using UnityEngine;

namespace Colosseum.Shop
{
    /// <summary>
    /// Shop item that grants arrow ammo to WeaponInventory.
    /// </summary>
    [CreateAssetMenu(fileName = "ShopItem_Arrows", menuName = "Colosseum/Shop/Ammo Item")]
    public class AmmoShopItemSO : ShopItemSO
    {
        [Header("Ammo")]
        [SerializeField] [Min(1)] private int arrowAmount = 10;
        [SerializeField] private bool onlyShowIfBowOwned = false;

        public override string CategoryLabel => "AMMO";

        public override bool CanAppearInShop(ShopContext context, int purchasedCountThisRun)
        {
            if (onlyShowIfBowOwned && context?.WeaponInventory != null && !context.WeaponInventory.HasWeapon(WeaponType.Bow))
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

            if (context.WeaponInventory == null)
            {
                blockReason = "UNAVAILABLE";
                return false;
            }

            return true;
        }

        public override bool ApplyPurchase(ShopContext context)
        {
            if (context?.WeaponInventory == null)
            {
                return false;
            }

            context.WeaponInventory.AddArrows(arrowAmount);
            return true;
        }
    }
}
