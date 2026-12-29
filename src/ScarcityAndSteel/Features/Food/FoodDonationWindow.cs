using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Food;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Food
{
    /// <summary>The "Donate food" window (movie SnsDonateFood): one slider for each kind of food the party carries.</summary>
    internal static class FoodDonationWindow
    {
        internal const string MovieName = "SnsDonateFood";

        internal static FoodDonationVM Shown => OverlayHost.Current as FoodDonationVM;

        internal static bool Open(Town town)
        {
            if (town?.Settlement == null || MobileParty.MainParty == null) return false;
            return OverlayHost.Open(MovieName, new FoodDonationVM(town));
        }

        internal static void Tick()
        {
            try
            {
                Shown?.Tick();
            }
            catch (Exception ex)
            {
                Log.Error(FoodDonationFeature.FeatureId, ex, "window tick");
                OverlayHost.Close();
            }
        }
    }

    internal sealed class FoodDonationVM : ViewModel
    {
        private readonly Town _town;
        private readonly FoodRules _rules;
        private readonly int _room;
        private string _titleText;
        private string _storesText;
        private string _afterText;
        private string _giveText;
        private bool _canGive;
        private MBBindingList<FoodDonationRowVM> _rows;

        internal FoodDonationVM(Town town)
        {
            _town = town;
            _rules = FoodConfig.Read();
            _room = FoodDonation.Room(town.FoodStocks, town.FoodStocksUpperLimit(), _rules);
            Rows = new MBBindingList<FoodDonationRowVM>();
            foreach (var gift in FoodDonations.Carried(MobileParty.MainParty))
            {
                var item = Game.Current.ObjectManager.GetObject<ItemObject>(gift.ItemId);
                if (item != null) Rows.Add(new FoodDonationRowVM(this, gift.ItemId, item.Name?.ToString() ?? gift.ItemId, gift.Count));
            }

            TitleText = new TextObject("{=sns_food_donate_title}Donate food to {SETTLEMENT}").SetTextVariable("SETTLEMENT", town.Name).ToString();
            StoresText = new TextObject("{=sns_food_donate_stores}Stores: {STOCKS} of {LIMIT}, {CHANGE} a day. There is room for {ROOM} more.")
                .SetTextVariable("STOCKS", Fmt.Num(town.FoodStocks))
                .SetTextVariable("LIMIT", town.FoodStocksUpperLimit())
                .SetTextVariable("CHANGE", Fmt.Signed(town.FoodChange))
                .SetTextVariable("ROOM", _room).ToString();
            Refresh();
        }

        internal int Total => Rows.Sum(row => row.Amount);

        /// <summary>How much of a row still fits, with what the other rows give.</summary>
        internal int RoomFor(FoodDonationRowVM row) => Math.Max(0, _room - Rows.Where(each => each != row).Sum(each => each.Amount));

        internal void Tick()
        {
            foreach (var row in Rows) row.Tick();
        }

        internal void Refresh()
        {
            var total = Total;
            CanGive = total > 0;
            var after = Math.Min(_town.FoodStocksUpperLimit(), Math.Max(0, _town.FoodStocks) + total * _rules.FoodPerItem);
            var change = (double)_town.FoodChange;
            AfterText = total <= 0
                ? new TextObject("{=sns_food_donate_pick}Choose how much to give; what doesn't fit stays with your party.").ToString()
                : change < 0
                    ? new TextObject("{=sns_food_donate_after}After {TOTAL} given: {STOCKS} in the stores, enough for {DAYS} days.")
                        .SetTextVariable("TOTAL", total).SetTextVariable("STOCKS", Fmt.Num(after))
                        .SetTextVariable("DAYS", Fmt.Num(Math.Floor(FoodMath.DaysLeft(after, change)))).ToString()
                    : new TextObject("{=sns_food_donate_after_growing}After {TOTAL} given: {STOCKS} in the stores, and growing.")
                        .SetTextVariable("TOTAL", total).SetTextVariable("STOCKS", Fmt.Num(after)).ToString();
            GiveText = new TextObject("{=sns_food_donate_give}Give {TOTAL}").SetTextVariable("TOTAL", total).ToString();
        }

        /// <summary>Fill the stores: every kind gives, the biggest heaps first.</summary>
        public void ExecuteFill()
        {
            var give = FoodDonation.Fill(Rows.Select(row => row.Carried).ToList(), _room);
            for (var i = 0; i < give.Length; i++) Rows[i].Set(0);
            for (var i = 0; i < give.Length; i++) Rows[i].Set(give[i]);
        }

        public void ExecuteClear()
        {
            foreach (var row in Rows) row.Set(0);
        }

        public void ExecuteClose() => OverlayHost.Close();

        public void ExecuteGive()
        {
            var total = Total;
            if (total <= 0) return;
            try
            {
                foreach (var body in FoodDonation.Write(Rows.Select(row => new FoodGift(row.ItemId, row.Amount))))
                {
                    var problem = SnsNet.Send(FoodGame.TopicDonate, _town.Settlement.StringId, body);
                    if (problem == null) continue;
                    InformationManager.DisplayMessage(new InformationMessage(problem, Colors.Red));
                    OverlayHost.Close();
                    return;
                }

                InformationManager.DisplayMessage(new InformationMessage(
                    new TextObject("{=sns_food_donate_done}You gave {TOTAL} food to the stores of {SETTLEMENT}.")
                        .SetTextVariable("TOTAL", total).SetTextVariable("SETTLEMENT", _town.Name).ToString(), Colors.Green));
            }
            catch (Exception ex)
            {
                Log.Error(FoodDonationFeature.FeatureId, ex, "giving food");
            }

            OverlayHost.Close();
            Campaign.Current?.CurrentMenuContext?.Refresh();
        }

        [DataSourceProperty]
        public string TitleText
        {
            get => _titleText;
            set
            {
                if (value == _titleText) return;
                _titleText = value;
                OnPropertyChangedWithValue(value, nameof(TitleText));
            }
        }

        [DataSourceProperty]
        public string StoresText
        {
            get => _storesText;
            set
            {
                if (value == _storesText) return;
                _storesText = value;
                OnPropertyChangedWithValue(value, nameof(StoresText));
            }
        }

        [DataSourceProperty]
        public string AfterText
        {
            get => _afterText;
            set
            {
                if (value == _afterText) return;
                _afterText = value;
                OnPropertyChangedWithValue(value, nameof(AfterText));
            }
        }

        [DataSourceProperty]
        public string GiveText
        {
            get => _giveText;
            set
            {
                if (value == _giveText) return;
                _giveText = value;
                OnPropertyChangedWithValue(value, nameof(GiveText));
            }
        }

        [DataSourceProperty]
        public bool CanGive
        {
            get => _canGive;
            set
            {
                if (value == _canGive) return;
                _canGive = value;
                OnPropertyChangedWithValue(value, nameof(CanGive));
            }
        }

        [DataSourceProperty]
        public string FillText => new TextObject("{=sns_food_donate_fill}Fill the stores").ToString();

        [DataSourceProperty]
        public string ClearText => new TextObject("{=sns_food_donate_clear}None").ToString();

        [DataSourceProperty]
        public string CloseText => new TextObject("{=sns_food_donate_close}Close").ToString();

        [DataSourceProperty]
        public MBBindingList<FoodDonationRowVM> Rows
        {
            get => _rows;
            set
            {
                if (value == _rows) return;
                _rows = value;
                OnPropertyChangedWithValue(value, nameof(Rows));
            }
        }
    }

    internal sealed class FoodDonationRowVM : ViewModel
    {
        private readonly FoodDonationVM _owner;
        private int _amount;
        private bool _announce;

        internal FoodDonationRowVM(FoodDonationVM owner, string itemId, string name, int carried)
        {
            _owner = owner;
            ItemId = itemId;
            Carried = carried;
            NameText = name;
        }

        internal string ItemId { get; }

        [DataSourceProperty]
        public int Carried { get; }

        [DataSourceProperty]
        public string NameText { get; }

        [DataSourceProperty]
        public string AmountText => _amount + " / " + Carried;

        /// <summary>What this kind gives. Set by the slider; cut to what fits in the stores.</summary>
        [DataSourceProperty]
        public int Amount
        {
            get => _amount;
            set
            {
                var allowed = Math.Max(0, Math.Min(Math.Min(value, Carried), _owner.RoomFor(this)));
                // The slider that just moved ignores an answer while it sets this; tell it again on the next frame.
                if (allowed != value) _announce = true;
                if (allowed == _amount) return;
                _amount = allowed;
                OnPropertyChangedWithValue(_amount, nameof(Amount));
                OnPropertyChangedWithValue(AmountText, nameof(AmountText));
                _owner.Refresh();
            }
        }

        internal void Set(int amount)
        {
            Amount = amount;
            _announce = true;
        }

        internal void Tick()
        {
            if (!_announce) return;
            _announce = false;
            OnPropertyChangedWithValue(_amount, nameof(Amount));
        }

        public void ExecuteLess() => Set(_amount - 1);

        public void ExecuteMore() => Set(_amount + 1);
    }
}
