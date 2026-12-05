using UnityEngine;

namespace PixelFrontier.Combat
{
    public enum EnemyAnimationKind
    {
        SquashHop = 0,  // Slimes, Boss Slime, ToxicSlug
        WingFlutter = 1, // Bat, Specter, LavaElemental, LesserDemon
        MarchStep = 2    // Skeleton, Wolf, Beetle, Golem, Guardian
    }

    /// <summary>
    /// Zero-allocation procedural 16-bit animation for enemies & bosses (squash-stretch, flutter, step tilt).
    /// </summary>
    public sealed class EnemyVisualAnimator : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer targetRenderer;
        [SerializeField] private EnemyAnimationKind animationKind = EnemyAnimationKind.SquashHop;
        [SerializeField] private float cycleSpeed = 5.5f;
        [SerializeField] private float squashAmount = 0.12f;
        [SerializeField] private float bobHeight = 0.08f;

        private Rigidbody2D _rb;
        private Transform _visualTransform;
        private Vector3 _baseLocalPos;
        private Vector3 _baseLocalScale = Vector3.one;
        private float _phase;
        private float _hitPunchTimer;

        private void Awake()
        {
            if (targetRenderer == null)
            {
                targetRenderer = GetComponentInChildren<SpriteRenderer>();
            }
            _rb = GetComponent<Rigidbody2D>();
            if (targetRenderer != null)
            {
                _visualTransform = targetRenderer.transform;
                _baseLocalPos = _visualTransform.localPosition;
                _baseLocalScale = _visualTransform.localScale;
            }
            _phase = Random.Range(0f, Mathf.PI * 2f);
        }

        public void Configure(EnemyAnimationKind kind)
        {
            animationKind = kind;
        }

        public void TriggerHitPunch()
        {
            _hitPunchTimer = 0.10f;
        }

        private void LateUpdate()
        {
            if (_visualTransform == null) return;

            bool selfRoot = _visualTransform == transform;
            float speedFactor = _rb != null && Mathf.Abs(_rb.linearVelocity.x) > 0.25f ? 1.45f : 0.9f;
            float t = (Time.time * cycleSpeed * speedFactor) + _phase;

            float sx = _baseLocalScale.x;
            float sy = _baseLocalScale.y;
            float yOffset = 0f;
            float rotZ = 0f;

            switch (animationKind)
            {
                case EnemyAnimationKind.SquashHop:
                {
                    float s = Mathf.Sin(t);
                    sx *= 1f + (s * squashAmount);
                    sy *= 1f - (s * squashAmount * 0.9f);
                    break;
                }
                case EnemyAnimationKind.WingFlutter:
                {
                    float s = Mathf.Sin(t * 1.4f);
                    yOffset = s * bobHeight;
                    sx *= 1f + (Mathf.Cos(t * 2.2f) * 0.08f);
                    break;
                }
                case EnemyAnimationKind.MarchStep:
                {
                    float s = Mathf.Sin(t);
                    rotZ = (_rb != null && Mathf.Abs(_rb.linearVelocity.x) > 0.25f) ? s * 5.5f : s * 1.5f;
                    sy *= 1f + (Mathf.Abs(s) * 0.05f);
                    break;
                }
            }

            if (_hitPunchTimer > 0f)
            {
                _hitPunchTimer -= Time.deltaTime;
                sx *= 1.16f;
                sy *= 0.85f;
            }

            _visualTransform.localScale = new Vector3(sx, sy, _baseLocalScale.z);
            if (!selfRoot)
            {
                _visualTransform.localPosition = _baseLocalPos + new Vector3(0f, yOffset, 0f);
                _visualTransform.localRotation = Quaternion.Euler(0f, 0f, rotZ);
            }
        }
    }
}
