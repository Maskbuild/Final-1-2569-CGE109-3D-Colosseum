using UnityEngine;

namespace Colosseum.Weapons
{
    /// <summary>
    /// ScriptableObject defining stats, shop metadata, and viewmodel prefab for a weapon.
    /// </summary>
    [CreateAssetMenu(fileName = "WeaponData", menuName = "Colosseum/Weapon Data")]
    public class WeaponDataSO : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string weaponId = "longsword";
        [SerializeField] private WeaponType weaponType = WeaponType.Longsword;
        [SerializeField] private string displayName = "Longsword";
        [SerializeField] [TextArea(2, 3)] private string description;
        [SerializeField] private Sprite icon;

        [Header("Shop & Progression")]
        [SerializeField] private int shopPrice = 50;
        [SerializeField] private bool isStarterWeapon = false;

        [Header("Combat Stats")]
        [SerializeField] private float damage = 25f;
        [SerializeField] private float attackCooldown = 0.55f;
        [SerializeField] private float range = 2.8f;
        [SerializeField] private float hitRadius = 0.45f;
        [SerializeField] [Range(-1f, 1f)] private float lifestealRatio = -1f;
        [SerializeField] private float secondaryCooldown = 1.5f;

        [Header("Visuals")]
        [SerializeField] private GameObject viewmodelPrefab;
        [SerializeField] private Color placeholderColor = Color.gray;

        public string WeaponId => weaponId;
        public WeaponType WeaponType => weaponType;
        public string DisplayName => displayName;
        public string Description => description;
        public Sprite Icon => icon;

        public int ShopPrice => shopPrice;
        public bool IsStarterWeapon => isStarterWeapon;

        public float Damage => damage;
        public float AttackCooldown => attackCooldown;
        public float Range => range;
        public float HitRadius => hitRadius;
        public float LifestealRatio => lifestealRatio;
        public float SecondaryCooldown => secondaryCooldown;

        public GameObject ViewmodelPrefab => viewmodelPrefab;
        public Color PlaceholderColor => placeholderColor;
    }
}
