using UnityEngine;

namespace Colosseum.Shop
{
    /// <summary>
    /// Consumable shop item that restores player HP (set healAmount <= 0 for a Full Heal).
    /// </summary>
    [CreateAssetMenu(fileName = "ShopItem_Heal", menuName = "Colosseum/Shop/Heal Item")]
    public class HealShopItemSO : ShopItemSO
    {
        [Header("Healing")]
        [Tooltip("HP restored on purchase. Values <= 0 restore HP to full.")]
        [SerializeField] private float healAmount = 40f;

        public override string CategoryLabel => "CONSUMABLE";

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

            if (context.Health.CurrentHealth >= context.Health.MaxHealth - 0.01f)
            {
                blockReason = "HP FULL";
                return false;
            }

            return true;
        }

        public override bool ApplyPurchase(ShopContext context)
        {
            if (context?.Health == null || !context.Health.IsAlive)
            {
                return false;
            }

            float amount = healAmount <= 0f ? context.Health.MaxHealth : healAmount;
            context.Health.Heal(amount);
            return true;
        }
    }
}
