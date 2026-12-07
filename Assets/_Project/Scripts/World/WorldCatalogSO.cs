using System.Collections.Generic;
using UnityEngine;

namespace PixelFrontier.World
{
    /// <summary>
    /// Central catalog of all WorldConfigSO assets so Late-Joining clients and any gameplay scene
    /// can deterministically resolve ActiveWorldId without first visiting 02_TownHub.
    /// </summary>
    [CreateAssetMenu(menuName = "PixelFrontier/WorldCatalog")]
    public sealed class WorldCatalogSO : ScriptableObject
    {
        public WorldConfigSO[] worlds;

        public WorldConfigSO FindById(string worldId)
        {
            if (string.IsNullOrWhiteSpace(worldId) || worlds == null) return null;
            for (int i = 0; i < worlds.Length; i++)
            {
                if (worlds[i] != null && worlds[i].worldId == worldId)
                {
                    return worlds[i];
                }
            }
            return null;
        }
    }
}
