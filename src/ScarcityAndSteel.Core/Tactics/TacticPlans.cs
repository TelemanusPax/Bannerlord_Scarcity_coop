using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Army;

namespace ScarcityAndSteel.Core.Tactics
{
    /// <summary>What the infantry does. The game layer maps each order onto vanilla formation behaviours.</summary>
    public enum InfantryOrder
    {
        /// <summary>Hold a line where deployed (shield wall under missile fire), counter-charge what reaches it.</summary>
        Hold,

        /// <summary>Hold the high ground in front of the archers, screening them.</summary>
        HoldHighGround,

        /// <summary>Advance slowly in formation, staying in range of the own archers, shield wall under fire.</summary>
        CautiousAdvance,

        /// <summary>Advance in formation and engage.</summary>
        Advance,

        /// <summary>All-out charge.</summary>
        Charge
    }

    /// <summary>What foot archers and crossbowmen do.</summary>
    public enum RangedOrder
    {
        /// <summary>Shoot from behind the main infantry.</summary>
        BehindInfantry,

        /// <summary>Form a firing line of their own.</summary>
        Line,

        /// <summary>Skirmish freely, keeping distance.</summary>
        Skirmish,

        /// <summary>All-out charge.</summary>
        Charge
    }

    /// <summary>What melee cavalry does.</summary>
    public enum CavalryOrder
    {
        /// <summary>Guard the flanks of the main line and intercept enemy cavalry.</summary>
        GuardFlanks,

        /// <summary>Screen the own ranged troops.</summary>
        Screen,

        /// <summary>Wait in reserve behind the line (engaging only what comes close).</summary>
        Reserve,

        /// <summary>Ride around to the enemy flank or rear and charge from there.</summary>
        Flank,

        /// <summary>Charge, disengage, reform and charge again.</summary>
        RepeatedCharge,

        /// <summary>All-out charge.</summary>
        Charge
    }

    /// <summary>What horse archers do.</summary>
    public enum HorseArcherOrder
    {
        /// <summary>Stay mobile and shoot, avoiding contact.</summary>
        Harass,

        /// <summary>Guard the flanks like melee cavalry.</summary>
        GuardFlanks,

        /// <summary>All-out charge.</summary>
        Charge
    }

    /// <summary>Battle phases of a plan. Phases only move forward; Fallback hands control back to the vanilla AI.</summary>
    public enum TacticPhase
    {
        Opening = 0,
        Commit = 1,
        Assault = 2,
        Fallback = 3
    }

    /// <summary>Orders for each troop role in one phase.</summary>
    public sealed class PhaseOrders
    {
        public PhaseOrders(InfantryOrder infantry, RangedOrder ranged, CavalryOrder cavalry, HorseArcherOrder horseArchers)
        {
            Infantry = infantry;
            Ranged = ranged;
            Cavalry = cavalry;
            HorseArchers = horseArchers;
        }

        public InfantryOrder Infantry { get; }
        public RangedOrder Ranged { get; }
        public CavalryOrder Cavalry { get; }
        public HorseArcherOrder HorseArchers { get; }

        public override string ToString() => "inf " + Infantry + ", ranged " + Ranged + ", cav " + Cavalry + ", HA " + HorseArchers;
    }

    /// <summary>
    /// The battle plan of one army template: orders for the opening and the commit phase, when to commit, and whether
    /// the cavalry fights as one shock group. The assault phase (everyone charges) is shared by all plans.
    /// </summary>
    public sealed class TacticPlan
    {
        internal TacticPlan(string templateId, string style, PhaseOrders opening, PhaseOrders commit,
            double commitScale, bool keepCavalryTogether)
        {
            TemplateId = templateId;
            Style = style;
            Opening = opening;
            Commit = commit;
            CommitScale = commitScale;
            KeepCavalryTogether = keepCavalryTogether;
        }

        public string TemplateId { get; }

        /// <summary>The family of plans this one belongs to (shield_wall, hammer_and_anvil, ...).</summary>
        public string Style { get; }

