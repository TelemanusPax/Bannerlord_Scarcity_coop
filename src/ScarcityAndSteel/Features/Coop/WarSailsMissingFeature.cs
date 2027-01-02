using System;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Coop
{
    /// <summary>
    /// Says so on the main menu when the game was started with War Sails but left it out (DECISIONS WS3). It does that without
    /// a word when the Steam account that is signed in doesn't own the expansion, and the first thing a player would notice is
    /// Coop turning them away, or a campaign that won't load. Nothing else; not on Coop's server, where nobody looks.
    /// </summary>
    public sealed class WarSailsMissingFeature : Feature
    {
        internal const string FeatureId = "coop.war_sails_missing";

        private bool _menu;
        private bool _told;

        public override string Id => FeatureId;

        public override void OnBeforeInitialModuleScreenSetAsRoot() => _menu = true;

        public override void OnApplicationTick(float dt)
        {
            if (!_menu || _told || !(GameStateManager.Current?.ActiveState is InitialState)) return;
            _told = true;
            if (GameWorld.WarSails || !AskedFor()) return;
            Log.Warn("[" + FeatureId + "] the game was started with War Sails, but runs without it.");
            if (NetworkRole.LaunchedAsServer) return;
            InformationManager.ShowInquiry(new InquiryData("War Sails is not running",
                "The game was started with War Sails but left it out. It does that when the Steam account that is signed in doesn't own it.\n\n" +
                "Sign in to Steam with the account that does, or switch War Sails off in the setup (W) on both your PCs. Campaigns begun with War Sails don't load without it.",
                true, false, "OK", string.Empty, null, null));
        }

        /// <summary>The module list on the command line has it: "_MODULES_*Native*...*NavalDLC*..._MODULES_".</summary>
        private static bool AskedFor() =>
            Environment.CommandLine.IndexOf("*" + GameWorld.WarSailsModule + "*", StringComparison.OrdinalIgnoreCase) >= 0;
    }
}
