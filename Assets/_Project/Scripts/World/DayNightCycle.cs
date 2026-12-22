using System;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PixelFrontier.World
{
    public sealed class DayNightCycle : MonoBehaviour
    {
        [SerializeField] private float dayDurationSeconds = 120f;
        [SerializeField] private float nightDurationSeconds = 120f;
        [SerializeField] private float duskWarningSeconds = 15f;
        [SerializeField] private Light2D globalLight;
        [SerializeField] private Color dayLightColor = new(1f, 0.96f, 0.88f, 1f);
        [SerializeField] private Color nightLightColor = new(0.22f, 0.26f, 0.42f, 1f);

        private float _phaseRemaining;
        private int _lastPublishedSecond = -1;
        private int _lastPublishedDay = -1;
        private bool _lastPublishedNight;
        private int _lastSurvivedDayNotified;
        private bool _duskWarningSentThisDay;
        private Color? _eventColorOverride;
        private float? _eventIntensityOverride;

        public int DayNumber { get; private set; } = 1;
        public bool IsNight { get; private set; }
        public float PhaseRemainingSeconds => _phaseRemaining;
        public bool DuskWarningSentThisDay => _duskWarningSentThisDay;

        public event Action<int> OnNightSurvived;
        public event Action<bool> OnPhaseChanged;
        public event Action<int, float> OnDuskWarning;

        private void Awake()
        {
            _phaseRemaining = dayDurationSeconds;
            IsNight = false;
            DayNumber = 1;
            _lastSurvivedDayNotified = 0;
        }

        private void OnEnable()
        {
            EventBus.Subscribe<CoopDayNightStateSyncedEvent>(HandleCoopDayNightSynced);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<CoopDayNightStateSyncedEvent>(HandleCoopDayNightSynced);
        }

        private void Start()
        {
            ApplyLighting();
            PublishClock();
        }

        private void Update()
        {
            if (CoopRuntimeBridge.IsCoopClient) return;
            Tick(Time.deltaTime);
        }

        private void HandleCoopDayNightSynced(CoopDayNightStateSyncedEvent evt)
        {
            if (!CoopRuntimeBridge.IsCoopClient) return;

            bool prevNight = IsNight;
            int prevDay = DayNumber;

            DayNumber = Mathf.Max(1, evt.DayNumber);
            IsNight = evt.IsNight;
            _phaseRemaining = Mathf.Max(0f, evt.PhaseRemainingSeconds);

            if (prevNight && !IsNight)
            {
                int survivedDay = DayNumber > prevDay ? prevDay : Mathf.Max(1, DayNumber - 1);
                if (survivedDay > _lastSurvivedDayNotified)
                {
                    _lastSurvivedDayNotified = survivedDay;
                    OnNightSurvived?.Invoke(survivedDay);
                }
            }
            if (prevNight != IsNight)
            {
                ApplyLighting();
                OnPhaseChanged?.Invoke(IsNight);
            }

            PublishClock();
        }

        public void InitializeForTests(float dayDuration, float nightDuration)
        {
            dayDurationSeconds = dayDuration;
            nightDurationSeconds = nightDuration;
            DayNumber = 1;
            IsNight = false;
            _phaseRemaining = dayDuration;
            _duskWarningSentThisDay = false;
            _lastSurvivedDayNotified = 0;
            _eventColorOverride = null;
            _eventIntensityOverride = null;
        }

        public void RestoreState(int dayNumber, bool isNight, float phaseRemaining)
        {
            DayNumber = Mathf.Max(1, dayNumber);
            IsNight = isNight;
            _phaseRemaining = Mathf.Max(0.1f, phaseRemaining);
            _duskWarningSentThisDay = isNight || _phaseRemaining <= duskWarningSeconds;
            ApplyLighting();
            PublishClock();
        }

        public void SetEventLightingTint(Color? overrideColor, float? overrideIntensity)
        {
            _eventColorOverride = overrideColor;
            _eventIntensityOverride = overrideIntensity;
            ApplyLighting();
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;

            _phaseRemaining -= deltaTime;

            if (!IsNight && !_duskWarningSentThisDay && _phaseRemaining <= duskWarningSeconds && _phaseRemaining > 0f)
            {
                _duskWarningSentThisDay = true;
                OnDuskWarning?.Invoke(DayNumber, _phaseRemaining);
                EventBus.Publish(new SurvivalDuskWarningEvent(DayNumber, _phaseRemaining));
                AudioManager.Instance?.PlaySFX(SfxId.ComboFail, 0.85f);
            }

            while (_phaseRemaining <= 0f)
            {
                if (!IsNight)
                {
                    IsNight = true;
                    _phaseRemaining += nightDurationSeconds;
                }
                else
                {
                    int survivedDay = DayNumber;
                    IsNight = false;
                    DayNumber++;
                    _phaseRemaining += dayDurationSeconds;
                    _duskWarningSentThisDay = false;
                    _eventColorOverride = null;
                    _eventIntensityOverride = null;
                    OnNightSurvived?.Invoke(survivedDay);
                }

                ApplyLighting();
                OnPhaseChanged?.Invoke(IsNight);
            }

            PublishClock();
        }

        [ContextMenu("Debug: Advance Phase (Day/Night)")]
        public void DebugAdvancePhase()
        {
            Tick(_phaseRemaining + 0.05f);
        }

        private void ApplyLighting()
        {
            if (globalLight != null)
            {
                globalLight.color = _eventColorOverride ?? (IsNight ? nightLightColor : dayLightColor);
                float baseIntensity = IsNight ? 0.55f : 1.0f;
                globalLight.intensity = _eventIntensityOverride ?? baseIntensity;
            }
        }

        private void PublishClock()
        {
            int sec = Mathf.CeilToInt(Mathf.Max(0f, _phaseRemaining));
            if (sec == _lastPublishedSecond && DayNumber == _lastPublishedDay && IsNight == _lastPublishedNight)
            {
                return;
            }
            _lastPublishedSecond = sec;
            _lastPublishedDay = DayNumber;
            _lastPublishedNight = IsNight;

            int tokens = GameManager.Instance != null && GameManager.Instance.CurrentSaveData != null
                ? GameManager.Instance.CurrentSaveData.survivalTokens
                : 0;
            EventBus.Publish(new DayNightChangedEvent(DayNumber, IsNight, Mathf.Max(0f, _phaseRemaining), tokens));

            if (CoopRuntimeBridge.IsCoopHost)
            {
                CoopRuntimeBridge.OnHostPublishDayNightState?.Invoke(DayNumber, IsNight, Mathf.Max(0f, _phaseRemaining));
            }
        }
    }
}
