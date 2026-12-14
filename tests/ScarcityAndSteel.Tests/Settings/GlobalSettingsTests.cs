using System.Linq;
using ScarcityAndSteel.Core.Settings;
using Xunit;

namespace ScarcityAndSteel.Tests.Settings
{
    /// <summary>The main-menu settings apply to every campaign the machine runs (DECISIONS S14).</summary>
    public class GlobalSettingsTests
    {
        private static readonly SettingsValues Saved = SettingsValues.Defaults().With(K.SkillsXpMult, 2).With(K.CoopPickupGuard, 0);
        private static readonly SettingsValues Local = SettingsValues.Defaults().With(K.SkillsXpMult, 6);

        [Fact]
        public void The_machine_running_the_campaign_uses_its_own_settings_whatever_the_save_carried()
        {
            var inForce = GlobalSettings.ForLoadedCampaign(Saved, Local, true);
            Assert.Equal(6, inForce.Get(K.SkillsXpMult));
            Assert.True(inForce.GetBool(K.CoopPickupGuard));
            Assert.Equal(Local.Fingerprint(), inForce.Fingerprint());
        }

        [Fact]
        public void A_coop_client_uses_the_hosts_settings_from_the_save()
        {
            var inForce = GlobalSettings.ForLoadedCampaign(Saved, Local, false);
            Assert.Equal(Saved.Fingerprint(), inForce.Fingerprint());
        }

        [Fact]
        public void A_save_without_settings_runs_with_this_machines_settings()
        {
            Assert.Equal(Local.Fingerprint(), GlobalSettings.ForLoadedCampaign(null, Local, true).Fingerprint());
            Assert.Equal(Local.Fingerprint(), GlobalSettings.ForLoadedCampaign(null, Local, false).Fingerprint());
        }

        [Fact]
        public void The_changes_list_old_and_new_values_in_catalogue_order_without_personal_settings()
        {
            var from = Saved.With(K.UiHotkeySettings, 3);
            var lines = GlobalSettings.DescribeChanges(from, Local, 10, out var total);

            Assert.Equal(2, total);
            Assert.Equal(2, lines.Count);
            Assert.Contains(lines, l => l.StartsWith(K.SkillsXpMult + ": ") && l.EndsWith(" -> " + SettingsCatalog.Get(K.SkillsXpMult).Format(6)));
            Assert.Contains(lines, l => l == K.CoopPickupGuard + ": false -> true");
            Assert.DoesNotContain(lines, l => l.StartsWith("ui."));
            var keys = SettingsCatalog.All.Select(d => d.Key).ToList();
            var xpFirst = keys.IndexOf(K.SkillsXpMult) < keys.IndexOf(K.CoopPickupGuard);
            Assert.Equal(xpFirst, lines[0].StartsWith(K.SkillsXpMult));
        }

        [Fact]
        public void The_changes_are_cut_at_the_limit_but_all_counted()
        {
            var lines = GlobalSettings.DescribeChanges(Saved, Local, 1, out var total);
            Assert.Single(lines);
            Assert.Equal(2, total);
            Assert.Empty(GlobalSettings.DescribeChanges(Local, Local, 10, out var none));
            Assert.Equal(0, none);
        }
    }
}
