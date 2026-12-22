using UnityEngine;

namespace PixelFrontier.World
{
    /// <summary>
    /// Horizontal parallax with a shared ground line for the two outdoor routes.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public sealed class ParallaxBackground2D : MonoBehaviour
    {
        [SerializeField] private Transform cameraTransform;
        [SerializeField] private bool followElevation;
        [SerializeField] [Range(0f, 1f)] private float parallaxFactorX = 0.35f;
        [SerializeField] [Range(0f, 0.05f)] private float parallaxFactorY = 0f;
        [SerializeField] private bool lockVerticalToHorizon = true;
        [SerializeField] private float autoDriftSpeedX = 0f;

        private Vector3 _startPos;
        private Vector3 _camStartPos;
        private float _driftOffsetX;
        private bool _initialized;
        private SpriteRenderer _layer;
        private Camera _camera;
        private Transform _subsoil;
        private float _depth;
        private float _cameraRetryTimer;

        public void BindSubsoil(SpriteRenderer bedrock)
        {
            _subsoil = bedrock.transform;
            _depth = bedrock.size.y;
        }

        public float ParallaxFactorY => parallaxFactorY;
        public bool LockVerticalToHorizon => lockVerticalToHorizon;
        public float AutoDriftSpeedX => autoDriftSpeedX;

        public void SetAutoDriftSpeed(float speedX)
        {
            autoDriftSpeedX = speedX;
        }

        private void Start()
        {
            _camera = Camera.main;
            if (cameraTransform == null && _camera != null)
            {
                cameraTransform = _camera.transform;
            }
            _startPos = transform.position;
            _camStartPos = cameraTransform != null ? cameraTransform.position : Vector3.zero;
            _layer = GetComponent<SpriteRenderer>();
            _initialized = true;
        }

        public Vector3 ComputeParallaxPosition(Vector3 startPos, Vector3 camStartPos, Vector3 camCurrentPos)
        {
            Vector3 camDelta = camCurrentPos - camStartPos;
            float newX = startPos.x + (camDelta.x * (1f - Mathf.Clamp01(parallaxFactorX))) + _driftOffsetX;
            float newY = lockVerticalToHorizon
                ? startPos.y
                : startPos.y + (camDelta.y * Mathf.Clamp(parallaxFactorY, 0f, 0.05f));
            return new Vector3(newX, newY, startPos.z);
        }

        private void LateUpdate()
        {
            if (!_initialized) return;
            if (Mathf.Abs(autoDriftSpeedX) > 0.001f)
            {
                _driftOffsetX += autoDriftSpeedX * Time.deltaTime;
            }
            if (cameraTransform == null)
            {
                _cameraRetryTimer -= Time.deltaTime;
                if (_cameraRetryTimer > 0f) return;
                _cameraRetryTimer = 0.5f;

                Camera mainCam = Camera.main;
                if (mainCam == null) return;
                _camera = mainCam;
                cameraTransform = mainCam.transform;
                _camStartPos = cameraTransform.position;
            }
            else if (_camera == null)
            {
                cameraTransform.TryGetComponent(out _camera);
            }

            var next = ComputeParallaxPosition(_startPos, _camStartPos, cameraTransform.position);
            if (followElevation && _camera != null)
            {
                // Keep ordinary jumps on the same horizon. Only the climb between routes
                // moves the skyline, with the opaque backing meeting it on the same pixel.
                const float rise = AdventureGraph.Rise;
                float climb = Mathf.InverseLerp(rise * .5f, rise, cameraTransform.position.y);
                next.y = Mathf.Round(Mathf.SmoothStep(0, rise, climb) * 16f) / 16f;
                if (_subsoil != null)
                {
                    Vector3 basePoint = _subsoil.position;
                    basePoint.y = next.y - _depth;
                    _subsoil.position = basePoint;
                }
            }
            transform.position = next;
            // Keep long maps covered with more tiles at their original scale.
            if (_layer == null || _layer.drawMode != SpriteDrawMode.Tiled || _camera == null || !_camera.orthographic)
                return;

            float scaleX = Mathf.Abs(transform.lossyScale.x);
            if (scaleX <= 0f) return;

            float halfView = _camera.orthographicSize * _camera.aspect;
            float requiredWidth = 2f * (Mathf.Abs(cameraTransform.position.x - transform.position.x) + halfView) / scaleX;
            Vector2 size = _layer.size;
            if (requiredWidth > size.x) size.x = Mathf.Ceil(requiredWidth / 32f) * 32f;
            if (followElevation && _layer.sortingOrder <= -60)
            {
                float scaleY = Mathf.Max(.001f, Mathf.Abs(transform.lossyScale.y));
                float viewTop = cameraTransform.position.y + _camera.orthographicSize;
                size.y = Mathf.Max(size.y, (viewTop - next.y + .5f) / scaleY);
            }
            if (size != _layer.size) _layer.size = size;
        }
    }
}
