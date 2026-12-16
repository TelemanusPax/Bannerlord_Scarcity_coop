using System.Collections.Generic;
using System.Text;
using ScarcityAndSteel.Core.Diplomacy;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Diplomacy
{
    /// <summary>
    /// The war messages: "Vlandia declares war on Sturgia. Claims: Sargot, Tyal." and, at peace, the claims taken and
    /// both sides' exhaustion. Shown where a player is (single-player at once; a co-op player's game once the host's
    /// "war.state" answer arrives). The game's own war and peace notifications still appear as well.
    /// </summary>
    internal static class WarNews
    {
        private static readonly Color MessageColor = new Color(0.94f, 0.78f, 0.45f);

        /// <summary>Up to this many wars that start together are told one by one, whoever fights them.</summary>
        private const int Few = 3;

        /// <summary>The wars that started within the last hour: each of them, or the player's realm's and how many others.</summary>
        internal static void AnnounceWars(IReadOnlyList<WarRecord> wars)
        {
            if (wars == null || wars.Count == 0 || !NetworkRole.HasLocalPlayer || !Settings.On(K.WarMessages)) return;
            var told = WarPanel.Told(wars, Hero.MainHero?.Clan?.Kingdom?.StringId, Few, out var others);
            foreach (var war in told) AnnounceWar(war);
            if (others <= 0) return;
            var text = new TextObject("{=sns_war_declared_others}{COUNT} other wars between realms begin. The Governance window shows each realm's wars.");
            text.SetTextVariable("COUNT", others);
            Show(text.ToString());
        }

        private static void AnnounceWar(WarRecord record)
        {
            if (record == null) return;
            var t = WarState.Tuning();
            var parts = new List<string>();
            var text = new TextObject("{=sns_war_declared}{DECLARER} declares war on {DEFENDER}.");
            text.SetTextVariable("DECLARER", WarState.KingdomName(record.Declarer));
            text.SetTextVariable("DEFENDER", WarState.KingdomName(record.Defender));
            parts.Add(text.ToString());

            if (t.Claims)
            {
                var claims = WarPanel.ClaimsBy(record, record.Declarer, ClaimKind.War);
                if (claims.Count > 0)
                {
                    var c = new TextObject("{=sns_war_declared_claims}Claims: {CLAIMS}.");
                    c.SetTextVariable("CLAIMS", Towns(claims));
                    parts.Add(c.ToString());
                }

                var counter = WarPanel.ClaimsBy(record, record.Defender, ClaimKind.Counter);
                if (counter.Count > 0)
                {
                    var c = new TextObject("{=sns_war_declared_counter}{DEFENDER} claims {CLAIMS} in return.");
                    c.SetTextVariable("DEFENDER", WarState.KingdomName(record.Defender));
                    c.SetTextVariable("CLAIMS", Towns(counter));
                    parts.Add(c.ToString());
                }
            }

            var declarer = WarState.FindKingdom(record.Declarer);
            var defender = WarState.FindKingdom(record.Defender);
            if (declarer != null && defender != null)
            {
                AddReunify(parts, declarer, defender);
                AddReunify(parts, defender, declarer);
            }

            Show(string.Join(" ", parts));
        }

        internal static void AnnouncePeace(WarRecord record)
        {
            if (record == null || !NetworkRole.HasLocalPlayer || !Settings.On(K.WarMessages)) return;
            var t = WarState.Tuning();
            var parts = new List<string>();
            var text = new TextObject("{=sns_war_peace}{A} and {B} make peace.");
            text.SetTextVariable("A", WarState.KingdomName(record.Declarer));
            text.SetTextVariable("B", WarState.KingdomName(record.Defender));
            parts.Add(text.ToString());

            if (t.Claims && record.Claims.Count > 0)
            {
                var taken = WarPanel.TakenAtEnd(record);
                if (taken.Count > 0)
                {
                    var sb = new StringBuilder();
                    foreach (var c in taken)
                    {
                        if (sb.Length > 0) sb.Append(", ");
                        var one = new TextObject("{=sns_war_claim_taken_by}{TOWN} ({KINGDOM})");
                        one.SetTextVariable("TOWN", WarState.NameOf(c.Settlement));
                        one.SetTextVariable("KINGDOM", WarState.KingdomName(c.Claimant));
                        sb.Append(one);
                    }

                    var line = new TextObject("{=sns_war_peace_taken}Claims taken: {CLAIMS}.");
                    line.SetTextVariable("CLAIMS", sb.ToString());
                    parts.Add(line.ToString());
                }
                else
                {
                    parts.Add(new TextObject("{=sns_war_peace_none}No claimed town changed hands.").ToString());
                }
            }

            if (t.Exhaustion)
            {
                var ex = new TextObject("{=sns_war_peace_exhaustion}Exhaustion: {A} {A_VALUE}, {B} {B_VALUE}.");
                ex.SetTextVariable("A", WarState.KingdomName(record.Declarer));
                ex.SetTextVariable("A_VALUE", record.ExhaustionDeclarer.ToString("0"));
                ex.SetTextVariable("B", WarState.KingdomName(record.Defender));
                ex.SetTextVariable("B_VALUE", record.ExhaustionDefender.ToString("0"));
                parts.Add(ex.ToString());
            }

            Show(string.Join(" ", parts));
        }

        /// <summary>"Western Empire fights to reunify the Empire (3 towns)." when the side claims imperial towns of the other.</summary>
        private static void AddReunify(List<string> parts, Kingdom side, Kingdom other)
        {
            var towns = WarState.ReunifyTargets(side, other).Count;
            if (towns == 0) return;
            var r = new TextObject("{=sns_war_declared_reunify}{KINGDOM} fights to reunify the Empire ({COUNT} towns).");
            r.SetTextVariable("KINGDOM", side.Name);
            r.SetTextVariable("COUNT", towns);
            parts.Add(r.ToString());
        }

        private static string Towns(List<string> ids)
        {
            var sb = new StringBuilder();
            foreach (var id in ids)
            {
                if (sb.Length > 0) sb.Append(", ");
                sb.Append(WarState.NameOf(id));
            }

            return sb.ToString();
        }

        private static void Show(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            InformationManager.DisplayMessage(new InformationMessage(text, MessageColor));
        }
    }
}
