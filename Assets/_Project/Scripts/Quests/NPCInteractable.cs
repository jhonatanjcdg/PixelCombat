using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.World;
using UnityEngine;

namespace PixelFrontier.Quests
{
    public sealed class NPCInteractable : MonoBehaviour, IInteractable
    {
        [SerializeField] private string npcId = "npc_aldric";
        [SerializeField] private string npcName = "Guía Aldeana";
        [SerializeField] private GameObject dialogueOrQuestPanel;
        [SerializeField] private float idleBobAmplitude = 0.04f;
        [SerializeField] private float idleBobSpeed = 2.2f;

        private Vector3 _baseLocalPos;

        public string NpcId => npcId;
        public string InteractPrompt => $"[E] Hablar con {npcName}";
        public Transform Transform => transform;

        private void Awake()
        {
            _baseLocalPos = transform.localPosition;
        }

        private void Update()
        {
            if (Application.isPlaying && idleBobAmplitude > 0f)
            {
                float y = Mathf.Sin(Time.time * idleBobSpeed) * idleBobAmplitude;
                transform.localPosition = _baseLocalPos + new Vector3(0f, y, 0f);
            }
        }

        public void Configure(string displayName, GameObject panel)
        {
            npcName = displayName;
            dialogueOrQuestPanel = panel;
        }

        public void ConfigureNpc(string id, string displayName, GameObject panel)
        {
            npcId = id;
            npcName = displayName;
            dialogueOrQuestPanel = panel;
        }

        public void Interact(GameObject interactor)
        {
            if (dialogueOrQuestPanel != null)
            {
                if (dialogueOrQuestPanel.TryGetComponent(out PixelFrontier.UI.TownNpcDialogueUI dialogueUi))
                {
                    dialogueUi.ShowNpcDialogue(npcId);
                }
                else
                {
                    PixelFrontier.UI.UIModalManager.OpenPanel(dialogueOrQuestPanel);
                }
            }
        }
    }
}
