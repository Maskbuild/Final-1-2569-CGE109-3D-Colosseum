using UnityEngine;

namespace Colosseum.Shop
{
    /// <summary>
    /// Roguelike upgrade item that increases the player's Max Health for the current run.
    /// </summary>
    [CreateAssetMenu(fileName = "ShopItem_MaxHealth", menuName = "Colosseum/Shop/Max Health Upgrade")]
    public class MaxHealthShopItemSO : ShopItemSO
    {
        [Header("Upgrade")]
        [SerializeField] [Min(1f)] private float maxHealthBonus = 25f;
        [SerializeField] private bool healBonusAmount = true;
        [SerializeField] [Min(0)] private int priceIncreasePerPurchase = 15;

        public override string CategoryLabel => "UPGRADE";

        public override int GetPrice(ShopContext context, int purchasedCountThisRun)
        {
            return BasePrice + Mathf.Max(0, purchasedCountThisRun) * priceIncreasePerPurchase;
        }

        public override bool CanPurchase(ShopContext context, int purchasedCountThisRun, out string blockReason)
        {
            if (!base.CanPurchase(context, purchasedCountThisRun, out blockReason))
            {
                return false;
            }

            if (context.Health == null || !context.Health.IsAlive)
            {
                blockReason = "UNAVAILABLE";
                return false;
            }

            return true;
        }

        public override bool ApplyPurchase(ShopContext context)
        {
            if (context?.Health == null)
            {
                return false;
            }

            context.Health.IncreaseMaxHealth(maxHealthBonus, healBonusAmount);
            return true;
        }
    }
}
