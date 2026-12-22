using UnityEngine;

namespace PixelFrontier.Combat
{
    public enum EnemyAnimationKind
    {
        SquashHop = 0,
        WingFlutter = 1,
        MarchStep = 2
    }

    public enum EnemyPose : byte
    {
        Idle, Move, Rise, Fall, Windup, Impact, Recover, Hurt, Charge, Volley, Summon
    }

    [DisallowMultipleComponent]
    public sealed class EnemyVisualAnimator : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer targetRenderer;
        [SerializeField] private EnemyAnimationKind animationKind;
        [SerializeField] private Sprite[] idle;
        [SerializeField] private Sprite[] move;
        [SerializeField] private Sprite rise;
        [SerializeField] private Sprite fall;
        [SerializeField] private Sprite windup;
        [SerializeField] private Sprite impact;
        [SerializeField] private Sprite recover;
        [SerializeField] private Sprite hurt;
        [Header("Boss spells")]
        [SerializeField] private Sprite charge;
        [SerializeField] private Sprite volley;
        [SerializeField] private Sprite summon;

        private Rigidbody2D _body;
        private EnemyAI _enemy;
        private BossAI _boss;
        private float _cycle;
        private float _hurtUntil;
        private float _impactUntil;
        private float _recoverUntil;
        private EnemyPose _attackPose;
        private EnemyPose? _remotePose;

        public EnemyPose CurrentPose { get; private set; }

        private void Awake()
        {
            if (targetRenderer == null) targetRenderer = GetComponent<SpriteRenderer>();
            _body = GetComponent<Rigidbody2D>();
            _enemy = GetComponent<EnemyAI>();
            _boss = GetComponent<BossAI>();
        }

        private void OnEnable()
        {
            _hurtUntil = _impactUntil = _recoverUntil = 0f;
            _cycle = Mathf.Repeat(transform.position.x * 0.73f, 3.6f);
            CurrentPose = EnemyPose.Idle;
            if (targetRenderer != null && idle is { Length: > 0 }) targetRenderer.sprite = idle[0];
        }

        public void Configure(EnemyAnimationKind kind) => animationKind = kind;

        public void SetRemotePose(EnemyPose? pose) => _remotePose = pose;

        public void TriggerHitPunch() => _hurtUntil = Time.time + 0.11f;

        internal void Strike(EnemyPose pose = EnemyPose.Impact, float duration = 0.12f)
        {
            _attackPose = pose;
            _impactUntil = Time.time + duration;
            _recoverUntil = _impactUntil + (_boss != null ? 0.18f : 0.11f);
        }

        private EnemyPose ResolvePose(Vector2 velocity)
        {
            if (Time.time < _hurtUntil) return EnemyPose.Hurt;
            if (_remotePose.HasValue) return _remotePose.Value;
            if (_boss != null)
            {
                if (_boss.IsWindingUp) return _boss.IsChargingSpell ? EnemyPose.Charge : EnemyPose.Windup;
                if (_boss.IsSeismicAirborne) return velocity.y > 0f ? EnemyPose.Rise : EnemyPose.Fall;
            }
            if (_enemy != null)
            {
                if (_enemy.IsWindingUp) return EnemyPose.Windup;
                if (_enemy.IsLunging) return EnemyPose.Impact;
            }
            if (Time.time < _impactUntil) return _attackPose;
            if (Time.time < _recoverUntil) return EnemyPose.Recover;
            if (velocity.y > 0.45f) return EnemyPose.Rise;
            if (velocity.y < -0.45f) return EnemyPose.Fall;
            return Mathf.Abs(velocity.x) > 0.18f ? EnemyPose.Move : EnemyPose.Idle;
        }

        private Sprite IdleFrame()
        {
            float phase = Mathf.Repeat(_cycle, 3.6f);
            if (phase >= 3.49f) return idle[3];
            if (animationKind == EnemyAnimationKind.WingFlutter)
                return idle[(Mathf.FloorToInt(phase * 7f) % 4) switch { 1 => 1, 3 => 2, _ => 0 }];
            phase = Mathf.Repeat(phase, 1.8f);
            return idle[phase < 0.55f || phase > 1.48f ? 0 : phase < 1f ? 1 : 2];
        }

        private void LateUpdate()
        {
            if (targetRenderer == null || !targetRenderer.enabled || idle == null || idle.Length < 4) return;
            if (_enemy != null && _enemy.IsDormant && !_remotePose.HasValue) return;

            Vector2 velocity = _body != null ? _body.linearVelocity : Vector2.zero;
            EnemyPose pose = ResolvePose(velocity);
            if (pose != CurrentPose) _cycle = 0f;
            CurrentPose = pose;
            float rate = _boss != null ? (_boss.IsEnraged ? 9f : 7f) :
                animationKind == EnemyAnimationKind.WingFlutter ? 14f : 10f;
            _cycle += Time.deltaTime * (pose == EnemyPose.Move ? rate : 1f);

            Sprite frame = pose switch
            {
                EnemyPose.Idle => IdleFrame(),
                EnemyPose.Move => move[Mathf.FloorToInt(_cycle) % move.Length],
                EnemyPose.Rise => rise,
                EnemyPose.Fall => fall,
                EnemyPose.Windup => windup,
                EnemyPose.Impact => impact,
                EnemyPose.Recover => recover,
                EnemyPose.Hurt => hurt,
                EnemyPose.Charge => charge,
                EnemyPose.Volley => volley,
                EnemyPose.Summon => summon,
                _ => idle[0]
            };
            if (frame != null && targetRenderer.sprite != frame) targetRenderer.sprite = frame;
        }
    }
}
