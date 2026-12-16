using System;
using System.Collections.Generic;
using System.Text;
using ScarcityAndSteel.Core.Diplomacy;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Diplomacy
{
    /// <summary>
    /// Realm page, "Wars": each war of the realm with the enemy, both sides' exhaustion (computed here from the
    /// game's synchronised war statistics), the war's claims and where each stands, the "Reunify the Empire" goal,
    /// and peace made in the last 30 days. Claims come from the ledger this machine sees (a co-op player's game asks
    /// the host when the page opens).
    /// </summary>
    internal sealed class WarsSection : GovernanceSection
    {
        private const double RecentPeaceDays = 30;

        public override string Id => "war.wars";

        public override string Title => new TextObject("{=sns_war_section_wars}Wars").ToString();

        public override int Order => 50;

        public override PanelScope Scope => PanelScope.Realm;

        public override bool AppliesTo(Kingdom kingdom)
        {
            if (kingdom == null || kingdom.IsEliminated) return false;
            var t = WarState.Tuning();
            return t.Exhaustion || t.Claims || t.Reunify;
        }

        public override void OnOpen(Kingdom kingdom) => WarBehavior.Instance?.RequestState(false);

        public override void Build(Kingdom kingdom, PanelContent content)
        {
            try
            {
                BuildWars(kingdom, content);
            }
            catch (Exception ex)
            {
                Log.Error(WarState.FeatureId, ex, "Wars section");
            }
        }

        private static void BuildWars(Kingdom kingdom, PanelContent content)
        {
            if (kingdom == null) return;
            var t = WarState.Tuning();
            var ledger = WarState.Ledger;

            var enemies = new List<Kingdom>();
            foreach (var other in Kingdom.All)
            {
                if (other != null && other != kingdom && !other.IsEliminated && kingdom.IsAtWarWith(other)) enemies.Add(other);
            }

            enemies.Sort((a, b) =>
            {
                var c = kingdom.GetStanceWith(a).WarStartDate.ToHours.CompareTo(kingdom.GetStanceWith(b).WarStartDate.ToHours);
                return c != 0 ? c : string.CompareOrdinal(a.StringId, b.StringId);
            });

            if (enemies.Count == 0)
            {
                var peace = new TextObject("{=sns_war_at_peace}{KINGDOM} is at war with no other realm.");
                peace.SetTextVariable("KINGDOM", kingdom.Name);
                content.Text(peace.ToString(), PanelTone.Good);
            }

            foreach (var enemy in enemies)
            {
                BuildWar(kingdom, enemy, ledger?.Active(kingdom.StringId, enemy.StringId), t, content);
            }

            if (WarState.IsReunifyClaimant(kingdom)) BuildReunify(kingdom, content);
            BuildRecentPeace(kingdom, ledger, t, content);
        }

        private static void BuildWar(Kingdom kingdom, Kingdom enemy, WarRecord record, WarTuning t, PanelContent content)
        {
            var stance = kingdom.GetStanceWith(enemy);
            var days = Math.Max(0, (int)stance.WarStartDate.ElapsedDaysUntilNow);
            var label = new TextObject("{=sns_war_with}War with {ENEMY}");
            label.SetTextVariable("ENEMY", enemy.Name);
            var endless = EndlessWars.Between(kingdom, enemy);
            var value = endless ? new TextObject("{=sns_war_days_endless}{DAYS} days, no peace possible") : new TextObject("{=sns_war_days}{DAYS} days");
            value.SetTextVariable("DAYS", days);
            string tooltip = null;
            if (record != null && record.KnownDeclarer)
            {
                var who = new TextObject("{=sns_war_declared_by}Declared by {KINGDOM}.");
                who.SetTextVariable("KINGDOM", WarState.KingdomName(record.Declarer));
                tooltip = who.ToString();
            }

            content.Line(label.ToString(), value.ToString(), tooltip);

            if (t.Exhaustion)
            {
                AddExhaustion(kingdom, enemy, kingdom, t, content, true);
                AddExhaustion(enemy, kingdom, kingdom, t, content, false);
            }

            if (t.Claims) AddClaims(kingdom, enemy, record, content);

            var reunify = WarState.ReunifyTargets(kingdom, enemy);
            if (reunify.Count > 0)
            {
                var line = new TextObject("{=sns_war_reunify_war}Reunify the Empire: {ENEMY} holds {COUNT} imperial towns");
                line.SetTextVariable("ENEMY", enemy.Name);
                line.SetTextVariable("COUNT", reunify.Count);
                content.Line(line.ToString(), "", TownList(reunify, false));
            }

            var theirReunify = WarState.ReunifyTargets(enemy, kingdom);
            if (theirReunify.Count > 0)
            {
                var line = new TextObject("{=sns_war_reunify_against}{ENEMY} claims {COUNT} of our towns to reunify the Empire");
                line.SetTextVariable("ENEMY", enemy.Name);
                line.SetTextVariable("COUNT", theirReunify.Count);
                content.Line(line.ToString(), "", TownList(theirReunify, false), PanelTone.Warning);
            }
        }

        private static void AddExhaustion(Kingdom side, Kingdom other, Kingdom realm, WarTuning t, PanelContent content, bool own)
        {
            if (!WarState.TryStats(side, other, out var stats)) return;
            var value = WarExhaustion.Compute(stats, t);
            var label = new TextObject("{=sns_war_exhaustion_of}{KINGDOM} exhaustion");
            label.SetTextVariable("KINGDOM", side.Name);
            var tone = own ? WarPanel.OwnExhaustionTone(value, t) : WarPanel.EnemyExhaustionTone(value, t);
            content.Meter(label.ToString(), value / WarExhaustion.Max, value.ToString("0"), Breakdown(stats, t, EndlessWars.Between(side, other)), ToTone(tone));
        }

        private static string Breakdown(in WarStats s, WarTuning t, bool endless)
        {
            var text = new TextObject(
                "{=sns_war_exhaustion_breakdown}Towns lost: {TOWNS} (+{TOWNS_E})\nCastles lost: {CASTLES} (+{CASTLES_E})\nVillages looted: {VILLAGES} (+{VILLAGES_E})\nMen lost: {MEN} (+{MEN_E})\nWeeks at war: {WEEKS} (+{WEEKS_E})\nTowns and castles taken: {TAKEN} (-{TAKEN_E})\n{PEACE}");
            text.SetTextVariable("TOWNS", s.TownsLost);
            text.SetTextVariable("TOWNS_E", (s.TownsLost * t.TownLost).ToString("0.#"));
            text.SetTextVariable("CASTLES", s.CastlesLost);
            text.SetTextVariable("CASTLES_E", (s.CastlesLost * t.CastleLost).ToString("0.#"));
            text.SetTextVariable("VILLAGES", s.VillagesLooted);
            text.SetTextVariable("VILLAGES_E", (s.VillagesLooted * t.VillageLooted).ToString("0.#"));
            text.SetTextVariable("MEN", s.Casualties);
            text.SetTextVariable("MEN_E", (s.Casualties / 1000f * t.Per1000Casualties).ToString("0.#"));
            text.SetTextVariable("WEEKS", (s.Days / WarExhaustion.DaysPerWeek).ToString("0.#"));
            text.SetTextVariable("WEEKS_E", (s.Days / WarExhaustion.DaysPerWeek * t.PerWeek).ToString("0.#"));
            text.SetTextVariable("TAKEN", s.FortificationsTaken);
            text.SetTextVariable("TAKEN_E", (s.FortificationsTaken * t.FortTaken).ToString("0.#"));
            var peace = endless
                ? new TextObject("{=sns_war_exhaustion_endless}This war can't end in peace, however exhausted a side is.")
                : new TextObject("{=sns_war_exhaustion_peace}Peace is sought from {PEACE_AT}.");
            peace.SetTextVariable("PEACE_AT", t.PeaceAt.ToString("0"));
            text.SetTextVariable("PEACE", peace);
            return text.ToString();
        }

        private static void AddClaims(Kingdom kingdom, Kingdom enemy, WarRecord record, PanelContent content)
        {
            if (record == null || !record.ClaimsChosen)
            {
                var text = NetworkRole.IsCoopClient
                    ? new TextObject("{=sns_war_claims_asking}Claims: asking the host...")
                    : new TextObject("{=sns_war_claims_soon}Claims are chosen within the hour.");
                content.Text(text.ToString());
                return;
            }

            if (record.Claims.Count == 0)
            {
                content.Text(new TextObject("{=sns_war_no_claims}No town is claimed in this war.").ToString());
                return;
            }

            foreach (var claim in WarPanel.Ordered(record, kingdom.StringId))
            {
                var ours = string.Equals(claim.Claimant, kingdom.StringId, StringComparison.Ordinal);
                var owner = WarState.OwnerOf(claim.Settlement);
                var view = WarPanel.ViewOf(ours, claim.StateFor(owner));
                TextObject label;
                if (ours)
                    label = claim.Kind == ClaimKind.Counter
                        ? new TextObject("{=sns_war_our_counter}Our counter-claim: {TOWN}")
                        : new TextObject("{=sns_war_our_claim}Our claim: {TOWN}");
                else
                    label = claim.Kind == ClaimKind.Counter
                        ? new TextObject("{=sns_war_their_counter}Their counter-claim: {TOWN}")
                        : new TextObject("{=sns_war_their_claim}Their claim: {TOWN}");
                label.SetTextVariable("TOWN", WarState.NameOf(claim.Settlement));
                content.Line(label.ToString(), StatusText(view, owner, enemy).ToString(), null, ToTone(WarPanel.ToneOf(view)));
            }
        }

        private static TextObject StatusText(ClaimView view, string ownerId, Kingdom enemy)
        {
            TextObject text;
            switch (view)
            {
                case ClaimView.OursTaken:
                    return new TextObject("{=sns_war_claim_taken}taken");
                case ClaimView.TheirsHeld:
                    return new TextObject("{=sns_war_claim_held}held");
                case ClaimView.TheirsLost:
                    return new TextObject("{=sns_war_claim_lost}lost");
                case ClaimView.OursHeldByEnemy:
                    text = new TextObject("{=sns_war_claim_held_by}held by {HOLDER}");
                    text.SetTextVariable("HOLDER", enemy.Name);
                    return text;
                default:
                    text = new TextObject("{=sns_war_claim_held_by}held by {HOLDER}");
                    text.SetTextVariable("HOLDER", WarState.KingdomName(ownerId));
                    return text;
            }
        }

        private static void BuildReunify(Kingdom kingdom, PanelContent content)
        {
            var missing = WarState.ReunifyTargets(kingdom);
            var held = 0;
            foreach (var s in kingdom.Settlements)
            {
                if (s != null && s.IsTown && s.IsActive &&
                    string.Equals(WarState.FoundingCulture(s), Empire.CultureId, StringComparison.Ordinal)) held++;
            }

            var total = held + missing.Count;
            var value = new TextObject("{=sns_war_reunify_value}{HELD} of {TOTAL} imperial towns held");
            value.SetTextVariable("HELD", held);
            value.SetTextVariable("TOTAL", total);
            var tooltip = missing.Count > 0
                ? new TextObject("{=sns_war_reunify_tip}Every town the Empire built is claimed. Held by others:").ToString() + "\n" +
                  TownList(missing, true)
                : new TextObject("{=sns_war_reunify_done}Every town the Empire built is ours.").ToString();
            content.Line(new TextObject("{=sns_war_reunify}Reunify the Empire").ToString(), value.ToString(), tooltip,
                missing.Count == 0 ? PanelTone.Good : PanelTone.Neutral);
        }

        private static void BuildRecentPeace(Kingdom kingdom, WarLedger ledger, WarTuning t, PanelContent content)
        {
            if (ledger == null) return;
            var now = CampaignTime.Now.ToHours;
            foreach (var w in ledger.Wars)
            {
                if (w.IsActive || !w.Involves(kingdom.StringId)) continue;
                var daysAgo = (now - w.EndHour) / CampaignTime.HoursInDay;
                if (daysAgo < 0 || daysAgo > RecentPeaceDays) continue;
                var other = w.OtherSide(kingdom.StringId);
                var label = new TextObject("{=sns_war_recent_peace}Peace with {ENEMY}");
                label.SetTextVariable("ENEMY", WarState.KingdomName(other));
                var value = new TextObject("{=sns_war_days_ago}{DAYS} days ago");
                value.SetTextVariable("DAYS", (int)daysAgo);

                var sb = new StringBuilder();
                if (t.Exhaustion)
                {
                    var left = WarState.Residual(WarState.FindKingdom(kingdom.StringId), WarState.FindKingdom(other));
                    var ex = new TextObject("{=sns_war_recent_exhaustion}Our exhaustion at peace: {AT_PEACE}, now {NOW}.");
                    ex.SetTextVariable("AT_PEACE", w.ExhaustionOf(kingdom.StringId).ToString("0"));
                    ex.SetTextVariable("NOW", left.ToString("0"));
                    sb.Append(ex);
                }

                foreach (var c in WarPanel.TakenAtEnd(w))
                {
                    var one = new TextObject("{=sns_war_recent_taken}{TOWN} taken by {KINGDOM}");
                    one.SetTextVariable("TOWN", WarState.NameOf(c.Settlement));
                    one.SetTextVariable("KINGDOM", WarState.KingdomName(c.Claimant));
                    if (sb.Length > 0) sb.Append('\n');
                    sb.Append(one);
                }

                content.Line(label.ToString(), value.ToString(), sb.Length > 0 ? sb.ToString() : null);
            }
        }

        internal static string TownList(List<Settlement> towns, bool withHolder)
        {
            var sb = new StringBuilder();
            foreach (var s in towns)
            {
                if (sb.Length > 0) sb.Append(withHolder ? "\n" : ", ");
                sb.Append(s.Name);
                if (withHolder && s.MapFaction != null) sb.Append(" (").Append(s.MapFaction.Name).Append(')');
            }

            return sb.ToString();
        }

        internal static PanelTone ToTone(RowTone tone)
        {
            switch (tone)
            {
                case RowTone.Good:
                    return PanelTone.Good;
                case RowTone.Warning:
                    return PanelTone.Warning;
                case RowTone.Bad:
                    return PanelTone.Bad;
                default:
                    return PanelTone.Neutral;
            }
        }
    }

    /// <summary>Settlement page, "War goals": who claims this town, in which war ("Claimed by X in its war with Y").</summary>
    internal sealed class WarGoalsSection : GovernanceSection
    {
        public override string Id => "war.goals";

        public override string Title => new TextObject("{=sns_war_section_goals}War goals").ToString();

        public override int Order => 50;

        public override PanelScope Scope => PanelScope.Settlement;

        public override bool AppliesTo(Settlement settlement)
        {
            try
            {
                return settlement != null && settlement.IsTown && ClaimsOn(settlement).Count > 0;
            }
            catch (Exception ex)
            {
                Log.Error(WarState.FeatureId, ex, "War goals section");
                return false;
            }
        }

        public override void OnOpen(Settlement settlement) => WarBehavior.Instance?.RequestState(false);

        public override void Build(Settlement settlement, PanelContent content)
        {
            try
            {
                if (settlement == null) return;
                // The local player's current clan: after Coop's "join clan" Clan.PlayerClan keeps naming the clan the
                // player started the session in (Coop sets it only when the player joins), so ask the hero.
                var viewer = ((NetworkRole.HasLocalPlayer ? Hero.MainHero?.Clan : null) ?? Clan.PlayerClan)?.MapFaction;
                var holder = settlement.MapFaction;
                foreach (var claim in ClaimsOn(settlement))
                {
                    TextObject text;
                    if (claim.Reunify)
                    {
                        text = new TextObject("{=sns_war_claimed_reunify}Claimed by {CLAIMANT} (Reunify the Empire)");
                    }
                    else
                    {
                        text = claim.Kind == ClaimKind.Counter
                            ? new TextObject("{=sns_war_counter_claimed_by}Counter-claimed by {CLAIMANT} in its war with {ENEMY}")
                            : new TextObject("{=sns_war_claimed_by}Claimed by {CLAIMANT} in its war with {ENEMY}");
                        text.SetTextVariable("ENEMY", WarState.KingdomName(claim.Enemy));
                    }

                    text.SetTextVariable("CLAIMANT", WarState.KingdomName(claim.Claimant));
                    var tone = PanelTone.Neutral;
                    if (viewer != null)
                    {
                        if (string.Equals(viewer.StringId, claim.Claimant, StringComparison.Ordinal)) tone = PanelTone.Good;
                        else if (ReferenceEquals(holder, viewer)) tone = PanelTone.Warning;
                    }

                    content.Text(text.ToString(), tone);
                }
            }
            catch (Exception ex)
            {
                Log.Error(WarState.FeatureId, ex, "War goals section");
            }
        }

        private static List<SettlementClaim> ClaimsOn(Settlement settlement)
        {
            var t = WarState.Tuning();
            return WarPanel.ClaimsOn(settlement.StringId, settlement.IsTown, settlement.MapFaction?.StringId,
                t.Reunify ? WarState.FoundingCulture(settlement) : null, WarState.Ledger, WarState.ReunifyClaimants(), t.Claims,
                t.Reunify);
        }
    }
}
