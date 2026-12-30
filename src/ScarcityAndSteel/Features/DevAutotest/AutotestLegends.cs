using System;
using System.IO;
using System.Linq;
using ScarcityAndSteel.Core.Legends;
using ScarcityAndSteel.Features.Legends;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_legends: opens the Chronicle page by page before the day soak, with a sample battle and two sample
    /// rivals, photographs each page, keeps a copy of the book, celebrates a new year, and photographs the title card of
    /// every battle of the battle test. A page that comes up empty fails the run.
    /// </summary>
    internal static class AutotestLegends
    {
        internal static readonly bool Requested = AutotestFeature.HasFlag("/sns_autotest_legends");

        private static BattleCardVM _shot;
        private static DateTime? _cardDue;
        private static int _cards;
        private static int _years;
        private static bool _celebrating;
        private static DateTime? _yearDue;

        /// <summary>The book opens by itself the first time only where a run looks at it.</summary>
        internal static bool LetsTheBookOpen { get; private set; }

        internal static void AddTo(AutotestUiShots shots)
        {
            shots.Add("legends_first", () => LetsTheBookOpen = true, 14, true); // the cover, opened by itself
            shots.Add("legends_first_check", CheckCover, 0.5, false);
            if (NetworkRole.IsAuthority) shots.Add("legends_samples", AddSamples, 1, false);
            var year = ChronicleDate.Year(LegendsClient.Today);
            foreach (var page in new[] { year.ToString(), (year - 1).ToString(), ChronicleVM.Battles, ChronicleVM.Names, ChronicleVM.Rivals, ChronicleVM.Realms })
            {
                shots.Add("legends_" + page, () => Show(page), 3, true);
                shots.Add("legends_" + page + "_check", () => Check(page), 0.2, false);
            }

            shots.Add("legends_keep", () => ChronicleWindow.Shown?.ExecuteKeep(), 8, false);
            shots.Add("legends_kept", CheckCopy, 0.5, false);
            shots.Add("legends_close", OverlayHost.Close, 1, false);
            shots.Add("legends_new_year", () => NewYear.Celebrate(year), 8, true);
            shots.Add("legends_new_year_check", () => Expect(NewYear.IsShowing, "the new year is celebrated"), 14, false);
            shots.Add("legends_new_year_over", () => Expect(!NewYear.IsShowing, "the celebration is over"), 0.5, false);
        }

        /// <summary>Every frame of a run: the title card of a battle, two and a half seconds after it came up.</summary>
        internal static void Tick()
        {
            if (!Requested) return;
            if (NewYear.IsShowing != _celebrating)
            {
                _celebrating = NewYear.IsShowing;
                _yearDue = _celebrating ? DateTime.UtcNow.AddSeconds(6) : (DateTime?)null;
            }

            if (_yearDue != null && DateTime.UtcNow >= _yearDue.Value)
            {
                _yearDue = null;
                Photograph("year_" + ++_years);
            }

            if (BattleCardLogic.Last == null) return;
            if (BattleCardLogic.Last != _shot)
            {
                _shot = BattleCardLogic.Last;
                _cardDue = DateTime.UtcNow.AddSeconds(2.5);
                return;
            }

            if (_cardDue == null || DateTime.UtcNow < _cardDue.Value) return;
            _cardDue = null;
            Photograph("card_" + ++_cards);
        }

        private static void Photograph(string what)
        {
            var path = Path.Combine(Path.GetDirectoryName(Log.FilePath) ?? "", "sns_ui_legends_" + what + ".png");
            if (File.Exists(path)) File.Delete(path);
            TaleWorlds.Engine.Utilities.TakeScreenshot(path);
            Log.Info("[autotest] legends: photographed " + path);
        }

        private static void CheckCover()
        {
            Expect(ChronicleWindow.Shown?.IsCover == true, "the book opened by itself at its cover");
            if (ChronicleWindow.Shown == null) ChronicleWindow.Open();
        }

        private static void Show(string page)
        {
            if (ChronicleWindow.Shown == null) ChronicleWindow.Open();
            ChronicleWindow.Shown?.Show(page);
        }

        private static void Check(string page)
        {
            var view = ChronicleWindow.Shown;
            var rows = view == null ? 0 : view.Entries.Count + view.People.Count + view.Fights.Count + view.Bars.Count;
            // A co-op player's rivals and battles are what the campaign has: they may be none yet.
            var mayBeEmpty = !NetworkRole.IsAuthority && (page == ChronicleVM.Battles || page == ChronicleVM.Rivals || page == ChronicleVM.Names);
            Expect(view != null && view.Page == page && (rows > 0 || mayBeEmpty), "page " + page + " has " + rows + " rows, titled '" + view?.Title + "'");
        }

        private static void CheckCopy()
        {
            var file = ChronicleVM.LastCopy;
            Expect(file != null && File.Exists(file) && new FileInfo(file).Length > 2000, "a copy of the book was kept (" + (file == null ? "none" : new FileInfo(file).Length + " bytes") + ")");
        }

        private static void Expect(bool holds, string what)
        {
            if (holds) Log.Info("[autotest] legends: " + what + ".");
            else Log.Error("dev.autotest", "legends: NOT " + what + ".");
        }

        private static void AddSamples()
        {
            var behavior = ChronicleBehavior.Current;
            var book = behavior?.Ready();
            if (book == null) return;
            var today = LegendsClient.Today;
            var year = ChronicleDate.Year(today);
            if (!book.YearTitles.ContainsKey(year - 1))
            {
                book.Add(today - ChronicleDate.DaysInYear, ChronicleKind.Realm, 98, "", "A sample of an older year: a realm fell.");
                behavior.CloseYears(year);
            }

            var lords = Hero.AllAliveHeroes.Where(each => each.IsLord && each.IsPartyLeader && each.MapFaction is Kingdom && each.MapFaction != Hero.MainHero.MapFaction)
                .OrderBy(each => each.StringId, StringComparer.Ordinal).Take(3).ToList();
            if (lords.Count < 3) return;
            var facts = new BattleFacts
            {
                Day = today, Sort = BattleSort.Field, Place = "Sargot", Attacker = LegendTexts.Name(lords[0]), Defender = LegendTexts.Name(lords[1]), Attackers = 612,
                Defenders = 1140, AttackersLost = 214, DefendersLost = 803, AttackerWon = true, AttackerRealm = LegendTexts.Realm(lords[0].MapFaction), DefenderRealm = LegendTexts.Realm(lords[1].MapFaction),
            };
            var name = BattleProse.Name(facts, book.Battles.Select(each => each.Name));
            book.Battles.Add(new GreatBattle
            {
                Day = today, Name = name, Attacker = BattleProse.Side(facts.Attacker, facts.AttackerRealm), Defender = BattleProse.Side(facts.Defender, facts.DefenderRealm), Attackers = 612,
                Defenders = 1140, AttackersLost = 214, DefendersLost = 803, AttackerWon = true, Clans = LegendsClient.OwnClan ?? "",
            });
            book.Add(today, ChronicleKind.Battle, 90, LegendsClient.OwnClan, BattleProse.Tell(facts, name));
            for (var i = 0; i < 3; i++)
            {
                var rival = book.RivalryBetween(lords[i].StringId, LegendTexts.Name(lords[i]), Hero.MainHero.StringId, LegendTexts.FirstName(Hero.MainHero));
                rival.LordWins = i + 1;
                rival.PlayerWins = 1;
                rival.LordCaptures = i;
                rival.LastDay = today - 9 * i;
                rival.LastPlace = "Sargot";
                rival.LordWonLast = i % 2 == 0;
                behavior.Tell(rival, lords[i], Hero.MainHero);
            }

            BattleCardLogic.StandIn = lords[2];
            LegendsClient.AskNews();
            LegendsClient.AskIndex();
        }
    }
}
