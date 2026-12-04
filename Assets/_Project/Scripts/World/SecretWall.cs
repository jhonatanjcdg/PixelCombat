using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using UnityEngine;

namespace PixelFrontier.World
{
    /// <summary>
    /// Cracked secret wall on the far right of 02_TownHub (GDD §5.1).
    /// Breakable only when the player possesses the Wall Breaker Hammer (Martillo Rompemuros).
    /// </summary>
    public sealed class SecretWall : MonoBehaviour, IDamageable, IInteractable
    {
        public const string RequiredHammerItemId = "wall_breaker_hammer";

        [SerializeField] private int maxHP = 40;
        [SerializeField] private GameObject[] objectsToReveal;

        private int _currentHP;
        private bool _broken;

        public bool IsAlive => !_broken && _currentHP > 0;
        public int Defense => 0;
        public float KnockbackResist => 1f;
        public DamageTargetType TargetType => DamageTargetType.ResourceNode;
        public Vector3 HitPopupPosition => transform.position + new Vector3(0f, 1.5f, 0f);
        public string InteractPrompt => HasWallBreakerHammer()
            ? "[E] Derribar Muro Secreto (Martillo)"
            : "Muro Agrietado (Requiere Martillo Rompemuros)";
        public Transform Transform => transform;

        private void Awake()
        {
            _currentHP = maxHP;
        }

        private void Start()
        {
            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null && GameManager.Instance.CurrentSaveData.secretWallBroken)
            {
                ApplyBrokenState(saveProgress: false);
            }
            else
            {
                SetRevealedObjectsActive(false);
            }
        }

        public DamageResult TakeDamage(in DamageInfo damageInfo)
        {
            if (!IsAlive) return new DamageResult(0, false, false);

            if (!HasWallBreakerHammer())
            {
                EventBus.Publish(new InteractPromptChangedEvent(true, "Requiere Martillo Rompemuros (Jefe Día 6)"));
                return new DamageResult(0, false, false);
            }

            int dmg = Mathf.Max(1, damageInfo.RawAttackerAtk);
            _currentHP = Mathf.Max(0, _currentHP - dmg);
            EventBus.Publish(new DamageDealtEvent(HitPopupPosition, dmg, false, false));

            bool killed = _currentHP <= 0;
            if (killed)
            {
                ApplyBrokenState(saveProgress: true);
            }

            return new DamageResult(dmg, false, killed);
        }

        public void Interact(GameObject interactor)
        {
            if (_broken || !HasWallBreakerHammer()) return;
            ApplyBrokenState(saveProgress: true);
        }

        public static bool HasWallBreakerHammer()
        {
            if (EquipmentManager.Instance != null)
            {
                ItemDataSO w = EquipmentManager.Instance.GetEquipped(EquipmentSlot.Weapon);
                ItemDataSO t = EquipmentManager.Instance.GetEquipped(EquipmentSlot.Tool);
                if ((w != null && w.itemId == RequiredHammerItemId) || (t != null && t.itemId == RequiredHammerItemId))
                {
                    return true;
                }
            }

            return InventoryManager.Instance != null && InventoryManager.Instance.GetItemCount(RequiredHammerItemId) > 0;
        }

        private void ApplyBrokenState(bool saveProgress)
        {
            _broken = true;
            _currentHP = 0;

            if (saveProgress && GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                GameManager.Instance.CurrentSaveData.secretWallBroken = true;
                GameManager.Instance.SaveGame();
            }

            SetRevealedObjectsActive(true);
            gameObject.SetActive(false);
        }

        private void SetRevealedObjectsActive(bool active)
        {
            if (objectsToReveal == null) return;
            for (int i = 0; i < objectsToReveal.Length; i++)
            {
                if (objectsToReveal[i] != null)
                {
                    objectsToReveal[i].SetActive(active);
                }
            }
        }
    }
}
