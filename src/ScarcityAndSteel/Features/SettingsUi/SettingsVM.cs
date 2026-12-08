using System;
using System.Linq;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.SettingsUi
{
    /// <summary>
    /// The settings screen over <see cref="SettingsCatalog"/>. Edits working copies; Save applies them:
    ///  * main menu: this machine's local defaults (SettingsService.SaveLocalDefaults),
    ///  * in a campaign: the campaign's settings (SettingsService.TrySetCampaign), stored with the next save;
    ///    read-only where SettingsService.CanEditCampaign says no (Coop clients), with its reason shown.
    /// The Interface area (hotkeys, menu entry) is personal: it is always read from and saved to this machine's local
    /// defaults, so it stays editable for Coop clients and never changes the campaign.
    /// </summary>
    internal sealed class SettingsVM : ViewModel
    {
        private readonly bool _campaignMode;
        private readonly bool _readOnly;
        private readonly Action _openSkillPool;
        private readonly Action _openControlGroups;
        private SettingsValues _working;
        private SettingsValues _original;
        private SettingsValues _personal;
        private SettingsValues _personalOriginal;
        private string _selectedArea;
        private bool _closeArmed;

        private string _titleText;
        private string _modeText;
        private string _noteText;
        private string _statusText;
        private string _areaTitleText;
        private bool _hasNote;
        private bool _isReadOnly;
        private bool _canSave;
        private bool _showCampaignTools;
        private MBBindingList<SettingsAreaVM> _areas;
        private MBBindingList<SettingRowVM> _rows;

        public SettingsVM(Action openSkillPool, Action openControlGroups)
        {
            _openSkillPool = openSkillPool;
            _openControlGroups = openControlGroups;
            _campaignMode = SettingsService.InCampaign;
            _personal = SettingsService.LocalDefaults;
            _personalOriginal = _personal;
            string note;
            if (_campaignMode)
            {
                _readOnly = !SettingsService.CanEditCampaign(out var reason);
                _original = Settings.Current;
                ModeText = "This campaign's settings (from " + SettingsService.Source + "). They are stored in the save.";
                if (_readOnly)
                {
                    note = reason + " Interface settings are personal and can still be changed here.";
                }
                else
                {
                    note = "Save applies the changes at once. \"Save as defaults\" also keeps them for new campaigns.";
                    if (NetworkRole.IsCoopServer) note += " Co-op players keep the settings they joined with until they reconnect.";
                }
            }
            else
            {
                _readOnly = false;
                _original = SettingsService.LocalDefaults;
                ModeText = "This machine's defaults for new campaigns (" + SettingsService.LocalFilePath + ").";
                note = "Campaigns keep their own copy: change a running campaign from its Esc menu.";
            }

            _working = _original;
            TitleText = "Scarcity & Steel settings";
            NoteText = note;
            HasNote = !string.IsNullOrEmpty(note);
            IsReadOnly = _readOnly;
            ShowCampaignTools = _campaignMode && NetworkRole.HasLocalPlayer;
            StatusText = string.Empty;
            Areas = new MBBindingList<SettingsAreaVM>();
            Rows = new MBBindingList<SettingRowVM>();
            foreach (var area in SettingsCatalog.Areas) Areas.Add(new SettingsAreaVM(area, SelectArea));
            SelectArea(SettingsCatalog.Areas.FirstOrDefault());
            UpdateState();
        }

        /// <summary>Settings that belong to this machine rather than the campaign (see class summary).</summary>
        public static bool IsPersonal(SettingDef def) => def.Area == SettingsCatalog.AreaNames.Interface;

        private bool UsesPersonalCopy(SettingDef def) => _campaignMode && IsPersonal(def);

        private SettingsValues ValuesFor(SettingDef def) => UsesPersonalCopy(def) ? _personal : _working;

        private void SelectArea(string area)
        {
            if (area == null) return;
            _selectedArea = area;
            foreach (var item in Areas) item.IsSelected = item.Area == area;
            Rows.Clear();
            foreach (var def in SettingsCatalog.All)
            {
                if (def.Area != area) continue;
                Rows.Add(UsesPersonalCopy(def)
                    ? new SettingRowVM(def, () => _personal, SetPersonal, false)
                    : new SettingRowVM(def, () => _working, SetValue, _readOnly));
            }

            AreaTitleText = area;
        }

        private void SetValue(string key, double value)
        {
            if (_readOnly) return;
            _working = _working.With(key, value);
            AfterEdit(key);
        }

        private void SetPersonal(string key, double value)
        {
            _personal = _personal.With(key, value);
            AfterEdit(key);
        }

        private void AfterEdit(string key)
        {
            foreach (var row in Rows)
            {
                if (row.Key == key) row.Refresh();
            }

            StatusText = string.Empty;
            UpdateState();
        }

        private bool SharedChanged => !_readOnly && _working.Differences(_original).Count > 0;

        private bool PersonalChanged => _campaignMode && _personal.Differences(_personalOriginal).Count > 0;

        private void UpdateState()
        {
            _closeArmed = false;
            CanSave = SharedChanged || PersonalChanged;
            foreach (var item in Areas)
            {
                var area = item.Area;
                item.IsChanged = SettingsCatalog.All.Any(d => d.Area == area && !ValuesFor(d).IsDefault(d.Key));
            }
        }

        /// <summary>Copies the personal (Interface) values of <paramref name="personal"/> into <paramref name="values"/>.</summary>
        private static SettingsValues WithPersonal(SettingsValues values, SettingsValues personal)
        {
            foreach (var def in SettingsCatalog.All)
            {
                if (IsPersonal(def)) values = values.With(def.Key, personal.Get(def.Key));
            }

            return values;
        }

        public void ExecuteSave()
        {
            try
            {
                if (!_campaignMode)
                {
                    if (!SettingsService.SaveLocalDefaults(_working, out var error))
                    {
                        StatusText = "Not saved: " + error;
                        return;
                    }

                    _original = _working;
                    StatusText = "Saved to " + SettingsService.LocalFilePath + ".";
                    Log.Info("Settings screen: local defaults saved, fingerprint " + _working.Fingerprint() + ".");
                    return;
                }

                var messages = string.Empty;
                if (SharedChanged)
                {
                    if (SettingsService.TrySetCampaign(_working, out var reason))
                    {
                        _original = _working;
                        messages = "Saved for this campaign.";
                        Log.Info("Settings screen: campaign settings changed, fingerprint " + _working.Fingerprint() + ".");
                    }
                    else
                    {
                        messages = "Campaign settings not saved: " + reason;
                    }
                }

                if (PersonalChanged)
                {
                    if (SettingsService.SaveLocalDefaults(WithPersonal(SettingsService.LocalDefaults, _personal), out var error))
                    {
                        _personalOriginal = _personal;
                        messages += (messages.Length > 0 ? " " : string.Empty) + "Interface settings saved on this machine.";
                    }
                    else
                    {
                        messages += (messages.Length > 0 ? " " : string.Empty) + "Interface settings not saved: " + error;
                    }
                }

                StatusText = messages;
            }
            catch (Exception ex)
            {
                Log.Error("settings-ui", ex, "save");
                StatusText = "Not saved: " + ex.Message;
            }
            finally
            {
                UpdateState();
            }
        }

        /// <summary>Campaign mode: keep the values on screen as this machine's defaults for new campaigns.</summary>
        public void ExecuteSaveAsDefaults()
        {
            try
            {
                var values = WithPersonal(_working, _personal);
                if (SettingsService.SaveLocalDefaults(values, out var error))
                {
                    _personalOriginal = _personal;
                    StatusText = "Saved as this machine's defaults for new campaigns" +
                                 (SharedChanged ? " (press Save to apply them to this campaign too)." : ".");
                }
                else
                {
                    StatusText = "Not saved: " + error;
                }
            }
            catch (Exception ex)
            {
                Log.Error("settings-ui", ex, "save defaults");
                StatusText = "Not saved: " + ex.Message;
            }
            finally
            {
                UpdateState();
            }
        }

        public void ExecuteResetArea()
        {
            if (_selectedArea == null) return;
            foreach (var def in SettingsCatalog.All)
            {
                if (def.Area != _selectedArea) continue;
                if (UsesPersonalCopy(def)) _personal = _personal.With(def.Key, def.Default);
                else if (!_readOnly) _working = _working.With(def.Key, def.Default);
            }

            foreach (var row in Rows) row.Refresh();
            StatusText = "Defaults restored for " + _selectedArea + " (press Save to keep them).";
            UpdateState();
        }

        public void ExecuteRevert()
        {
            _working = _original;
            _personal = _personalOriginal;
            foreach (var row in Rows) row.Refresh();
            StatusText = "Unsaved changes discarded.";
            UpdateState();
        }

        /// <summary>Closes the window; with unsaved changes the first press only warns (Esc always closes).</summary>
        public void ExecuteClose()
        {
            if (MayLeave()) OverlayHost.Close();
        }

        public void ExecuteOpenSkillPool()
        {
            if (MayLeave()) _openSkillPool?.Invoke();
        }

        public void ExecuteOpenControlGroups()
        {
            if (MayLeave()) _openControlGroups?.Invoke();
        }

        /// <summary>False (and a warning) the first time the window is left with unsaved changes.</summary>
        private bool MayLeave()
        {
            if (!CanSave || _closeArmed) return true;
            StatusText = "There are unsaved changes: press Save to keep them, or press the button again to drop them.";
            _closeArmed = true;
            return false;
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
        public string ModeText
        {
            get => _modeText;
            set
            {
                if (value == _modeText) return;
                _modeText = value;
                OnPropertyChangedWithValue(value, nameof(ModeText));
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
        public string AreaTitleText
        {
            get => _areaTitleText;
            set
            {
                if (value == _areaTitleText) return;
                _areaTitleText = value;
                OnPropertyChangedWithValue(value, nameof(AreaTitleText));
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
        public bool IsReadOnly
        {
            get => _isReadOnly;
            set
            {
                if (value == _isReadOnly) return;
                _isReadOnly = value;
                OnPropertyChangedWithValue(value, nameof(IsReadOnly));
            }
        }

        [DataSourceProperty]
        public bool CanSave
        {
            get => _canSave;
            set
            {
                if (value == _canSave) return;
                _canSave = value;
                OnPropertyChangedWithValue(value, nameof(CanSave));
            }
        }

        /// <summary>Campaign mode: shows "Save as defaults" and the buttons to the skill pool and control groups.</summary>
        [DataSourceProperty]
        public bool ShowCampaignTools
        {
            get => _showCampaignTools;
            set
            {
                if (value == _showCampaignTools) return;
                _showCampaignTools = value;
                OnPropertyChangedWithValue(value, nameof(ShowCampaignTools));
            }
        }

        [DataSourceProperty]
        public MBBindingList<SettingsAreaVM> Areas
        {
            get => _areas;
            set
            {
                if (value == _areas) return;
                _areas = value;
                OnPropertyChangedWithValue(value, nameof(Areas));
            }
        }

        [DataSourceProperty]
        public MBBindingList<SettingRowVM> Rows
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

    /// <summary>One entry of the area list on the left of the settings screen.</summary>
    internal sealed class SettingsAreaVM : ViewModel
    {
        private readonly Action<string> _select;
        private string _nameText;
        private bool _isSelected;
        private bool _isChanged;

        public SettingsAreaVM(string area, Action<string> select)
        {
            Area = area;
            _select = select;
            NameText = area;
        }

        public string Area { get; }

        public void ExecuteSelect() => _select?.Invoke(Area);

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

        /// <summary>True when any setting of the area differs from the catalogue default (marked in the list).</summary>
        [DataSourceProperty]
        public bool IsChanged
        {
            get => _isChanged;
            set
            {
                if (value == _isChanged) return;
                _isChanged = value;
                OnPropertyChangedWithValue(value, nameof(IsChanged));
            }
        }
    }
}
