using System.Collections;
using PixelFrontier.Combat;
using PixelFrontier.World;
using UnityEngine;

namespace PixelFrontier.Core
{
    /// <summary>
    /// Coordinates micro Hit-Stop and Camera Shake "juice" on critical strikes,
    /// resource harvests, and boss impacts without allocating per frame.
    /// </summary>
    public sealed class GameFeelManager : MonoBehaviour
    {
        public const string HapticsPrefKey = "PF_HapticsEnabled";
        public static GameFeelManager Instance { get; private set; }

        [Header("Hit-Stop & Camera Shake")]
        [SerializeField] private float critHitStopSeconds = 0.028f;
        [SerializeField] private float harvestHitStopSeconds = 0.025f;
        [SerializeField] private float critShakeAmplitude = 0.14f;
        [SerializeField] private float critShakeDuration = 0.12f;
        [SerializeField] private float harvestShakeAmplitude = 0.09f;
        [SerializeField] private float harvestShakeDuration = 0.10f;

        private Coroutine _hitStopRoutine;
        private CameraFollow2D _cachedCameraFollow;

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
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<DamageDealtEvent>(HandleDamageDealt);
            EventBus.Unsubscribe<ResourceHarvestedEvent>(HandleResourceHarvested);
            RestoreTimeScale();
        }

        private void OnDestroy()
        {
            RestoreTimeScale();
            if (Instance == this)
            {
                Instance = null;
            }
        }

        public void TriggerCameraShake(float amplitude, float duration)
        {
            if (_cachedCameraFollow == null)
            {
                _cachedCameraFollow = Object.FindAnyObjectByType<CameraFollow2D>();
            }
            _cachedCameraFollow?.TriggerShake(amplitude, duration);
        }

        public void TriggerHitStop(float seconds)
        {
            if (!Application.isPlaying || seconds <= 0f) return;
            if (Time.timeScale <= 0.01f) return; // Respect game pause cleanly

            if (_hitStopRoutine != null)
            {
                StopCoroutine(_hitStopRoutine);
                RestoreTimeScale();
            }
            _hitStopRoutine = StartCoroutine(HitStopCoroutine(seconds));
        }

        private IEnumerator HitStopCoroutine(float seconds)
        {
            float previousScale = Time.timeScale;
            Time.timeScale = 0f;
            yield return new WaitForSecondsRealtime(seconds);
            if (Time.timeScale == 0f)
            {
                Time.timeScale = previousScale > 0f ? previousScale : 1f;
            }
            _hitStopRoutine = null;
        }

        private void RestoreTimeScale()
        {
            if (_hitStopRoutine != null)
            {
                StopCoroutine(_hitStopRoutine);
                _hitStopRoutine = null;
                if (Time.timeScale == 0f)
                {
                    Time.timeScale = 1f;
                }
            }
        }

        public static bool IsHapticsEnabled => PlayerPrefs.GetInt(HapticsPrefKey, 1) == 1;

        public void TriggerHapticFeedback()
        {
            if (!Application.isPlaying || !IsHapticsEnabled) return;
#if UNITY_ANDROID && !UNITY_EDITOR
            Handheld.Vibrate();
#endif
        }

        private void HandleDamageDealt(DamageDealtEvent evt)
        {
            if (!evt.TargetIsPlayer && evt.IsCritical)
            {
                TriggerHitStop(critHitStopSeconds);
                TriggerCameraShake(critShakeAmplitude, critShakeDuration);
                TriggerHapticFeedback();
            }
            else if (evt.TargetIsPlayer && evt.Amount > 0)
            {
                TriggerHapticFeedback();
            }
        }

        private void HandleResourceHarvested(ResourceHarvestedEvent evt)
        {
            TriggerHitStop(harvestHitStopSeconds);
            TriggerCameraShake(harvestShakeAmplitude, harvestShakeDuration);
        }
    }
}
