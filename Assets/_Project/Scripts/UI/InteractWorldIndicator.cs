using PixelFrontier.Player;
using UnityEngine;

namespace PixelFrontier.UI
{
    /// <summary>
    /// Floating world-space [E] marker anchored above the currently highlighted interactable target.
    /// Zero-allocation in Update; shown only when PlayerInteractor has a target in range.
    /// </summary>
    public sealed class InteractWorldIndicator : MonoBehaviour
    {
        [SerializeField] private PlayerInteractor interactor;
        [SerializeField] private GameObject visualRoot;
        [SerializeField] private float heightOffset = 1.55f;
        [SerializeField] private float bobAmplitude = 0.08f;
        [SerializeField] private float bobFrequency = 4.5f;

        private void Awake()
        {
            if (interactor == null)
            {
                interactor = Object.FindAnyObjectByType<PlayerInteractor>();
            }
            if (visualRoot == null)
            {
                visualRoot = gameObject;
            }
        }

        private void LateUpdate()
        {
            if (UIPlatformHints.IsTouchDevice || interactor == null || interactor.CurrentTarget == null || interactor.CurrentTarget.Transform == null)
            {
                if (visualRoot != null && visualRoot.activeSelf && visualRoot != gameObject)
                {
                    visualRoot.SetActive(false);
                }
                else if (visualRoot == gameObject)
                {
                    SetChildVisualsActive(false);
                }
                return;
            }

            if (visualRoot != null && !visualRoot.activeSelf && visualRoot != gameObject)
            {
                visualRoot.SetActive(true);
            }
            else if (visualRoot == gameObject)
            {
                SetChildVisualsActive(true);
            }

            Vector3 targetPos = interactor.CurrentTarget.Transform.position;
            float bob = Mathf.Sin(Time.unscaledTime * bobFrequency) * bobAmplitude;
            transform.position = new Vector3(targetPos.x, targetPos.y + heightOffset + bob, 0f);
        }

        private void SetChildVisualsActive(bool active)
        {
            for (int i = 0; i < transform.childCount; i++)
            {
                GameObject child = transform.GetChild(i).gameObject;
                if (child.activeSelf != active)
                {
                    child.SetActive(active);
                }
            }
        }
    }
}
