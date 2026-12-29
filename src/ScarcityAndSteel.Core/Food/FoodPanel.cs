using System;
using System.Collections.Generic;
using System.Linq;

namespace ScarcityAndSteel.Core.Food
{
    public enum FoodRowKind
    {
        Text,
        Line,
        Meter,
        Button,
    }

    public enum FoodTone
    {
        Neutral,
        Good,
        Warning,
        Bad,
    }

    /// <summary>Where the numbers only the authority keeps came from.</summary>
    public enum FoodDataSource
    {
        /// <summary>This game is the authority (single-player or the host's own state).</summary>
        Live,

        /// <summary>The authority's answer to this player's query.</summary>
        Answer,

        /// <summary>The save the player joined with (co-op, no answer yet).</summary>
        Save,
    }

    /// <summary>One row of the "Food &amp; stockpiles" section.</summary>
    public sealed class FoodRow
    {
        public FoodRowKind Kind;

        /// <summary>Buttons: "requisition" or "slaughter25", "slaughter50", "slaughter100".</summary>
        public string Id;

        public Txt Label;
        public Txt Value;
        public readonly List<Txt> Tooltip = new List<Txt>();
        public FoodTone Tone;
        public float Fraction;
        public bool Enabled = true;
        public Txt DisabledReason;
        public Txt Confirm;

        /// <summary>Slaughter buttons: share of the herd in percent.</summary>
        public int Percent;
    }

    /// <summary>A bound village whose fields are recovering from a looting.</summary>
    public sealed class RecoveringVillage
    {
        public string Name;
        public bool LootedNow;
        public double DaysSinceLoot;
        public double Factor;
        public double DaysLeft;
    }

    /// <summary>Everything the section shows for one town or castle (read by the game on the player's machine).</summary>
    public sealed class FoodPanelInput
    {
        public FoodRules Rules = new FoodRules();
        public string Name = "";
        public bool IsTown;
        public double Stocks;
        public double Limit;
        public double Change;
        public bool Starving;
        public bool Besieged;

        /// <summary>The daily change's tooltip lines (the game's localised names) and values.</summary>
        public readonly List<KeyValuePair<string, double>> ChangeLines = new List<KeyValuePair<string, double>>();

        /// <summary>Food from the bound villages today (after raids and sieges).</summary>
        public double VillageFood;

        /// <summary>Food the bound villages send when all of them work and none is raided.</summary>
        public double VillagePotential;

        /// <summary>Food today from the lands around and the market.</summary>
        public double OtherFood;

        public readonly List<RecoveringVillage> Recovering = new List<RecoveringVillage>();

        /// <summary>Refugees by the name of the village they fled from.</summary>
        public readonly List<KeyValuePair<string, double>> Refugees = new List<KeyValuePair<string, double>>();

        public double Hoard;
        public double Approval;
        public DayPlan Plan = new DayPlan();
        public double Herd;
        public double HerdCap;
        public double HerdFill;
        public double Meat;

        public FoodDataSource Source = FoodDataSource.Live;

        /// <summary>Co-op: a query was sent and its answer hasn't come yet.</summary>
        public bool Waiting;

        /// <summary>Co-op: the host can't be asked in this session.</summary>
        public bool Unreachable;

        public long Today;
        public long LastRequisitionDay = -1;

        /// <summary>The player leads the clan that owns the settlement.</summary>
        public bool PlayerIsOwner;

        /// <summary>Grain and fish in the market that feeds this fief (its own, or its clan's nearest town's), or -1 when none does.</summary>
        public int MarketGoods = -1;

        /// <summary>The town whose market feeds a castle; null for a town (its own market).</summary>
        public string MarketTown;

        /// <summary>The player may order a slaughter (owner clan leader or the governor's side).</summary>
        public bool PlayerMaySlaughter;
    }

    /// <summary>Builds the "Food &amp; stockpiles" section's rows. Pure; the game renders the rows.</summary>
    public static class FoodPanel
    {
        public const string RequisitionId = "requisition";
        public const string SlaughterIdPrefix = "slaughter";

