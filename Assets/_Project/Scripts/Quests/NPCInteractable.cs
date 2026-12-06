using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.World;
using UnityEngine;

namespace PixelFrontier.Quests
{
    public sealed class NPCInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private string npcName = "Guía Aldeana";
        [SerializeField] private GameObject dialogueOrQuestPanel;

        public string InteractPrompt => $"[E] Hablar con {npcName}";
        public Transform Transform => transform;

        public void Configure(string displayName, GameObject panel)
        {
            npcName = displayName;
            dialogueOrQuestPanel = panel;
        }

        public void Interact(GameObject interactor)
        {
            if (dialogueOrQuestPanel != null)
            {
                dialogueOrQuestPanel.SetActive(true);
                EventBus.Publish(new UiModalOpenedEvent());
            }
        }
    }
}
