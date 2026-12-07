using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.World;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelFrontier.Player
{
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [SerializeField] private float interactRadius = 1.6f;
        [SerializeField] private LayerMask interactableLayers = ~0;

        private InputAction _interactAction;
        private PlayerStats _stats;
        private readonly Collider2D[] _buffer = new Collider2D[12];
        private IInteractable _currentTarget;
        private string _lastPrompt = string.Empty;
        private bool _lastVisible;

        public IInteractable CurrentTarget => _currentTarget;

        private void Awake()
        {
            _stats = GetComponent<PlayerStats>();
            _interactAction = new InputAction("Interact", InputActionType.Button);
            _interactAction.AddBinding("<Keyboard>/e");
            _interactAction.AddBinding("<Gamepad>/buttonNorth");
        }

        private void OnEnable()
        {
            _interactAction?.Enable();
        }

        private void OnDisable()
        {
            _interactAction?.Disable();
            PublishPrompt(false, string.Empty);
        }

        private void OnDestroy()
        {
            _interactAction?.Dispose();
        }

        private void Update()
        {
            if (CoopRuntimeBridge.IsLocalInputPaused || (_stats != null && !_stats.IsAlive))
            {
                _currentTarget = null;
                if (_lastVisible) PublishPrompt(false, string.Empty);
                return;
            }

            FindNearestInteractable();

            if (_interactAction != null && _interactAction.WasPressedThisFrame())
            {
                TriggerInteract();
            }
        }

        public void TriggerInteract()
        {
            if (_currentTarget != null)
            {
                _currentTarget.Interact(gameObject);
            }
        }

        private void FindNearestInteractable()
        {
            ContactFilter2D filter = default;
            filter.useLayerMask = true;
            filter.layerMask = interactableLayers;
            filter.useTriggers = true;

            int count = Physics2D.OverlapCircle((Vector2)transform.position + new Vector2(0f, 0.6f), interactRadius, filter, _buffer);
            IInteractable best = null;
            float bestSqrDist = float.MaxValue;

            for (int i = 0; i < count; i++)
            {
                Collider2D col = _buffer[i];
                if (col == null) continue;

                IInteractable candidate = col.GetComponentInParent<IInteractable>();
                if (candidate == null) continue;

                float sqr = (candidate.Transform.position - transform.position).sqrMagnitude;
                if (sqr < bestSqrDist)
                {
                    bestSqrDist = sqr;
                    best = candidate;
                }
            }

            _currentTarget = best;
            bool visible = best != null;
            string prompt = visible ? best.InteractPrompt : string.Empty;
            if (visible != _lastVisible || prompt != _lastPrompt)
            {
                PublishPrompt(visible, prompt);
            }
        }

        private void PublishPrompt(bool visible, string prompt)
        {
            _lastVisible = visible;
            _lastPrompt = prompt;
            EventBus.Publish(new InteractPromptChangedEvent(visible, prompt));
        }
    }
}
