using System;
using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Core;
using PixelFrontier.Inventory;
using PixelFrontier.Player;
using PixelFrontier.UI;
using UnityEngine;
using UnityEngine.Rendering.Universal;

namespace PixelFrontier.World
{
    [Flags]
    public enum AdventureFlag
    {
        None = 0, GuardianDown = 1, Key = 2, Vault = 4, Curse = 8,
        Trial = 16, TrialWon = 32, SecretA = 64, SecretB = 128, Victory = 256
    }

    [Serializable]
    public sealed class AdventureKit
    {
        public Sprite chestIcon, shrineIcon, bossIcon, dot;
        public Sprite runeOff, runeOn, skullChest, vault, key, crack, altar, merchant, direction, aura;
        public ItemDataSO egg, potion, energy, shopKey;
    }

    // One instance per scene. The host owns shared transitions. Fog, travel and shop spending are local.
    public sealed class AdventureSession : MonoBehaviour
    {
        public static AdventureSession Current { get; private set; }
        public static Action<int, int> SendRequest;
        public static Action<int, int, int, int> PublishState;
        public int Seed { get; private set; }
        public AdventureGraph Graph { get; private set; }
        public AdventureKit Kit { get; private set; }
        public AdventureFlag State { get; private set; }
        public int CurseLeft { get; private set; }
        public int WaveLeft { get; private set; }
        public int Visited { get; private set; }
        public int ActiveRunes { get; private set; }
        public int ChestRooms { get; private set; }
        public bool Has(AdventureFlag flag) => (State & flag) != 0;
        public readonly Dictionary<int, Vector2> Runes = new();
        private readonly Dictionary<AdventureFlag, AdventureSite> _sites = new();
        private readonly Dictionary<int, AdventureFlag> _locks = new();
        private readonly List<CombatEntityBase> _wave = new();
        private readonly List<(LootChest loot, int id)> _chests = new();
        private CombatEntityBase _guardian;
        private Func<Vector2, int, EnemyAI> _spawn;
        private AdventureMap _map;
        private bool _died, _pendingEgg;
        private int _trialSize;
        private Transform _aura;
        private Vector2 _guardianStart;
        private SpriteRenderer _trialIcon;
        private Light2D _trialLight;

        public void Setup(AdventureGraph graph, AdventureKit kit, int seed, RectTransform track,
            Func<Vector2, int, EnemyAI> spawn)
        {
            Current = this;
            Graph = graph;
            Kit = kit;
            Seed = seed;
            _spawn = spawn;
            _trialSize = new System.Random(unchecked(seed ^ 0x45a227)).Next(3, 5);
            EventBus.Subscribe<EnemyKilledEvent>(Killed);
            EventBus.Subscribe<PlayerDiedEvent>(Died);
            if (track != null)
            {
                _map = gameObject.AddComponent<AdventureMap>();
                _map.Build(this, track);
            }
            foreach (var room in graph.Rooms) PlaceSites(room);
        }

        private void OnDestroy()
        {
            EventBus.Unsubscribe<EnemyKilledEvent>(Killed);
            EventBus.Unsubscribe<PlayerDiedEvent>(Died);
            if (Current == this) Current = null;
        }

        private void Died(PlayerDiedEvent evt)
        {
            _died = true;
            _map?.Close();
        }

        private SpriteRenderer Draw(Sprite sprite, Vector2 pos, int order = 4)
        {
            var go = new GameObject(sprite.name);
            go.transform.SetParent(transform, false);
            go.transform.position = pos;
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sprite;
            sr.sortingOrder = order;
            return sr;
        }

        private AdventureSite Site(AdventureRoom room, Sprite sprite, Vector2 offset, AdventureFlag flag,
            string prompt, Action local = null)
        {
            var sr = Draw(sprite, room.Center + offset);
            var site = sr.gameObject.AddComponent<AdventureSite>();
            site.Setup(this, flag, prompt, local);
            if (flag != AdventureFlag.None) _sites.Add(flag, site);
            return site;
        }

