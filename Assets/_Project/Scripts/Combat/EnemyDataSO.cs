using PixelFrontier.Inventory;
using PixelFrontier.Player;
using UnityEngine;

namespace PixelFrontier.Combat
{
    [CreateAssetMenu(menuName = "PixelFrontier/EnemyData")]
    public class EnemyDataSO : ScriptableObject
    {
        public string enemyId;
        public string displayName;
        public GameObject prefab;
        public int maxHP = 30;
        public int defense = 1;
        public int attackDamage = 12;
        public float moveSpeed = 2.5f;
        public ItemDataSO dropItem;
        public int minDrops = 1;
        public int maxDrops = 2;
        public int goldDrop = 5;

        [Header("Phase 4: Status Effect & Pet Egg")]
        public bool inflictsStatus;
        public StatusEffectType statusEffect;
        [Range(0f, 1f)] public float statusApplyChance = 0.5f;
        public GameObject eggPickupPrefab;
        [Range(0f, 1f)] public float eggDropChance = 0.12f;
    }
}
