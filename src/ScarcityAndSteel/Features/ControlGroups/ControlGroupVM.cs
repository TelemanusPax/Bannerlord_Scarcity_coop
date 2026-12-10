using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ScarcityAndSteel.Core.ControlGroups;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.ControlGroups
{
    /// <summary>
    /// The control-group preset editor: one row per troop (type and tier) of the player's party, plus troops that
    /// already have a preset and, on request, every troop the party's troops can upgrade into. Changes are saved at once.
    /// Purely local: it edits this machine's preset file and nothing in the campaign.
    /// </summary>
    internal sealed class ControlGroupVM : ViewModel
    {
        internal static readonly string[] GroupNames =
        {
            "Infantry", "Ranged", "Cavalry", "Horse archers", "Skirmishers", "Heavy infantry", "Light cavalry", "Heavy cavalry"
        };

        private readonly ControlGroupPreset _preset;
        private bool _showUpgrades;
        private string _titleText;
        private string _infoText;
        private string _noteText;
        private string _statusText;
        private string _upgradesButtonText;
        private bool _hasNote;
        private MBBindingList<ControlGroupRowVM> _rows;

        public ControlGroupVM()
        {
            _preset = PresetStore.Current ?? new ControlGroupPreset();
            TitleText = "Control-group presets";
            InfoText = "Choose a control group (1-8) for each troop type and tier; troops without a preset go to their usual group. " +
                       "Presets apply to your own party's troops in battles you command, from the next one on and with any number of troops.";
            if (!Settings.On(K.ControlGroups)) NoteText = "Control-group presets are switched off in the settings (Control groups).";
            else if (NetworkRole.CoopActive) NoteText = "Co-op: these presets are yours alone and are applied by your own game to your own troops.";
            else NoteText = string.Empty;
            HasNote = !string.IsNullOrEmpty(NoteText);
            StatusText = string.Empty;
            Rows = new MBBindingList<ControlGroupRowVM>();
            Rebuild();
        }

        public static string GroupLabel(int group) =>
            group >= 1 && group <= GroupNames.Length ? group.ToString(CultureInfo.InvariantCulture) + " " + GroupNames[group - 1] : "-";

        private void Rebuild()
        {
            Rows.Clear();
            var counts = new Dictionary<CharacterObject, int>();
            var troops = new List<CharacterObject>();
            try
            {
                var roster = MobileParty.MainParty?.MemberRoster;
                if (roster != null)
                {
                    foreach (var element in roster.GetTroopRoster())
                    {
                        var troop = element.Character;
                        if (troop == null || troop.IsHero) continue;
                        if (!counts.ContainsKey(troop))
                        {
                            counts[troop] = 0;
                            troops.Add(troop);
                        }

                        counts[troop] += element.Number;
                    }
                }

                foreach (var entry in _preset.Entries)
                {
                    var troop = CharacterObject.Find(entry.Key);
                    if (troop != null && !troop.IsHero && !troops.Contains(troop)) troops.Add(troop);
                }

                if (_showUpgrades)
                {
                    var queue = new Queue<CharacterObject>(troops);
                    while (queue.Count > 0)
                    {
                        var upgrades = queue.Dequeue().UpgradeTargets;
                        if (upgrades == null) continue;
                        foreach (var next in upgrades)
                        {
                            if (next == null || next.IsHero || troops.Contains(next)) continue;
                            troops.Add(next);
                            queue.Enqueue(next);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("control-groups", ex, "listing troops");
            }

            var ordered = troops
                .OrderBy(t => counts.ContainsKey(t) ? 0 : 1)
                .ThenBy(t => (int)t.DefaultFormationClass)
                .ThenBy(t => t.Tier)
                .ThenBy(t => t.Name?.ToString() ?? t.StringId, StringComparer.CurrentCulture);
            foreach (var troop in ordered)
            {
                counts.TryGetValue(troop, out var count);
                Rows.Add(new ControlGroupRowVM(troop, count, counts.ContainsKey(troop), this));
            }

            UpgradesButtonText = _showUpgrades ? "Hide upgrade lines" : "Show upgrade lines";
        }

        internal int GroupOf(CharacterObject troop) => _preset.TryGetGroup(troop.StringId, out var group) ? group : 0;

        internal void SetGroup(CharacterObject troop, int group)
        {
            _preset.Set(troop.StringId, group);
            Persist();
        }

        private void Persist()
        {
            StatusText = PresetStore.Save(out var error)
                ? "Saved (" + _preset.Count + " preset" + (_preset.Count == 1 ? string.Empty : "s") + ")."
                : "Not saved: " + error;
        }

        public void ExecuteToggleUpgrades()
        {
            _showUpgrades = !_showUpgrades;
            Rebuild();
        }

        public void ExecuteClearAll()
        {
            _preset.ClearAll();
            Persist();
            foreach (var row in Rows) row.Refresh();
        }

        public void ExecuteClose() => OverlayHost.Close();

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
        public string InfoText
        {
            get => _infoText;
            set
            {
                if (value == _infoText) return;
                _infoText = value;
                OnPropertyChangedWithValue(value, nameof(InfoText));
            }
        }

        [DataSourceProperty]
        public string NoteText
        {
            get => _noteText;
            set
            {
                if (value == _noteText) return;
                _noteText = value;
                OnPropertyChangedWithValue(value, nameof(NoteText));
            }
        }

        [DataSourceProperty]
        public bool HasNote
        {
            get => _hasNote;
            set
            {
                if (value == _hasNote) return;
                _hasNote = value;
                OnPropertyChangedWithValue(value, nameof(HasNote));
            }
        }

        [DataSourceProperty]
        public string StatusText
        {
            get => _statusText;
            set
            {
                if (value == _statusText) return;
                _statusText = value;
                OnPropertyChangedWithValue(value, nameof(StatusText));
            }
        }

        [DataSourceProperty]
        public string UpgradesButtonText
        {
            get => _upgradesButtonText;
            set
            {
                if (value == _upgradesButtonText) return;
                _upgradesButtonText = value;
                OnPropertyChangedWithValue(value, nameof(UpgradesButtonText));
            }
        }

        [DataSourceProperty]
        public MBBindingList<ControlGroupRowVM> Rows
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

    /// <summary>One troop (type and tier) in the control-group preset editor.</summary>
    internal sealed class ControlGroupRowVM : ViewModel
    {
        private readonly CharacterObject _troop;
        private readonly ControlGroupVM _owner;
        private string _nameText;
        private string _detailText;
        private string _groupText;
        private bool _hasPreset;

        public ControlGroupRowVM(CharacterObject troop, int count, bool inParty, ControlGroupVM owner)
        {
            _troop = troop;
            _owner = owner;
            NameText = troop.Name?.ToString() ?? troop.StringId;
            var defaultIndex = (int)troop.DefaultFormationClass;
            var usual = defaultIndex >= 0 && defaultIndex < ControlGroupPreset.GroupCount
                ? "usual group " + ControlGroupVM.GroupLabel(defaultIndex + 1)
                : "usual group by class";
            DetailText = "Tier " + troop.Tier.ToString(CultureInfo.InvariantCulture) + " - " +
                         (inParty ? count.ToString(CultureInfo.InvariantCulture) + " in party" : "not in party") + " - " + usual;
            Refresh();
        }

        public void Refresh()
        {
            var group = _owner.GroupOf(_troop);
            HasPreset = group > 0;
            GroupText = group > 0 ? "Group " + ControlGroupVM.GroupLabel(group) : "Usual group";
        }

        public void ExecuteNextGroup() => Cycle(+1);

        public void ExecutePreviousGroup() => Cycle(-1);

        public void ExecuteClearGroup()
        {
            _owner.SetGroup(_troop, 0);
            Refresh();
        }

        private void Cycle(int direction)
        {
            _owner.SetGroup(_troop, ControlGroupPreset.NextGroup(_owner.GroupOf(_troop), direction));
            Refresh();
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
        public string DetailText
        {
            get => _detailText;
            set
            {
                if (value == _detailText) return;
                _detailText = value;
                OnPropertyChangedWithValue(value, nameof(DetailText));
            }
        }

        [DataSourceProperty]
        public string GroupText
        {
            get => _groupText;
            set
            {
                if (value == _groupText) return;
                _groupText = value;
                OnPropertyChangedWithValue(value, nameof(GroupText));
            }
        }

        [DataSourceProperty]
        public bool HasPreset
        {
            get => _hasPreset;
            set
            {
                if (value == _hasPreset) return;
                _hasPreset = value;
                OnPropertyChangedWithValue(value, nameof(HasPreset));
            }
        }
    }
}
