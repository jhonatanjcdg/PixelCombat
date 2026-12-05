using UnityEngine;

namespace PixelFrontier.World
{
    /// <summary>
    /// Smooth 2D horizontal Parallax layer anchored behind gameplay (GDD §1 & §8).
    /// Zero Update allocations.
    /// </summary>
    public sealed class ParallaxBackground2D : MonoBehaviour
    {
        [SerializeField] private Transform cameraTransform;
        [SerializeField] [Range(0f, 1f)] private float parallaxFactorX = 0.35f;
        [SerializeField] [Range(0f, 1f)] private float parallaxFactorY = 0.08f;

        private Vector3 _startPos;
        private Vector3 _camStartPos;
        private bool _initialized;

        private void Start()
        {
            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
            _startPos = transform.position;
            _camStartPos = cameraTransform != null ? cameraTransform.position : Vector3.zero;
            _initialized = true;
        }

        private void LateUpdate()
        {
            if (!_initialized) return;
            if (cameraTransform == null)
            {
                if (Camera.main == null) return;
                cameraTransform = Camera.main.transform;
                _camStartPos = cameraTransform.position;
            }

            Vector3 camDelta = cameraTransform.position - _camStartPos;
            transform.position = new Vector3(
                _startPos.x + (camDelta.x * (1f - parallaxFactorX)),
                _startPos.y + (camDelta.y * (1f - parallaxFactorY)),
                _startPos.z);
        }
    }
}
