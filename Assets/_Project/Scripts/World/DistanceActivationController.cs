using PixelFrontier.Combat;
using PixelFrontier.Core;
using UnityEngine;

namespace PixelFrontier.World
{
    /// <summary>
    /// Activates/deactivates distant EnemyAI components on a 0.25s cadence with hysteresis
    /// to reduce CPU and 2D physics overhead on Android devices (Phase 9).
    /// </summary>
    public sealed class DistanceActivationController : MonoBehaviour
    {
        [SerializeField] private float baseActivationRadius = 28f;
        [SerializeField] private float evaluationInterval = 0.25f;

        private float _timer;

        private void Update()
        {
            if (!Application.isPlaying) return;
            _timer -= Time.deltaTime;
            if (_timer > 0f) return;
            _timer = evaluationInterval;
            StepEvaluation();
        }

        public static bool EvaluateActivation(float playerX, float entityX, float radius, bool currentlyActive = true)
        {
            float dist = Mathf.Abs(entityX - playerX);
            float threshold = currentlyActive ? radius : Mathf.Max(4f, radius - 2f);
            return dist <= threshold;
        }

        public void StepEvaluation()
        {
            Transform player = EntityRegistry.GetPlayerTransform();
            if (player == null) return;

            float mult = GraphicsQualitySettings.GetActivationRadiusMultiplier(GraphicsQualitySettings.GetEffectivePreset());
            float radius = baseActivationRadius * mult;
            float px = player.position.x;

            var enemies = EntityRegistry.Enemies;
            for (int i = 0; i < enemies.Count; i++)
            {
                EnemyAI e = enemies[i];
                if (e == null || !e.IsAlive) continue;
                bool active = EvaluateActivation(px, e.transform.position.x, radius, e.enabled);
                if (e.enabled != active)
                {
                    e.enabled = active;
                }
            }
        }
    }
}
