using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace ScarcityAndSteel.Core.Food
{
    /// <summary>
    /// A text to show: a string id, its English default with {VARIABLES}, and the variables' values. The game turns it
    /// into a TextObject ("{=id}default" plus the variables), so it can be translated; tests use <see cref="Render"/>.
    /// A literal (no id) is text that is already final, for example the names of the game's own tooltip lines.
    /// </summary>
    public sealed class Txt
    {
        private readonly List<KeyValuePair<string, string>> _vars = new List<KeyValuePair<string, string>>();

        public Txt(string id, string text)
        {
            Id = id;
            Text = text ?? "";
        }

        /// <summary>The string id (without "{=}"), or null for a literal.</summary>
        public string Id { get; }

        /// <summary>The English text with {TAGS}.</summary>
        public string Text { get; }

        public IReadOnlyList<KeyValuePair<string, string>> Vars => _vars;

        public static Txt Literal(string text) => new Txt(null, text);

        public Txt With(string tag, string value)
        {
            _vars.Add(new KeyValuePair<string, string>(tag, value ?? ""));
            return this;
        }

        public Txt With(string tag, double value, string format = "0") => With(tag, Fmt.Num(value, format));

        /// <summary>The text with its variables filled in (English).</summary>
        public string Render()
        {
            var text = Text;
            foreach (var kv in _vars) text = text.Replace("{" + kv.Key + "}", kv.Value);
            return text;
        }

        public override string ToString() => Render();
    }

    /// <summary>Number formats for the food texts (invariant culture).</summary>
    public static class Fmt
    {
        public static string Num(double value, string format = "0")
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) value = 0;
            var text = value.ToString(format, CultureInfo.InvariantCulture);
            return text == "-0" || text == "-0.0" ? text.Substring(1) : text;
        }

        /// <summary>A daily change with its sign: "+3.5", "-12.0", "0.0".</summary>
        public static string Signed(double value)
        {
            var text = Num(value, "0.0");
            return value > 0 && text != "0.0" ? "+" + text : text;
        }

        /// <summary>A share as a whole percent: 0.257 → "26".</summary>
        public static string Percent(double fraction) => Num(fraction * 100, "0");

        /// <summary>Joins rendered lines with newlines.</summary>
        public static string Lines(IEnumerable<string> lines)
        {
            var sb = new StringBuilder();
            foreach (var line in lines)
            {
                if (string.IsNullOrEmpty(line)) continue;
                if (sb.Length > 0) sb.Append('\n');
                sb.Append(line);
            }

            return sb.ToString();
        }
    }

    /// <summary>The texts of refusals, shared by the Governance window and the authority's answers.</summary>
    public static class FoodTexts
    {
        public static Txt Refusal(DecreeRefusal refusal, bool slaughter, string settlementName, int cooldownLeft, FoodRules r)
        {
            switch (refusal)
            {
                case DecreeRefusal.None:
                    return null;
                case DecreeRefusal.Off:
                    return new Txt("sns_food_refuse_off", "Switched off in this campaign's settings.");
                case DecreeRefusal.NotTown:
                    return new Txt("sns_food_refuse_not_town", "Only towns have townsfolk who hoard food.");
                case DecreeRefusal.NotAllowed:
                    return slaughter
                        ? new Txt("sns_food_refuse_not_allowed_slaughter", "Only the leader of the clan that owns {SETTLEMENT} or its governor can order this.").With("SETTLEMENT", settlementName)
                        : new Txt("sns_food_refuse_not_allowed", "Only the leader of the clan that owns {SETTLEMENT} can issue this decree.").With("SETTLEMENT", settlementName);
                case DecreeRefusal.NothingHoarded:
                    return new Txt("sns_food_refuse_no_hoard", "Nothing worth seizing is hoarded.");
                case DecreeRefusal.Cooldown:
                    return new Txt("sns_food_refuse_cooldown", "The townsfolk won't stand another requisition for {DAYS} days.").With("DAYS", cooldownLeft);
                case DecreeRefusal.NoRoom:
                    return new Txt("sns_food_refuse_no_room", "The stores are full.");
                case DecreeRefusal.NoLivestock:
                    return new Txt("sns_food_refuse_no_livestock", "There is not enough livestock.");
                case DecreeRefusal.NoEmergency:
                    return new Txt("sns_food_refuse_no_emergency", "Only during a siege or a food shortage (food for fewer than {DAYS} days).").With("DAYS", r.ShortageDays);
                case DecreeRefusal.BadAmount:
                    return new Txt("sns_food_refuse_bad_amount", "Choose between 1 and 100 percent of the herd.");
                default:
                    return new Txt("sns_food_refuse_other", "Not possible now.");
            }
        }
    }
}
