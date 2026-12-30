using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Ashen;
using ScarcityAndSteel.Core.Legends;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Legends;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Ashen
{
    /// <summary>The War Table (Ctrl+F6).</summary>
    internal static class WarTable
    {
        internal static WarTableVM Shown => OverlayHost.Current as WarTableVM;

        internal static void Open()
        {
            if (Campaign.Current == null || Hero.MainHero == null) return;
            if (NetworkRole.IsCoopClient && SnsNet.Available) AshenClient.Ask();
            OverlayHost.Open(WarTableVM.MovieName, new WarTableVM());
        }
    }

    /// <summary>Data source of SnsWarTable.xml: the map with the Host on it, its lords, the relics, the news and three wishes.</summary>
    internal sealed class WarTableVM : ViewModel
    {
        internal const string MovieName = "SnsWarTable";
        private const float MostWidth = 1090f;
        private const float MostHeight = 800f;
        private const float BarWidth = 500f;

        private string _heading = "";
        private string _status = "";
        private string _strength = "";
        private string _own = "";
        private string _note = "";
        private string _beaconText = "";
        private bool _canBeacon;
        private bool _canHasten;
        private bool _hasBar;
        private bool _hasLords;
        private float _barFill;
        private string _seen;

        internal WarTableVM()
        {
            Lords = new MBBindingList<WarLineVM>();
            Relics = new MBBindingList<WarRelicVM>();
            News = new MBBindingList<WarLineVM>();
            Labels = new MBBindingList<WarLabelVM>();
            WarMapMaker.Tick(true);
            var aspect = WarMapMaker.Aspect;
            MapWidth = Math.Min(MostWidth, MostHeight / aspect);
            MapHeight = MapWidth * aspect;
            SnsNet.StateReceived += OnState;
            Fill();
        }

        [DataSourceProperty]
        public float MapWidth { get; }

        [DataSourceProperty]
        public float MapHeight { get; }

        [DataSourceProperty]
        public MBBindingList<WarLineVM> Lords { get; }

        [DataSourceProperty]
        public MBBindingList<WarRelicVM> Relics { get; }

        [DataSourceProperty]
        public MBBindingList<WarLineVM> News { get; }

        [DataSourceProperty]
        public MBBindingList<WarLabelVM> Labels { get; }

        [DataSourceProperty]
        public string CloseText => "Close";

        [DataSourceProperty]
        public string HastenText => "Let them come now";

        [DataSourceProperty]
        public string LordsText => "Its lords";

        [DataSourceProperty]
        public string RelicsText => "Relics";

        [DataSourceProperty]
        public string NewsText => "What the riders say";

        [DataSourceProperty]
        public string Heading { get => _heading; set => Set(ref _heading, value, nameof(Heading)); }

        [DataSourceProperty]
        public string Status { get => _status; set => Set(ref _status, value, nameof(Status)); }

        [DataSourceProperty]
        public string Strength { get => _strength; set => Set(ref _strength, value, nameof(Strength)); }

        [DataSourceProperty]
        public string Own { get => _own; set => Set(ref _own, value, nameof(Own)); }

        [DataSourceProperty]
        public string Note { get => _note; set => Set(ref _note, value, nameof(Note)); }

        [DataSourceProperty]
        public string BeaconText { get => _beaconText; set => Set(ref _beaconText, value, nameof(BeaconText)); }

        [DataSourceProperty]
        public bool CanBeacon { get => _canBeacon; set => Set(ref _canBeacon, value, nameof(CanBeacon)); }

        [DataSourceProperty]
        public bool CanHasten { get => _canHasten; set => Set(ref _canHasten, value, nameof(CanHasten)); }

        [DataSourceProperty]
        public bool HasBar { get => _hasBar; set => Set(ref _hasBar, value, nameof(HasBar)); }

        [DataSourceProperty]
        public bool HasLords { get => _hasLords; set => Set(ref _hasLords, value, nameof(HasLords)); }

        [DataSourceProperty]
        public float BarFill { get => _barFill; set => Set(ref _barFill, value, nameof(BarFill)); }

        private void Set<T>(ref T field, T value, string name)
        {
            if (EqualityComparer<T>.Default.Equals(field, value)) return;
            field = value;
            OnPropertyChanged(name);
        }

        public override void OnFinalize()
        {
            SnsNet.StateReceived -= OnState;
            SnsWarMapWidget.Marks.Clear();
            base.OnFinalize();
        }

        public void ExecuteClose() => OverlayHost.Close();

        public void ExecuteBeacon()
        {
            var problem = SnsNet.Send(AshenNet.TopicBeacon, "", "");
            Note = problem ?? "The beacons are lit. Who has seen them turns towards you within the hour.";
            Refresh();
        }

        public void ExecuteHasten()
        {
            InformationManager.ShowInquiry(new InquiryData("Let them come now", "No more signs: the Ashen Host lands with the next day, in every player's campaign. Do you want that?", true, true, "Yes", "Not yet", () =>
            {
                var problem = SnsNet.Send(AshenNet.TopicNow, "", "");
                Note = problem ?? "The fire on the shore is lit. They land with the next day.";
                Refresh();
            }, null));
        }

        /// <summary>Asks to whom, from the player's own clan.</summary>
        internal void Give(string relicId)
        {
            var clan = Hero.MainHero.Clan;
            if (clan == null) return;
            var who = clan.Heroes.Where(each => each != null && each.IsAlive && !each.IsChild && (each.IsLord || each.IsPlayerCompanion || each == Hero.MainHero)).Distinct()
                .Concat(clan.Companions.Where(each => each != null && each.IsAlive)).Distinct()
                .Select(each => new InquiryElement(each.StringId, LegendTexts.Name(each), new CharacterImageIdentifier(CharacterCode.CreateFrom(each.CharacterObject)))).ToList();
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(Core.Ashen.Relics.NameOf(relicId), Core.Ashen.Relics.Of(relicId)?.Effect ?? "", who, true, 1, 1, "Give", "Cancel", chosen =>
            {
                if (chosen == null || chosen.Count == 0) return;
                var problem = SnsNet.Send(AshenNet.TopicGive, relicId, (string)chosen[0].Identifier);
                Note = problem ?? "It has changed hands.";
                Refresh();
            }, null), false);
        }

        private void Refresh()
        {
            if (NetworkRole.IsCoopClient) AshenClient.Ask();
            Fill();
        }

        private void OnState(string topic, string key)
        {
            if (topic == AshenNet.TopicState) Fill();
        }

        private void Fill()
        {
            var state = AshenClient.Now ?? new AshenState();
            var today = AshenBehavior.Today;
            var text = state.Write() + today;
            if (text == _seen) return;
            _seen = text;

            var realm = AshenRealm.Find(state);
            var ashore = state.Phase == AshenPhase.War && realm != null;
            HasBar = HasLords = ashore;
            CanHasten = !ashore && Settings.On(K.Ashen);
            CanBeacon = ashore && Settings.On(K.AshenBeacons);
            switch (state.Phase)
            {
                case AshenPhase.Quiet:
                    Heading = "All is quiet";
                    Status = !Settings.On(K.Ashen) ? "The Ashen Host is switched off in this campaign (ashen.enabled)."
                        : "The coast is watched, and there is nothing to see. The old maps have a mark far out in the water that nobody can read.";
                    break;
                case AshenPhase.Omens:
                    Heading = "Signs off " + state.SeatName;
                    Status = "Sign " + state.OmensTold + " of " + AshenPlan.Omens + ". " + (state.OmensTold >= AshenPlan.Omens ? "They will land within " : "Another is due within ") + Days(Math.Max(1, state.Next - today)) + ".";
                    break;
                case AshenPhase.War:
                    var fiefs = realm?.Settlements.Count(each => each.IsFortification) ?? 0;
                    Heading = AshenLore.RealmName;
                    Status = "Ashore for " + Days(Math.Max(1, today - state.Since)) + ", holding " + fiefs + (fiefs == 1 ? " place" : " places") + ". It makes no peace. It breaks when a player beats " + (state.Warlord?.Name ?? "its warlord") + " in battle.";
                    break;
                default:
                    Heading = "The Host is broken";
                    var years = Settings.Int(K.AshenReturnYears);
                    Status = (state.BrokenBy.Length > 0 ? AshenLore.WarlordOf(state.Coming).FullName + " fell to " + state.BrokenBy + "." : "Nobody knows what became of its warlord.") +
                             (years > 0 && Settings.On(K.Ashen) ? " But the sea is wide, and fire finds a new hand to carry it." : "");
                    break;
            }

            var share = state.Landed <= 0 ? 0f : Math.Min(1f, state.Men / (float)state.Landed);
            Strength = ashore ? AshenLore.Number(state.Men) + " soldiers in the field of " + AshenLore.Number(state.Landed) + " who came ashore" : "";
            BarFill = share * BarWidth;

            FillLords(state, ashore);
            FillRelics(state);
            News.Clear();
            foreach (var each in Enumerable.Reverse(state.News).Take(6)) News.Add(new WarLineVM(ChronicleDate.Short(each.Key), each.Value, false));

            state.Deeds.TryGetValue(Hero.MainHero.StringId, out var deeds);
            Own = deeds == null || deeds.Battles == 0 ? "" : "Your part: " + deeds.Battles + (deeds.Battles == 1 ? " battle, " : " battles, ") + AshenLore.Number(deeds.Slain) + " of them struck down, " + deeds.Captains + (deeds.Captains == 1 ? " captain." : " captains.");
            var wait = deeds == null ? 0 : deeds.BeaconDay + Settings.Int(K.AshenBeaconAgain) - today;
            var riding = state.Calls.Count(each => each.CallerId == Hero.MainHero.StringId);
            BeaconText = wait > 0 ? riding > 0 ? riding + (riding == 1 ? " lord rides" : " lords ride") + " with you" : "New wood in " + Days(wait) : "Light the beacons";
            if (wait > 0) CanBeacon = false;
            Mark(state, realm);
        }

        private static string Days(int count) => count + (count == 1 ? " day" : " days");

        private void FillLords(AshenState state, bool ashore)
        {
            Lords.Clear();
            if (!ashore) return;
            var eye = SeesAll();
            foreach (var lord in state.Lords.Where(each => each.Rank < 100).OrderBy(each => each.Rank))
            {
                var hero = AshenBehavior.Find(lord.Id);
                var party = hero?.PartyBelongedTo;
                string where;
                if (lord.Fallen || hero == null || !hero.IsAlive) where = "fallen";
                else if (hero.IsPrisoner) where = "in chains";
                else if (lord.IsWarlord && !eye) where = AshenLore.Number(state.WarlordMen) + " soldiers, last seen near " + state.WarlordNear;
                else if (eye && party != null) where = AshenLore.Number(party.MemberRoster.TotalManCount) + " soldiers near " + LegendTexts.Name(LegendTexts.Nearest(party.Position.ToVec2()));
                else where = party == null ? "gathering men" : "somewhere in the smoke";
                Lords.Add(new WarLineVM(lord.Name, where, lord.Fallen));
            }
        }

        private static bool SeesAll()
        {
            var clan = Hero.MainHero.Clan;
            return AshenClient.Bears(Hero.MainHero, Core.Ashen.Relics.Eye) || clan != null && clan.Heroes.Any(each => AshenClient.Bears(each, Core.Ashen.Relics.Eye));
        }

        private void FillRelics(AshenState state)
        {
            Relics.Clear();
            if (!Settings.On(K.AshenRelics)) return;
            var clan = Hero.MainHero.Clan;
            foreach (var sort in Core.Ashen.Relics.All)
            {
                var relic = state.RelicOf(sort.Id);
                var bearer = AshenBehavior.Find(relic?.BearerId);
                var own = bearer != null && clan != null && bearer.Clan == clan;
                var who = relic != null ? own ? bearer == Hero.MainHero ? "You carry it" : relic.BearerName + " carries it" : "With " + relic.BearerName : CarrierIn(state, sort.Id);
                Relics.Add(new WarRelicVM(this, sort, who, own));
            }
        }

        /// <summary>Who of the Host has it, as far as people know.</summary>
        private static string CarrierIn(AshenState state, string relicId)
        {
            if (state.Phase != AshenPhase.War) return "Nobody has seen it";
            if (AshenLore.WarlordOf(state.Coming).RelicId == relicId) return "With " + state.Warlord?.Name;
            var at = Array.IndexOf(Core.Ashen.Relics.OfCaptains(state.Coming, AshenRealm.Captains), relicId);
            var lord = at < 0 ? null : state.Lords.Find(each => each.Rank == at + 1);
            return lord == null ? "Nobody has seen it" : "With " + lord.Name;
        }

        /// <summary>Puts everything on the map: towns, castles, the Host, the player and who rides to them.</summary>
        private void Mark(AshenState state, Kingdom host)
        {
            var marks = SnsWarMapWidget.Marks;
            marks.Clear();
            Labels.Clear();
            foreach (var place in Settlement.All)
            {
                if (!place.IsFortification) continue;
                var spot = WarMapMaker.Spot(place.GatePosition.ToVec2());
                var burns = host != null && place.MapFaction == host;
                marks.Add(new WarMark { X = spot.x, Y = spot.y, Size = burns ? 13f : place.IsTown ? 11f : 6f, IsFire = burns, Color = Color.FromUint((place.MapFaction?.Color ?? 0xFF808080) | 0xFF000000) });
                if (place.IsTown || burns) Labels.Add(new WarLabelVM(LegendTexts.Name(place), spot.x * MapWidth, spot.y * MapHeight, burns, MapWidth));
            }

            if (host != null)
            {
                var eye = SeesAll();
                foreach (var lord in state.Lords.Where(each => !each.Fallen && (each.IsWarlord || eye)))
                {
                    var party = AshenBehavior.Find(lord.Id)?.PartyBelongedTo;
                    if (party == null) continue;
                    var spot = WarMapMaker.Spot(party.Position.ToVec2());
                    marks.Add(new WarMark { X = spot.x, Y = spot.y, Size = lord.IsWarlord ? 17f : 9f, IsFire = true });
                    if (lord.IsWarlord) Labels.Add(new WarLabelVM(lord.Name, spot.x * MapWidth, spot.y * MapHeight + 14f, true, MapWidth));
                }
            }

            foreach (var call in state.Calls.Where(each => each.CallerId == Hero.MainHero.StringId))
            {
                var party = MobileParty.AllLordParties.FirstOrDefault(each => each.StringId == call.PartyId);
                if (party == null) continue;
                var spot = WarMapMaker.Spot(party.Position.ToVec2());
                marks.Add(new WarMark { X = spot.x, Y = spot.y, Size = 8f, Color = new Color(0.55f, 0.85f, 1f) });
            }

            var own = MobileParty.MainParty;
            if (own == null) return;
            var here = WarMapMaker.Spot(own.Position.ToVec2());
            marks.Add(new WarMark { X = here.x, Y = here.y, Size = 12f, Color = new Color(1f, 1f, 1f) });
            Labels.Add(new WarLabelVM("You", here.x * MapWidth, here.y * MapHeight + 12f, false, MapWidth));
        }
    }

    internal sealed class WarLineVM : ViewModel
    {
        internal WarLineVM(string name, string text, bool isOver)
        {
            Name = name;
            Text = text;
            IsOver = isOver;
        }

        [DataSourceProperty]
        public string Name { get; }

        [DataSourceProperty]
        public string Text { get; }

        [DataSourceProperty]
        public bool IsOver { get; }

        [DataSourceProperty]
        public bool IsNotOver => !IsOver;
    }

    internal sealed class WarRelicVM : ViewModel
    {
        private readonly WarTableVM _table;
        private readonly string _id;

        internal WarRelicVM(WarTableVM table, RelicSort sort, string who, bool own)
        {
            _table = table;
            _id = sort.Id;
            Name = sort.Name;
            Effect = sort.Effect;
            Who = who;
            IsOwn = own;
        }

        public void ExecuteGive() => _table.Give(_id);

        [DataSourceProperty]
        public string Name { get; }

        [DataSourceProperty]
        public string Effect { get; }

        [DataSourceProperty]
        public string Who { get; }

        [DataSourceProperty]
        public bool IsOwn { get; }

        [DataSourceProperty]
        public string GiveText => "Give";
    }

    internal sealed class WarLabelVM : ViewModel
    {
        private const float Width = 180f;

        internal WarLabelVM(string text, float x, float y, bool isFire, float mapWidth)
        {
            Text = text;
            Left = Math.Max(0f, Math.Min(mapWidth - Width, x - Width / 2));
            Top = y + 6f;
            IsFire = isFire;
        }

        [DataSourceProperty]
        public string Text { get; }

        [DataSourceProperty]
        public float Left { get; }

        [DataSourceProperty]
        public float Top { get; }

        [DataSourceProperty]
        public bool IsFire { get; }

        [DataSourceProperty]
        public bool IsPlain => !IsFire;
    }
}