        private void PlaceSites(AdventureRoom r)
        {
            if (r.Rune)
            {
                var site = Site(r, Kit.runeOff, new Vector2(r.Kind == RoomKind.Entry ? -4 : -4.5f, 0),
                    AdventureFlag.None, "[E] Viaje por runas", () => _map?.Open(r.Id));
                Runes.Add(r.Id, site.transform.position);
                site.RuneId = r.Id;
                site.Lamp(new Color(.18f,.85f,1f)).enabled = false;
            }
            switch (r.Kind)
            {
                case RoomKind.Guardian:
                    _guardianStart = r.Center + Vector2.right;
                    _aura = Draw(Kit.aura, _guardianStart, 3).transform;
                    var key = Site(r, Kit.key, Vector2.right, AdventureFlag.Key, "[E] Recoger llave de mazmorra");
                    key.Lamp(Color.yellow);
                    key.gameObject.SetActive(false);
                    break;
                case RoomKind.Vault:
                case RoomKind.Secret:
                    bool vault = r.Kind == RoomKind.Vault;
                    var flag = vault ? AdventureFlag.Vault :
                        _sites.ContainsKey(AdventureFlag.SecretA) ? AdventureFlag.SecretB : AdventureFlag.SecretA;
                    _locks.Add(r.Id, flag);
                    Site(r, vault ? Kit.vault : Kit.crack, Vector2.up * 3.5f, flag,
                        vault ? "[E] Abrir bóveda" : "[E] Romper muro").Seal(!vault);
                    break;
                case RoomKind.Curse:
                    Site(r, Kit.skullChest, Vector2.zero, AdventureFlag.Curse, "[E] +12 gemas · daño ×2 durante 6 bajas")
                        .Lamp(new Color(1,.12f,.36f));
                    break;
                case RoomKind.Trial:
                    var trial = Site(r, Kit.altar, Vector2.zero, AdventureFlag.Trial,
                        $"[E] Desafío · {_trialSize} enemigos");
                    _trialIcon = trial.GetComponent<SpriteRenderer>();
                    _trialLight = trial.Lamp(new Color(.87f,.36f,1));
                    break;
                case RoomKind.Merchant:
                    Site(r, Kit.merchant, new Vector2(1.5f,0), AdventureFlag.None, "[E] Mercader errante",
                        () => _map?.Shop());
                    break;
            }
        }

        public void BindLoot(GameObject go, Vector2 pos)
        {
            if (go == null) return;
            int id = Graph.Locate(pos).Id;
            if (go.TryGetComponent(out LootChest chest)) _chests.Add((chest, id));
            if (_locks.TryGetValue(id, out var flag)) _sites[flag].Conceal(go);
        }

        public void BindGuardian(CombatEntityBase enemy) => _guardian = enemy;
        public bool IsLocked(int id) => _locks.TryGetValue(id, out var flag) && !Has(flag);

        private void Update()
        {
            var player = EntityRegistry.GetPlayerTransform();
            if (player == null) return;
            var here = Graph.Locate(player.position);
            int bit = 1 << here.Id;
            if ((Visited & bit) == 0)
            {
                Visited |= bit;
                _map?.Refresh();
            }
            if (_aura != null && !Has(AdventureFlag.GuardianDown))
            {
                if (_guardian == null && CoopRuntimeBridge.IsCoopClient)
                {
                    foreach (var enemy in EntityRegistry.Enemies)
                        if (enemy != null && Vector2.Distance(enemy.transform.position, _guardianStart) < 2)
                        { _guardian = enemy; break; }
                }
                if (_guardian != null) _aura.position = _guardian.transform.position;
            }
            int chestMask = 0;
            for (int i = 0; i < _chests.Count; i++)
            {
                var (chest, id) = _chests[i];
                if (chest == null || chest.Opened) continue;
                if (!IsLocked(id)) chestMask |= 1 << id;
            }
            if (ChestRooms != chestMask) { ChestRooms = chestMask; _map?.Refresh(); }
        }

        public void Discover(int room)
        {
            if ((ActiveRunes & (1 << room)) != 0) return;
            ActiveRunes |= 1 << room;
            Visited |= 1 << room;
            AudioManager.Instance?.PlaySFX(SfxId.Pickup);
            VFXManager.Instance?.SpawnMagicExplosion(Runes[room] + Vector2.up, Color.cyan);
            _map?.Refresh();
        }

