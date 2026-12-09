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

        private PixelPerfectCamera _pixelPerfectCamera;
        private Vector3 _velocity;
        private float _lastTargetX;
        private float _facingSign = 1f;
        private float _shakeTimer;
        private float _shakeDuration;
        private float _shakeAmplitude;

        private void Awake()
        {
            _pixelPerfectCamera = GetComponent<PixelPerfectCamera>();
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
            if (target == null) return;

            float deltaX = target.position.x - _lastTargetX;
            if (Mathf.Abs(deltaX) > 0.002f)
            {
                _facingSign = Mathf.Sign(deltaX);
            }
            _lastTargetX = target.position.x;

            Vector3 desired = new Vector3(
                target.position.x + offset.x + (_facingSign * lookAheadX),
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
                float mag = _shakeAmplitude * decay;
                smoothed.x += Random.Range(-mag, mag);
                smoothed.y += Random.Range(-mag, mag);
            }

            transform.position = smoothed;
        }
    }
}
