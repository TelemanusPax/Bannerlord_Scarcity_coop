using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Rts;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Rts
{
    public class RtsRulesTests
    {
        [Fact]
        public void Each_part_follows_its_own_setting()
        {
            var both = RtsRules.Decide(true, true, false, false, null);
            Assert.True(both.Camera);
            Assert.True(both.Command);
            Assert.Null(both.Reason);

            var commandOnly = RtsRules.Decide(false, true, false, false, null);
            Assert.False(commandOnly.Camera);
            Assert.True(commandOnly.Command);

            var cameraOnly = RtsRules.Decide(true, false, false, false, null);
            Assert.True(cameraOnly.Camera);
            Assert.False(cameraOnly.Command);
        }

        [Fact]
        public void In_Middle_earth_the_commands_go_with_the_camera()
        {
            var both = RtsRules.Decide(true, true, false, false, null, true);
            Assert.True(both.Camera);
            Assert.True(both.Command);

            // Without the camera TAOM's own orders come back, on the same keys.
            var commandOnly = RtsRules.Decide(false, true, false, false, null, true);
            Assert.False(commandOnly.Camera);
            Assert.False(commandOnly.Command);
            Assert.Contains("Seat of Seeing", commandOnly.Reason);

            Assert.True(RtsRules.Decide(true, false, false, false, null, true).Camera);
            Assert.Null(RtsRules.Decide(false, false, false, false, null, true).Reason);
        }

        [Theory]
        [InlineData(false, false, "RTSCamera", "standalone module RTSCamera")]
        [InlineData(true, false, null, "measurement run")]
        [InlineData(false, true, null, "Coop server process")]
        [InlineData(true, true, "RTSCamera.CommandSystem", "standalone module RTSCamera.CommandSystem")]
        public void Standalone_module_measurement_runs_and_the_coop_server_turn_both_parts_off(bool measuring, bool server, string module, string reason)
        {
            var parts = RtsRules.Decide(true, true, measuring, server, module);
            Assert.False(parts.Camera);
            Assert.False(parts.Command);
            Assert.Contains(reason, parts.Reason);
        }

        [Fact]
        public void Time_controls_and_campaign_changes_are_single_player_only()
        {
            Assert.True(RtsRules.TimeControlsAllowed(false));
            Assert.False(RtsRules.TimeControlsAllowed(true));
            Assert.True(RtsRules.CampaignChangesAllowed(false));
            Assert.False(RtsRules.CampaignChangesAllowed(true));
        }

        [Fact]
        public void In_coop_only_agents_this_machine_runs_can_be_taken_over()
        {
            Assert.True(RtsRules.CanTakeControl(false, false));
            Assert.True(RtsRules.CanTakeControl(false, true));
            Assert.True(RtsRules.CanTakeControl(true, false));
            Assert.False(RtsRules.CanTakeControl(true, true));
        }

        [Fact]
        public void In_a_coop_session_the_camera_features_are_for_battles_only()
        {
            Assert.True(RtsRules.FeaturesAllowed(false, false));
            Assert.True(RtsRules.FeaturesAllowed(false, true));
            Assert.True(RtsRules.FeaturesAllowed(true, true));
            Assert.False(RtsRules.FeaturesAllowed(true, false));
            Assert.False(RtsRules.FeaturesAllowed(false, true, true)); // a battle that uses the camera or its keys itself
            Assert.False(RtsRules.FeaturesAllowed(true, true, true));
        }

        [Fact]
        public void Key_lists_line_up_and_offer_no_function_keys()
        {
            Assert.Equal(RtsKeys.Labels.Length, RtsKeys.InputKeyNames.Length);
            Assert.Equal("Off", RtsKeys.Labels[0]);
            Assert.Equal(string.Empty, RtsKeys.InputKeyNames[0]);
            var names = RtsKeys.InputKeyNames.Skip(1).ToList();
            Assert.Equal(names.Count, names.Distinct().Count());
            // The mod's own hotkeys are function keys with a modifier: none of these can clash with them.
            Assert.DoesNotContain(names, n => n.Length >= 2 && n[0] == 'F' && char.IsDigit(n[1]));
        }

        private static readonly string[] KeySettings =
        {
            K.RtsKeyFreeCamera, K.RtsKeyControlTroop, K.RtsKeySelectCharacter, K.RtsKeyToggleHud, K.RtsKeyPause,
            K.RtsKeySlowMotion, K.RtsKeyFastForward, K.RtsKeyAutoVolley, K.RtsKeyManualVolley, K.RtsKeyVolleyFire
        };

        [Fact]
        public void Every_rts_action_has_its_own_default_key()
        {
            var defaults = new List<int>();
            foreach (var key in KeySettings)
            {
                var def = SettingsCatalog.Find(key);
                Assert.NotNull(def);
                Assert.Equal(RtsKeys.Labels.Length, def.Choices.Count);
                Assert.True(def.Default > 0, key + " has no default key");
                defaults.Add((int)def.Default);
            }

            Assert.Equal(defaults.Count, defaults.Distinct().Count());
        }

        [Fact]
        public void Rts_options_are_personal_and_the_part_switches_default_on()
        {
            foreach (var def in SettingsCatalog.All.Where(d => d.Key.StartsWith("rts.")))
            {
                Assert.True(SettingsCatalog.IsPersonal(def), def.Key + " should be personal");
            }

            Assert.Equal(1.0, SettingsCatalog.Find(K.RtsCamera).Default);
            Assert.Equal(1.0, SettingsCatalog.Find(K.RtsCommand).Default);
            Assert.Equal(1.0, SettingsCatalog.Find(K.RtsKeepCommandAfterFall).Default);
            // A game-wide UI change (the game would load every screen from XML): off unless the player asks for it.
            Assert.Equal(0.0, SettingsCatalog.Find(K.RtsClickableOrders).Default);
        }
    }
}