        public bool Travel(int origin, int target)
        {
            if (origin == target || !Runes.TryGetValue(origin, out var from) || !Runes.TryGetValue(target, out var to) ||
                (ActiveRunes & (1 << target)) == 0 || (ActiveRunes & (1 << origin)) == 0) return false;
            var p = EntityRegistry.GetPlayerStats();
            if (p == null || !p.IsAlive || Vector2.Distance(p.transform.position, from) > 2.8f ||
                !p.TryGetComponent(out Rigidbody2D body)) return false;
            body.linearVelocity = Vector2.zero;
            body.position = to + Vector2.up * .12f;
            p.transform.position = body.position;
            if (Camera.main != null && Camera.main.TryGetComponent(out CameraFollow2D follow)) follow.SnapToTarget();
            VFXManager.Instance?.SpawnMagicExplosion(to + Vector2.up, Color.cyan);
            AudioManager.Instance?.PlaySFX(SfxId.ComboSuccess);
            return true;
        }

        internal void Request(AdventureFlag flag, GameObject actor)
        {
            if (flag == AdventureFlag.Trial && _pendingEgg) { GrantEgg(); return; }
            if (flag == AdventureFlag.Vault && !Has(AdventureFlag.Key)) { Toast("Busca al guardián de la llave"); return; }
            if (CoopRuntimeBridge.IsCoopClient) SendRequest?.Invoke(Seed, (int)flag);
            else Authorize(flag, actor.transform.position);
        }

        public void Authorize(AdventureFlag flag, Vector2 from)
        {
            if (CoopRuntimeBridge.IsCoopClient || Has(flag) || !_sites.TryGetValue(flag, out var site) ||
                !site.gameObject.activeSelf) return;
            Vector2 d = from - (Vector2)site.transform.position;
            if (Mathf.Abs(d.x) > (site.IsGate ? 6.5f : 3.5f) || Mathf.Abs(d.y) > 3.75f) return;
            if (flag == AdventureFlag.Key && !Has(AdventureFlag.GuardianDown)) return;
            if (flag == AdventureFlag.Vault && !Has(AdventureFlag.Key)) return;
            if (flag == AdventureFlag.Trial)
            {
                for (int i = 0; i < _trialSize; i++)
                {
                    Vector2 socket = new((i % 2 == 0 ? -1 : 1) * (i < 2 ? 6 : 4), i < 2 ? .05f : 1.8f);
                    var enemy = _spawn((Vector2)site.transform.position + socket, i);
                    if (enemy != null) _wave.Add(enemy);
                }
                if (_wave.Count == 0) return;
            }
            Commit(State | flag, flag == AdventureFlag.Curse ? 6 : CurseLeft, _wave.Count);
        }

        private void Killed(EnemyKilledEvent evt)
        {
            if (CoopRuntimeBridge.IsCoopClient || evt.IsBoss) return;
            var flags = State;
            if (_guardian != null && !_guardian.IsAlive) flags |= AdventureFlag.GuardianDown;
            _wave.RemoveAll(e => e == null || !e.IsAlive);
            if (Has(AdventureFlag.Trial) && _wave.Count == 0) flags |= AdventureFlag.TrialWon;
            if (flags != State || CurseLeft > 0 || WaveLeft != _wave.Count)
                Commit(flags, Mathf.Max(0, CurseLeft - 1), _wave.Count);
        }

        public void Victory() => Commit(State | AdventureFlag.Victory, CurseLeft, WaveLeft);

        private void Commit(AdventureFlag flags, int curse, int wave)
        {
            Apply(flags, curse, wave, false);
            if (CoopRuntimeBridge.IsCoopHost) PublishState?.Invoke(Seed, (int)flags, curse, wave);
        }

