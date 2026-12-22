using System.Collections.Generic;
using PixelFrontier.Core;
using PixelFrontier.World;

namespace PixelFrontier.Quests
{
    public readonly struct TownNpcProfile
    {
        public string NpcId { get; }
        public string DisplayName { get; }
        public string RoleTitle { get; }
        public string DailyActivity { get; }
        public TownBuildingType AssociatedBuilding { get; }

        public TownNpcProfile(string npcId, string displayName, string roleTitle, string dailyActivity, TownBuildingType building)
        {
            NpcId = npcId;
            DisplayName = displayName;
            RoleTitle = roleTitle;
            DailyActivity = dailyActivity;
            AssociatedBuilding = building;
        }
    }

    /// <summary>
    /// 8 original TownHub NPCs with Spanish names, roles, daily activities, and contextual
    /// dialogue driven by player progression (Phase 8).
    /// </summary>
    public static class TownNpcCatalog
    {
        private static readonly TownNpcProfile[] Npcs =
        {
            new("npc_aldric", "Aldric el Herrero", "Maestro de Forja", "Templando acero junto al yunque", TownBuildingType.Blacksmith),
            new("npc_lyra", "Lyra la Alquimista", "Boticaria", "Destilando esencias curativas", TownBuildingType.Alchemist),
            new("npc_bram", "Bram el Guardián", "Intendente del Almacén", "Inventariando cofres del pueblo", TownBuildingType.Warehouse),
            new("npc_mina", "Mina la Cuidadora", "Maestra de Mascotas", "Cuidando huevos en la incubadora", TownBuildingType.Hatchery),
            new("npc_garrick", "Garrick el Mercader", "Comerciante", "Ordenando mercancía rara", TownBuildingType.Shop),
            new("npc_sera", "Sera la Tabernera", "Anfitriona", "Sirviendo estofado caliente", TownBuildingType.Tavern),
            new("npc_orin", "Orin el Veterano", "Maestro de Contratos", "Actualizando el tablón de caza", TownBuildingType.ContractBoard),
            new("npc_elena", "Elena la Botánica", "Jardinera Medicinal", "Regando hierbas curativas", TownBuildingType.MedicinalGarden)
        };

        public static IReadOnlyList<TownNpcProfile> AllNpcs => Npcs;

        public static TownNpcProfile GetProfile(string npcId)
        {
            for (int i = 0; i < Npcs.Length; i++)
            {
                if (Npcs[i].NpcId == npcId) return Npcs[i];
            }
            return Npcs[0];
        }

        public static string ResolveContextualDialogue(string npcId, PlayerSaveData save)
        {
            TownNpcProfile p = GetProfile(npcId);
            if (save == null)
            {
                return $"Hola, soy {p.DisplayName}. ¡Bienvenido a Pixel Frontier!";
            }

            int completedTutorials = save.completedQuestIds != null ? save.completedQuestIds.Count : 0;
            int bossesDefeated = save.codex != null && save.codex.defeatedBossIds != null ? save.codex.defeatedBossIds.Count : 0;

            if (save.secondaryWeaponUnlocked || bossesDefeated >= 3)
            {
                return $"{p.DisplayName}: ¡Tu leyenda resuena en todo el reino! Incluso los jefes de Profundidades Ígneas temen tu nombre.";
            }
            if (save.highestSurvivalDay >= 5)
            {
                return $"{p.DisplayName}: Sobrevivir {save.highestSurvivalDay} noches demuestra un temple increíble. El pueblo está orgulloso.";
            }
            if (save.highestBiomeUnlocked >= 3)
            {
                return $"{p.DisplayName}: Veo que ya exploraste biomas avanzados (Bioma {save.highestBiomeUnlocked}). ¡Mejora el pueblo para prepararte!";
            }
            if (completedTutorials < 5)
            {
                return $"{p.DisplayName}: Llevas {completedTutorials}/5 misiones de inicio. Te recomiendo hablar con el Guía del Pueblo si necesitas ayuda.";
            }
            return $"{p.DisplayName}: ¡El pueblo crece cada día contigo! Revisa el Tablón de Contratos o mejora los edificios.";
        }
    }
}
