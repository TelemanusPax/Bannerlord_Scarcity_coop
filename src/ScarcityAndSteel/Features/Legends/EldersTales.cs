using System.Collections.Generic;
using System.Linq;
using HarmonyLib;
using ScarcityAndSteel.Core.Legends;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.LogEntries;

namespace ScarcityAndSteel.Features.Legends
{
    /// <summary>
    /// The years before the chronicle: what a campaign that is already running still remembers by itself. The game keeps
    /// weddings, births and alliances for years, deaths with the dead, prisoners for a year and battles for a week only.
    /// </summary>
    internal static class EldersTales
    {
        internal static void Tell(Chronicle book, int today)
        {
            var start = (int)Campaign.Current.Models.CampaignTimeModel.CampaignStartTime.ToDays;
            var behavior = ChronicleBehavior.Current;
            var logs = Campaign.Current.LogEntryHistory.GameActionLogs;
            var before = new List<ChronicleEntry>();
            foreach (var log in logs.ToList())
            {
                var day = (int)log.GameTime.ToDays;
                if (day < start || day > today) continue;
                switch (log)
                {
                    case CharacterMarriedLogEntry wedding when wedding.MarriedHero != null && wedding.MarriedTo != null:
                        before.Add(book.Add(day, ChronicleKind.Wedding, LegendTexts.IsNotable(wedding.MarriedHero) || LegendTexts.IsNotable(wedding.MarriedTo) ? 55 : 22,
                            LegendTexts.Clans(wedding.MarriedHero.Clan, wedding.MarriedTo.Clan), ChronicleBehavior.WeddingText(wedding.MarriedHero, wedding.MarriedTo, day)));
                        break;
                    case CharacterBornLogEntry birth when birth.BornCharacter?.Mother != null &&
                                                          (LegendTexts.IsNotable(birth.BornCharacter.Mother) || LegendTexts.IsNotable(birth.BornCharacter.Father)):
                        before.Add(book.Add(day, ChronicleKind.Birth, 45, LegendTexts.Clans(birth.BornCharacter.Clan),
                            ChronicleBehavior.BirthText(new List<Hero> { birth.BornCharacter }, birth.BornCharacter.Mother, birth.BornCharacter.Father)));
                        break;
                    case StartAllianceLogEntry _:
                    case EndAllianceLogEntry _:
                    case TradeAgreementLogEntry _:
                        if (!(AccessTools.Field(log.GetType(), "_kingdom1")?.GetValue(log) is Kingdom one) || !(AccessTools.Field(log.GetType(), "_kingdom2")?.GetValue(log) is Kingdom two)) break;
                        before.Add(book.Add(day, ChronicleKind.Peace, 45, LegendTexts.Clans(one.RulingClan, two.RulingClan), log is TradeAgreementLogEntry
                            ? "The " + LegendTexts.Realm(one) + " and the " + LegendTexts.Realm(two) + " opened their markets to each other."
                            : ChronicleBehavior.AllianceText(one, two, log is StartAllianceLogEntry)));
                        break;
                    case TakePrisonerLogEntry taken when taken.Prisoner != null:
                        var captor = taken.CapturerMobilePartyLeader ?? taken.CapturerHero;
                        if (captor == null || captor == taken.Prisoner || !captor.IsAlive || !taken.Prisoner.IsAlive) break;
                        behavior?.Count(captor, Deed.Captives);
                        behavior?.Capture(captor, taken.Prisoner);
                        var rival = book.Rivals.Find(each => each.LordId == captor.StringId && each.PlayerId == taken.Prisoner.StringId ||
                                                             each.LordId == taken.Prisoner.StringId && each.PlayerId == captor.StringId);
                        if (rival != null) rival.LastDay = day;
                        break;
                    case ChangeSettlementOwnerLogEntry owner when owner.Settlement != null && owner.Settlement.IsFortification && owner.NewClan?.Leader != null &&
                                                                  owner.PreviousClan != null && owner.PreviousClan.MapFaction != owner.NewClan.MapFaction:
                        before.Add(book.Add(day, ChronicleKind.Fief, 48, LegendTexts.Clans(owner.NewClan, owner.PreviousClan),
                            Chronicle.Clean(owner.Settlement.Name.ToString()) + " passed to " + LegendTexts.WithRealm(owner.NewClan.Leader) + "."));
                        break;
                    case DeclareWarLogEntry war when war.Faction1 is Kingdom && war.Faction2 is Kingdom:
                        before.Add(book.Add(day, ChronicleKind.War, 62, "", "The " + LegendTexts.Realm(war.Faction1) + " declared war on the " + LegendTexts.Realm(war.Faction2) + "."));
                        break;
                    case RebellionStartedLogEntry revolt when revolt.Settlement != null:
                        before.Add(book.Add(day, ChronicleKind.Fief, 55, "", Chronicle.Clean(revolt.Settlement.Name.ToString()) + " rose in rebellion and shut its gates."));
                        break;
                    case EndCaptivityLogEntry free when free.Prisoner != null && free.Detail == TaleWorlds.CampaignSystem.Actions.EndCaptivityDetail.ReleasedAfterEscape:
                        behavior?.Count(free.Prisoner, Deed.Escapes);
                        break;
                }
            }

            foreach (var hero in Campaign.Current.DeadOrDisabledHeroes.ToList())
            {
                if (hero == null || !hero.IsDead || !hero.IsLord) continue;
                var day = (int)hero.DeathDay.ToDays;
                if (day <= start || day > today) continue;
                before.Add(book.Add(day, ChronicleKind.Death, LegendTexts.IsNotable(hero) ? 70 : 34, LegendTexts.Clans(hero.Clan),
                    ChronicleBehavior.DeathText(hero, hero.DeathMarkKillerHero, hero.DeathMark)));
            }

            var leaders = Campaign.Current.TournamentManager?.GetLeaderboard();
            if (leaders != null)
            {
                foreach (var each in leaders)
                {
                    if (each.Key == null || !each.Key.IsAlive || !each.Key.IsLord) continue;
                    var lord = book.Lord(each.Key.StringId, LegendTexts.Name(each.Key));
                    if (lord != null) lord[Deed.Tournaments] = each.Value;
                }
            }

            behavior?.CloseYears(ChronicleDate.Year(today));

            var standing = Kingdom.All.Where(each => !each.IsEliminated).Select(LegendTexts.Realm).ToList();
            var gone = Kingdom.All.Where(each => each.IsEliminated).Select(LegendTexts.Realm).ToList();
            var opening = before.Count == 0
                ? "Here begins the Chronicle of Calradia. The first page is empty, and that will not last."
                : "Here begins the Chronicle of Calradia. What is older than this page was told by the elders, and the elders forget battles sooner than weddings.";
            opening += " " + BattleProse.Capital(Words(standing.Count)) + " realms stand today: the " + Join(standing) + ".";
            if (gone.Count > 0) opening += " Gone, but not forgotten: the " + Join(gone) + ".";
            book.Add(today, ChronicleKind.Elders, 100, "", opening);
            Log.Info("[" + LegendsFeature.FeatureId + "] the elders told of " + before.Count + " things from " + logs.Count + " log entries.");
        }

        private static string Join(List<string> names)
            => names.Count < 2 ? string.Join("", names) : string.Join(", the ", names.Take(names.Count - 1)) + " and the " + names[names.Count - 1];

        private static string Words(int number)
        {
            string[] words = { "no", "one", "two", "three", "four", "five", "six", "seven", "eight", "nine", "ten", "eleven", "twelve" };
            return number >= 0 && number < words.Length ? words[number] : number.ToString(System.Globalization.CultureInfo.InvariantCulture);
        }
    }
}
