using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.Combat
{
    public sealed class DamageNumberSpawner : MonoBehaviour
    {
        [SerializeField] private GameObject damageNumberPrefab;
        [SerializeField] private int prewarmCount = 16;

        private void Start()
        {
            if (ObjectPool.Instance != null && damageNumberPrefab != null)
            {
                ObjectPool.Instance.Prewarm(damageNumberPrefab, prewarmCount);
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<DamageDealtEvent>(HandleDamageDealt);
            EventBus.Subscribe<FloatingWorldNoticeEvent>(HandleWorldNotice);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<DamageDealtEvent>(HandleDamageDealt);
            EventBus.Unsubscribe<FloatingWorldNoticeEvent>(HandleWorldNotice);
        }

        private void HandleDamageDealt(DamageDealtEvent evt)
        {
            if (damageNumberPrefab == null || ObjectPool.Instance == null)
            {
                return;
            }

            GameObject go = ObjectPool.Instance.Spawn(damageNumberPrefab, evt.WorldPosition, Quaternion.identity);
            if (go != null && go.TryGetComponent(out FloatingDamageNumber popup))
            {
                popup.Initialize(evt.Amount, evt.IsCritical, evt.TargetIsPlayer);
            }
        }

        private void HandleWorldNotice(FloatingWorldNoticeEvent evt)
        {
            if (damageNumberPrefab == null || ObjectPool.Instance == null || string.IsNullOrEmpty(evt.Message))
            {
                return;
            }

            GameObject go = ObjectPool.Instance.Spawn(damageNumberPrefab, evt.WorldPosition, Quaternion.identity);
            if (go != null && go.TryGetComponent(out FloatingDamageNumber popup))
            {
                popup.InitializeNotice(evt.Message, evt.Color);
            }
        }
    }
}
