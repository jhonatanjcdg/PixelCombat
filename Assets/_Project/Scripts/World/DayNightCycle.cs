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
        [SerializeField] private Light2D globalLight;
        [SerializeField] private Color dayLightColor = new(1f, 0.96f, 0.88f, 1f);
        [SerializeField] private Color nightLightColor = new(0.22f, 0.26f, 0.42f, 1f);

        private float _phaseRemaining;
        private int _lastPublishedSecond = -1;
        private int _lastPublishedDay = -1;
        private bool _lastPublishedNight;

        public int DayNumber { get; private set; } = 1;
        public bool IsNight { get; private set; }
        public float PhaseRemainingSeconds => _phaseRemaining;

        public event Action<int> OnNightSurvived;
        public event Action<bool> OnPhaseChanged;

        private void Awake()
        {
            _phaseRemaining = dayDurationSeconds;
            IsNight = false;
            DayNumber = 1;
        }

        private void Start()
        {
            ApplyLighting();
            PublishClock();
        }

        private void Update()
        {
            Tick(Time.deltaTime);
        }

        public void InitializeForTests(float dayDuration, float nightDuration)
        {
            dayDurationSeconds = dayDuration;
            nightDurationSeconds = nightDuration;
            DayNumber = 1;
            IsNight = false;
            _phaseRemaining = dayDuration;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;

            _phaseRemaining -= deltaTime;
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
                globalLight.color = IsNight ? nightLightColor : dayLightColor;
                globalLight.intensity = IsNight ? 0.55f : 1.0f;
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
        }
    }
}