        public static List<FoodRow> Build(FoodPanelInput p)
        {
            var r = p.Rules ?? new FoodRules();
            var rows = new List<FoodRow>();
            AddSourceNote(rows, p);
            AddStocks(rows, p, r);
            if (r.MarketFeed && p.MarketGoods >= 0) AddMarketFeed(rows, p, r);
            if (r.Villages) AddVillages(rows, p, r);
            if (r.RaidRecovery) AddRecovering(rows, p);
            if (r.Refugees && p.IsTown) AddRefugees(rows, p, r);
            if (r.Hoarding && p.IsTown) AddHoard(rows, p, r);
            if (r.Livestock) AddLivestock(rows, p, r);
            if (r.Hoarding && r.Requisition && p.IsTown) AddRequisition(rows, p, r);
            if (r.Livestock && r.Slaughter) AddSlaughter(rows, p, r);
            return rows;
        }

        public static DecreeInputs DecreeInputsOf(FoodPanelInput p, bool slaughter) => new DecreeInputs
        {
            IsTown = p.IsTown,
            Allowed = slaughter ? p.PlayerMaySlaughter : p.PlayerIsOwner,
            Besieged = p.Besieged,
            Starving = p.Starving,
            Stocks = p.Stocks,
            Limit = p.Limit,
            Change = p.Change,
            Approval = p.Approval,
            Hoard = p.Hoard,
            Herd = p.Herd,
            Today = p.Today,
            LastRequisitionDay = p.LastRequisitionDay,
        };

        private static void AddSourceNote(List<FoodRow> rows, FoodPanelInput p)
        {
            if (p.Source == FoodDataSource.Live) return;
            Txt note;
            if (p.Unreachable)
                note = new Txt("sns_food_note_unreachable", "The host's game can't be asked in this session: refugees, hoard and livestock are as they were when you joined.");
            else if (p.Source == FoodDataSource.Save)
                note = new Txt("sns_food_note_waiting", "Asking the host's game for the refugees, hoard and livestock; until it answers they are as they were when you joined.");
            else if (p.Waiting)
                note = new Txt("sns_food_note_refreshing", "Refreshing the host's numbers...");
            else
                return;
            rows.Add(new FoodRow { Kind = FoodRowKind.Text, Label = note, Tone = FoodTone.Neutral });
        }

        private static void AddStocks(List<FoodRow> rows, FoodPanelInput p, FoodRules r)
        {
            var shortage = FoodMath.Shortage(p.Stocks, p.Change, p.Starving, r);
            var stocks = new FoodRow
            {
                Kind = FoodRowKind.Meter,
                Label = new Txt("sns_food_stocks", "Food stocks"),
                Value = new Txt("sns_food_stocks_value", "{STOCKS} / {LIMIT}").With("STOCKS", p.Stocks).With("LIMIT", p.Limit),
                Fraction = p.Limit > 0 ? (float)Math.Max(0, Math.Min(1, p.Stocks / p.Limit)) : 0f,
                Tone = p.Starving ? FoodTone.Bad : shortage ? FoodTone.Warning : FoodTone.Good,
            };
            stocks.Tooltip.Add(new Txt("sns_food_stocks_tip", "Food in the stores. They hold at most {LIMIT}; what comes in beyond that is lost.").With("LIMIT", p.Limit));
            if (r.Livestock && p.Meat >= 1)
                stocks.Tooltip.Add(new Txt("sns_food_stocks_meat_tip", "{MEAT} of it is fresh meat.").With("MEAT", p.Meat));
            rows.Add(stocks);

            var change = new FoodRow
            {
                Kind = FoodRowKind.Line,
                Label = new Txt("sns_food_change", "Daily change"),
                Value = Txt.Literal(Fmt.Signed(p.Change)),
                Tone = p.Change < 0 ? FoodTone.Bad : FoodTone.Good,
            };
            foreach (var line in p.ChangeLines)
            {
                if (Math.Abs(line.Value) < 0.05) continue;
                change.Tooltip.Add(Txt.Literal(line.Key + ": " + Fmt.Signed(line.Value)));
            }

            rows.Add(change);

            var lasts = new FoodRow { Kind = FoodRowKind.Line, Label = new Txt("sns_food_lasts", "Food lasts") };
            if (p.Starving || (p.Stocks <= 0 && p.Change < 0))
            {
                lasts.Value = new Txt("sns_food_lasts_starving", "Starving");
                lasts.Tone = FoodTone.Bad;
            }
            else if (p.Change >= 0)
            {
                lasts.Value = new Txt("sns_food_lasts_growing", "Stocks growing");
                lasts.Tone = FoodTone.Good;
            }
            else
            {
                var days = FoodMath.DaysLeft(p.Stocks, p.Change);
                lasts.Value = new Txt("sns_food_lasts_days", "{DAYS} days").With("DAYS", Math.Floor(days));
                lasts.Tone = days < r.ShortageDays ? FoodTone.Warning : FoodTone.Neutral;
            }

            rows.Add(lasts);
        }

