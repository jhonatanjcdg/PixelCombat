using System;
using PixelFrontier.Core;
using PixelFrontier.Combat;
using PixelFrontier.Player;
using UnityEngine;

namespace PixelFrontier.World
{
    /// <summary>One trigger for a whole strip. Only the local player's vitals belong to this peer.</summary>
    [RequireComponent(typeof(BoxCollider2D))]
    public sealed class EnvironmentalHazard : MonoBehaviour
    {
        private BiomeIdentityType _biome;
        private const float DamageInterval = .8f;
        private SpriteRenderer[] _spikes;
        private Sprite _up, _warning, _down;
        private int _stage;
        private Func<double> _clock;
        private double _offset;
        private float _nextHit;
        private float _slide;
        private bool _extended;

        public void Configure(BiomeIdentityType biome, Transform visuals, float phase,
            Sprite retracted, Sprite warning)
        {
            _biome = biome;
            _spikes = biome == BiomeIdentityType.AncientRuins
                ? visuals.GetComponentsInChildren<SpriteRenderer>() : null;
            _up = _spikes != null && _spikes.Length > 0 ? _spikes[0].sprite : null;
            _down = retracted;
            _warning = warning;
            _stage = -1;
            _offset = phase;
            _clock = biome == BiomeIdentityType.AncientRuins ? ResolveClock() : null;
            GetComponent<BoxCollider2D>().isTrigger = true;
            ResetContact();
            UpdateSpikes();
        }

        // Gameplay has no Netcode assembly dependency. Bind the existing NGO clock once, including late joins.
        private static Func<double> ResolveClock()
        {
            if (CoopRuntimeBridge.IsCoopSessionActive)
            {
                var type = Type.GetType("Unity.Netcode.NetworkManager, Unity.Netcode.Runtime");
                var manager = type?.GetProperty("Singleton")?.GetValue(null);
                var system = manager?.GetType().GetProperty("NetworkTimeSystem")?.GetValue(manager);
                var getter = system?.GetType().GetProperty("ServerTime")?.GetMethod;
                if (getter != null) return (Func<double>)getter.CreateDelegate(typeof(Func<double>), system);
            }
            return () => Time.timeAsDouble;
        }

        private void ResetContact()
        {
            _nextHit = 0;
            _slide = 0;
        }

        private void OnDisable() => ResetContact();

        private void FixedUpdate()
        {
            if (_clock != null) UpdateSpikes();
        }

        private void UpdateSpikes()
        {
            if (_clock == null || _spikes == null) return;
            double t = (_clock() + _offset) % 3.2;
            _extended = t >= 1.95;
            // Half a second of visible warning before the teeth can deal damage.
            int stage = _extended ? 2 : t >= 1.45 ? 1 : 0;
            if (_stage == stage) return;
            _stage = stage;
            Sprite frame = stage == 2 ? _up : stage == 1 ? _warning : _down;
            foreach (var spike in _spikes) spike.sprite = frame;
        }

        private void OnTriggerEnter2D(Collider2D other) => Touch(other);
        private void OnTriggerStay2D(Collider2D other) => Touch(other);

        private void OnTriggerExit2D(Collider2D other)
        {
            if (other.attachedRigidbody != null && other.attachedRigidbody.transform == EntityRegistry.GetPlayerTransform())
                _slide = 0;
        }

        private void Touch(Collider2D other)
        {
            var body = other.attachedRigidbody;
            if (!isActiveAndEnabled || body == null || body.transform != EntityRegistry.GetPlayerTransform()) return;
            var player = EntityRegistry.GetPlayerStats();
            if (player == null || !player.IsAlive) return;
            if (_biome == BiomeIdentityType.SnowValley)
            {
                // Retain a little momentum when the controller brakes, without accelerating a dash.
                Vector2 v = body.linearVelocity;
                if (Mathf.Abs(v.y) > .15f || Mathf.Abs(v.x) > 6f || CoopRuntimeBridge.IsLocalInputPaused)
                {
                    _slide = 0;
                    return;
                }
                if (Mathf.Abs(v.x) < Mathf.Abs(_slide) && v.x * _slide >= 0)
                {
                    v.x = Mathf.MoveTowards(_slide, v.x, 14f * Time.fixedDeltaTime);
                    body.linearVelocity = v;
                }
                _slide = v.x;
                return;
            }

            if (Time.time < _nextHit || (_biome == BiomeIdentityType.AncientRuins && !_extended)) return;
            _nextHit = Time.time + DamageInterval;
            int damage = 8;
            Color flash = new Color(1f, .68f, .46f);
            switch (_biome)
            {
                case BiomeIdentityType.MushroomValley:
                    if (!player.TryGetComponent(out StatusEffectHandler status) ||
                        !status.ApplyEffect(StatusEffectType.Poison, 3f)) return;
                    flash = new Color(.65f, 1f, .2f);
                    damage = 0;
                    break;
                case BiomeIdentityType.InfernoDepths:
                    if (player.TryGetComponent(out StatusEffectHandler burn))
                        burn.ApplyEffect(StatusEffectType.Burn, 3f);
                    flash = new Color(1, .3f, .04f);
                    damage = 12;
                    break;
                case BiomeIdentityType.Grasslands:
                    damage = 3;
                    break;
            }

            if (damage > 0) player.ApplyDirectDamage(damage);
            VFXManager.Instance?.SpawnBurst(player.transform.position + Vector3.up * .3f, flash, Color.white, 7);
            AudioManager.Instance?.PlaySFX(SfxId.Hit, .68f);
            if (player.IsAlive && player.TryGetComponent(out PlayerController controller))
            {
                var v = body.linearVelocity;
                v.y = Mathf.Max(v.y, 4.3f);
                controller.ApplyKnockback(v, .065f);
            }
        }
    }
}
