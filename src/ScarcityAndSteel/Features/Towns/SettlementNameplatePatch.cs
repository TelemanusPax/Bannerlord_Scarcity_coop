using System;
using System.Runtime.CompilerServices;
using System.Threading;
using HarmonyLib;
using SandBox.ViewModelCollection.Nameplate;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Culture;
using ScarcityAndSteel.Infrastructure;

namespace ScarcityAndSteel.Features.Towns
{
    /// <summary>
    /// What the campaign map's settlement names show besides the name: the development counter ("Pravend [12]",
    /// <see cref="Development"/>) and, only when its setting is on, the culture mixture (culture.nameplate.enabled; off
    /// by default since the user asked for culture to move to the Governance window). Display only; runs where there
    /// is a player. Nameplates refresh on worker threads, so they read immutable snapshots the game thread publishes.
    /// </summary>
    internal static class SettlementNameplates
    {
        private static int _version;

        public static int Version => Volatile.Read(ref _version);

        /// <summary>Something shown changed: every nameplate recomposes on its next refresh.</summary>
        public static void Touch() => Interlocked.Increment(ref _version);

        public static string Compose(string baseName, string settlementId)
        {
            var name = baseName;
            if (Settings.On(K.TownsDevelopmentNameplate))
            {
                var level = Development.Published(settlementId);
                if (level >= 0) name += " [" + level + "]";
            }

            if (Settings.On(K.CultureNameplate))
            {
                var culture = NameplateText.For(settlementId);
                if (!string.IsNullOrEmpty(culture)) name += " (" + culture + ")";
            }

            return name;
        }
    }

    [HarmonyPatch(typeof(SettlementNameplateVM), nameof(SettlementNameplateVM.RefreshDynamicProperties))]
    internal static class SettlementNameplatePatch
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

                var version = SettlementNameplates.Version;
                if (state.Version == version) return;
                state.Version = version;
                state.Composed = SettlementNameplates.Compose(state.BaseName, settlement.StringId);
                ____bindName = state.Composed;
            }
            catch (Exception ex)
            {
                Log.Error("towns.nameplate", ex, "nameplate");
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
