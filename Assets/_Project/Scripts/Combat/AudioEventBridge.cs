using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.Combat
{
    /// <summary>
    /// Bridges Gameplay EventBus events to <see cref="AudioManager"/> without coupling Core to Gameplay.
    /// </summary>
    public sealed class AudioEventBridge : MonoBehaviour
    {
        public static AudioEventBridge Instance { get; private set; }

        private int _lastPetLevel = -1;
        private string _lastPetId = string.Empty;
        private bool _lastNightState;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetStatics()
        {
            Instance = null;
        }

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }

            Instance = this;
            if (Application.isPlaying && transform.parent == null)
            {
                DontDestroyOnLoad(gameObject);
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<DamageDealtEvent>(HandleDamageDealt);
            EventBus.Subscribe<ResourceHarvestedEvent>(HandleResourceHarvested);
            EventBus.Subscribe<PickupCollectedEvent>(HandlePickupCollected);
            EventBus.Subscribe<CombinationResultEvent>(HandleCombinationResult);
            EventBus.Subscribe<ActivePetChangedEvent>(HandleActivePetChanged);
            EventBus.Subscribe<DayNightChangedEvent>(HandleDayNightChanged);
            EventBus.Subscribe<BossHealthChangedEvent>(HandleBossHealthChanged);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<DamageDealtEvent>(HandleDamageDealt);
            EventBus.Unsubscribe<ResourceHarvestedEvent>(HandleResourceHarvested);
            EventBus.Unsubscribe<PickupCollectedEvent>(HandlePickupCollected);
            EventBus.Unsubscribe<CombinationResultEvent>(HandleCombinationResult);
            EventBus.Unsubscribe<ActivePetChangedEvent>(HandleActivePetChanged);
            EventBus.Unsubscribe<DayNightChangedEvent>(HandleDayNightChanged);
            EventBus.Unsubscribe<BossHealthChangedEvent>(HandleBossHealthChanged);
        }

        private void OnDestroy()
        {
            if (Instance == this) Instance = null;
        }

        private static void HandleDamageDealt(DamageDealtEvent evt)
        {
            if (AudioManager.Instance == null) return;
            AudioManager.Instance.PlaySFX(evt.IsCritical ? SfxId.CritHit : SfxId.Hit, 0.85f);
        }

        private static void HandleResourceHarvested(ResourceHarvestedEvent evt)
        {
            AudioManager.Instance?.PlaySFX(SfxId.MineChop, 0.9f);
        }

        private static void HandlePickupCollected(PickupCollectedEvent evt)
        {
            AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.75f);
        }

        private static void HandleCombinationResult(CombinationResultEvent evt)
        {
            AudioManager.Instance?.PlaySFX(evt.Success ? SfxId.ComboSuccess : SfxId.ComboFail, 1.0f);
        }

        private void HandleActivePetChanged(ActivePetChangedEvent evt)
        {
            if (string.IsNullOrEmpty(evt.PetId)) return;
            if (_lastPetId == evt.PetId && evt.Level > _lastPetLevel && _lastPetLevel > 0)
            {
                AudioManager.Instance?.PlaySFX(SfxId.LevelUp, 1.0f);
                GameObject p = GameObject.FindWithTag("Player");
                if (p != null) VFXManager.Instance?.SpawnLevelUp(p.transform.position);
            }
            _lastPetId = evt.PetId;
            _lastPetLevel = evt.Level;
        }

        private void HandleDayNightChanged(DayNightChangedEvent evt)
        {
            if (_lastNightState == evt.IsNight) return;
            _lastNightState = evt.IsNight;
            AudioManager.Instance?.PlayMusic(evt.IsNight ? MusicTrack.SurvivalNight : MusicTrack.Exploration);
        }

        private static void HandleBossHealthChanged(BossHealthChangedEvent evt)
        {
            if (evt.IsActive)
            {
                AudioManager.Instance?.PlayMusic(MusicTrack.ArenaBoss);
            }
        }
    }
}
