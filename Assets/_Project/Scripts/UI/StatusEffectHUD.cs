using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Player;
using TMPro;
using UnityEngine;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Displays active player status effect badges (Poison, Fatigue, Cold, Burn)
    /// directly beneath the top-center mode clock (GDD §3.1 & §4.3).
    /// </summary>
    public sealed class StatusEffectHUD : MonoBehaviour
    {
        [SerializeField] private StatusEffectHandler statusHandler;
        [SerializeField] private GameObject[] badgeRoots;
        [SerializeField] private UnityEngine.UI.Image[] badgeBackgrounds;
        [SerializeField] private TextMeshProUGUI[] badgeTexts;

        private void Awake()
        {
            HideAllBadges();
        }

        private void OnEnable()
        {
            EventBus.Subscribe<StatusEffectsChangedEvent>(HandleStatusEffectsChanged);
            if (statusHandler != null)
            {
                UpdateBadges(statusHandler.GetActiveSnapshots());
            }
            else
            {
                HideAllBadges();
            }
        }

        private void OnDisable()
        {
            EventBus.Unsubscribe<StatusEffectsChangedEvent>(HandleStatusEffectsChanged);
        }

        private void HandleStatusEffectsChanged(StatusEffectsChangedEvent evt)
        {
            UpdateBadges(evt.ActiveEffects);
        }

        public void UpdateBadges(IReadOnlyList<StatusEffectSnapshot> snapshots)
        {
            if (badgeRoots == null) return;

            int count = snapshots != null ? snapshots.Count : 0;
            for (int i = 0; i < badgeRoots.Length; i++)
            {
                if (badgeRoots[i] == null) continue;
                bool active = i < count;
                badgeRoots[i].SetActive(active);
                if (!active) continue;

                StatusEffectSnapshot snap = snapshots[i];
                if (badgeBackgrounds != null && i < badgeBackgrounds.Length && badgeBackgrounds[i] != null)
                {
                    badgeBackgrounds[i].color = GetBadgeColor(snap.Type);
                }
                if (badgeTexts != null && i < badgeTexts.Length && badgeTexts[i] != null)
                {
                    int sec = Mathf.CeilToInt(snap.RemainingSeconds);
                    badgeTexts[i].text = $"{GetShortCode(snap.Type)} {sec}s";
                }
            }
        }

        private void HideAllBadges()
        {
            if (badgeRoots == null) return;
            for (int i = 0; i < badgeRoots.Length; i++)
            {
                if (badgeRoots[i] != null) badgeRoots[i].SetActive(false);
            }
        }

        private static string GetShortCode(StatusEffectType type)
        {
            return type switch
            {
                StatusEffectType.Poison => "VEN",
                StatusEffectType.Fatigue => "FAT",
                StatusEffectType.Cold => "CON",
                StatusEffectType.Burn => "QUE",
                _ => "EST"
            };
        }

        private static Color GetBadgeColor(StatusEffectType type)
        {
            return type switch
            {
                StatusEffectType.Poison => new Color(0.18f, 0.65f, 0.25f, 0.94f),
                StatusEffectType.Fatigue => new Color(0.68f, 0.52f, 0.16f, 0.94f),
                StatusEffectType.Cold => new Color(0.18f, 0.62f, 0.88f, 0.94f),
                StatusEffectType.Burn => new Color(0.86f, 0.28f, 0.14f, 0.94f),
                _ => new Color(0.3f, 0.3f, 0.3f, 0.9f)
            };
        }
    }
}