        public PhaseOrders Opening { get; }
        public PhaseOrders Commit { get; }

        /// <summary>Multiplies the commit/assault thresholds: below 1 commits earlier (aggressive), above 1 later.</summary>
        public double CommitScale { get; }

        /// <summary>True: all melee cavalry forms one group; false: left and right flank groups.</summary>
        public bool KeepCavalryTogether { get; }

        public PhaseOrders OrdersFor(TacticPhase phase)
        {
            switch (phase)
            {
                case TacticPhase.Commit: return Commit;
                case TacticPhase.Assault: return TacticPlans.AssaultOrders;
                default: return Opening;
            }
        }
    }

    /// <summary>
    /// The twelve army templates of spec section 5 grouped into six parameterised plan styles. Each plan follows the
    /// tactics text of its template in <see cref="ArmyTemplates"/>.
    /// </summary>
    public static class TacticPlans
    {
        public const string ShieldWall = "shield_wall";
        public const string HammerAndAnvil = "hammer_and_anvil";
        public const string FireLine = "fire_line";
        public const string HighGroundArchers = "high_ground_archers";
        public const string HorseArcherSwarm = "horse_archer_swarm";
        public const string CombinedArms = "combined_arms";

        /// <summary>Shared final phase: everybody charges (ranged keep shooting while they have ammunition).</summary>
        public static readonly PhaseOrders AssaultOrders =
            new PhaseOrders(InfantryOrder.Charge, RangedOrder.Skirmish, CavalryOrder.Charge, HorseArcherOrder.Charge);

