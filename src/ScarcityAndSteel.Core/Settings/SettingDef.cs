using System;
using System.Collections.Generic;
using System.Globalization;

namespace ScarcityAndSteel.Core.Settings
{
    public enum SettingKind
    {
        Bool,
        Int,
        Float,
        Choice
    }

    /// <summary>
    /// One adjustable value. Every value is stored as a double; bools are 0/1, choices are the index into
    /// <see cref="Choices"/>. Definitions are immutable and identical on every machine.
    /// </summary>
    public sealed class SettingDef
    {
        private readonly string[] _choices;

        internal SettingDef(string area, string key, SettingKind kind, double defaultValue, double min, double max,
            string label, string help, string[] choices)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("Setting key is empty.", nameof(key));
            if (min > max) throw new ArgumentException("Setting " + key + " has min > max.");
            Area = area;
            Key = key;
            Kind = kind;
            Min = min;
            Max = max;
            Label = label ?? key;
            Help = help ?? string.Empty;
            _choices = choices ?? new string[0];
            Default = Normalize(defaultValue);
            if (Math.Abs(Default - defaultValue) > 1e-9)
                throw new ArgumentException("Default of setting " + key + " is outside its range.");
        }

        public string Area { get; }
        public string Key { get; }
        public SettingKind Kind { get; }
        public double Default { get; }
        public double Min { get; }
        public double Max { get; }
        public string Label { get; }
        public string Help { get; }
        public IReadOnlyList<string> Choices => _choices;

        /// <summary>True for the switch that turns a whole feature on or off.</summary>
        public bool IsToggle => Kind == SettingKind.Bool;

        public double Normalize(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return Default;
            switch (Kind)
            {
                case SettingKind.Bool:
                    return value >= 0.5 ? 1d : 0d;
                case SettingKind.Int:
                case SettingKind.Choice:
                    value = Math.Round(value, MidpointRounding.AwayFromZero);
                    break;
            }

            if (value < Min) value = Min;
            if (value > Max) value = Max;
            return value;
        }

        public string Format(double value)
        {
            value = Normalize(value);
            switch (Kind)
            {
                case SettingKind.Bool:
                    return value >= 0.5 ? "true" : "false";
                case SettingKind.Int:
                    return ((long)value).ToString(CultureInfo.InvariantCulture);
                case SettingKind.Choice:
                    var index = (int)value;
                    return index >= 0 && index < _choices.Length
                        ? _choices[index]
                        : index.ToString(CultureInfo.InvariantCulture);
                default:
                    return value.ToString("R", CultureInfo.InvariantCulture);
            }
        }

        public bool TryParse(string text, out double value)
        {
            value = Default;
            if (text == null) return false;
            text = text.Trim();
            if (text.Length == 0) return false;

            switch (Kind)
            {
                case SettingKind.Bool:
                    switch (text.ToLowerInvariant())
                    {
                        case "true":
                        case "1":
                        case "yes":
                        case "on":
                            value = 1;
                            return true;
                        case "false":
                        case "0":
                        case "no":
                        case "off":
                            value = 0;
                            return true;
                        default:
                            return false;
                    }
                case SettingKind.Choice:
                    // Labels match ignoring case and spaces, so files written with older labels ("RelationBased"
                    // for "Relation based") still read.
                    var wanted = WithoutSpaces(text);
                    for (var i = 0; i < _choices.Length; i++)
                    {
                        if (string.Equals(WithoutSpaces(_choices[i]), wanted, StringComparison.OrdinalIgnoreCase))
                        {
                            value = i;
                            return true;
                        }
                    }

                    break;
            }

            if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)) return false;
            value = Normalize(parsed);
            return true;
        }

        private static string WithoutSpaces(string text) => text.Replace(" ", string.Empty);

        public string DescribeRange()
        {
            switch (Kind)
            {
                case SettingKind.Bool:
                    return "true/false";
                case SettingKind.Choice:
                    return string.Join(" | ", _choices);
                case SettingKind.Int:
                    return Format(Min) + " to " + Format(Max);
                default:
                    return Min.ToString("0.###", CultureInfo.InvariantCulture) + " to " +
                           Max.ToString("0.###", CultureInfo.InvariantCulture);
            }
        }
    }
}
