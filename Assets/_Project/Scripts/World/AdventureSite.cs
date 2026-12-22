using System;
using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PixelFrontier.World
{
    public sealed class AdventureSite : MonoBehaviour, IInteractable, IDamageable
    {
        private AdventureSession _session;
        private AdventureFlag _flag;
        private Action _local;
        private BoxCollider2D _box;
        private Light2D _lamp;
        private bool _breakable;
        private readonly List<Behaviour> _hidden = new();
        private readonly List<Renderer> _art = new();
        public string Prompt { get; set; }
        public int RuneId { get; set; } = -1;
        public bool IsGate { get; private set; }
        public string InteractPrompt => Prompt;
        public Transform Transform => transform;
        public bool IsAlive => _breakable && gameObject.activeSelf;
        public int Defense => 0;
        public float KnockbackResist => 1;
        public DamageTargetType TargetType => DamageTargetType.ResourceNode;
        public Vector3 HitPopupPosition => transform.position + Vector3.up;

        internal void Setup(AdventureSession session, AdventureFlag flag, string prompt, Action local)
        {
            _session = session;
            _flag = flag;
            _local = local;
            Prompt = prompt;
            _box = gameObject.AddComponent<BoxCollider2D>();
            _box.size = new Vector2(1.8f, 1.8f);
            _box.offset = Vector2.up * .9f;
            _box.isTrigger = true;
        }

        internal Light2D Lamp(Color color)
        {
            _lamp = gameObject.AddComponent<Light2D>();
            _lamp.lightType = Light2D.LightType.Point;
            _lamp.color = color;
            _lamp.pointLightOuterRadius = 3.2f;
            _lamp.intensity = 1.25f;
            return _lamp;
        }

        internal void Seal(bool breakable)
        {
            _breakable = breakable;
            IsGate = true;
            gameObject.layer = 11;
            // The Player layer ignores Resource collisions. Keep the hit target on Resource
            // and put the solid seal on Ground. Both disappear in the same state transition.
            _box.size = new Vector2(8.5f, 3);
            _box.offset = Vector2.up * 1.5f;
            var barrier = new GameObject("Seal") { layer = 8 };
            barrier.transform.SetParent(transform, false);
            var solid = barrier.AddComponent<BoxCollider2D>();
            solid.size = new Vector2(7.75f, 3);
            solid.offset = _box.offset;
        }

        // Keep components registered in their original order for the network delta stream.
        internal void Conceal(GameObject loot)
        {
            foreach (var col in loot.GetComponentsInChildren<Collider2D>())
                if (col.enabled) { _hidden.Add(col); col.enabled = false; }
            foreach (var art in loot.GetComponentsInChildren<Renderer>())
                if (art.enabled) { _art.Add(art); art.enabled = false; }
        }

        internal void Reveal(bool silent)
        {
            foreach (var col in _hidden) if (col != null) col.enabled = true;
            foreach (var art in _art) if (art != null) art.enabled = true;
            if (!silent)
            {
                VFXManager.Instance?.SpawnChestOpen(transform.position, Color.yellow);
                AudioManager.Instance?.PlaySFX(SfxId.ChestOpen);
            }
            gameObject.SetActive(false);
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (RuneId < 0 || other.attachedRigidbody == null ||
                other.attachedRigidbody.transform != EntityRegistry.GetPlayerTransform()) return;
            Activate();
        }

        private void Activate()
        {
            _session.Discover(RuneId);
            _lamp.enabled = true;
            GetComponent<SpriteRenderer>().sprite = _session.Kit.runeOn;
        }

        public void Interact(GameObject interactor)
        {
            if (interactor == null || !isActiveAndEnabled || interactor.transform != EntityRegistry.GetPlayerTransform()) return;
            if (RuneId >= 0) Activate();
            if (_local != null) _local();
            else _session.Request(_flag, interactor);
        }

        public DamageResult TakeDamage(in DamageInfo hit)
        {
            if (!IsAlive || hit.Attacker == null || hit.Attacker.transform != EntityRegistry.GetPlayerTransform()) return default;
            _session.Request(_flag, hit.Attacker);
            return new DamageResult(1, false, !IsAlive);
        }
    }
}
