using UnityEngine;

namespace Colosseum.Enemies
{
    /// <summary>
    /// Tuning and drop configuration for an enemy archetype.
    /// </summary>
    [CreateAssetMenu(fileName = "Enemy_New", menuName = "Colosseum/Enemy Data")]
    public class EnemyDataSO : ScriptableObject
    {
        [Header("Identity")]
        public string EnemyName = "Cultist";
        public EnemyArchetype Archetype = EnemyArchetype.Melee;
        public bool IsBoss;

        [Header("Vitals & Movement")]
        [Min(1f)] public float MaxHealth = 60f;
        [Min(0.5f)] public float MoveSpeed = 4.5f;
        [Min(0.2f)] public float StoppingDistance = 1.6f;
        [Min(0f)] public float PreferredMinDistance = 0f;
        [Range(0f, 1f)] public float KnockbackResistance = 0f;

        [Header("Combat")]
        [Min(0.2f)] public float AttackRange = 2.0f;
        [Min(0f)] public float AttackDamage = 15f;
        [Min(0.1f)] public float AttackCooldown = 1.2f;
        [Min(0f)] public float AttackWindup = 0.28f;

        [Header("Drops (Enemy-Drop Exclusive Arrows)")]
        [Min(0)] public int GoldReward = 10;
        [Range(0f, 1f)] public float ArrowDropChance = 0.35f;
        [Min(0)] public int MinArrowDrop = 1;
        [Min(0)] public int MaxArrowDrop = 3;

        [Header("3D Model / Prefab (Optional)")]
        [Tooltip("Assign a full Enemy Prefab or a 3D Model Prefab. Leave empty to use the prototype Capsule.")]
        public GameObject EnemyPrefab;

        [Header("Placeholder Visuals (Prototype)")]
        public Color PlaceholderColor = new Color(0.75f, 0.2f, 0.2f);
        public Vector3 PlaceholderScale = Vector3.one;
    }
}
