using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Food;
using Xunit;

namespace ScarcityAndSteel.Tests.Food
{
    public class FoodPanelTests
    {
        private static FoodPanelInput Town()
        {
            var p = new FoodPanelInput
            {
                Name = "Pravend",
                IsTown = true,
                Stocks = 120,
                Limit = 300,
                Change = -8,
                VillageFood = 70,
                VillagePotential = 95,
                OtherFood = 30,
                Hoard = 60,
                Approval = 25,
                Herd = 40,
                HerdCap = 74,
                HerdFill = 1.5,
                Meat = 20,
                Today = 300,
                PlayerIsOwner = true,
                PlayerMaySlaughter = true,
            };
            p.ChangeLines.Add(new KeyValuePair<string, double>("Prosperity", -92.5));
            p.ChangeLines.Add(new KeyValuePair<string, double>("Nothing", 0.01));
            p.ChangeLines.Add(new KeyValuePair<string, double>("Village A", 45));
            p.Refugees.Add(new KeyValuePair<string, double>("Village B", 150));
            p.Recovering.Add(new RecoveringVillage { Name = "Village B", DaysSinceLoot = 21, Factor = 0.6, DaysLeft = 21 });
            return p;
        }

        private static FoodRow Row(List<FoodRow> rows, string labelId) => rows.Single(r => r.Label.Id == labelId);

        [Fact]
        public void A_town_shows_stocks_change_villages_refugees_hoard_livestock_and_decrees()
        {
            var rows = FoodPanel.Build(Town());
            var labels = rows.Select(r => r.Label.Id).ToList();
            Assert.Equal(new[]
            {
                "sns_food_stocks", "sns_food_change", "sns_food_lasts", "sns_food_village_share", "sns_food_recovering_label",
                "sns_food_refugees", "sns_food_hoard", "sns_food_livestock", "sns_food_meat", "sns_food_requisition",
                "sns_food_slaughter", "sns_food_slaughter", "sns_food_slaughter",
            }, labels);

            Assert.Equal("120 / 300", Row(rows, "sns_food_stocks").Value.Render());
            Assert.Equal(0.4f, Row(rows, "sns_food_stocks").Fraction, 3);
            var change = Row(rows, "sns_food_change");
            Assert.Equal("-8.0", change.Value.Render());
            Assert.Equal(new[] { "Prosperity: -92.5", "Village A: +45.0" }, change.Tooltip.Select(t => t.Render()).ToArray());
            Assert.Equal("15 days", Row(rows, "sns_food_lasts").Value.Render());
            Assert.Equal("70%", Row(rows, "sns_food_village_share").Value.Render());
            Assert.Equal("Village B (raided)", Row(rows, "sns_food_recovering_label").Label.Render());
            Assert.Equal("60% of normal", Row(rows, "sns_food_recovering_label").Value.Render());
            Assert.Equal("150", Row(rows, "sns_food_refugees").Value.Render());
            Assert.Contains("3.8 food a day", Row(rows, "sns_food_refugees").Tooltip.Last().Render());
            Assert.Equal(FoodTone.Bad, Row(rows, "sns_food_hoard").Tone);
            Assert.Contains("1.1% of the stocks", Row(rows, "sns_food_hoard").Tooltip[1].Render());
            Assert.Equal("40 / 74 head", Row(rows, "sns_food_livestock").Value.Render());
        }

        [Fact]
        public void The_owner_can_requisition_and_slaughter_only_in_an_emergency()
        {
            var rows = FoodPanel.Build(Town());
            var requisition = rows.Single(r => r.Id == FoodPanel.RequisitionId);
            Assert.True(requisition.Enabled);
            Assert.Equal("Seize 48 hoarded food in Pravend for the stores? Approval falls by 10.", requisition.Confirm.Render());

            var slaughter = rows.Where(r => r.Kind == FoodRowKind.Button && r.Percent > 0).ToList();
            Assert.Equal(new[] { 25, 50, 100 }, slaughter.Select(r => r.Percent).ToArray());
            Assert.All(slaughter, r => Assert.False(r.Enabled));
            Assert.Equal("Only during a siege or a food shortage (food for fewer than 10 days).", slaughter[0].DisabledReason.Render());

            var besieged = Town();
            besieged.Besieged = true;
            rows = FoodPanel.Build(besieged);
            slaughter = rows.Where(r => r.Kind == FoodRowKind.Button && r.Percent > 0).ToList();
            Assert.All(slaughter, r => Assert.True(r.Enabled));
            Assert.Equal("Slaughter 10 animals in Pravend for 50 food of meat? Meat spoils 10% a day.", slaughter[0].Confirm.Render());
        }

