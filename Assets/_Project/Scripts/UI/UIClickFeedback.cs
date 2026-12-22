using PixelFrontier.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Attaches consistent subtle click audio and optional Android haptic feedback to uGUI Buttons.
    /// </summary>
    public sealed class UIClickFeedback : MonoBehaviour, IPointerClickHandler
    {
        public void OnPointerClick(PointerEventData eventData)
        {
            if (TryGetComponent<Button>(out var btn) && !btn.IsInteractable()) return;
            AudioManager.Instance?.PlaySFX(SfxId.Pickup, 0.25f);
            UIAccessibilitySettings.TriggerHaptic();
        }
    }
}
