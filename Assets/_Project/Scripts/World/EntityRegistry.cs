using System.Collections.Generic;
using PixelFrontier.Combat;
using PixelFrontier.Pets;
using PixelFrontier.Player;
using UnityEngine;

namespace PixelFrontier.World
{
    /// <summary>
    /// Zero-allocation static registry for active world entities (Enemies, Bosses, Chests, ResourceNodes, Traps, Players, Pet)
    /// replacing repeated FindObjectsByType calls in hot paths (Phase 9).
    /// </summary>
    public static class EntityRegistry
    {
        private static readonly List<EnemyAI> _enemies = new(32);
        private static readonly List<BossAI> _bosses = new(4);
        private static readonly List<LootChest> _chests = new(16);
        private static readonly List<ResourceNode> _resourceNodes = new(32);
        private static readonly List<TrapBase> _traps = new(32);
        private static readonly List<PlayerStats> _players = new(4);
        private static Transform _cachedPlayer;
        private static PlayerStats _cachedPlayerStats;
        private static PetController _cachedPet;

        public static IReadOnlyList<EnemyAI> Enemies => _enemies;
        public static IReadOnlyList<BossAI> Bosses => _bosses;
        public static IReadOnlyList<LootChest> Chests => _chests;
        public static IReadOnlyList<ResourceNode> ResourceNodes => _resourceNodes;
        public static IReadOnlyList<TrapBase> Traps => _traps;
        public static IReadOnlyList<PlayerStats> Players => _players;
        public static PetController ActivePet => _cachedPet;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        public static void ClearAll()
        {
            _enemies.Clear();
            _bosses.Clear();
            _chests.Clear();
            _resourceNodes.Clear();
            _traps.Clear();
            _players.Clear();
            _cachedPlayer = null;
            _cachedPlayerStats = null;
            _cachedPet = null;
        }

        public static void SetPlayerTransform(Transform t)
        {
            _cachedPlayer = t;
            if (t != null && t.TryGetComponent(out PlayerStats stats))
            {
                _cachedPlayerStats = stats;
            }
        }

        public static Transform GetPlayerTransform()
        {
            if (_cachedPlayer == null)
            {
                for (int i = 0; i < _players.Count; i++)
                {
                    PlayerStats p = _players[i];
                    if (p != null)
                    {
                        _cachedPlayer = p.transform;
                        _cachedPlayerStats = p;
                        return _cachedPlayer;
                    }
                }

                GameObject pGo = GameObject.FindWithTag("Player");
                if (pGo != null)
                {
                    _cachedPlayer = pGo.transform;
                    if (_cachedPlayerStats == null) pGo.TryGetComponent(out _cachedPlayerStats);
                }
            }
            return _cachedPlayer;
        }

        public static PlayerStats GetPlayerStats()
        {
            if (_cachedPlayerStats != null) return _cachedPlayerStats;

            for (int i = 0; i < _players.Count; i++)
            {
                PlayerStats p = _players[i];
                if (p != null)
                {
                    _cachedPlayerStats = p;
                    if (_cachedPlayer == null) _cachedPlayer = p.transform;
                    return _cachedPlayerStats;
                }
            }

            Transform t = GetPlayerTransform();
            if (t != null) t.TryGetComponent(out _cachedPlayerStats);
            return _cachedPlayerStats;
        }

        public static int CountAliveEnemies()
        {
            int count = 0;
            for (int i = 0; i < _enemies.Count; i++)
            {
                EnemyAI e = _enemies[i];
                if (e != null && e.IsAlive && e.gameObject.activeInHierarchy)
                {
                    count++;
                }
            }
            return count;
        }

        public static void RegisterEnemy(EnemyAI e)
        {
            if (e != null && !_enemies.Contains(e)) _enemies.Add(e);
        }

        public static void UnregisterEnemy(EnemyAI e) => _enemies.Remove(e);

        public static void RegisterBoss(BossAI b)
        {
            if (b != null && !_bosses.Contains(b)) _bosses.Add(b);
        }

        public static void UnregisterBoss(BossAI b) => _bosses.Remove(b);

        public static void RegisterChest(LootChest c)
        {
            if (c != null && !_chests.Contains(c)) _chests.Add(c);
        }

        public static void UnregisterChest(LootChest c) => _chests.Remove(c);

        public static void RegisterResourceNode(ResourceNode n)
        {
            if (n != null && !_resourceNodes.Contains(n)) _resourceNodes.Add(n);
        }

        public static void UnregisterResourceNode(ResourceNode n) => _resourceNodes.Remove(n);

        public static void RegisterTrap(TrapBase t)
        {
            if (t != null && !_traps.Contains(t)) _traps.Add(t);
        }

        public static void UnregisterTrap(TrapBase t) => _traps.Remove(t);

        public static void RegisterPlayer(PlayerStats p)
        {
            if (p == null) return;
            if (!_players.Contains(p)) _players.Add(p);
            _cachedPlayerStats = p;
            _cachedPlayer = p.transform;
        }

        public static void UnregisterPlayer(PlayerStats p)
        {
            if (p == null) return;
            _players.Remove(p);
            if (_cachedPlayerStats == p || _cachedPlayer == p.transform)
            {
                _cachedPlayerStats = null;
                _cachedPlayer = null;
                for (int i = 0; i < _players.Count; i++)
                {
                    if (_players[i] != null)
                    {
                        _cachedPlayerStats = _players[i];
                        _cachedPlayer = _players[i].transform;
                        break;
                    }
                }
            }
        }

        public static void RegisterPet(PetController p)
        {
            if (p != null) _cachedPet = p;
        }

        public static void UnregisterPet(PetController p)
        {
            if (_cachedPet == p) _cachedPet = null;
        }
    }
}