        [Fact]
        public void Other_players_see_why_they_cannot_issue_decrees()
        {
            var p = Town();
            p.PlayerIsOwner = false;
            p.PlayerMaySlaughter = false;
            p.Besieged = true;
            var rows = FoodPanel.Build(p);
            var requisition = rows.Single(r => r.Id == FoodPanel.RequisitionId);
            Assert.False(requisition.Enabled);
            Assert.Equal("Only the leader of the clan that owns Pravend can issue this decree.", requisition.DisabledReason.Render());
            Assert.All(rows.Where(r => r.Percent > 0), r => Assert.False(r.Enabled));

            p.PlayerIsOwner = true;
            p.LastRequisitionDay = 290;
            requisition = FoodPanel.Build(p).Single(r => r.Id == FoodPanel.RequisitionId);
            Assert.Equal("The townsfolk won't stand another requisition for 20 days.", requisition.DisabledReason.Render());
        }

        [Fact]
        public void A_castle_has_no_refugees_hoard_or_requisition()
        {
            var p = Town();
            p.IsTown = false;
            var labels = FoodPanel.Build(p).Select(r => r.Label.Id).ToList();
            Assert.DoesNotContain("sns_food_refugees", labels);
            Assert.DoesNotContain("sns_food_hoard", labels);
            Assert.DoesNotContain("sns_food_requisition", labels);
            Assert.Contains("sns_food_livestock", labels);
        }

        [Fact]
        public void Switched_off_parts_are_not_shown()
        {
            var p = Town();
            p.Rules = new FoodRules { Villages = false, RaidRecovery = false, Refugees = false, Hoarding = false, Livestock = false };
            var labels = FoodPanel.Build(p).Select(r => r.Label.Id).ToList();
            Assert.Equal(new[] { "sns_food_stocks", "sns_food_change", "sns_food_lasts" }, labels);
        }

        [Fact]
        public void Days_left_and_starving_and_growing()
        {
            var p = Town();
            p.Change = 4;
            Assert.Equal("Stocks growing", Row(FoodPanel.Build(p), "sns_food_lasts").Value.Render());
            p.Starving = true;
            var lasts = Row(FoodPanel.Build(p), "sns_food_lasts");
            Assert.Equal("Starving", lasts.Value.Render());
            Assert.Equal(FoodTone.Bad, lasts.Tone);
            p.Starving = false;
            p.Change = -20;
            lasts = Row(FoodPanel.Build(p), "sns_food_lasts");
            Assert.Equal("6 days", lasts.Value.Render());
            Assert.Equal(FoodTone.Warning, lasts.Tone);
        }

        [Fact]
        public void A_co_op_player_is_told_where_the_numbers_come_from()
        {
            var p = Town();
            p.Source = FoodDataSource.Save;
            Assert.Equal("sns_food_note_waiting", FoodPanel.Build(p)[0].Label.Id);
            p.Unreachable = true;
            Assert.Equal("sns_food_note_unreachable", FoodPanel.Build(p)[0].Label.Id);
            p.Unreachable = false;
            p.Source = FoodDataSource.Answer;
            Assert.Equal("sns_food_stocks", FoodPanel.Build(p)[0].Label.Id);
            p.Waiting = true;
            Assert.Equal("sns_food_note_refreshing", FoodPanel.Build(p)[0].Label.Id);
        }

        [Fact]
        public void Texts_fill_their_variables_and_formats_are_invariant()
        {
            var txt = new Txt("sns_x", "{A} and {B}").With("A", 1.5, "0.0").With("B", "b");
            Assert.Equal("1.5 and b", txt.Render());
            Assert.Equal("+3.5", Fmt.Signed(3.5));
            Assert.Equal("0.0", Fmt.Signed(-0.01));
            Assert.Equal("-2.0", Fmt.Signed(-2));
            Assert.Equal("26", Fmt.Percent(0.257));
            Assert.Equal("a\nb", Fmt.Lines(new[] { "a", "", null, "b" }));
            Assert.Null(FoodTexts.Refusal(DecreeRefusal.None, false, "x", 0, new FoodRules()));
        }
    }
}