        public void Apply(AdventureFlag flags, int curse, int wave, bool snapshot)
        {
            var added = flags & ~State;
            bool broke = CurseLeft > 0 && curse == 0;
            State = flags;
            CurseLeft = curse;
            WaveLeft = wave;
            if ((added & AdventureFlag.GuardianDown) != 0)
            {
                if (_aura != null) _aura.gameObject.SetActive(false);
                _sites[AdventureFlag.Key].gameObject.SetActive(!Has(AdventureFlag.Key));
                if (!snapshot) Toast("Guardián vencido · recoge la llave en su sala");
            }
            foreach (var pair in _sites)
                if ((added & pair.Key) != 0 && pair.Key != AdventureFlag.Trial)
                    pair.Value.Reveal(snapshot);
            if ((added & AdventureFlag.Trial) != 0) _sites[AdventureFlag.Trial].Prompt = "Derrota a la oleada";
            if ((added & AdventureFlag.TrialWon) != 0)
            {
                _trialLight.enabled = false;
                _trialIcon.color = Color.gray;
                _sites[AdventureFlag.Trial].Prompt = "Desafío completado";
                if (!snapshot) GrantEgg();
            }
            if (!snapshot)
            {
                var player = EntityRegistry.GetPlayerTransform();
                if ((added & AdventureFlag.GuardianDown) != 0) GrantMaterial(_essence, 1, _guardianStart);
                if ((added & AdventureFlag.Victory) != 0)
                {
                    var save = GameManager.Instance?.CurrentSaveData;
                    if (save != null)
                    {
                        save.completedExplorationBiomes |= 1 << (int)_biome;
                        save.highestBiomeUnlocked = Mathf.Max(save.highestBiomeUnlocked,
                            Mathf.Min((int)_biome + 2, (int)BiomeIdentityType.InfernoDepths + 1));
                    }
                    if (_essence != null) GrantMaterial(_essence, 2, player != null ? player.position : transform.position);
                    else GameManager.Instance?.SaveGame();
                }
                if ((added & AdventureFlag.Curse) != 0) Award(12, "Maldición · +12 gemas");
                if ((added & AdventureFlag.Key) != 0) Toast("Llave de mazmorra obtenida");
                if ((added & AdventureFlag.Victory) != 0 && !_died) Award(8, "Sin morir · +8 gemas");
                if (broke)
                {
                    var p = EntityRegistry.GetPlayerTransform();
                    if (p != null) VFXManager.Instance?.SpawnLevelUp(p.position);
                    AudioManager.Instance?.PlaySFX(SfxId.LevelUp);
                    Toast("Maldición rota");
                }
            }
            _map?.Refresh();
        }

        private ItemDataSO _essence;
        private BiomeIdentityType _biome;
        public void SetBiomeRewards(BiomeIdentityType biome, ItemDataSO essence)
        {
            _biome = biome;
            _essence = biome == BiomeIdentityType.Grasslands ? null : essence;
        }
        public void MarkChest(LootChest chest, int roomId) => _chests.Add((chest, roomId));

        public static void GrantMaterial(ItemDataSO item, int count, Vector3 where)
        {
            if (item == null) return;
            var inventory = InventoryManager.Instance;
            int remaining = inventory != null ? inventory.AddItem(item, count) : count;
            if (remaining > 0) PickupItem.SpawnDynamicDrop(item, remaining, where + Vector3.up * .6f, Vector2.up * 3, false);
            if (remaining < count) Toast($"+{count - remaining} {item.displayName}");
            if (remaining > 0) Toast($"Mochila llena · {remaining} {item.displayName} en el suelo");
            GameManager.Instance?.SaveGame();
        }

        private void GrantEgg()
        {
            var inv = InventoryManager.Instance;
            _pendingEgg = inv == null || !inv.TryExecuteTransaction(null, new[] { new InventoryItemDelta(Kit.egg, 1) }, out _);
            _sites[AdventureFlag.Trial].Prompt = _pendingEgg ? "[E] Recoger huevo" : "Desafío completado";
            Toast(_pendingEgg ? "Libera espacio y vuelve al altar" : "Desafío superado · +1 huevo de mascota");
            if (!_pendingEgg) GameManager.Instance?.SaveGame();
        }

        private static void Award(int gems, string message)
        {
            var save = GameManager.Instance?.CurrentSaveData;
            if (save == null) return;
            save.gems += gems;
            Economy(save.gold, save.survivalTokens, save.gems);
            Toast(message);
        }

        public string Buy(ItemDataSO item, int price)
        {
            var save = GameManager.Instance?.CurrentSaveData;
            var inv = InventoryManager.Instance;
            if (save == null || inv == null || item == null || price <= 0 || save.gold < price)
            return "Oro insuficiente";
            if (!inv.TryExecuteTransaction(null, new[] { new InventoryItemDelta(item, 1) }, out _))
            return "Mochila llena";
            save.gold -= price;
            Economy(save.gold, save.survivalTokens, save.gems);
            AudioManager.Instance?.PlaySFX(SfxId.Pickup);
            _map?.Refresh();
            return "Comprado · " + item.displayName;
        }

        private static void Economy(int gold, int tokens, int gems)
        {
            EventBus.Publish(new EconomyChangedEvent(gold, tokens, gems));
            GameManager.Instance?.SaveGame();
        }

        public static void Toast(string message) => EventBus.Publish(new CoopToastMessageEvent(message));
    }
}