        private static void AddMarketFeed(List<FoodRow> rows, FoodPanelInput p, FoodRules r)
        {
            var feeding = p.Starving || MarketFeed.Need(p.Stocks, p.Change, p.Limit, 1, r) > 0;
            var row = new FoodRow
            {
                Kind = FoodRowKind.Line,
                Label = p.MarketTown == null
                    ? new Txt("sns_food_market", "Grain and fish in the market")
                    : new Txt("sns_food_market_town", "Grain and fish in {TOWN}'s market").With("TOWN", p.MarketTown),
                Value = feeding
                    ? new Txt("sns_food_market_feeding", "{GOODS}, feeding the stores").With("GOODS", p.MarketGoods)
                    : Txt.Literal(Fmt.Num(p.MarketGoods)),
                Tone = feeding && p.MarketGoods == 0 ? FoodTone.Bad : FoodTone.Neutral,
            };
            row.Tooltip.Add(new Txt("sns_food_market_tip",
                "When the stores last fewer than {BELOW} days, the settlement takes grain and fish from this market every day, up to {KEEP} days of food.")
                .With("BELOW", r.MarketFeedBelowDays).With("KEEP", r.MarketFeedKeepDays));
            rows.Add(row);
        }

        private static void AddVillages(List<FoodRow> rows, FoodPanelInput p, FoodRules r)
        {
            var total = p.VillageFood + p.OtherFood;
            var share = total > 0 ? p.VillageFood / total : 0;
            var row = new FoodRow
            {
                Kind = FoodRowKind.Line,
                Label = new Txt("sns_food_village_share", "Grown by the villages"),
                Value = new Txt("sns_food_percent", "{PERCENT}%").With("PERCENT", Fmt.Percent(share)),
                Tone = p.Besieged || share < r.VillageMinShare - 1e-6 ? FoodTone.Warning : FoodTone.Good,
            };
            row.Tooltip.Add(new Txt("sns_food_village_share_tip",
                    "The bound villages send {VILLAGES} food a day ({POTENTIAL} when none is raided); the lands around and the market add {OTHER}.")
                .With("VILLAGES", p.VillageFood).With("POTENTIAL", p.VillagePotential).With("OTHER", p.OtherFood));
            if (r.VillageMinShare > 0)
                row.Tooltip.Add(new Txt("sns_food_village_min_tip",
                        "In peacetime the villages grow at least {PERCENT}% of the food: part of what the lands and the market bring counts as theirs, and the total is never below the game's own. A raided village loses its whole part of it, a siege all of it.")
                    .With("PERCENT", Fmt.Percent(r.VillageMinShare)));
            if (p.Besieged)
                row.Tooltip.Add(new Txt("sns_food_village_siege_tip", "Under siege nothing comes from the villages or the lands around."));
            rows.Add(row);
        }

        private static void AddRecovering(List<FoodRow> rows, FoodPanelInput p)
        {
            foreach (var village in p.Recovering)
            {
                var row = new FoodRow
                {
                    Kind = FoodRowKind.Line,
                    Label = new Txt("sns_food_recovering_label", "{VILLAGE} (raided)").With("VILLAGE", village.Name),
                    Value = village.LootedNow
                        ? new Txt("sns_food_recovering_looted", "Looted")
                        : new Txt("sns_food_recovering_value", "{PERCENT}% of normal").With("PERCENT", Fmt.Percent(village.Factor)),
                    Tone = village.LootedNow ? FoodTone.Bad : FoodTone.Warning,
                };
                row.Tooltip.Add(new Txt("sns_food_recovering_tip",
                        "Looted {AGO} days ago. Its fields yield {PERCENT}% of their food and animals now and recover fully in {LEFT} days.")
                    .With("AGO", Math.Floor(village.DaysSinceLoot)).With("PERCENT", Fmt.Percent(village.Factor)).With("LEFT", Math.Ceiling(village.DaysLeft)));
                if (village.LootedNow)
                    row.Tooltip.Add(new Txt("sns_food_recovering_looted_tip", "Until it is rebuilt it sends nothing."));
                rows.Add(row);
            }
        }

