using UnityEngine;

namespace PixelFrontier.World
{
    /// <summary>
    /// Smooth 2D horizontal Parallax layer anchored firmly to the world horizon (v0.7.2).
    /// Zero Update allocations. Jumping NEVER lifts horizon layers or exposes a blue strip beneath trees/mountains.
    /// </summary>
    public sealed class ParallaxBackground2D : MonoBehaviour
    {
        [SerializeField] private Transform cameraTransform;
        [SerializeField] [Range(0f, 1f)] private float parallaxFactorX = 0.35f;
        [SerializeField] [Range(0f, 0.05f)] private float parallaxFactorY = 0f;
        [SerializeField] private bool lockVerticalToHorizon = true;

        private Vector3 _startPos;
        private Vector3 _camStartPos;
        private bool _initialized;
        private SpriteRenderer _layer;
        private Camera _camera;

        public float ParallaxFactorY => parallaxFactorY;
        public bool LockVerticalToHorizon => lockVerticalToHorizon;

        private void Start()
        {
            if (cameraTransform == null && Camera.main != null)
            {
                cameraTransform = Camera.main.transform;
            }
            _startPos = transform.position;
            _camStartPos = cameraTransform != null ? cameraTransform.position : Vector3.zero;
            _layer = GetComponent<SpriteRenderer>();
            _camera = Camera.main;
            _initialized = true;
        }

        public Vector3 ComputeParallaxPosition(Vector3 startPos, Vector3 camStartPos, Vector3 camCurrentPos)
        {
            Vector3 camDelta = camCurrentPos - camStartPos;
            float newX = startPos.x + (camDelta.x * (1f - Mathf.Clamp01(parallaxFactorX)));
            float newY = lockVerticalToHorizon
                ? startPos.y
                : startPos.y + (camDelta.y * Mathf.Clamp(parallaxFactorY, 0f, 0.05f));
            return new Vector3(newX, newY, startPos.z);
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

            transform.position = ComputeParallaxPosition(_startPos, _camStartPos, cameraTransform.position);
            // Keep long maps covered with more tiles at their original scale.
            if (_layer == null || _layer.drawMode != SpriteDrawMode.Tiled || _camera == null || !_camera.orthographic)
                return;

            float scaleX = Mathf.Abs(transform.lossyScale.x);
            if (scaleX <= 0f) return;

            float halfView = _camera.orthographicSize * _camera.aspect;
            float requiredWidth = 2f * (Mathf.Abs(cameraTransform.position.x - transform.position.x) + halfView) / scaleX;
            Vector2 size = _layer.size;
            if (requiredWidth > size.x)
                _layer.size = new Vector2(Mathf.Ceil(requiredWidth / 32f) * 32f, size.y);
        }
    }
}