        private static readonly TacticPlan[] Plans =
        {
            // "Infantry shield wall absorbs charges; archers and crossbows behind; cavalry flanks or intercepts enemy cavalry."
            new TacticPlan("empire_legion", ShieldWall,
                O(InfantryOrder.Hold, RangedOrder.BehindInfantry, CavalryOrder.GuardFlanks, HorseArcherOrder.Harass),
                O(InfantryOrder.Advance, RangedOrder.BehindInfantry, CavalryOrder.Flank, HorseArcherOrder.Harass),
                1.0, false),

            // "Defensive infantry line with ranged support behind; cataphracts make repeated concentrated charges on exposed flanks and rear."
            new TacticPlan("empire_cataphract", HammerAndAnvil,
                O(InfantryOrder.Hold, RangedOrder.BehindInfantry, CavalryOrder.Flank, HorseArcherOrder.Harass),
                O(InfantryOrder.Advance, RangedOrder.BehindInfantry, CavalryOrder.RepeatedCharge, HorseArcherOrder.Harass),
                0.8, true),

            // "Horse archers stay mobile, firing and avoiding contact; melee cavalry punishes isolated or weakened units."
            new TacticPlan("khuzait_horde", HorseArcherSwarm,
                O(InfantryOrder.Hold, RangedOrder.Line, CavalryOrder.Reserve, HorseArcherOrder.Harass),
                O(InfantryOrder.Hold, RangedOrder.Line, CavalryOrder.Charge, HorseArcherOrder.Harass),
                1.0, true),

            // "Horse archers draw enemies out of formation and tire them; then a massed cavalry charge hits disorganised infantry or exposed ranged units."
            new TacticPlan("khuzait_mounted", HorseArcherSwarm,
                O(InfantryOrder.Hold, RangedOrder.Line, CavalryOrder.Reserve, HorseArcherOrder.Harass),
                O(InfantryOrder.Advance, RangedOrder.Skirmish, CavalryOrder.Charge, HorseArcherOrder.Charge),
                1.0, true),

            // "Knights kept together as a shock force; infantry pins while cavalry repeatedly charges flanks and rear."
            new TacticPlan("vlandia_knights", HammerAndAnvil,
                O(InfantryOrder.Advance, RangedOrder.Line, CavalryOrder.Flank, HorseArcherOrder.Harass),
                O(InfantryOrder.Charge, RangedOrder.Skirmish, CavalryOrder.RepeatedCharge, HorseArcherOrder.Charge),
                0.7, true),

            // "Crossbow firing line behind infantry; cavalry commits against formations weakened by sustained fire."
            new TacticPlan("vlandia_combined", FireLine,
                O(InfantryOrder.Hold, RangedOrder.BehindInfantry, CavalryOrder.Reserve, HorseArcherOrder.Harass),
                O(InfantryOrder.Hold, RangedOrder.BehindInfantry, CavalryOrder.RepeatedCharge, HorseArcherOrder.Harass),
                1.0, false),

            // "Infantry advances in a shield wall to absorb missiles and charges; archers fire from behind; cavalry guards the flanks."
            new TacticPlan("sturgia_shieldwall", ShieldWall,
                O(InfantryOrder.CautiousAdvance, RangedOrder.BehindInfantry, CavalryOrder.GuardFlanks, HorseArcherOrder.Harass),
                O(InfantryOrder.Charge, RangedOrder.Skirmish, CavalryOrder.Flank, HorseArcherOrder.Harass),
                1.0, false),

            // "Infantry engages and disrupts the line; cavalry and shock infantry break weakened sections with concentrated assaults."
            new TacticPlan("sturgia_shock", HammerAndAnvil,
                O(InfantryOrder.Advance, RangedOrder.BehindInfantry, CavalryOrder.Reserve, HorseArcherOrder.Harass),
                O(InfantryOrder.Charge, RangedOrder.Skirmish, CavalryOrder.Charge, HorseArcherOrder.Charge),
                0.6, true),

            // "Fian Champions on high ground with infantry screening them, maximising longbow range and damage; cavalry intercepts threats."
            new TacticPlan("battania_fian", HighGroundArchers,
                O(InfantryOrder.HoldHighGround, RangedOrder.BehindInfantry, CavalryOrder.Screen, HorseArcherOrder.Harass),
                O(InfantryOrder.HoldHighGround, RangedOrder.BehindInfantry, CavalryOrder.Flank, HorseArcherOrder.Harass),
                1.3, false),

            // "Infantry holds a defensive line while Fians fire; infantry advances once the enemy is weakened."
            new TacticPlan("battania_infantry", FireLine,
                O(InfantryOrder.Hold, RangedOrder.BehindInfantry, CavalryOrder.GuardFlanks, HorseArcherOrder.Harass),
                O(InfantryOrder.Advance, RangedOrder.BehindInfantry, CavalryOrder.Flank, HorseArcherOrder.Harass),
                1.0, false),

            // "Horse archers harass and disrupt; melee cavalry manoeuvres for coordinated flank and rear charges."
            new TacticPlan("aserai_cavalry", HorseArcherSwarm,
                O(InfantryOrder.Hold, RangedOrder.BehindInfantry, CavalryOrder.Flank, HorseArcherOrder.Harass),
                O(InfantryOrder.Advance, RangedOrder.BehindInfantry, CavalryOrder.RepeatedCharge, HorseArcherOrder.Harass),
                1.0, false),

            // "Infantry in the centre with archers behind; cavalry on the flanks exploits openings; horse archers harass and disrupt positioning."
            new TacticPlan("aserai_combined", CombinedArms,
                O(InfantryOrder.Hold, RangedOrder.BehindInfantry, CavalryOrder.GuardFlanks, HorseArcherOrder.Harass),
                O(InfantryOrder.Advance, RangedOrder.BehindInfantry, CavalryOrder.Flank, HorseArcherOrder.Harass),
                1.0, false)
        };

        public static IReadOnlyList<TacticPlan> All => Plans;

        /// <summary>The plan for a template id, or null for unknown ids.</summary>
        public static TacticPlan For(string templateId)
        {
            foreach (var p in Plans)
            {
                if (string.Equals(p.TemplateId, templateId, StringComparison.Ordinal)) return p;
            }

            return null;
        }

        private static PhaseOrders O(InfantryOrder i, RangedOrder r, CavalryOrder c, HorseArcherOrder h) => new PhaseOrders(i, r, c, h);
    }
}