        private static void AddRefugees(List<FoodRow> rows, FoodPanelInput p, FoodRules r)
        {
            var people = p.Refugees.Sum(kv => kv.Value);
            var row = new FoodRow
            {
                Kind = FoodRowKind.Line,
                Label = new Txt("sns_food_refugees", "Refugees"),
                Value = people >= 1 ? Txt.Literal(Fmt.Num(people)) : new Txt("sns_food_none", "None"),
                Tone = people >= 1 ? FoodTone.Warning : FoodTone.Neutral,
            };
            foreach (var kv in p.Refugees.Where(kv => kv.Value >= 1).OrderByDescending(kv => kv.Value))
                row.Tooltip.Add(new Txt("sns_food_refugees_from", "From {VILLAGE}: {PEOPLE}").With("VILLAGE", kv.Key).With("PEOPLE", kv.Value));
            row.Tooltip.Add(new Txt("sns_food_refugees_tip",
                    "Refugees from looted villages eat {FOOD} food a day and don't work. Each day {RATE}% settle: {HOME}% go home, the rest join the town.")
                .With("FOOD", Fmt.Num(FoodMath.RefugeeFood(people, r), "0.0")).With("RATE", Fmt.Num(r.RefugeeSettleRate * 100, "0.#"))
                .With("HOME", Fmt.Percent(r.RefugeeHomeShare)));
            rows.Add(row);
        }

        private static void AddHoard(List<FoodRow> rows, FoodPanelInput p, FoodRules r)
        {
            var rate = FoodMath.HoardRate(p.Approval, r);
            var returning = p.Approval >= r.HoardReturnApproval;
            var row = new FoodRow
            {
                Kind = FoodRowKind.Line,
                Label = new Txt("sns_food_hoard", "Hoarded by townsfolk"),
                Value = Txt.Literal(Fmt.Num(p.Hoard)),
                Tone = rate > 0 ? FoodTone.Bad : p.Hoard >= 1 && !returning ? FoodTone.Warning : FoodTone.Neutral,
            };
            row.Tooltip.Add(new Txt("sns_food_hoard_tip", "Food the townsfolk hide from the stores, out of reach of the people and the garrison."));
            if (rate > 0)
                row.Tooltip.Add(new Txt("sns_food_hoard_rising", "Approval {APPROVAL} is below {START}: {RATE}% of the stocks vanish into hoards each day.")
                    .With("APPROVAL", p.Approval).With("START", r.HoardStartApproval).With("RATE", Fmt.Num(rate * 100, "0.0")));
            else if (returning)
                row.Tooltip.Add(new Txt("sns_food_hoard_returning", "Approval {APPROVAL} is {RETURN} or more: {RATE}% of the hoard comes back each day.")
                    .With("APPROVAL", p.Approval).With("RETURN", r.HoardReturnApproval).With("RATE", Fmt.Num(r.HoardReturnRate * 100, "0.#")));
            else
                row.Tooltip.Add(new Txt("sns_food_hoard_steady", "Approval {APPROVAL}: the townsfolk hoard below {START} and give the hoard back from {RETURN}.")
                    .With("APPROVAL", p.Approval).With("START", r.HoardStartApproval).With("RETURN", r.HoardReturnApproval));
            rows.Add(row);
        }

        private static void AddLivestock(List<FoodRow> rows, FoodPanelInput p, FoodRules r)
        {
            var herd = new FoodRow
            {
                Kind = FoodRowKind.Meter,
                Label = new Txt("sns_food_livestock", "Livestock"),
                Value = new Txt("sns_food_livestock_value", "{HERD} / {CAP} head").With("HERD", p.Herd).With("CAP", p.HerdCap),
                Fraction = p.HerdCap > 0 ? (float)Math.Max(0, Math.Min(1, p.Herd / p.HerdCap)) : 0f,
                Tone = p.Plan != null && p.Plan.HerdLost > 0 ? FoodTone.Warning : FoodTone.Neutral,
            };
            herd.Tooltip.Add(new Txt("sns_food_livestock_tip",
                    "A reserve that doesn't spoil: worth {MEAT} food as meat ({PER} an animal). It eats {FODDER} food a day as fodder; the villages send {FILL} animals a day.")
                .With("MEAT", p.Herd * r.MeatPerHead).With("PER", Fmt.Num(r.MeatPerHead, "0.#"))
                .With("FODDER", Fmt.Num(FoodMath.Fodder(p.Herd, r), "0.0")).With("FILL", Fmt.Num(p.HerdFill, "0.0")));
            if (p.Plan != null && p.Plan.HerdLost > 0)
                herd.Tooltip.Add(new Txt("sns_food_livestock_starving", "The stores couldn't pay the fodder today: {LOST} animals were lost.")
                    .With("LOST", Fmt.Num(p.Plan.HerdLost, "0.#")));
            rows.Add(herd);

            if (p.Meat < 1) return;
            var meat = new FoodRow
            {
                Kind = FoodRowKind.Line,
                Label = new Txt("sns_food_meat", "Fresh meat"),
                Value = Txt.Literal(Fmt.Num(p.Meat)),
                Tone = FoodTone.Warning,
            };
            meat.Tooltip.Add(new Txt("sns_food_meat_tip", "Part of the food stocks. It is eaten first; {RATE}% of it spoils each day.")
                .With("RATE", Fmt.Percent(r.MeatSpoilRate)));
            rows.Add(meat);
        }

