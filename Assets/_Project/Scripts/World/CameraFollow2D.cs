using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PixelFrontier.World
{
    public sealed class CameraFollow2D : MonoBehaviour
    {
        [Header("Target")]
        [SerializeField] private Transform target;
        [SerializeField] private Vector2 offset = new(0f, 1.5f);
        [SerializeField] private float lookAheadX = 1.2f;
        [SerializeField] private float smoothTime = 0.16f;

        [Header("Bounds")]
        [SerializeField] private bool useBounds = true;
        [SerializeField] private Vector2 minBounds = new(-11f, 0.5f);
        [SerializeField] private Vector2 maxBounds = new(11f, 7f);

        public const string ShakeIntensityPrefKey = "PF_CameraShakeIntensity";

        public static float ShakeIntensityMultiplier =>
            Mathf.Clamp01(PlayerPrefs.GetFloat(ShakeIntensityPrefKey, 0.75f));

        public static void SetShakeIntensityMultiplier(float multiplier)
        {
            PlayerPrefs.SetFloat(ShakeIntensityPrefKey, Mathf.Clamp01(multiplier));
        }

        public static bool IsSupportedMobileAspect(float width, float height)
        {
            if (width <= 0f || height <= 0f) return false;
            float aspect = width / height;
            // Supports 16:9 (1.77), 18:9 (2.0), 19.5:9 (2.16), 20:9 (2.22)
            return aspect >= 1.55f && aspect <= 2.35f;
        }

        public static bool NeedsOddResolutionGuard(int width, int height)
        {
            return width > 0 && height > 0 && ((width & 1) != 0 || (height & 1) != 0);
        }

        private PixelPerfectCamera _pixelPerfectCamera;
        private PixelPerfectCamera.GridSnapping _baseGridSnapping;
        private PixelPerfectCamera.CropFrame _baseCropFrame;
        private int _lastScreenWidth = -1;
        private int _lastScreenHeight = -1;
        private Vector3 _velocity;
        private float _lastTargetX;
        private float _facingSign = 1f;
        private float _currentLookAhead;
        private float _shakeTimer;
        private float _shakeDuration;
        private float _shakeAmplitude;

        private void Awake()
        {
            _pixelPerfectCamera = GetComponent<PixelPerfectCamera>();
            if (_pixelPerfectCamera != null)
            {
                _baseGridSnapping = _pixelPerfectCamera.gridSnapping;
                _baseCropFrame = _pixelPerfectCamera.cropFrame;
            }
        }

        private void Start()
        {
            if (target == null)
            {
                GameObject playerGo = GameObject.FindWithTag("Player");
                if (playerGo != null)
                {
                    target = playerGo.transform;
                }
            }

            if (target != null)
            {
                _lastTargetX = target.position.x;
            }

            UpdateOddResolutionGuard();
        }

        public void SetTarget(Transform newTarget)
        {
            target = newTarget;
            if (target != null)
            {
                _lastTargetX = target.position.x;
            }
        }

        public void SetHorizontalBounds(float minX, float maxX)
        {
            useBounds = true;
            minBounds.x = Mathf.Min(minX, maxX);
            maxBounds.x = Mathf.Max(minX, maxX);
        }

        public void SnapToTarget()
        {
            if (target == null) return;
            _lastTargetX = target.position.x;
            _velocity = Vector3.zero;
            _currentLookAhead = 0;
            Vector2 point = (Vector2)target.position + offset;
            if (useBounds)
            {
                point.x = Mathf.Clamp(point.x, minBounds.x, maxBounds.x);
                point.y = Mathf.Clamp(point.y, minBounds.y, maxBounds.y);
            }
            transform.position = new Vector3(point.x, point.y, transform.position.z);
        }

        public void TriggerShake(float amplitude, float duration)
        {
            if (amplitude > _shakeAmplitude || _shakeTimer <= 0f)
            {
                _shakeAmplitude = amplitude;
                _shakeDuration = Mathf.Max(0.02f, duration);
                _shakeTimer = _shakeDuration;
            }
        }

        private void LateUpdate()
        {
            UpdateOddResolutionGuard();
            if (target == null) return;

            float deltaX = target.position.x - _lastTargetX;
            if (Mathf.Abs(deltaX) > 0.002f)
            {
                _facingSign = Mathf.Sign(deltaX);
            }
            _lastTargetX = target.position.x;
            _currentLookAhead = Mathf.Lerp(_currentLookAhead, _facingSign * lookAheadX, Time.deltaTime * 5.5f);

            Vector3 desired = new Vector3(
                target.position.x + offset.x + _currentLookAhead,
                target.position.y + offset.y,
                transform.position.z);

            if (useBounds)
            {
                desired.x = Mathf.Clamp(desired.x, minBounds.x, maxBounds.x);
                desired.y = Mathf.Clamp(desired.y, minBounds.y, maxBounds.y);
            }

            Vector3 smoothed = Vector3.SmoothDamp(transform.position, desired, ref _velocity, smoothTime);
            if (_pixelPerfectCamera != null)
            {
                smoothed = _pixelPerfectCamera.RoundToPixel(smoothed);
                smoothed.z = transform.position.z;
            }

            if (_shakeTimer > 0f)
            {
                _shakeTimer -= Time.unscaledDeltaTime;
                float decay = Mathf.Clamp01(_shakeTimer / _shakeDuration);
                float mag = _shakeAmplitude * ShakeIntensityMultiplier * decay;
                smoothed.x += Random.Range(-mag, mag);
                smoothed.y += Random.Range(-mag, mag);
            }

            transform.position = smoothed;
        }

        private void UpdateOddResolutionGuard()
        {
            if (_pixelPerfectCamera == null) return;

            int w = Screen.width;
            int h = Screen.height;
            if (w == _lastScreenWidth && h == _lastScreenHeight) return;

            _lastScreenWidth = w;
            _lastScreenHeight = h;

            if (NeedsOddResolutionGuard(w, h) && _baseCropFrame == PixelPerfectCamera.CropFrame.None)
            {
                int zoom = Mathf.Max(1, Mathf.Min(
                    w / Mathf.Max(1, _pixelPerfectCamera.refResolutionX),
                    h / Mathf.Max(1, _pixelPerfectCamera.refResolutionY)));
                if (zoom > 1)
                {
                    _pixelPerfectCamera.gridSnapping = PixelPerfectCamera.GridSnapping.UpscaleRenderTexture;
                    _pixelPerfectCamera.cropFrame = PixelPerfectCamera.CropFrame.None;
                }
                else
                {
                    _pixelPerfectCamera.gridSnapping = _baseGridSnapping;
                    _pixelPerfectCamera.cropFrame = PixelPerfectCamera.CropFrame.StretchFill;
                }
            }
            else
            {
                _pixelPerfectCamera.gridSnapping = _baseGridSnapping;
                _pixelPerfectCamera.cropFrame = _baseCropFrame;
            }
        }
    }
}
