using System;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Armour
{
    /// <summary>
    /// Spec 4, expensive armour buffs. <see cref="ArmourApplier"/> rewrites the defence values of every armour item
    /// through the armour curve once the game's objects are loaded (campaign and custom battle), and again whenever
    /// the settings change. Static item data, so it runs identically on every machine; nothing is saved.
    /// </summary>
    public sealed class ArmourFeature : Feature
    {
        internal const string FeatureId = "armour.buffs";

        public override string Id => FeatureId;

        public override string ToggleKey => K.Armour;

        public override void OnLoad(Harmony harmony)
        {
            Settings.Changed += OnSettingsChanged;
        }

        public override void OnGameInitializationFinished(Game game)
        {
            ArmourApplier.Attach(game);
        }

        public override void OnGameEnd(Game game)
        {
            ArmourApplier.Detach(game);
        }

        public override string Describe() => "Armour: " + ArmourApplier.Status;

        private static void OnSettingsChanged()
        {
            try
            {
                ArmourApplier.Refresh("settings changed");
            }
            catch (Exception ex)
            {
                Log.Error(FeatureId, ex, "settings changed");
            }
        }
    }
}
