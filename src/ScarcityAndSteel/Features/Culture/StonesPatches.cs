using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using SandBox.View.Map;
using ScarcityAndSteel.Core.Army;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.GameComponents;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.Culture
{
    /// <summary>
    /// "The stones stay, the people change" (spec section 9). Settlement.Culture follows the people (so militia,
    /// villagers, townsfolk and tavern crowds change); the few places where the game derives architecture and setting
    /// from that field are pointed back at the builders' culture. Town and village scenes and the map models come
    /// from each settlement's own data and never change. Display only; runs wherever the player looks.
    /// </summary>
    internal static class Stones
    {
        /// <summary>The builders' culture id when it differs from the culture the settlement shows now, else null.</summary>
        public static string BuilderOf(Settlement settlement, out string currentId)
        {
            currentId = null;
            if (settlement == null || !Settings.On(K.CultureStones)) return null;
            var entry = CultureMixtureBehavior.Instance?.EntryOf(settlement);
            currentId = settlement.Culture?.StringId;
            var builder = entry?.BuilderCulture;
            if (builder == null || currentId == null || string.Equals(builder, currentId, StringComparison.Ordinal)) return null;
            return builder;
        }

        /// <summary>A meeting scene (outside the walls) of the builders' culture, picked without random numbers.</summary>
        public static string MeetingScene(Settlement settlement, string chosen)
        {
            var builder = BuilderOf(settlement, out _);
            if (builder == null) return chosen;
            var scenes = GameSceneDataManager.Instance?.MeetingScenes;
            if (scenes == null) return chosen;
            var candidates = new List<string>();
            foreach (var scene in scenes)
            {
                if (!string.IsNullOrEmpty(scene.SceneID) && string.Equals(scene.Culture?.StringId, builder, StringComparison.Ordinal))
                {
                    candidates.Add(scene.SceneID);
                }
            }

            if (candidates.Count == 0 || candidates.Contains(chosen)) return chosen;
            candidates.Sort(StringComparer.Ordinal);
            return candidates[(int)(ArmyTemplates.StableHash(settlement.StringId) % (uint)candidates.Count)];
        }
    }

    /// <summary>The settlement's weather atmosphere ("semicloudy_&lt;culture&gt;") keeps the builders' culture.</summary>
    [HarmonyPatch(typeof(DefaultMapWeatherModel), "GetSelectedAtmosphereId")]
    internal static class StonesAtmospherePatch
    {
        private static void Postfix(ref string __result)
        {
            try
            {
                var builder = Stones.BuilderOf(Settlement.CurrentSettlement, out var current);
                if (builder != null && string.Equals(__result, "semicloudy_" + current, StringComparison.Ordinal)) __result = "semicloudy_" + builder;
            }
            catch (Exception ex)
            {
                Log.Error("culture.stones", ex, "atmosphere");
            }
        }
    }

    /// <summary>Tavern, arena and keep menu backgrounds ("&lt;culture&gt;_tavern" etc.) keep the builders' culture.</summary>
    [HarmonyPatch]
    internal static class StonesMenuBackgroundPatch
    {
        private static readonly Dictionary<string, string> Suffixes = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["town_backstreet_on_init"] = "_tavern",
            ["game_menu_town_menu_arena_on_init"] = "_arena",
            ["game_menu_town_menu_keep_on_init"] = "_keep"
        };

        private static IEnumerable<MethodBase> TargetMethods()
        {
            foreach (var name in Suffixes.Keys)
            {
                var method = AccessTools.Method(typeof(PlayerTownVisitCampaignBehavior), name);
                if (method != null) yield return method;
            }
        }

        private static void Postfix(MenuCallbackArgs args, MethodBase __originalMethod)
        {
            try
            {
                if (args?.MenuContext == null || __originalMethod == null || !Suffixes.TryGetValue(__originalMethod.Name, out var suffix)) return;
                var builder = Stones.BuilderOf(Settlement.CurrentSettlement, out _);
                if (builder != null) args.MenuContext.SetBackgroundMeshName(builder + suffix);
            }
            catch (Exception ex)
            {
                Log.Error("culture.stones", ex, "menu background");
            }
        }
    }

    /// <summary>Map conversation scenes inside settlements ("conv_&lt;culture&gt;_...") keep the builders' culture.</summary>
    [HarmonyPatch(typeof(DefaultMapConversationDataProvider), "SandBox.View.Map.IMapConversationDataProvider.GetAtmosphereNameFromData")]
    internal static class StonesConversationScenePatch
    {
        private static void Postfix(MapConversationTableauData data, ref string __result)
        {
            try
            {
                if (__result == null) return;
                var builder = Stones.BuilderOf(data?.Settlement, out var current);
                if (builder == null) return;
                var prefix = "conv_" + current + "_";
                if (__result.StartsWith(prefix, StringComparison.Ordinal)) __result = "conv_" + builder + "_" + __result.Substring(prefix.Length);
            }
            catch (Exception ex)
            {
                Log.Error("culture.stones", ex, "conversation scene");
            }
        }
    }

    /// <summary>Meeting scenes outside a besieged settlement's walls keep the builders' culture.</summary>
    [HarmonyPatch(typeof(EncounterGameMenuBehavior), "GetMeetingScene")]
    internal static class StonesEncounterMeetingPatch
    {
        private static void Postfix(ref string __result)
        {
            try
            {
                __result = Stones.MeetingScene(Settlement.CurrentSettlement, __result);
            }
            catch (Exception ex)
            {
                Log.Error("culture.stones", ex, "encounter meeting scene");
            }
        }
    }

    /// <summary>Parley scenes outside a settlement's walls keep the builders' culture.</summary>
    [HarmonyPatch(typeof(ParleyCampaignBehavior), "GetMeetingScene")]
    internal static class StonesParleyMeetingPatch
    {
        private static void Postfix(PartyBase ____parleyedParty, ref string __result)
        {
            try
            {
                __result = Stones.MeetingScene(____parleyedParty?.Settlement, __result);
            }
            catch (Exception ex)
            {
                Log.Error("culture.stones", ex, "parley meeting scene");
            }
        }
    }
}
