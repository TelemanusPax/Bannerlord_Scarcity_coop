using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Characters;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.ImageIdentifiers;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Promotion
{
    /// <summary>Data source of SnsPromotion.xml: the soldiers of the last battle who may become companions.</summary>
    internal sealed class PromotionVM : ViewModel
    {
        internal const string MovieName = "SnsPromotion";

        private readonly int _freeAtStart = Promotions.FreePlaces(Clan.PlayerClan);
        private int _left;
        private int _promoted;
        private string _placesText;
        private MBBindingList<PromotionRowVM> _rows;

        internal PromotionVM(IEnumerable<Veteran> soldiers)
        {
            _left = Math.Max(1, Settings.Int(K.CharactersPromotionPerBattle));
            Rows = new MBBindingList<PromotionRowVM>();
            foreach (var soldier in soldiers)
            {
                var troop = Promotions.TroopOf(soldier.TroopId);
                if (troop != null) Rows.Add(new PromotionRowVM(this, soldier, troop));
            }

            Refresh();
        }

        internal static PromotionVM Shown => OverlayHost.Current as PromotionVM;

        internal void Refresh()
        {
            var clan = Clan.PlayerClan;
            // The host's answer takes a moment in co-op, so places already asked for count as taken.
            var free = _freeAtStart - _promoted;
            PlacesText = free <= 0
                ? new TextObject("{=sns_promo_full}Your clan has {COUNT} of {LIMIT} companions: there is no place for another.")
                    .SetTextVariable("COUNT", clan.Companions.Count).SetTextVariable("LIMIT", clan.CompanionLimit).ToString()
                : _left <= 0
                    ? new TextObject("{=sns_promo_enough}That is all for this battle.").ToString()
                    : new TextObject("{=sns_promo_places}You may promote {LEFT} of them. Companions: {COUNT} of {LIMIT}.")
                        .SetTextVariable("LEFT", Math.Min(_left, free)).SetTextVariable("COUNT", clan.Companions.Count).SetTextVariable("LIMIT", clan.CompanionLimit).ToString();
            foreach (var row in Rows) row.CanPromote = !row.IsPromoted && _left > 0 && free > 0;
        }

        internal void Promote(PromotionRowVM row)
        {
            if (row.IsPromoted || !row.CanPromote) return;
            var problem = SnsNet.Send(PromotionFeature.Topic, row.Soldier.TroopId, VeteranRules.Write(row.Soldier.Kills, row.Soldier.Wounded));
            if (problem != null)
            {
                InformationManager.DisplayMessage(new InformationMessage(problem, Colors.Red));
                return;
            }

            _left--;
            _promoted++;
            row.IsPromoted = true;
            Refresh();
            InformationManager.DisplayMessage(new InformationMessage(new TextObject("{=sns_promo_done}{TROOP} joins your companions.")
                .SetTextVariable("TROOP", row.NameText).ToString(), Colors.Green));
            if (Rows.All(each => !each.CanPromote)) OverlayHost.Close();
        }

        public void ExecuteClose() => OverlayHost.Close();

        [DataSourceProperty]
        public string TitleText => new TextObject("{=sns_promo_title}Exceptional soldiers").ToString();

        [DataSourceProperty]
        public string IntroText => new TextObject("{=sns_promo_intro}They stood out in the battle. Make one a companion, or leave them in the ranks.").ToString();

        [DataSourceProperty]
        public string CloseText => new TextObject("{=sns_promo_close}Leave them in the ranks").ToString();

        [DataSourceProperty]
        public string PlacesText
        {
            get => _placesText;
            set
            {
                if (value == _placesText) return;
                _placesText = value;
                OnPropertyChangedWithValue(value, nameof(PlacesText));
            }
        }

        [DataSourceProperty]
        public MBBindingList<PromotionRowVM> Rows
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

    internal sealed class PromotionRowVM : ViewModel
    {
        private readonly PromotionVM _owner;
        private bool _canPromote;
        private bool _isPromoted;

        internal PromotionRowVM(PromotionVM owner, Veteran soldier, CharacterObject troop)
        {
            _owner = owner;
            Soldier = soldier;
            NameText = troop.Name?.ToString() ?? troop.StringId;
            DetailText = (soldier.Wounded
                    ? new TextObject("{=sns_promo_detail_wounded}Tier {TIER}, {CULTURE}, wounded")
                    : new TextObject("{=sns_promo_detail}Tier {TIER}, {CULTURE}"))
                .SetTextVariable("TIER", soldier.Tier).SetTextVariable("CULTURE", troop.Culture?.Name ?? TextObject.GetEmpty()).ToString();
            KillsText = new TextObject("{=sns_promo_kills}{KILLS} kills").SetTextVariable("KILLS", soldier.Kills).ToString();
            Image = new CharacterImageIdentifierVM(CampaignUIHelper.GetCharacterCode(troop));
        }

        internal Veteran Soldier { get; }

        public void ExecutePromote() => _owner.Promote(this);

        [DataSourceProperty]
        public string NameText { get; }

        [DataSourceProperty]
        public string DetailText { get; }

        [DataSourceProperty]
        public string KillsText { get; }

        [DataSourceProperty]
        public CharacterImageIdentifierVM Image { get; }

        [DataSourceProperty]
        public string PromoteText => (_isPromoted ? new TextObject("{=sns_promo_promoted}Promoted") : new TextObject("{=sns_promo_promote}Promote")).ToString();

        [DataSourceProperty]
        public bool CanPromote
        {
            get => _canPromote;
            set
            {
                if (value == _canPromote) return;
                _canPromote = value;
                OnPropertyChangedWithValue(value, nameof(CanPromote));
            }
        }

        internal bool IsPromoted
        {
            get => _isPromoted;
            set
            {
                _isPromoted = value;
                OnPropertyChanged(nameof(PromoteText));
            }
        }
    }
}
