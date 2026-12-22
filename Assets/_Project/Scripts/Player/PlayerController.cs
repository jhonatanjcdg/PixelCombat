using PixelFrontier.Combat;
using PixelFrontier.Core;
using UnityEngine;
using UnityEngine.InputSystem;

namespace PixelFrontier.Player
{
    [RequireComponent(typeof(Rigidbody2D))]
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class PlayerController : MonoBehaviour
    {
        [Header("Movement & Jump Feel")]
        [SerializeField] private float moveSpeed = 5.6f;
        [SerializeField] private float groundAcceleration = 72f;
        [SerializeField] private float groundDeceleration = 88f;
        [SerializeField] private float airAcceleration = 48f;
        [SerializeField] private float airDeceleration = 34f;
        [SerializeField] private float baseGravityScale = 3.0f;
        [SerializeField] private float fallGravityMultiplier = 1.45f;
        [SerializeField] private float jumpVelocity = 12.2f;
        [SerializeField] private float doubleJumpVelocityMultiplier = 0.92f;
        [SerializeField] private int maxJumps = 2;
        [SerializeField] private float jumpCutMultiplier = 0.45f;
        [SerializeField] private float coyoteTime = 0.11f;
        [SerializeField] private float jumpBufferTime = 0.11f;

        [Header("Ground Detection")]
        [SerializeField] private LayerMask groundLayer;
        [SerializeField] private Vector2 groundCheckOffset = new(0f, 0.02f);
        [SerializeField] private Vector2 groundCheckSize = new(0.62f, 0.12f);

        [Header("Visuals")]
        [SerializeField] private SpriteRenderer spriteRenderer;

        private Rigidbody2D _rb;
        private PlayerStats _stats;
        private StatusEffectHandler _statusHandler;

        private InputAction _moveAction;
        private InputAction _jumpAction;
        private InputAction _attackAction;

        private float _touchMove;
        private bool _touchJumpHeld;
        private bool _prevTouchJumpHeld;
        private bool _touchAttackHeld;

        private float _coyoteTimer;
        private float _jumpBufferTimer;
        private float _knockbackLockTimer;
        private float _dashTimer;
        private float _dashSpeedX;
        private float _dodgeCooldownTimer;
        private int _jumpsRemaining;
        private bool _isGrounded;

        private readonly Collider2D[] _groundHits = new Collider2D[4];

        public int FacingDirection { get; private set; } = 1;
        public bool IsGrounded => _isGrounded;
        public bool IsDodging => _dashTimer > 0f;
        public float DodgeCooldownRemaining => Mathf.Max(0f, _dodgeCooldownTimer);
        public int MaxJumps => maxJumps;
        public int JumpsRemaining => _jumpsRemaining;
        public bool IsAttackInputHeld => (_attackAction != null && _attackAction.IsPressed()) || _touchAttackHeld;

        private void Awake()
        {
            _rb = GetComponent<Rigidbody2D>();
            _rb.interpolation = RigidbodyInterpolation2D.Interpolate;
            _rb.freezeRotation = true;
            _rb.gravityScale = baseGravityScale;

            _stats = GetComponent<PlayerStats>();
            _statusHandler = GetComponent<StatusEffectHandler>();
            _jumpsRemaining = Mathf.Max(1, maxJumps);
            if (spriteRenderer == null)
            {
                spriteRenderer = GetComponentInChildren<SpriteRenderer>();
            }

            CreateInputActions();
        }

        private void OnEnable()
        {
            _moveAction?.Enable();
            _jumpAction?.Enable();
            _attackAction?.Enable();
        }

        private void OnDisable()
        {
            _moveAction?.Disable();
            _jumpAction?.Disable();
            _attackAction?.Disable();
        }

        private void OnDestroy()
        {
            _moveAction?.Dispose();
            _jumpAction?.Dispose();
            _attackAction?.Dispose();
        }

        public void SetTouchMove(float horizontal)
        {
            _touchMove = Mathf.Clamp(horizontal, -1f, 1f);
        }

        public void SetTouchJumpHeld(bool held)
        {
            _touchJumpHeld = held;
        }

        public void SetTouchAttackHeld(bool held)
        {
            _touchAttackHeld = held;
        }

        public void ClearAllInputs()
        {
            _touchMove = 0f;
            _touchJumpHeld = false;
            _prevTouchJumpHeld = false;
            _touchAttackHeld = false;
            _jumpBufferTimer = 0f;
        }

        public void ApplyDashImpulse(float speedX, float durationSeconds)
        {
            _dashSpeedX = FacingDirection * Mathf.Abs(speedX);
            _dashTimer = Mathf.Max(0.05f, durationSeconds);
        }

        public bool TryDodge()
        {
            if (_dodgeCooldownTimer > 0f || _dashTimer > 0f) return false;
            if (_stats != null && !_stats.IsAlive) return false;

            _dodgeCooldownTimer = 1.6f;
            ApplyDashImpulse(12.5f, 0.22f);
            _stats?.GrantBriefInvulnerability(0.24f);
            AudioManager.Instance?.PlaySFX(SfxId.Jump, 1.15f);
            return true;
        }

        public void ApplyKnockback(Vector2 velocity, float lockDuration = 0.18f)
        {
            _knockbackLockTimer = lockDuration;
            _rb.linearVelocity = velocity;
        }

        private void Update()
        {
            float dt = Time.deltaTime;

            if (CoopRuntimeBridge.IsLocalInputPaused || (_stats != null && !_stats.IsAlive))
            {
                _prevTouchJumpHeld = _touchJumpHeld;
                return;
            }

            if (_knockbackLockTimer > 0f)
            {
                _knockbackLockTimer -= dt;
            }
            if (_dashTimer > 0f)
            {
                _dashTimer -= dt;
            }
            if (_dodgeCooldownTimer > 0f)
            {
                _dodgeCooldownTimer -= dt;
            }

            bool jumpJustPressed = (_jumpAction != null && _jumpAction.WasPressedThisFrame()) ||
                                   (_touchJumpHeld && !_prevTouchJumpHeld);

            bool jumpJustReleased = (_jumpAction != null && _jumpAction.WasReleasedThisFrame()) ||
                                    (!_touchJumpHeld && _prevTouchJumpHeld);

            _prevTouchJumpHeld = _touchJumpHeld;

            if (jumpJustPressed)
            {
                _jumpBufferTimer = jumpBufferTime;
            }
            else if (_jumpBufferTimer > 0f)
            {
                _jumpBufferTimer -= dt;
            }

            if (_isGrounded)
            {
                _coyoteTimer = coyoteTime;
                if (_rb == null || _rb.linearVelocity.y <= 0.1f)
                {
                    _jumpsRemaining = Mathf.Max(1, maxJumps);
                }
            }
            else if (_coyoteTimer > 0f)
            {
                _coyoteTimer -= dt;
            }

            // Variable jump height: cut upward velocity when jump button is released early.
            if (jumpJustReleased && _rb.linearVelocity.y > 0f)
            {
                _rb.linearVelocity = new Vector2(_rb.linearVelocity.x, _rb.linearVelocity.y * jumpCutMultiplier);
            }
        }

        private void FixedUpdate()
        {
            UpdateGroundedState();

            if (CoopRuntimeBridge.IsLocalInputPaused || (_stats != null && !_stats.IsAlive))
            {
                _rb.linearVelocity = new Vector2(0f, _rb.linearVelocity.y);
                return;
            }

            if (_knockbackLockTimer > 0f)
            {
                return;
            }

            if (_dashTimer > 0f)
            {
                _rb.linearVelocity = new Vector2(_dashSpeedX, _rb.linearVelocity.y * 0.5f);
                return;
            }

            float inputX = GetHorizontalInput();
            if (Mathf.Abs(inputX) > 0.05f)
            {
                FacingDirection = inputX > 0f ? 1 : -1;
                if (spriteRenderer != null)
                {
                    spriteRenderer.flipX = FacingDirection < 0;
                }
            }

            float targetVy = _rb.linearVelocity.y;
            if (_jumpBufferTimer > 0f &&
                TryConsumeJump(ref _jumpsRemaining, ref _coyoteTimer, Mathf.Max(1, maxJumps), jumpVelocity, doubleJumpVelocityMultiplier, out float nextJumpVy, out bool isDoubleJump))
            {
                targetVy = nextJumpVy;
                _jumpBufferTimer = 0f;
                _isGrounded = false;
                if (isDoubleJump)
                {
                    PixelBurstSpawner.Instance?.SpawnDoubleJumpBurst(transform.position);
                    AudioManager.Instance?.PlaySFXWithPitch(SfxId.Jump, 0.85f, 1.28f);
                }
                else
                {
                    AudioManager.Instance?.PlaySFX(SfxId.Jump, 0.8f);
                }
            }

            float speedMult = _statusHandler != null ? _statusHandler.MoveSpeedMultiplier : 1f;
            float nextVx = ComputeStepVelocityX(
                _rb.linearVelocity.x,
                inputX,
                moveSpeed * speedMult,
                _isGrounded,
                Time.fixedDeltaTime,
                groundAcceleration,
                groundDeceleration,
                airAcceleration,
                airDeceleration);

            _rb.gravityScale = targetVy < -0.1f ? baseGravityScale * fallGravityMultiplier : baseGravityScale;
            _rb.linearVelocity = new Vector2(nextVx, targetVy);
        }

        /// <summary>
        /// Deterministic double-jump evaluator supporting coyote time on first jump and mid-air second jump.
        /// </summary>
        public static bool TryConsumeJump(
            ref int jumpsRemaining,
            ref float coyoteTimer,
            int maxJumpCount,
            float baseJumpVelocity,
            float doubleJumpMultiplier,
            out float outVelocityY,
            out bool isDoubleJump)
        {
            if (coyoteTimer > 0f)
            {
                coyoteTimer = 0f;
                jumpsRemaining = Mathf.Max(0, maxJumpCount - 1);
                outVelocityY = baseJumpVelocity;
                isDoubleJump = false;
                return true;
            }

            if (jumpsRemaining > 0)
            {
                jumpsRemaining--;
                outVelocityY = baseJumpVelocity * Mathf.Clamp(doubleJumpMultiplier, 0.5f, 1.25f);
                isDoubleJump = true;
                return true;
            }

            outVelocityY = 0f;
            isDoubleJump = false;
            return false;
        }

        public static float ComputeStepVelocityX(
            float currentVx,
            float inputX,
            float maxSpeed,
            bool isGrounded,
            float dt,
            float gAccel = 72f,
            float gDecel = 88f,
            float aAccel = 48f,
            float aDecel = 34f)
        {
            float targetVx = Mathf.Clamp(inputX, -1f, 1f) * maxSpeed;
            bool accelerating = Mathf.Abs(inputX) > 0.05f;
            float rate = isGrounded
                ? (accelerating ? gAccel : gDecel)
                : (accelerating ? aAccel : aDecel);
            return Mathf.MoveTowards(currentVx, targetVx, rate * Mathf.Max(0f, dt));
        }

        private float GetHorizontalInput()
        {
            float keyboardMove = _moveAction != null ? _moveAction.ReadValue<float>() : 0f;
            float combined = Mathf.Abs(_touchMove) > 0.05f ? _touchMove : keyboardMove;
            return Mathf.Clamp(combined, -1f, 1f);
        }

        private void UpdateGroundedState()
        {
            Vector2 center = (Vector2)transform.position + groundCheckOffset;
            ContactFilter2D filter = default;
            filter.useLayerMask = true;
            filter.layerMask = groundLayer;
            filter.useTriggers = false;

            int hitCount = Physics2D.OverlapBox(center, groundCheckSize, 0f, filter, _groundHits);
            _isGrounded = hitCount > 0;
        }

        private void CreateInputActions()
        {
            _moveAction = new InputAction("Move", InputActionType.Value);
            _moveAction.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/a")
                .With("Positive", "<Keyboard>/d");
            _moveAction.AddCompositeBinding("1DAxis")
                .With("Negative", "<Keyboard>/leftArrow")
                .With("Positive", "<Keyboard>/rightArrow");
            _moveAction.AddBinding("<Gamepad>/leftStick/x");
            _moveAction.AddBinding("<Gamepad>/dpad/x");

            _jumpAction = new InputAction("Jump", InputActionType.Button);
            _jumpAction.AddBinding("<Keyboard>/space");
            _jumpAction.AddBinding("<Keyboard>/w");
            _jumpAction.AddBinding("<Keyboard>/upArrow");
            _jumpAction.AddBinding("<Gamepad>/buttonSouth");

            _attackAction = new InputAction("Attack", InputActionType.Button);
            _attackAction.AddBinding("<Keyboard>/j");
            _attackAction.AddBinding("<Keyboard>/enter");
            _attackAction.AddBinding("<Gamepad>/buttonWest");
        }
    }
}
