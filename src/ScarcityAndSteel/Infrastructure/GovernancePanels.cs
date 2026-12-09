using System;
using System.Collections.Generic;
using System.Linq;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Infrastructure
{
    /// <summary>Where a <see cref="GovernanceSection"/> appears: a settlement's page, or a realm's page.</summary>
    public enum PanelScope
    {
        Settlement,
        Realm,
    }

    /// <summary>Colour of a line or meter: how good the value is for the people who live there or the realm.</summary>
    public enum PanelTone
    {
        Neutral,
        Good,
        Warning,
        Bad,
    }

    public enum PanelItemKind
    {
        /// <summary>A paragraph.</summary>
        Text,

        /// <summary>A label with a value on the right.</summary>
        Line,

        /// <summary>A label, a bar filled to <see cref="PanelItem.Fraction"/> and a value.</summary>
        Meter,

        /// <summary>A slider from <see cref="PanelItem.Min"/> to <see cref="PanelItem.Max"/>.</summary>
        Slider,

        /// <summary>A button.</summary>
        Button,
    }

    /// <summary>One row of a section. Build them with <see cref="PanelContent"/>.</summary>
    public sealed class PanelItem
    {
        public PanelItemKind Kind;
        public string Label = "";
        public string Value = "";

        /// <summary>Hover text (several lines allowed).</summary>
        public string Tooltip;

        public PanelTone Tone;

        /// <summary>Meter: 0 to 1.</summary>
        public float Fraction;

        /// <summary>Slider and button: an id unique within the section, stable across rebuilds.</summary>
        public string Id;

        public float Min;
        public float Max;
        public float Step;
        public float Current;

        /// <summary>Slider: the text shown for a value (the window shows it while dragging).</summary>
        public Func<float, string> Format;

        public bool Enabled = true;

        /// <summary>Why a disabled slider or button can't be used (shown on hover).</summary>
        public string DisabledReason;

        /// <summary>Slider: called once with the chosen value, when the player lets go of it.</summary>
        public Action<float> Commit;

        /// <summary>Button: called when it is pressed (after <see cref="ConfirmText"/>, if any, was confirmed).</summary>
        public Action Execute;

        /// <summary>Button: when set, the window asks "are you sure" with this text first.</summary>
        public string ConfirmText;
    }

    /// <summary>The rows a section shows for one settlement or realm, in order.</summary>
    public sealed class PanelContent
    {
        public List<PanelItem> Items { get; } = new List<PanelItem>();

        public PanelContent Text(string text, PanelTone tone = PanelTone.Neutral)
        {
            Items.Add(new PanelItem { Kind = PanelItemKind.Text, Label = text ?? "", Tone = tone });
            return this;
        }

        public PanelContent Line(string label, string value, string tooltip = null, PanelTone tone = PanelTone.Neutral)
        {
            Items.Add(new PanelItem { Kind = PanelItemKind.Line, Label = label ?? "", Value = value ?? "", Tooltip = tooltip, Tone = tone });
            return this;
        }

        /// <summary>A bar: <paramref name="fraction"/> from 0 (empty) to 1 (full).</summary>
        public PanelContent Meter(string label, float fraction, string valueText, string tooltip = null, PanelTone tone = PanelTone.Neutral)
        {
            Items.Add(new PanelItem
            {
                Kind = PanelItemKind.Meter,
                Label = label ?? "",
                Fraction = Math.Max(0f, Math.Min(1f, fraction)),
                Value = valueText ?? "",
                Tooltip = tooltip,
                Tone = tone,
            });
            return this;
        }

        /// <summary>
        /// A slider. <paramref name="commit"/> runs once, with the chosen value, when the player lets go; for state the
        /// authority keeps, it should call <see cref="SnsNet.Send"/>. Disabled sliders show the value read-only.
        /// </summary>
        public PanelContent Slider(string id, string label, float min, float max, float step, float current,
            Func<float, string> format, Action<float> commit, bool enabled = true, string tooltip = null,
            string disabledReason = null)
        {
            Items.Add(new PanelItem
            {
                Kind = PanelItemKind.Slider,
                Id = id,
                Label = label ?? "",
                Min = min,
                Max = max,
                Step = step,
                Current = current,
                Format = format,
                Commit = commit,
                Enabled = enabled && commit != null,
                Tooltip = tooltip,
                DisabledReason = disabledReason,
            });
            return this;
        }

        /// <summary>A button. For state the authority keeps, <paramref name="execute"/> should call <see cref="SnsNet.Send"/>.</summary>
        public PanelContent Button(string id, string label, Action execute, bool enabled = true, string tooltip = null,
            string disabledReason = null, string confirmText = null)
        {
            Items.Add(new PanelItem
            {
                Kind = PanelItemKind.Button,
                Id = id,
                Label = label ?? "",
                Execute = execute,
                Enabled = enabled && execute != null,
                Tooltip = tooltip,
                DisabledReason = disabledReason,
                ConfirmText = confirmText,
            });
            return this;
        }
    }

    /// <summary>
    /// One section of the Governance window (Features/Governance renders it). Areas contribute sections without
    /// depending on each other: food and stockpiles, culture, war goals and so on. Register an instance once with
    /// <see cref="GovernancePanels.Register"/> (for example in <c>Feature.OnLoad</c>).
    /// Build runs on the game thread whenever the window (re)builds, on every machine with a player (single-player
    /// and co-op players' games): read synchronised game state, settings, and for state only the authority keeps,
    /// <see cref="SnsNet.Cached"/> after asking for it in OnOpen. Never change campaign state in Build.
    /// </summary>
    public abstract class GovernanceSection
    {
        /// <summary>Short stable id, for example "food".</summary>
        public abstract string Id { get; }

        public abstract string Title { get; }

        /// <summary>Lower comes first. Approval 0, taxes 10, food 20, development 30, culture 40, war 50.</summary>
        public virtual int Order => 100;

        public virtual PanelScope Scope => PanelScope.Settlement;

        public virtual bool AppliesTo(Settlement settlement) => settlement != null;

        public virtual bool AppliesTo(Kingdom kingdom) => kingdom != null;

        /// <summary>The window opened (or was refreshed) on this settlement: send <see cref="SnsNet.Query"/> calls here.</summary>
        public virtual void OnOpen(Settlement settlement)
        {
        }

        /// <summary>The window opened (or was refreshed) on this realm: send <see cref="SnsNet.Query"/> calls here.</summary>
        public virtual void OnOpen(Kingdom kingdom)
        {
        }

        public virtual void Build(Settlement settlement, PanelContent content)
        {
        }

        public virtual void Build(Kingdom kingdom, PanelContent content)
        {
        }
    }

    /// <summary>The Governance window's sections, and the way to open it.</summary>
    public static class GovernancePanels
    {
        private static readonly List<GovernanceSection> Sections = new List<GovernanceSection>();
        private static readonly object Gate = new object();

        /// <summary>Raised when shown data changed (for example a query's answer arrived): an open window rebuilds.</summary>
        public static event Action Changed;

        /// <summary>
        /// Set by the window's feature: opens the window on a settlement, or on a realm when the settlement is null.
        /// </summary>
        public static Action<Settlement, Kingdom> Opener { get; set; }

        /// <summary>Adds a section, or replaces the one with the same id.</summary>
        public static void Register(GovernanceSection section)
        {
            if (section == null || string.IsNullOrEmpty(section.Id)) return;
            lock (Gate)
            {
                Sections.RemoveAll(s => s.Id == section.Id);
                Sections.Add(section);
            }
        }

        /// <summary>Sections of one scope, by Order, then Id.</summary>
        public static IReadOnlyList<GovernanceSection> For(PanelScope scope)
        {
            lock (Gate)
                return Sections.Where(s => s.Scope == scope).OrderBy(s => s.Order).ThenBy(s => s.Id, StringComparer.Ordinal).ToList();
        }

        public static void NotifyChanged()
        {
            try
            {
                Changed?.Invoke();
            }
            catch (Exception ex)
            {
                Log.Error("governance", ex, "rebuilding the Governance window");
            }
        }

        /// <summary>Opens the window if its feature is loaded. Returns false when it isn't.</summary>
        public static bool Open(Settlement settlement, Kingdom kingdom = null)
        {
            var open = Opener;
            if (open == null) return false;
            open(settlement, kingdom);
            return true;
        }
    }
}
