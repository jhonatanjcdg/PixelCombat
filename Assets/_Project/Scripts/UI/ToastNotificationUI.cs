using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using TMPro;
using UnityEngine;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Non-blocking floating toast notifications for pickups, quests, and crafting results.
    /// Zero per-frame allocations.
    /// </summary>
    public sealed class ToastNotificationUI : MonoBehaviour
    {
        [SerializeField] private CanvasGroup canvasGroup;
        [SerializeField] private TextMeshProUGUI toastText;
        [SerializeField] private float displayDuration = 1.85f;
        [SerializeField] private float fadeDuration = 0.25f;

        private readonly Queue<string> _queue = new(8);
        private float _timer;
        private bool _showing;

        private void Awake()
        {
            if (canvasGroup == null) canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 0f;
                canvasGroup.blocksRaycasts = false;
                canvasGroup.interactable = false;
            }
        }

        private void OnEnable()
        {
            EventBus.Subscribe<PickupCollectedEvent>(HandlePickup);
            EventBus.Subscribe<QuestsUpdatedEvent>(HandleQuestUpdated);
            EventBus.Subscribe<CombinationResultEvent>(HandleCombination);
            EventBus.Subscribe<CoopToastMessageEvent>(HandleCoopToast);
            EventBus.Subscribe<CoopTeamWipeEvent>(HandleCoopTeamWipe);
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<PickupCollectedEvent>(HandlePickup);
            EventBus.Unsubscribe<QuestsUpdatedEvent>(HandleQuestUpdated);
            EventBus.Unsubscribe<CombinationResultEvent>(HandleCombination);
            EventBus.Unsubscribe<CoopToastMessageEvent>(HandleCoopToast);
            EventBus.Unsubscribe<CoopTeamWipeEvent>(HandleCoopTeamWipe);
        }

        private void Update()
        {
            if (!_showing)
            {
                if (_queue.Count > 0)
                {
                    ShowNext();
                }
                return;
            }

            _timer -= Time.unscaledDeltaTime;
            if (canvasGroup != null)
            {
                if (_timer <= fadeDuration && fadeDuration > 0.01f)
                {
                    canvasGroup.alpha = Mathf.Clamp01(_timer / fadeDuration);
                }
                else
                {
                    canvasGroup.alpha = 1f;
                }
            }

            if (_timer <= 0f)
            {
                _showing = false;
                if (canvasGroup != null) canvasGroup.alpha = 0f;
                if (_queue.Count > 0)
                {
                    ShowNext();
                }
            }
        }

        public void EnqueueMessage(string message)
        {
            if (string.IsNullOrWhiteSpace(message)) return;
            if (_queue.Count >= 4) _queue.Dequeue();
            _queue.Enqueue(message);
        }

        private void ShowNext()
        {
            if (_queue.Count == 0) return;
            string msg = _queue.Dequeue();
            if (toastText != null)
            {
                toastText.text = msg;
            }
            _showing = true;
            _timer = displayDuration;
            if (canvasGroup != null)
            {
                canvasGroup.alpha = 1f;
            }
        }

        private void HandlePickup(PickupCollectedEvent evt)
        {
            if (!string.IsNullOrEmpty(evt.DisplayName))
            {
                EnqueueMessage($"+{evt.Amount} {evt.DisplayName}");
            }
        }

        private void HandleQuestUpdated(QuestsUpdatedEvent evt)
        {
            if (!string.IsNullOrEmpty(evt.NotificationMessage))
            {
                EnqueueMessage(evt.NotificationMessage);
            }
        }

        private void HandleCoopToast(CoopToastMessageEvent evt)
        {
            if (!string.IsNullOrEmpty(evt.Message))
            {
                EnqueueMessage(evt.Message);
            }
        }

        private void HandleCoopTeamWipe(CoopTeamWipeEvent evt)
        {
            if (!string.IsNullOrEmpty(evt.Message))
            {
                EnqueueMessage(evt.Message);
            }
        }

        private void HandleCombination(CombinationResultEvent evt)
        {
            if (evt.Success && !string.IsNullOrEmpty(evt.ResultName))
            {
                EnqueueMessage($"¡Crafteado: {evt.Quantity}x {evt.ResultName}!");
            }
        }
    }
}
