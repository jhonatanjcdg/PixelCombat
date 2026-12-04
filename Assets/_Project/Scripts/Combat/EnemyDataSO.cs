using PixelFrontier.Inventory;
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
    }
}