        private static void AddRequisition(List<FoodRow> rows, FoodPanelInput p, FoodRules r)
        {
            var d = DecreeInputsOf(p, slaughter: false);
            var refusal = FoodDecrees.CheckRequisition(d, r);
            var amount = FoodMath.RequisitionAmount(p.Hoard, p.Stocks, p.Limit, r);
            var row = new FoodRow
            {
                Kind = FoodRowKind.Button,
                Id = RequisitionId,
                Label = new Txt("sns_food_requisition", "Requisition hoarded food"),
                Enabled = refusal == DecreeRefusal.None,
                DisabledReason = FoodTexts.Refusal(refusal, false, p.Name, FoodMath.CooldownLeft(p.LastRequisitionDay, p.Today, r), r),
                Confirm = new Txt("sns_food_requisition_confirm", "Seize {AMOUNT} hoarded food in {SETTLEMENT} for the stores? Approval falls by {COST}.")
                    .With("AMOUNT", amount).With("SETTLEMENT", p.Name).With("COST", r.RequisitionCost),
            };
            row.Tooltip.Add(new Txt("sns_food_requisition_tip",
                    "Seize {PERCENT}% of the hoard ({AMOUNT} food) for the stores at once. Approval falls by {COST}; the townsfolk won't stand another for {DAYS} days.")
                .With("PERCENT", Fmt.Percent(r.RequisitionShare)).With("AMOUNT", amount).With("COST", r.RequisitionCost)
                .With("DAYS", r.RequisitionCooldownDays));
            rows.Add(row);
        }

        private static void AddSlaughter(List<FoodRow> rows, FoodPanelInput p, FoodRules r)
        {
            var d = DecreeInputsOf(p, slaughter: true);
            foreach (var percent in FoodDecrees.SlaughterPercents)
            {
                var refusal = FoodDecrees.CheckSlaughter(d, percent, r);
                var heads = FoodMath.SlaughterHeads(p.Herd, percent / 100.0, p.Stocks, p.Limit, r);
                var food = heads * r.MeatPerHead;
                var row = new FoodRow
                {
                    Kind = FoodRowKind.Button,
                    Id = SlaughterIdPrefix + percent,
                    Percent = percent,
                    Label = new Txt("sns_food_slaughter", "Slaughter {PERCENT}% of the livestock").With("PERCENT", percent),
                    Enabled = refusal == DecreeRefusal.None,
                    DisabledReason = FoodTexts.Refusal(refusal, true, p.Name, 0, r),
                    Confirm = new Txt("sns_food_slaughter_confirm", "Slaughter {HEADS} animals in {SETTLEMENT} for {FOOD} food of meat? Meat spoils {RATE}% a day.")
                        .With("HEADS", Fmt.Num(heads, "0.#")).With("SETTLEMENT", p.Name).With("FOOD", food).With("RATE", Fmt.Percent(r.MeatSpoilRate)),
                };
                row.Tooltip.Add(new Txt("sns_food_slaughter_tip",
                        "Slaughter {HEADS} animals: {FOOD} food of meat goes into the stores at once (only as much as fits). It is eaten first and {RATE}% spoils each day.")
                    .With("HEADS", Fmt.Num(heads, "0.#")).With("FOOD", food).With("RATE", Fmt.Percent(r.MeatSpoilRate)));
                rows.Add(row);
            }
        }
    }
}
