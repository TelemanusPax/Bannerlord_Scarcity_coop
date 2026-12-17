using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Core.ImageIdentifiers;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Recruitment
{
    /// <summary>
    /// Middle-earth (DECISIONS ME18): the pop-ups behind the "Lords, clans, realms" row of the Clan screen's Fiefs page.
    /// Allow… asks what kind (a realm, a clan or a lord), then lists them with the game's search; Deny… lists whom the
    /// clan allows now. Each choice goes to the authority as a "recruit.allow" request (<see cref="FiefRecruiting"/>).
    /// </summary>
    internal static class RecruitAllowUi
    {
        /// <summary>The realm's, clan's or lord's name, or null when the game has none of that id.</summary>
        internal static string NameOf(AllowKind kind, string id)
        {
            if (id == null) return null;
            switch (kind)
            {
                case AllowKind.Realm:
                    return Kingdom.All.FirstOrDefault(k => k?.StringId == id)?.Name?.ToString();
                case AllowKind.Clan:
                    return Clan.All.FirstOrDefault(c => c?.StringId == id)?.Name?.ToString();
                default:
                    return (Hero.AllAliveHeroes.FirstOrDefault(h => h?.StringId == id)
                            ?? Hero.DeadOrDisabledHeroes.FirstOrDefault(h => h?.StringId == id))?.Name?.ToString();
            }
        }

        private static string KindText(AllowKind kind) => kind == AllowKind.Realm ? "Realm" : kind == AllowKind.Clan ? "Clan" : "Lord";

        internal static void ShowAllow(Clan clan)
        {
            if (clan == null) return;
            var kinds = new List<InquiryElement>
            {
                new InquiryElement(AllowKind.Realm, "A realm: all its clans, mercenaries too", new EmptyImageIdentifier()),
                new InquiryElement(AllowKind.Clan, "A clan: all its lords and caravans", new EmptyImageIdentifier()),
                new InquiryElement(AllowKind.Lord, "A lord", new EmptyImageIdentifier())
            };
            MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                "Allow to recruit in your fiefs", "Whom do you allow in all your fiefs, open or denied (never while at war with you)?",
                kinds, true, 1, 1, "Choose", "Cancel", chosen =>
                {
                    if (chosen != null && chosen.Count > 0 && chosen[0]?.Identifier is AllowKind kind) ShowCandidates(clan, kind);
                }, null));
        }

        private static void ShowCandidates(Clan clan, AllowKind kind)
        {
            try
            {
                var elements = Candidates(clan, kind);
                if (elements.Count == 0)
                {
                    InformationManager.DisplayMessage(new InformationMessage("Scarcity & Steel: there is nobody more of that kind to allow."));
                    return;
                }

                MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                    "Allow " + (kind == AllowKind.Realm ? "realms" : kind == AllowKind.Clan ? "clans" : "lords"),
                    "They may recruit in all your fiefs.", elements, true, 1, elements.Count, "Allow", "Cancel", chosen =>
                    {
                        if (chosen == null) return;
                        foreach (var element in chosen)
                            if (element?.Identifier is string id) FiefRecruiting.ChooseAllowed(clan, kind, id, true);
                        FiefRecruitingPanel.Refresh();
                    }, null, string.Empty, true));
            }
            catch (Exception ex)
            {
                Log.Error(FiefRecruitingFeature.FeatureId, ex, "allow list");
            }
        }

        private static List<InquiryElement> Candidates(Clan clan, AllowKind kind)
        {
            var allowed = FiefRecruiting.Allowed;
            var list = new List<KeyValuePair<string, InquiryElement>>();
            switch (kind)
            {
                case AllowKind.Realm:
                    foreach (var kingdom in Kingdom.All)
                    {
                        if (kingdom == null || kingdom.IsEliminated || allowed.Contains(clan.StringId, kind, kingdom.StringId)) continue;
                        var name = kingdom.Name?.ToString() ?? kingdom.StringId;
                        list.Add(Pair(name, kingdom.StringId, name, kingdom.Clans.Count + " clans; ruler " + (kingdom.Leader?.Name?.ToString() ?? "none")));
                    }

                    break;
                case AllowKind.Clan:
                    foreach (var other in Clan.NonBanditFactions)
                    {
                        if (other == null || other == clan || other.IsEliminated || other.Leader == null
                            || allowed.Contains(clan.StringId, kind, other.StringId)) continue;
                        var name = other.Name?.ToString() ?? other.StringId;
                        var realm = other.Kingdom?.Name?.ToString();
                        list.Add(Pair(name, other.StringId, name + (realm != null ? " (" + realm + ")" : string.Empty),
                            (other.IsUnderMercenaryService ? "Mercenaries of " : "Of ") + (realm ?? "no realm") + "; leader " + other.Leader.Name));
                    }

                    break;
                default:
                    foreach (var hero in Hero.AllAliveHeroes)
                    {
                        if (hero == null || !hero.IsLord || hero.IsChild || hero.Clan == null || hero.Clan == clan || hero.Clan.IsBanditFaction
                            || allowed.Contains(clan.StringId, kind, hero.StringId)) continue;
                        var name = hero.Name?.ToString() ?? hero.StringId;
                        list.Add(Pair(name, hero.StringId, name + " (" + hero.Clan.Name + ")",
                            "Of " + hero.Clan.Name + (hero.Clan.Kingdom != null ? ", " + hero.Clan.Kingdom.Name : string.Empty)));
                    }

                    break;
            }

            return list.OrderBy(p => p.Key, StringComparer.CurrentCultureIgnoreCase).Select(p => p.Value).ToList();
        }

        private static KeyValuePair<string, InquiryElement> Pair(string sortName, string id, string title, string hint)
            => new KeyValuePair<string, InquiryElement>(sortName, new InquiryElement(id, title, new EmptyImageIdentifier(), true, hint));

        internal static void ShowDeny(Clan clan)
        {
            if (clan == null) return;
            try
            {
                var entries = FiefRecruiting.Allowed.Entries(clan.StringId);
                if (entries.Count == 0)
                {
                    InformationManager.DisplayMessage(new InformationMessage("Scarcity & Steel: you allow nobody by name."));
                    return;
                }

                var elements = entries.Select(e => new InquiryElement(RecruitAllowTable.Key(e.Key, e.Value),
                    KindText(e.Key) + ": " + (NameOf(e.Key, e.Value) ?? e.Value), new EmptyImageIdentifier())).ToList();
                MBInformationManager.ShowMultiSelectionInquiry(new MultiSelectionInquiryData(
                    "No longer allow", "They recruit in your fiefs again only where the fief is open to them.", elements, true, 1,
                    elements.Count, "Deny", "Cancel", chosen =>
                    {
                        if (chosen == null) return;
                        foreach (var element in chosen)
                            if (element?.Identifier is string key && RecruitAllowTable.TryParseKey(key, out var kind, out var id))
                                FiefRecruiting.ChooseAllowed(clan, kind, id, false);
                        FiefRecruitingPanel.Refresh();
                    }, null, string.Empty, elements.Count > 8));
            }
            catch (Exception ex)
            {
                Log.Error(FiefRecruitingFeature.FeatureId, ex, "deny list");
            }
        }
    }

    /// <summary>
    /// Middle-earth's row "Lords, clans, realms" (SnsFiefRecruitingRow.xml, the same properties as
    /// <see cref="FiefRecruitingRowVM"/>): how many the clan allows by name, Allow… and Deny….
    /// </summary>
    internal sealed class RecruitAllowRowVM : ViewModel
    {
        private Clan _clan;
        private string _nameText = "Lords, clans, realms";
        private string _stateText = string.Empty;
        private string _allowText = "Allow...";
        private string _denyText = "Deny...";
        private bool _canChange;

        internal void Update(Clan clan, bool canChange)
        {
            _clan = clan;
            var count = clan == null ? 0 : FiefRecruiting.Allowed.Entries(clan.StringId).Count;
            StateText = count == 0 ? "nobody" : count + " allowed";
            CanChange = canChange;
        }

        public void ExecuteAllow()
        {
            try
            {
                RecruitAllowUi.ShowAllow(_clan);
            }
            catch (Exception ex)
            {
                Log.Error(FiefRecruitingFeature.FeatureId, ex, "allow");
            }
        }

        public void ExecuteDeny()
        {
            try
            {
                RecruitAllowUi.ShowDeny(_clan);
            }
            catch (Exception ex)
            {
                Log.Error(FiefRecruitingFeature.FeatureId, ex, "deny");
            }
        }

        [DataSourceProperty]
        public string NameText
        {
            get => _nameText;
            set
            {
                if (value == _nameText) return;
                _nameText = value;
                OnPropertyChangedWithValue(value, nameof(NameText));
            }
        }

        [DataSourceProperty]
        public string StateText
        {
            get => _stateText;
            set
            {
                if (value == _stateText) return;
                _stateText = value;
                OnPropertyChangedWithValue(value, nameof(StateText));
            }
        }

        [DataSourceProperty]
        public string AllowText
        {
            get => _allowText;
            set
            {
                if (value == _allowText) return;
                _allowText = value;
                OnPropertyChangedWithValue(value, nameof(AllowText));
            }
        }

        [DataSourceProperty]
        public string DenyText
        {
            get => _denyText;
            set
            {
                if (value == _denyText) return;
                _denyText = value;
                OnPropertyChangedWithValue(value, nameof(DenyText));
            }
        }

        /// <summary>Neither button is lit: the row is a list, not a choice.</summary>
        [DataSourceProperty]
        public bool IsAllowed => false;

        [DataSourceProperty]
        public bool IsDenied => false;

        [DataSourceProperty]
        public bool CanChange
        {
            get => _canChange;
            set
            {
                if (value == _canChange) return;
                _canChange = value;
                OnPropertyChangedWithValue(value, nameof(CanChange));
            }
        }
    }
}
