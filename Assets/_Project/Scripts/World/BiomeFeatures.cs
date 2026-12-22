using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Player;
using PixelFrontier.UI;
using UnityEngine;

namespace PixelFrontier.World
{
    public sealed class RestCampfireStation : MonoBehaviour, IInteractable
    {
        [SerializeField] private int healAmount = 40;
        [SerializeField] private int manaAmount = 25;
        [SerializeField] private float cooldownSeconds = 12f;

        private float _cooldownTimer;

        public string InteractPrompt => _cooldownTimer > 0f
            ? "Hoguera reposando..."
            : "[E] Descansar en la Hoguera";
        public Transform Transform => transform;

        private void Update()
        {
            if (_cooldownTimer > 0f) _cooldownTimer -= Time.deltaTime;
        }

        public void Interact(GameObject interactor)
        {
            if (_cooldownTimer > 0f) return;
            GameObject target = interactor != null ? interactor : GameObject.FindWithTag("Player");
            if (target == null) return;

            if (target.TryGetComponent(out PlayerStats stats) && stats.IsAlive)
            {
                stats.Heal(healAmount);
                stats.RestoreMana(manaAmount);
            }
            if (target.TryGetComponent(out StatusEffectHandler status))
            {
                status.CureEffects(StatusEffectMask.Cold | StatusEffectMask.Poison);
            }

            _cooldownTimer = cooldownSeconds;
            AudioManager.Instance?.PlaySFX(SfxId.LevelUp, 0.85f);
            VFXManager.Instance?.SpawnLevelUp(transform.position);
            EventBus.Publish(new FloatingWorldNoticeEvent(transform.position + new Vector3(0f, 1.5f, 0f), "¡Descanso reparador!", new Color(1f, 0.82f, 0.35f, 1f)));
        }
    }

    public sealed class BouncyMushroomPad : MonoBehaviour
    {
        [SerializeField] private float bounceVelocityY = 16.5f;
        [SerializeField] private float retriggerCooldown = 0.2f;

        private float _lastBounceTime = -10f;

        public float BounceVelocityY => bounceVelocityY;

