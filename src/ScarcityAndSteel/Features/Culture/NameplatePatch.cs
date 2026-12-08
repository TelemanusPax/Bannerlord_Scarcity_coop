using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Threading;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using SandBox.ViewModelCollection.Nameplate;

namespace ScarcityAndSteel.Features.Culture
{
    /// <summary>
    /// The nameplate texts of the day, published by the main thread after each daily step as an immutable snapshot,
    /// read by the nameplate view models (which refresh on worker threads).
    /// </summary>
    internal static class NameplateText
    {
        private static IReadOnlyDictionary<string, string> _texts = new Dictionary<string, string>();
        private static int _version;

        public static int Version => Volatile.Read(ref _version);

        public static void Publish(IReadOnlyDictionary<string, string> texts)
        {
            Volatile.Write(ref _texts, texts ?? new Dictionary<string, string>());
            Interlocked.Increment(ref _version);
        }

        public static string For(string settlementId)
        {
            if (settlementId == null) return null;
            var texts = Volatile.Read(ref _texts);
            return texts.TryGetValue(settlementId, out var text) ? text : null;
        }
    }

    /// <summary>
    /// "Visible on the map": appends the settlement's culture mixture and the day's movement to its map nameplate,
    /// e.g. "Pravend (Bat 62% Vla 38%, moved 0.4% today)". Display only; runs where there is a player.
    /// </summary>
    [HarmonyPatch(typeof(SettlementNameplateVM), nameof(SettlementNameplateVM.RefreshDynamicProperties))]
    internal static class NameplatePatch
    {
        private static readonly ConditionalWeakTable<SettlementNameplateVM, PlateState> States =
            new ConditionalWeakTable<SettlementNameplateVM, PlateState>();

        private static void Postfix(SettlementNameplateVM __instance, ref string ____bindName)
        {
            try
            {
                var current = ____bindName;
                var settlement = __instance?.Settlement;
                if (current == null || settlement == null) return;
                var state = States.GetValue(__instance, _ => new PlateState());
                if (!string.Equals(current, state.Composed, StringComparison.Ordinal))
                {
                    // The game set a fresh name (first refresh, rename, owner change): that is the base from now on.
                    state.BaseName = current;
                    state.Version = -1;
                }

                var version = NameplateText.Version;
                if (state.Version == version) return;
                state.Version = version;
                var suffix = Settings.On(K.CultureNameplate) ? NameplateText.For(settlement.StringId) : null;
                state.Composed = string.IsNullOrEmpty(suffix) ? state.BaseName : state.BaseName + " (" + suffix + ")";
                ____bindName = state.Composed;
            }
            catch (Exception ex)
            {
                Log.Error("culture.nameplate", ex, "nameplate");
            }
        }

        private sealed class PlateState
        {
            public string BaseName;
            public string Composed;
            public int Version = -1;
        }
    }
}
