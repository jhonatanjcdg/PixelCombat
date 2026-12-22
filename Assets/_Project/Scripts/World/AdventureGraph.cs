using System;
using System.Collections.Generic;
using PixelFrontier.Core;
using UnityEngine;
using Random = System.Random;

namespace PixelFrontier.World
{
    public enum RoomKind
    {
        Entry, Junction, Mine, Crossing, Shrine, Antechamber, Boss,
        Guardian, Vault, Curse, Trial, Merchant, Secret, Arena
    }

    public sealed class AdventureRoom
    {
        public int Id, Column, Level;
        public RoomKind Kind;
        public bool Rune;
        public float X => AdventureGraph.Start + (Column + .5f) * AdventureGraph.Span;
        public float Y => Level * AdventureGraph.Rise;
        public Vector2 Center => new(X, Y);
        public readonly List<AdventureRoom> Neighbors = new(4);
        public bool Leads(int dx, int dy)
        {
            foreach (var n in Neighbors)
                if (n.Column == Column + dx && n.Level == Level + dy) return true;
            return false;
        }
    }

    /// <summary>The physical cuts, map and encounter builder all consume this same graph.</summary>
    public sealed class AdventureGraph
    {
        public const float Start = -10, Span = 34, Rise = 12, End = Start + Span * 7;
        public readonly List<AdventureRoom> Rooms = new(17);
        private readonly AdventureRoom[,] _cells = new AdventureRoom[7, 3];
        public AdventureRoom At(int col, int level) => _cells[col, level + 1];

        public AdventureRoom Locate(Vector2 position)
        {
            int column = Mathf.Clamp(Mathf.FloorToInt((position.x - Start) / Span), 0, 6);
            int level = Mathf.Clamp(Mathf.FloorToInt((position.y + 2) / Rise), -1, 1);
            return At(column, level) ?? At(column, 0);
        }

        private AdventureRoom Add(int col, int level, RoomKind kind)
        {
            var room = new AdventureRoom { Column = col, Level = level, Kind = kind, Id = Rooms.Count };
            _cells[col, level + 1] = room;
            Rooms.Add(room);
            return room;
        }

        private static void Link(AdventureRoom a, AdventureRoom b)
        {
            if (a.Neighbors.Contains(b)) return;
            a.Neighbors.Add(b);
            b.Neighbors.Add(a);
        }

        // Remove a passage only if every branch still has two ways out and the entire graph is reachable.
        private void Partition(int col, int level)
        {
            var a = At(col, level);
            var b = At(col + 1, level);
            if (a.Neighbors.Count <= 2 || b.Neighbors.Count <= 2 || !a.Neighbors.Remove(b)) return;
            b.Neighbors.Remove(a);
            var queue = new Queue<AdventureRoom>();
            int visited = 1;
            queue.Enqueue(Rooms[0]);
            while (queue.Count > 0)
            {
                foreach (var n in queue.Dequeue().Neighbors)
                {
                    int bit = 1 << n.Id;
                    if ((visited & bit) != 0) continue;
                    visited |= bit;
                    queue.Enqueue(n);
                }
            }
            if (visited != (1 << Rooms.Count) - 1) Link(a, b);
        }

        public static AdventureGraph Generate(Random rng, BiomeIdentityType biome)
        {
            var graph = new AdventureGraph();
            RoomKind[] spine = { RoomKind.Entry, RoomKind.Junction, RoomKind.Crossing, RoomKind.Shrine,
                RoomKind.Arena, RoomKind.Antechamber, RoomKind.Boss };
            for (int i = 0; i < 7; i++)
            {
                var room = graph.Add(i, 0, spine[i]);
                room.Rune = i == 0 || i == 3 || i == 5;
                if (i > 0) Link(graph.At(i - 1, 0), room);
            }
            for (int side = -1; side <= 1; side += 2)
            {
                for (int i = 1; i <= 5; i++)
                {
                    var room = graph.Add(i, side, RoomKind.Mine);
                    if (i > 1) Link(graph.At(i - 1, side), room);
                    if (i % 2 == 1) Link(graph.At(i, 0), room);
                }
            }

            // Both outer lanes join the spine at the fork, rest stop and final staircase.
            int first = rng.Next(2) == 0 ? 2 : 4;
            int last = 6 - first;
            int sideRoute = rng.Next(2) == 0 ? -1 : 1;
            void Stair(int col, int row) => Link(graph.At(col, 0), graph.At(col, row));
            switch (biome)
            {
                case BiomeIdentityType.Grasslands:
                    Stair(first, 1);
                    break;
                case BiomeIdentityType.Darklands:
                    Stair(first, -1);
                    Stair(last, -1);
                    graph.Partition(first, 0);
                    graph.Partition(last - 1, -1);
                    break;
                case BiomeIdentityType.MushroomValley:
                    Stair(first, sideRoute);
                    Stair(last, -sideRoute);
                    graph.Partition(first - 1, 0);
                    graph.Partition(last, 0);
                    break;
                case BiomeIdentityType.SnowValley:
                    Stair(last, 1);
                    graph.Partition(last - 1, 1);
                    break;
                case BiomeIdentityType.AncientRuins:
                    foreach (int col in new[] { 2, 4 })
                    {
                        Stair(col, 1);
                        Stair(col, -1);
                        graph.Partition(col - 1, col == first ? 1 : -1);
                        graph.Partition(col, 0);
                    }
                    break;
                case BiomeIdentityType.InfernoDepths:
                    Stair(first, -1);
                    graph.Partition(last, 0);
                    graph.At(4, 0).Kind = RoomKind.Crossing;
                    break;
            }

            // Keep the lock off the critical path, and place its guardian on the opposite branch.
            graph.At(first, sideRoute).Kind = RoomKind.Guardian;
            graph.At(last, -sideRoute).Kind = RoomKind.Vault;
            graph.At(first, sideRoute).Rune = true;
            var free = graph.Rooms.FindAll(r => r.Kind == RoomKind.Mine);
            void Assign(RoomKind kind)
            {
                int slot = rng.Next(free.Count);
                free[slot].Kind = kind;
                free.RemoveAt(slot);
            }
            // Meadows always give the high lane a bridge. Reserve it before placing the optional sites.
            if (biome == BiomeIdentityType.Grasslands)
            {
                var high = free.FindAll(r => r.Level == 1);
                var bridge = high[rng.Next(high.Count)];
                bridge.Kind = RoomKind.Crossing;
                free.Remove(bridge);
            }
            Assign(RoomKind.Curse);
            Assign(RoomKind.Trial);
            Assign(RoomKind.Merchant);
            Assign(RoomKind.Secret);
            if (rng.Next(2) == 0) Assign(RoomKind.Secret);
            if (biome != BiomeIdentityType.Grasslands)
                Assign(biome == BiomeIdentityType.InfernoDepths ? RoomKind.Crossing : RoomKind.Arena);
            return graph;
        }
    }
}
