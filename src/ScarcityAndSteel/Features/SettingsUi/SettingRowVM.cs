using System;
using System.Globalization;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.SettingsUi
{
    /// <summary>One setting in the settings screen: a toggle for Bool settings, -/+ for numbers and choices.</summary>
    internal sealed class SettingRowVM : ViewModel
    {
        private readonly SettingDef _def;
        private readonly Func<SettingsValues> _get;
        private readonly Action<string, double> _set;
        private readonly bool _readOnly;

        private string _labelText;
        private string _valueText;
        private string _defaultText;
        private bool _isBool;
        private bool _isAdjustable;
        private bool _isOn;
        private bool _isChanged;
        private bool _isEditable;
        private HintViewModel _hint;

        public SettingRowVM(SettingDef def, Func<SettingsValues> get, Action<string, double> set, bool readOnly)
        {
            _def = def;
            _get = get;
            _set = set;
            _readOnly = readOnly;
            LabelText = def.Label;
            IsBool = def.Kind == SettingKind.Bool;
            IsAdjustable = !IsBool;
            IsEditable = !readOnly;
            Hint = new HintViewModel(new TextObject("{=!}" + BuildHelp(def)));
            Refresh();
        }

        public string Key => _def.Key;

        public void Refresh()
        {
            var value = _get().Get(_def.Key);
            ValueText = FormatValue(_def, value);
            IsOn = value >= 0.5;
            var standard = GameWorld.Edition.DefaultOf(_def);
            IsChanged = Math.Abs(value - standard) > 1e-9;
            DefaultText = IsChanged ? "default " + FormatValue(_def, standard) : string.Empty;
        }

        public void ExecuteToggle()
        {
            if (_readOnly || _def.Kind != SettingKind.Bool) return;
            _set(_def.Key, _get().GetBool(_def.Key) ? 0 : 1);
        }

        public void ExecuteIncrease() => Step(+1);

        public void ExecuteDecrease() => Step(-1);

        public void ExecuteReset()
        {
            if (_readOnly) return;
            _set(_def.Key, GameWorld.Edition.DefaultOf(_def));
        }

        private void Step(int direction)
        {
            if (_readOnly) return;
            var current = _get().Get(_def.Key);
            double next;
            switch (_def.Kind)
            {
                case SettingKind.Bool:
                    next = current >= 0.5 ? 0 : 1;
                    break;
                case SettingKind.Choice:
                    var count = _def.Choices.Count;
                    if (count == 0) return;
                    var index = ((int)current + direction) % count;
                    if (index < 0) index += count;
                    next = index;
                    break;
                default:
                    var step = SettingStep.For(_def);
                    if (ShiftDown()) step *= 10;
                    else if (CtrlDown()) step = SettingStep.Fine(_def, step);
                    next = SettingStep.Apply(_def, current, direction * step);
                    break;
            }

            _set(_def.Key, next);
        }

        private static bool ShiftDown()
        {
            try
            {
                return Input.IsKeyDown(InputKey.LeftShift) || Input.IsKeyDown(InputKey.RightShift);
            }
            catch
            {
                return false;
            }
        }

        private static bool CtrlDown()
        {
            try
            {
                return Input.IsKeyDown(InputKey.LeftControl) || Input.IsKeyDown(InputKey.RightControl);
            }
            catch
            {
                return false;
            }
        }

        public static string FormatValue(SettingDef def, double value)
        {
            value = def.Normalize(value);
            switch (def.Kind)
            {
                case SettingKind.Bool:
                    return value >= 0.5 ? "On" : "Off";
                case SettingKind.Float:
                    return value.ToString("0.###", CultureInfo.InvariantCulture);
                default:
                    return def.Format(value);
            }
        }

        private static string BuildHelp(SettingDef def)
        {
            var text = def.Help;
            if (!string.IsNullOrEmpty(text) && !text.EndsWith(".")) text += ".";
            text += (string.IsNullOrEmpty(text) ? string.Empty : "\n") + "Range: " + def.DescribeRange() + ". Default: " + FormatValue(def, GameWorld.Edition.DefaultOf(def)) + ".";
            if (def.Kind == SettingKind.Int || def.Kind == SettingKind.Float)
                text += "\nHold Shift for steps of " + (SettingStep.For(def) * 10).ToString("0.###", CultureInfo.InvariantCulture) +
                        ", Ctrl for steps of " + SettingStep.Fine(def, SettingStep.For(def)).ToString("0.###", CultureInfo.InvariantCulture) + ".";
            return text + "\n(" + def.Key + ")";
        }

        [DataSourceProperty]
        public string LabelText
        {
            get => _labelText;
            set
            {
                if (value == _labelText) return;
                _labelText = value;
                OnPropertyChangedWithValue(value, nameof(LabelText));
            }
        }

        [DataSourceProperty]
        public string ValueText
        {
            get => _valueText;
            set
            {
                if (value == _valueText) return;
                _valueText = value;
                OnPropertyChangedWithValue(value, nameof(ValueText));
            }
        }

        [DataSourceProperty]
        public string DefaultText
        {
            get => _defaultText;
            set
            {
                if (value == _defaultText) return;
                _defaultText = value;
                OnPropertyChangedWithValue(value, nameof(DefaultText));
            }
        }

        [DataSourceProperty]
        public bool IsBool
        {
            get => _isBool;
            set
            {
                if (value == _isBool) return;
                _isBool = value;
                OnPropertyChangedWithValue(value, nameof(IsBool));
            }
        }

        [DataSourceProperty]
        public bool IsAdjustable
        {
            get => _isAdjustable;
            set
            {
                if (value == _isAdjustable) return;
                _isAdjustable = value;
                OnPropertyChangedWithValue(value, nameof(IsAdjustable));
            }
        }

        [DataSourceProperty]
        public bool IsOn
        {
            get => _isOn;
            set
            {
                if (value == _isOn) return;
                _isOn = value;
                OnPropertyChangedWithValue(value, nameof(IsOn));
            }
        }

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

        [DataSourceProperty]
        public bool IsEditable
        {
            get => _isEditable;
            set
            {
                if (value == _isEditable) return;
                _isEditable = value;
                OnPropertyChangedWithValue(value, nameof(IsEditable));
            }
        }

        [DataSourceProperty]
        public HintViewModel Hint
        {
            get => _hint;
            set
            {
                if (value == _hint) return;
                _hint = value;
                OnPropertyChangedWithValue(value, nameof(Hint));
            }
        }
    }
}
