using UnityEngine;

namespace PixelFrontier.World
{
    public interface IInteractable
    {
        string InteractPrompt { get; }
        Transform Transform { get; }
        void Interact(GameObject interactor);
    }
}
