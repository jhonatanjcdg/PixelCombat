using UnityEngine;

namespace PixelFrontier.Quests
{
    [DisallowMultipleComponent]
    [RequireComponent(typeof(SpriteRenderer))]
    public sealed class NPCVisualAnimator : MonoBehaviour
    {
        [SerializeField] private SpriteRenderer target;
        [SerializeField] private Sprite[] idleFrames;
        [SerializeField] private Transform player;
        [SerializeField, Min(0f)] private float lookRadius = 3.5f;

        private float _phase;
        private float _turnDelay;

        private void Awake()
        {
            if (target == null) target = GetComponent<SpriteRenderer>();
            _phase = Mathf.Repeat(transform.position.x * 0.73f, 4f);
        }

        private void Update()
        {
            if (idleFrames == null || idleFrames.Length < 3) return;
            _phase = Mathf.Repeat(_phase + Time.deltaTime, 4f);
            float breath = Mathf.Repeat(_phase, 2f);
            int index = breath < 0.6f || breath > 1.75f ? 0 : breath < 1.25f ? 1 : 2;
            bool blink = _phase > 3.89f;

            // Delay the flip until the player stays on one side. Turn during
            // a blink without scaling the sprite or moving the collider.
            if (player != null)
            {
                Vector2 delta = player.position - transform.position;
                bool left = delta.x < 0f;
                bool turn = delta.sqrMagnitude <= lookRadius * lookRadius &&
                    Mathf.Abs(delta.x) > 0.25f && target.flipX != left;
                _turnDelay = turn ? _turnDelay + Time.deltaTime : 0f;
                if (_turnDelay > 0.08f) blink = true;
                if (_turnDelay > 0.16f)
                {
                    target.flipX = left;
                    _turnDelay = 0f;
                }
            }

            if (blink && idleFrames.Length >= 4) index = 3;
            if (target.sprite != idleFrames[index]) target.sprite = idleFrames[index];
        }
    }
}
