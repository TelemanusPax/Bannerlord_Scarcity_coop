using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using ScarcityAndSteel.Core.Legends;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Legends
{
    /// <summary>Opens and closes the Chronicle over the campaign map.</summary>
    internal static class ChronicleWindow
    {
        internal static ChronicleVM Shown => OverlayHost.Current as ChronicleVM;

        internal static void Open()
        {
            if (!Settings.On(K.Legends) || Campaign.Current == null || Hero.MainHero == null) return;
            LegendsClient.AskIndex();
            var index = LegendsClient.Index;
            var first = index == null || !index.Readers.Contains(Hero.MainHero.StringId);
            if (!OverlayHost.Open(ChronicleVM.MovieName, new ChronicleVM(first))) return;
            FireworkSounds.Reset();
        }
    }

    /// <summary>Data source of SnsChronicle.xml: a list of pages on the left, the page on the right.</summary>
    internal sealed class ChronicleVM : ViewModel
    {
        internal const string MovieName = "SnsChronicle";
        internal const string Cover = "cover";
        internal const string Battles = "battles";
        internal const string Names = "names";
        internal const string Rivals = "rivals";
        internal const string Realms = "realms";

        private const double CopyWaitSeconds = 40;

        private string _page;
        private string _indexText;
        private string _yearText;
        private bool _isCover;
        private string _title = "";
        private string _subtitle = "";
        private string _note = "";
        private string _dedication = "";
        private float _fireworks;
        private DateTime? _copyUntil;

        internal ChronicleVM(bool first)
        {
            Pages = new MBBindingList<ChroniclePageVM>();
            Entries = new MBBindingList<ChronicleEntryVM>();
            People = new MBBindingList<ChroniclePersonVM>();
            Fights = new MBBindingList<ChronicleBattleVM>();
            Bars = new MBBindingList<ChronicleBarVM>();
            SnsNet.StateReceived += OnState;
            ListPages();
            Show(first ? Cover : ChronicleDate.Year(LegendsClient.Today).ToString(CultureInfo.InvariantCulture));
        }

        internal string Page => _page;

        public override void OnFinalize()
        {
            SnsNet.StateReceived -= OnState;
            base.OnFinalize();
        }

        public void ExecuteClose() => OverlayHost.Close();

        /// <summary>Writes the whole book to a file as a web page: every year's page is asked for first.</summary>
        public void ExecuteKeep()
        {
            var index = LegendsClient.Index;
            if (index == null || _copyUntil != null) return;
            _copyUntil = DateTime.UtcNow.AddSeconds(CopyWaitSeconds);
            Note = "Copying the book...";
            foreach (var year in YearsOf(index)) LegendsClient.AskYear(year);
            TryKeep();
        }

        internal void Show(string page)
        {
            _page = page;
            foreach (var each in Pages) each.IsSelected = each.Id == page;
            if (int.TryParse(page, NumberStyles.None, CultureInfo.InvariantCulture, out var year)) LegendsClient.AskYear(year);
            _yearText = null;
            Fill();
        }

        private void OnState(string topic, string key)
        {
            if (topic != LegendsNet.TopicIndex && topic != LegendsNet.TopicYear) return;
            if (topic == LegendsNet.TopicIndex)
            {
                var text = SnsNet.Cached(topic, key);
                if (text == _indexText) return;
                ListPages();
                if (_page != null) Fill();
            }
            else if (key == _page)
            {
                var text = SnsNet.Cached(topic, key);
                if (text != _yearText) Fill();
            }

            TryKeep();
        }

        private static List<int> YearsOf(Chronicle index)
        {
            var years = index.YearTitles.Keys.ToList();
            var now = ChronicleDate.Year(LegendsClient.Today);
            if (!years.Contains(now)) years.Add(now);
            return years;
        }

        private void ListPages()
        {
            _indexText = SnsNet.Cached(LegendsNet.TopicIndex, "");
            var index = LegendsClient.Index ?? new Chronicle();
            Pages.Clear();
            Pages.Add(new ChroniclePageVM(this, Cover, "The Chronicle", ""));
            Pages.Add(new ChroniclePageVM(this, Battles, "Great battles", Count(index.Battles.Count)));
            Pages.Add(new ChroniclePageVM(this, Names, "Names of renown", Count(index.Lords.Values.Count(each => each.Epithet.Length > 0))));
            Pages.Add(new ChroniclePageVM(this, Rivals, "Your rivals", Count(index.Rivals.Count(each => !each.Ended))));
            Pages.Add(new ChroniclePageVM(this, Realms, "The realms", ""));
            foreach (var year in YearsOf(index).OrderByDescending(each => each))
                Pages.Add(new ChroniclePageVM(this, year.ToString(CultureInfo.InvariantCulture), year.ToString(CultureInfo.InvariantCulture),
                    index.YearTitles.TryGetValue(year, out var title) ? title : "so far"));
            foreach (var each in Pages) each.IsSelected = each.Id == _page;
        }

        private static string Count(int number) => number == 0 ? "" : number.ToString(CultureInfo.InvariantCulture);

        private void Fill()
        {
            Entries.Clear();
            People.Clear();
            Fights.Clear();
            Bars.Clear();
            var index = LegendsClient.Index;
            IsCover = _page == Cover;
            Fireworks = IsCover ? 1.6f : 0f;
            Subtitle = "";
            if (IsCover)
            {
                Title = "The Chronicle of Calradia";
                Dedication = CoverText(index);
                return;
            }

            if (index == null)
            {
                Title = "The Chronicle of Calradia";
                Subtitle = SnsNet.Available ? "The book is being fetched..." : "The host's book can't be reached in this session.";
                return;
            }

            switch (_page)
            {
                case Battles:
                    FillBattles(index);
                    break;
                case Names:
                    FillNames(index);
                    break;
                case Rivals:
                    FillRivals(index);
                    break;
                case Realms:
                    FillRealms(index);
                    break;
                default:
                    FillYear(index, int.Parse(_page, CultureInfo.InvariantCulture));
                    break;
            }
        }

        private static string CoverText(Chronicle index)
        {
            var name = LegendTexts.FirstName(Hero.MainHero);
            var text = "A New Year's gift for " + name + ", and for everyone who rides beside them.\n\n" +
                       "Every battle you win from here, every wall you climb, every lord who swears to see you brought low: it will be written down, and it will be here when you want to remember it.\n\n";
            if (index != null && index.YearTitles.Count > 0)
            {
                text += "The elders have already told what they still knew of the " + (index.YearTitles.Count == 1 ? "year" : index.YearTitles.Count.ToString(CultureInfo.InvariantCulture) + " years") +
                        " before this page. The rest is yours.";
            }
            else text += "The pages are empty. The rest is yours.";
            var key = Hotkeys.KeyName(K.UiHotkeyChronicle);
            return key == null ? text : text + "\n\n" + key + " opens the book on the campaign map.";
        }

        private void FillYear(Chronicle index, int year)
        {
            _yearText = SnsNet.Cached(LegendsNet.TopicYear, _page);
            var book = LegendsClient.Year(year);
            var closed = index.YearTitles.TryGetValue(year, out var title);
            Title = closed ? year.ToString(CultureInfo.InvariantCulture) + ", " + title : year.ToString(CultureInfo.InvariantCulture);
            if (book == null)
            {
                Subtitle = "The page is being fetched...";
                return;
            }

            // The battles, realms and standings of the index complete the year's own entries for its summary.
            book.Battles.AddRange(index.Battles);
            book.Standings.AddRange(index.Standings);
            foreach (var realm in index.Realms) book.Realms[realm.Key] = realm.Value;
            var own = LegendsClient.OwnClan;
            Subtitle = closed ? string.Join(" ", YearReview.Lines(book, year, own)) : "The year is not over. The latest comes first.";
            var entries = book.OfYear(year);
            if (!closed) entries.Reverse();
            foreach (var entry in entries) Entries.Add(new ChronicleEntryVM(ChronicleDate.Short(entry.Day), entry.Text, entry.Concerns(own)));
            if (entries.Count == 0) Entries.Add(new ChronicleEntryVM("", "Nothing has been written down yet.", false));
        }

        private void FillBattles(Chronicle index)
        {
            Title = "Great battles";
            Subtitle = index.Battles.Count == 0
                ? "None yet. A battle of " + Settings.Int(K.LegendsMinBattle) + " soldiers earns a name, and a third of that is enough when you are in it."
                : "The largest first. The dark end of a bar is the men who fell.";
            var own = LegendsClient.OwnClan;
            var most = Math.Max(1, index.Battles.Count == 0 ? 1 : index.Battles.Max(each => Math.Max(each.Attackers, each.Defenders)));
            foreach (var battle in index.Battles.OrderByDescending(each => each.Total)) Fights.Add(new ChronicleBattleVM(battle, most, battle.Concerns(own)));
        }

        private void FillNames(Chronicle index)
        {
            Title = "Names of renown";
            var lords = index.Lords.Values.Where(each => each.Epithet.Length > 0).OrderByDescending(each => each.Fame).ToList();
            var rising = index.Lords.Values.Where(each => each.Epithet.Length == 0).OrderByDescending(each => each.Fame).Take(12).ToList();
            Subtitle = lords.Count == 0 ? "Nobody has earned a name yet." : "Names are earned, and only ever traded for greater ones.";
            foreach (var lord in lords)
            {
                var hero = Find(lord.Id);
                People.Add(new ChroniclePersonVM(hero, lord.FullName(hero?.IsFemale ?? false), Dead(hero) + BattleProse.Capital(Epithets.Reason(lord.Epithet)), lord.Tell() + "."));
            }

            foreach (var lord in rising)
            {
                var hero = Find(lord.Id);
                if (hero == null || !hero.IsAlive) continue;
                People.Add(new ChroniclePersonVM(hero, lord.Name, Epithets.HasOwnByname(lord.Name) ? "Known by that name long before this book" : "No name yet, but people are talking", lord.Tell() + "."));
            }
        }

        private void FillRivals(Chronicle index)
        {
            Title = "Your rivals";
            Subtitle = index.Rivals.Count == 0
                ? "Nobody has sworn anything against you yet. Beat a lord, or be beaten by one, and see."
                : "They remember. They drill their men harder than other lords, and beating them is worth more renown.";
            foreach (var rival in index.Rivals.OrderBy(each => each.Ended).ThenByDescending(each => each.Grudge))
            {
                var hero = Find(rival.LordId);
                var where = rival.Ended ? "Dead" : rival.Title + (hero?.MapFaction == null ? "" : ", " + LegendTexts.Realm(hero.MapFaction)) + (hero != null && hero.IsPrisoner ? ", now a prisoner" : "");
                People.Add(new ChroniclePersonVM(hero, hero == null ? rival.LordName : LegendTexts.Name(hero), where, rival.Tell(LegendsClient.Today)));
            }
        }

        private void FillRealms(Chronicle index)
        {
            Title = "The realms";
            if (index.Standings.Count == 0) return;
            var days = index.Standings.GroupBy(each => each.Day).OrderByDescending(each => each.Key).ToList();
            Subtitle = days.Count == 1 ? "Who holds the land today. Every season adds a line below." : "Who held the land, season by season. The latest comes first.";
            var most = Math.Max(1, days[0].Max(each => each.Fiefs));
            foreach (var realm in days[0].Where(each => index.Realms.ContainsKey(each.Realm)).OrderByDescending(each => each.Fiefs))
            {
                var name = index.Realms[realm.Realm];
                Bars.Add(new ChronicleBarVM(BattleProse.Capital(name.Name),
                    realm.Fiefs + (realm.Fiefs == 1 ? " fief, " : " fiefs, ") + BattleProse.Number(realm.Soldiers) + " soldiers",
                    new[] { new KeyValuePair<uint, float>(name.Color, realm.Fiefs / (float)most) }));
            }

            Bars.Add(new ChronicleBarVM("", "", new KeyValuePair<uint, float>[0]));
            foreach (var day in days)
            {
                var total = Math.Max(1, day.Sum(each => each.Fiefs));
                Bars.Add(new ChronicleBarVM(ChronicleDate.Season(day.Key) + " " + ChronicleDate.Year(day.Key), total + " fiefs",
                    day.Where(each => each.Fiefs > 0 && index.Realms.ContainsKey(each.Realm)).OrderBy(each => each.Realm, StringComparer.Ordinal)
                        .Select(each => new KeyValuePair<uint, float>(index.Realms[each.Realm].Color, each.Fiefs / (float)total)).ToArray()));
            }
        }

        private static Hero Find(string id) => string.IsNullOrEmpty(id) ? null : Campaign.Current?.CampaignObjectManager.Find<Hero>(id);

        private static string Dead(Hero hero) => hero == null || hero.IsDead ? "Dead. " : "";

        // ------------------------------------------------------------------------------------------------- the copy

        private void TryKeep()
        {
            if (_copyUntil == null) return;
            var index = LegendsClient.Index;
            if (index == null) return;
            var years = YearsOf(index);
            var pages = years.Select(LegendsClient.Year).ToList();
            if (pages.Any(each => each == null))
            {
                if (DateTime.UtcNow > _copyUntil.Value)
                {
                    _copyUntil = null;
                    Note = "Some pages didn't arrive. Try again.";
                }

                return;
            }

            _copyUntil = null;
            try
            {
                var book = Chronicle.Read(_indexText);
                foreach (var page in pages) book.Entries.AddRange(page.Entries);
                var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "Mount and Blade II Bannerlord", "Chronicles");
                Directory.CreateDirectory(folder);
                var file = Path.Combine(folder, "Chronicle " + ChronicleDate.Long(LegendsClient.Today).Replace(",", "") + ".html");
                File.WriteAllText(file, BookPage.Html(book, "The Chronicle of Calradia", LegendsClient.OwnClan, Hero.MainHero?.StringId, LegendsClient.Today), new UTF8Encoding(false));
                LastCopy = file;
                Note = "Copied to Documents, Mount and Blade II Bannerlord, Chronicles.";
            }
            catch (Exception ex)
            {
                Note = "The copy couldn't be written (see the Scarcity & Steel log).";
                Log.Error(LegendsFeature.FeatureId, ex, "keeping a copy of the book");
            }
        }

        /// <summary>The last file written, for the automated test.</summary>
        internal static string LastCopy { get; private set; }

        // --------------------------------------------------------------------------------------------------- bindings

        [DataSourceProperty]
        public MBBindingList<ChroniclePageVM> Pages { get; }

        [DataSourceProperty]
        public MBBindingList<ChronicleEntryVM> Entries { get; }

        [DataSourceProperty]
        public MBBindingList<ChroniclePersonVM> People { get; }

        [DataSourceProperty]
        public MBBindingList<ChronicleBattleVM> Fights { get; }

        [DataSourceProperty]
        public MBBindingList<ChronicleBarVM> Bars { get; }

        [DataSourceProperty]
        public string KeepText => "Keep a copy";

        [DataSourceProperty]
        public string CloseText => "Close";

        [DataSourceProperty]
        public bool IsCover
        {
            get => _isCover;
            private set
            {
                if (value == _isCover) return;
                _isCover = value;
                OnPropertyChangedWithValue(value, nameof(IsCover));
                OnPropertyChanged(nameof(IsPage));
            }
        }

        [DataSourceProperty]
        public bool IsPage => !_isCover;

        [DataSourceProperty]
        public float Fireworks
        {
            get => _fireworks;
            private set
            {
                if (value == _fireworks) return;
                _fireworks = value;
                OnPropertyChangedWithValue(value, nameof(Fireworks));
            }
        }

        [DataSourceProperty]
        public string Title
        {
            get => _title;
            private set => Set(ref _title, value, nameof(Title));
        }

        [DataSourceProperty]
        public string Subtitle
        {
            get => _subtitle;
            private set => Set(ref _subtitle, value, nameof(Subtitle));
        }

        [DataSourceProperty]
        public string Dedication
        {
            get => _dedication;
            private set => Set(ref _dedication, value, nameof(Dedication));
        }

        [DataSourceProperty]
        public string Note
        {
            get => _note;
            private set => Set(ref _note, value, nameof(Note));
        }

        private void Set(ref string field, string value, string name)
        {
            if (field == value) return;
            field = value;
            OnPropertyChangedWithValue(value, name);
        }
    }

    internal sealed class ChroniclePageVM : ViewModel
    {
        private readonly ChronicleVM _owner;
        private bool _isSelected;

        internal ChroniclePageVM(ChronicleVM owner, string id, string name, string detail)
        {
            _owner = owner;
            Id = id;
            NameText = name;
            DetailText = detail;
        }

        internal string Id { get; }

        public void ExecuteShow() => _owner.Show(Id);

        [DataSourceProperty]
        public string NameText { get; }

        [DataSourceProperty]
        public string DetailText { get; }

        [DataSourceProperty]
        public bool HasDetail => DetailText.Length > 0;

        [DataSourceProperty]
        public bool HasNoDetail => DetailText.Length == 0;

        [DataSourceProperty]
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (value == _isSelected) return;
                _isSelected = value;
                OnPropertyChangedWithValue(value, nameof(IsSelected));
            }
        }
    }

    internal sealed class ChronicleEntryVM : ViewModel
    {
        internal ChronicleEntryVM(string date, string text, bool own)
        {
            DateText = date;
            Text = text;
            IsOwn = own;
        }

        [DataSourceProperty]
        public string DateText { get; }

        [DataSourceProperty]
        public string Text { get; }

        [DataSourceProperty]
        public bool IsOwn { get; }
    }

    internal sealed class ChroniclePersonVM : ViewModel
    {
        internal ChroniclePersonVM(Hero hero, string name, string title, string text)
        {
            NameText = name;
            TitleText = title;
            Text = text;
            Image = hero?.CharacterObject == null ? new CharacterImageIdentifierVM(null) : new CharacterImageIdentifierVM(CampaignUIHelper.GetCharacterCode(hero.CharacterObject));
        }

        [DataSourceProperty]
        public string NameText { get; }

        [DataSourceProperty]
        public string TitleText { get; }

        [DataSourceProperty]
        public string Text { get; }

        [DataSourceProperty]
        public CharacterImageIdentifierVM Image { get; }
    }

    internal sealed class ChronicleBattleVM : ViewModel
    {
        private const float FullWidth = 430f;

        internal ChronicleBattleVM(GreatBattle battle, int most, bool own)
        {
            NameText = BattleProse.Capital(battle.Name);
            DateText = ChronicleDate.Long(battle.Day);
            AttackerText = BattleProse.Capital(battle.Attacker) + (battle.AttackerWon ? " (victor)" : "");
            DefenderText = BattleProse.Capital(battle.Defender) + (battle.AttackerWon ? "" : " (victor)");
            AttackerCount = BattleProse.Number(battle.Attackers) + ", " + BattleProse.Number(battle.AttackersLost) + " fell";
            DefenderCount = BattleProse.Number(battle.Defenders) + ", " + BattleProse.Number(battle.DefendersLost) + " fell";
            AttackerStood = FullWidth * Math.Max(0, battle.Attackers - battle.AttackersLost) / most;
            AttackerFell = FullWidth * battle.AttackersLost / most;
            DefenderStood = FullWidth * Math.Max(0, battle.Defenders - battle.DefendersLost) / most;
            DefenderFell = FullWidth * battle.DefendersLost / most;
            IsOwn = own;
        }

        [DataSourceProperty]
        public string NameText { get; }

        [DataSourceProperty]
        public string DateText { get; }

        [DataSourceProperty]
        public string AttackerText { get; }

        [DataSourceProperty]
        public string DefenderText { get; }

        [DataSourceProperty]
        public string AttackerCount { get; }

        [DataSourceProperty]
        public string DefenderCount { get; }

        [DataSourceProperty]
        public float AttackerStood { get; }

        [DataSourceProperty]
        public float AttackerFell { get; }

        [DataSourceProperty]
        public float DefenderStood { get; }

        [DataSourceProperty]
        public float DefenderFell { get; }

        [DataSourceProperty]
        public bool IsOwn { get; }
    }

    internal sealed class ChronicleBarVM : ViewModel
    {
        private const float FullWidth = 520f;

        internal ChronicleBarVM(string name, string text, IEnumerable<KeyValuePair<uint, float>> parts)
        {
            NameText = name;
            Text = text;
            Parts = new MBBindingList<ChronicleBarPartVM>();
            foreach (var part in parts) Parts.Add(new ChronicleBarPartVM(part.Key, FullWidth * part.Value));
        }

        [DataSourceProperty]
        public string NameText { get; }

        [DataSourceProperty]
        public string Text { get; }

        [DataSourceProperty]
        public MBBindingList<ChronicleBarPartVM> Parts { get; }
    }

    internal sealed class ChronicleBarPartVM : ViewModel
    {
        internal ChronicleBarPartVM(uint color, float width)
        {
            Color = TaleWorlds.Library.Color.FromUint(color | 0xFF000000);
            Width = width;
        }

        [DataSourceProperty]
        public Color Color { get; }

        [DataSourceProperty]
        public float Width { get; }
    }
}
