using PixelFrontier.Core;
using UnityEngine;
using Random = System.Random;

namespace PixelFrontier.World
{
    /// <summary>Local sockets reserve the outer eight metres for vertical circulation.</summary>
    internal sealed class DungeonRooms
    {
        private readonly Random _rng;
        private readonly int _resources, _enemies, _ore, _basic;
        private readonly BiomeIdentityType _biome;
        private readonly GeneratedWorldLayout _plan;
        private AdventureRoom _room;
        private int Zone => _room.Column == 6 ? 3 : _room.Column >= 3 ? 2 : _room.Column >= 2 ? 1 : 0;

        internal DungeonRooms(Random rng, int resources, int enemies, WorldConfigSO config)
        {
            _rng = rng;
            _resources = resources;
            _enemies = enemies;
            _biome = config != null ? config.biomeIdentity : BiomeIdentityType.Grasslands;
            _plan = new GeneratedWorldLayout
            {
                Graph = AdventureGraph.Generate(rng, _biome), ZoneCount = 4,
                StartX = AdventureGraph.Start, EndX = AdventureGraph.End, HasEndBoss = true,
                EndBossX = AdventureGraph.End - 14,
                BossZone = new BossZoneInfo
                {
                    HasBoss = true, EntranceX = AdventureGraph.End - AdventureGraph.Span,
                    ArenaStartX = AdventureGraph.End - AdventureGraph.Span, ArenaEndX = AdventureGraph.End - 1,
                    BossSpawnX = AdventureGraph.End - 14, ReturnPortalX = AdventureGraph.End - 3
                }
            };
            if (config == null) return;
            for (int i = 0; i < resources; i++)
            {
                string id = config.resourcePool[i] != null ? config.resourcePool[i].name : "";
                if (id == "Node_Tree" || id == "Node_Rock" || id == "Node_IronOre") _basic = i;
                if (id == "Node_Obsidian" || id == "Node_IceCrystal" ||
                    (id.EndsWith("Ore", System.StringComparison.Ordinal) && _biome != BiomeIdentityType.InfernoDepths)) _ore = i;
            }
        }

        internal GeneratedWorldLayout Build()
        {
            foreach (var room in _plan.Graph.Rooms)
            {
                _room = room;
                switch (room.Kind)
                {
                    case RoomKind.Entry:
                        Feature(TerrainFeatureKind.Torch, -14);
                        Feature(TerrainFeatureKind.Torch, -9);
                        Feature(TerrainFeatureKind.Sign, 0);
                        Node(5, 0, _basic);
                        Node(9, 0, _resources > 1 ? (_basic + 1) % _resources : 0);
                        break;
                    case RoomKind.Crossing: Crossing(); break;
                    case RoomKind.Mine: Mine(); break;
                    case RoomKind.Vault:
                    case RoomKind.Secret: Pocket(); break;
                    case RoomKind.Shrine:
                        Feature(TerrainFeatureKind.RestCampfire, 0);
                        Node(4, 0, _basic);
                        Node(7, 0, _ore);
                        break;
                    case RoomKind.Guardian:
                        Guard(1, 0, 1, elite: true);
                        Guard(6, 0, 0);
                        Deck(5, 1.75f);
                        Node(5, 1.75f, _ore);
                        break;
                    case RoomKind.Curse:
                        Guard(-5, 0, 0);
                        Guard(5, 0, 1);
                        break;
                    case RoomKind.Trial:
                        Deck(-4, 1.75f);
                        Deck(4, 1.75f);
                        break;
                    case RoomKind.Merchant: Feature(TerrainFeatureKind.Backdrop, 0); break;
                    case RoomKind.Antechamber:
                        Feature(TerrainFeatureKind.Torch, 6);
                        Feature(TerrainFeatureKind.Torch, -6);
                        Node(3, 0, _ore);
                        break;
                    case RoomKind.Boss:
                        Feature(TerrainFeatureKind.Torch, -16);
                        Feature(TerrainFeatureKind.Torch, -13);
                        Feature(TerrainFeatureKind.RuinPillar, -9);
                        Feature(TerrainFeatureKind.RuinPillar, 12);
                        Feature(TerrainFeatureKind.Backdrop, 0);
                        Deck(-5, 1.75f);
                        Deck(7.5f, 1.75f);
                        break;
                    default: Arena(); break;
                }
            }
            return _plan;
        }