        public bool ApplyBounce(Rigidbody2D rb)
        {
            if (rb == null) return false;
            if (Time.unscaledTime - _lastBounceTime < retriggerCooldown) return false;

            _lastBounceTime = Time.unscaledTime;
            Vector2 v = rb.linearVelocity;
            v.y = Mathf.Max(v.y, bounceVelocityY);
            rb.linearVelocity = v;
            AudioManager.Instance?.PlaySFX(SfxId.Pickup, 1.1f);
            return true;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other == null) return;
            if (other.CompareTag("Player") && other.TryGetComponent(out Rigidbody2D rb))
            {
                ApplyBounce(rb);
            }
        }
    }

    public sealed class BiomeHazardZone : MonoBehaviour
    {
        [SerializeField] private StatusEffectType statusToInflict = StatusEffectType.Poison;
        [SerializeField] private int directDamage = 8;
        [SerializeField] private float cyclePeriod = 5.0f;
        [SerializeField] private float activeDuration = 1.6f;
        [SerializeField] private bool alwaysActive = false;

        private SpriteRenderer _sr;
        private float _timer;
        private float _tickCooldown;
        private bool _isActivePhase;

        public bool IsHazardActive => alwaysActive || _isActivePhase;

        public void Configure(StatusEffectType status, int dmg, bool continuous)
        {
            statusToInflict = status;
            directDamage = Mathf.Max(0, dmg);
            alwaysActive = continuous;
        }

        private void Awake()
        {
            _sr = GetComponent<SpriteRenderer>();
        }

        private void Update()
        {
            if (_tickCooldown > 0f) _tickCooldown -= Time.deltaTime;
            if (alwaysActive)
            {
                _isActivePhase = true;
                return;
            }

            _timer += Time.deltaTime;
            float phase = _timer % Mathf.Max(2f, cyclePeriod);
            float warnStart = Mathf.Max(0f, cyclePeriod - activeDuration - 1.0f);
            bool warning = phase >= warnStart && phase < (cyclePeriod - activeDuration);
            _isActivePhase = phase >= (cyclePeriod - activeDuration);

            if (_sr != null)
            {
                if (_isActivePhase) _sr.color = new Color(1f, 0.28f, 0.12f, 0.85f);
                else if (warning) _sr.color = new Color(1f, 0.78f, 0.20f, 0.65f);
                else _sr.color = new Color(0.45f, 0.22f, 0.18f, 0.35f);
            }
        }

        private void OnTriggerStay2D(Collider2D other)
        {
            if (!IsHazardActive || _tickCooldown > 0f || other == null || !other.CompareTag("Player")) return;
            _tickCooldown = 1.1f;

            if (other.TryGetComponent(out StatusEffectHandler status))
            {
                status.ApplyEffect(statusToInflict);
            }
            if (directDamage > 0 && other.TryGetComponent(out IDamageable dmg) && dmg.IsAlive)
            {
                var info = new DamageInfo(directDamage, 1f, 0f, 1.5f, gameObject);
                dmg.TakeDamage(in info);
            }
        }
    }

    public sealed class SlipperyIceSurface : MonoBehaviour
    {
        [SerializeField] private float slideImpulseX = 1.1f;

        private void OnCollisionStay2D(Collision2D collision)
        {
            if (collision == null || !collision.collider.CompareTag("Player")) return;
            if (collision.collider.TryGetComponent(out Rigidbody2D rb) && Mathf.Abs(rb.linearVelocity.x) > 0.4f)
            {
                rb.AddForce(new Vector2(Mathf.Sign(rb.linearVelocity.x) * slideImpulseX, 0f), ForceMode2D.Force);
            }
        }
    }

    public sealed class RuinSealMechanism : MonoBehaviour, IInteractable
    {
        private GameObject _linkedDoor;
        private bool _activated;

        public bool IsActivated => _activated;
        public string InteractPrompt => _activated ? "Sello Antiguo Activado" : "[E] Activar Sello Antiguo";
        public Transform Transform => transform;

        public void LinkDoor(GameObject door)
        {
            _linkedDoor = door;
        }

        public void Interact(GameObject interactor)
        {
            if (_activated) return;
            _activated = true;

            if (_linkedDoor != null)
            {
                _linkedDoor.SetActive(false);
            }

            if (TryGetComponent(out SpriteRenderer sr))
            {
                sr.color = new Color(0.45f, 1f, 0.85f, 1f);
            }

            AudioManager.Instance?.PlaySFX(SfxId.ChestOpen, 1.0f);
            EventBus.Publish(new FloatingWorldNoticeEvent(transform.position + new Vector3(0f, 1.5f, 0f), "¡Puerta secreta abierta!", new Color(0.55f, 1f, 0.9f, 1f)));
        }
    }

    public sealed class SecretRoomPortalStation : MonoBehaviour, IInteractable
    {
        private Vector3 _destination;
        private string _label = "[E] Entrar a Cámara Secreta";

        public string InteractPrompt => _label;
        public Transform Transform => transform;

        public void Configure(Vector3 destination, string promptLabel)
        {
            _destination = destination;
            _label = promptLabel;
        }

        public void Interact(GameObject interactor)
        {
            GameObject target = interactor != null ? interactor : GameObject.FindWithTag("Player");
            if (target == null) return;
            target.transform.position = _destination;
            AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.9f);
        }
    }

    public sealed class TempBuffShrineStation : MonoBehaviour, IInteractable
    {
        private bool _used;

        public bool IsUsed => _used;
        public string InteractPrompt => _used ? "Santuario Agotado" : "[E] Bendición del Santuario";
        public Transform Transform => transform;

        public void Interact(GameObject interactor)
        {
            if (_used) return;
            _used = true;

            GameObject target = interactor != null ? interactor : GameObject.FindWithTag("Player");
            if (target != null && target.TryGetComponent(out PlayerStats stats) && stats.IsAlive)
            {
                stats.Heal(stats.MaxHP);
                stats.RestoreMana(stats.MaxMP);
            }
            if (target != null && target.TryGetComponent(out StatusEffectHandler status))
            {
                status.CureEffects(StatusEffectMask.Poison | StatusEffectMask.Burn | StatusEffectMask.Cold | StatusEffectMask.Fatigue);
            }

            if (TryGetComponent(out SpriteRenderer sr))
            {
                sr.color = new Color(0.6f, 0.6f, 0.6f, 1f);
            }

            AudioManager.Instance?.PlaySFX(SfxId.LevelUp, 1.0f);
            EventBus.Publish(new FloatingWorldNoticeEvent(transform.position + new Vector3(0f, 1.6f, 0f), "¡Bendición: Vida y Maná restaurados!", new Color(0.6f, 0.95f, 1f, 1f)));
        }
    }

    public sealed class VillagerRescueStation : MonoBehaviour, IInteractable
    {
        private bool _rescued;

        public bool IsRescued => _rescued;
        public string InteractPrompt => _rescued ? "Aldeano a salvo" : "[E] Rescatar Aldeano";
        public Transform Transform => transform;

        public void Interact(GameObject interactor)
        {
            if (_rescued) return;
            _rescued = true;

            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                GameManager.Instance.CurrentSaveData.gold += 75;
                GameManager.Instance.SaveGame();
                EventBus.Publish(new EconomyChangedEvent(
                    GameManager.Instance.CurrentSaveData.gold,
                    GameManager.Instance.CurrentSaveData.survivalTokens,
                    GameManager.Instance.CurrentSaveData.gems));
            }

            AudioManager.Instance?.PlaySFX(SfxId.LevelUp, 0.9f);
            EventBus.Publish(new FloatingWorldNoticeEvent(transform.position + new Vector3(0f, 1.5f, 0f), "¡Gracias! +75 Oro", new Color(1f, 0.88f, 0.35f, 1f)));
        }
    }

    public sealed class EnemyInvasionTrigger : MonoBehaviour
    {
        private EnemyDataSO[] _pool;
        private Transform _worldRoot;
        private bool _triggered;

        public void Configure(EnemyDataSO[] pool, Transform worldRoot)
        {
            _pool = pool;
            _worldRoot = worldRoot;
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (_triggered || other == null || !other.CompareTag("Player")) return;
            if (CoopRuntimeBridge.IsCoopClient) return;
            _triggered = true;

            EventBus.Publish(new FloatingWorldNoticeEvent(transform.position + new Vector3(0f, 2.0f, 0f), "¡Emboscada de enemigos!", new Color(1f, 0.42f, 0.32f, 1f)));
            if (_pool == null || _pool.Length == 0) return;

            for (int i = 0; i < 3; i++)
            {
                EnemyDataSO data = _pool[i % _pool.Length];
                if (data == null || data.prefab == null) continue;
                float offset = (i - 1) * 3.2f;
                Vector3 pos = new(transform.position.x + offset, 0.05f, 0f);
                GameObject spawned = (CoopRuntimeBridge.IsCoopHost && CoopRuntimeBridge.OnHostSpawnNetworkEnemy != null)
                    ? CoopRuntimeBridge.OnHostSpawnNetworkEnemy(data.prefab, pos, Quaternion.identity)
                    : Instantiate(data.prefab, pos, Quaternion.identity, _worldRoot);
                if (spawned != null && spawned.TryGetComponent(out CombatEntityBase entity))
                {
                    entity.BindEnemyData(data);
                }
            }
        }
    }

    public sealed class LostMerchantStation : MonoBehaviour, IInteractable
    {
        public string InteractPrompt => "[E] Comerciante Perdido";
        public Transform Transform => transform;

        public void Interact(GameObject interactor)
        {
            ShopUI shop = FindAnyObjectByType<ShopUI>(FindObjectsInactive.Include);
            if (shop != null)
            {
                shop.OpenWithCatalog(null);
                return;
            }

            if (GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null)
            {
                GameManager.Instance.CurrentSaveData.gold += 30;
                EventBus.Publish(new EconomyChangedEvent(
                    GameManager.Instance.CurrentSaveData.gold,
                    GameManager.Instance.CurrentSaveData.survivalTokens,
                    GameManager.Instance.CurrentSaveData.gems));
                EventBus.Publish(new FloatingWorldNoticeEvent(transform.position + new Vector3(0f, 1.5f, 0f), "Comerciante: ¡Toma 30 Oro de regalo!", new Color(1f, 0.85f, 0.35f, 1f)));
            }
        }
    }
}