        private void Feature(TerrainFeatureKind kind, float x, float y = 0, float w = 1, float h = 1)
        {
            _plan.TerrainFeatures.Add(new GeneratedTerrainFeature(kind, _room.X + x, _room.Y + y, w, h, Zone,
                kind == TerrainFeatureKind.Bridge, kind == TerrainFeatureKind.HazardZone ? _rng.Next(32) * .1f : 0));
        }

        private void Deck(float x, float top, bool bridge = false)
        {
            Feature(bridge ? TerrainFeatureKind.Bridge : TerrainFeatureKind.Platform, x, top, bridge ? 3.5f : 4, .5f);
            _plan.Platforms.Add(new GeneratedSpawnPoint(_room.X + x, _room.Y + top, 0, Zone));
        }

        private void Node(float x, float top, int id)
        {
            if (_resources > 0) _plan.Resources.Add(new GeneratedSpawnPoint(_room.X+x, _room.Y+top, id % _resources, Zone));
        }

        private void Chest(float x, float top, bool premium = false)
        {
            _plan.ChestXs.Add(_room.X + x);
            _plan.Chests.Add(new GeneratedSpawnPoint(_room.X+x, _room.Y+top, premium ? 1 : 0, Zone));
        }

        private void Guard(float x, float top, int species, bool ranged = false, bool elite = false)
        {
            if (_enemies == 0) return;
            var p = new GeneratedSpawnPoint(_room.X + x, _room.Y + top + .05f, species % _enemies, Zone);
            _plan.Enemies.Add(p);
            _plan.DetailedEnemies.Add(new GeneratedEnemySpawn(p.X, p.Y, p.PoolIndex, Zone,
                elite ? EnemyRarityTier.Elite : EnemyRarityTier.Common, 2.1f, 1.16f, ranged));
        }

        private void Arena()
        {
            int side = _rng.Next(2) == 0 ? -1 : 1;
            Feature(TerrainFeatureKind.Backdrop, 0);
            bool highBridge = _room.Level == 1 && _biome == BiomeIdentityType.Grasslands;
            Deck(-3.5f, 1.75f, highBridge);
            Deck(3.5f, 1.75f, highBridge);
            Guard(-6.75f, 0, 0);
            Guard(3.5f * side, 1.75f, 1, ranged:true);
            Guard(6.75f, 0, 0);
            Chest(-3.5f * side, 1.75f);
        }

        private void Mine()
        {
            Feature(TerrainFeatureKind.Backdrop, 0);
            Deck(-4.5f, 1.75f);
            Deck(0, 3.25f);
            Deck(4.5f, 1.75f);
            // Leave the staircase side completely clear, including the widest tree sprite.
            int bank = _room.Level > 0 ? 1 : -1;
            for (int i = 0; i < _resources; i++) Node(bank * (8 + i * 2.5f), 0, i);
            Node(-4.5f, 1.75f, _ore);
            Node(0, 3.25f, _ore);
            Node(4.5f, 1.75f, _ore);
            Guard(-1.25f, 0, 0);
            Guard(1.25f, 0, 1);
        }

        private void Pocket()
        {
            Deck(-5.75f, 1.75f);
            Deck(5.75f, 1.75f);
            Deck(-2, 3.5f);
            Deck(2, 3.5f);
            Node(0, 3.5f, _ore);
            Chest(-2.5f, 3.5f, true);
            if (_room.Kind == RoomKind.Vault) Chest(2.5f, 3.5f, true);
            Guard(-1.25f, 0, 0);
            Guard(1.25f, 0, 1);
        }

        private void Crossing()
        {
            bool ice = _biome == BiomeIdentityType.SnowValley;
            Feature(ice ? TerrainFeatureKind.SlipperyIce : TerrainFeatureKind.HazardZone, 0,
                ice ? 0 : -1, 10, ice ? .2f : .625f);
            Deck(-3.75f, .625f, true);
            Deck(0, 1.375f, true);
            Deck(3.75f, .625f, true);
            Deck((_rng.Next(2) == 0 ? -1 : 1) * 3.75f, 3.125f);
        }
    }
}
