using System;
using System.Collections.Generic;
using HarmonyLib;
using ScarcityAndSteel.Core.Army;
using ScarcityAndSteel.Core.Economy;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Economy;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.CultureArmies
{
    /// <summary>
    /// Culture army templates on the campaign map (spec section 5): AI lords recruit and upgrade toward their clan's
    /// template (one of its culture's two, chosen once per clan). Below a fill threshold (lower in peace) they take
    /// whatever they find; above it they prefer recruits that fill the template's gaps, at war only when such recruits
    /// are on offer, in peace strictly.
    /// </summary>
    internal static class TemplateRecruiting
    {
        /// <summary>An upgrade branch must beat the others by this many troops of gap filled to override the game's choice.</summary>
        private const double UpgradeMargin = 0.5;

        /// <summary>The template an AI lord's party follows, or null (players, garrisons, cultures without templates).</summary>
        public static ArmyTemplate TemplateOf(MobileParty party)
        {
            if (party == null || !party.IsLordParty || party.IsMainParty || party.IsGarrison) return null;
            var leader = party.LeaderHero;
            if (leader == null || leader.IsHumanPlayerCharacter || Recruitment.PlayerHeroes.IsHumanPlayer(leader)) return null;
            var clan = leader.Clan ?? party.ActualClan;
            if (clan == null || clan == Clan.PlayerClan || clan.Culture == null) return null;
            // Players' clans, also on Coop's server, where Clan.PlayerClan is not a player's clan (DECISIONS CO21).
            if (clan.Leader != null && Recruitment.PlayerHeroes.IsHumanPlayer(clan.Leader)) return null;
            return ArmyTemplates.ChooseFor(clan.Culture.StringId, clan.StringId);
        }

        /// <summary>Role counts of a party's regular troops, each counted by what it can become.</summary>
        public static double[] Composition(TroopRoster roster)
        {
            var counts = new double[ArmyTemplates.RoleCount];
            if (roster == null) return counts;
            for (var i = 0; i < roster.Count; i++)
            {
                var element = roster.GetElementCopyAtIndex(i);
                var troop = element.Character;
                if (troop == null || troop.IsHero || element.Number <= 0) continue;
                var roles = TroopCatalog.RoleVector(troop);
                if (roles == null) continue;
                for (var r = 0; r < counts.Length; r++) counts[r] += roles[r] * element.Number;
            }

            return counts;
        }

        /// <summary>At war with a kingdom or with a landed clan (bandits and minor factions don't count).</summary>
        public static bool IsAtWar(IFaction faction)
        {
            var enemies = faction?.FactionsAtWarWith;
            if (enemies == null) return false;
            foreach (var other in enemies)
            {
                if (other == null || other.IsEliminated) continue;
                if (other.IsKingdomFaction) return true;
                if (!other.IsBanditFaction && !other.IsMinorFaction) return true;
            }

            return false;
        }

        /// <summary>
        /// The volunteer slots the party should pass over at this settlement (to be emptied for one recruiting call),
        /// or null when it takes anything.
        /// </summary>
        public static HiddenVolunteers FindUnwanted(MobileParty party, Settlement settlement)
        {
            var template = TemplateOf(party);
            if (template == null || settlement == null) return null;
            var limit = party.Party.PartySizeLimit;
            if (limit <= 0) return null;
            var members = party.Party.NumberOfAllMembers;
            if (members >= limit) return null;
            // How full the lord feels: against the vanilla limit when AI lords judge their strength that way (DECISIONS
            // F5), as their armies and garrisons do; against the real limit otherwise. Above the vanilla size the
            // fill passes 1 and the lord stays choosy.
            var judgedLimit = AiPartyStrength.TryGetLimits(party, out _, out var vanillaLimit) ? vanillaLimit : limit;
            var fill = AiStrengthMath.JudgedRatio(members, judgedLimit);
            var mode = RecruitPreference.ModeFor(fill, IsAtWar(party.MapFaction), Settings.Double(K.ArmyTemplatesWarFreeFill),
                Settings.Double(K.ArmyTemplatesPeaceFreeFill));
            if (mode == RecruitMode.Free) return null;

            var deficits = RecruitPreference.Deficits(template.Shares, Composition(party.MemberRoster), 1);
            var minFit = Settings.Double(K.ArmyTemplatesFitShare);
            var volunteerModel = Campaign.Current?.Models?.VolunteerModel;
            var unwanted = new HiddenVolunteers();
            var fittingOnOffer = false;
            foreach (var notable in settlement.Notables)
            {
                var slots = notable?.VolunteerTypes;
                if (slots == null || !notable.IsAlive) continue;
                var reachable = volunteerModel != null ? volunteerModel.MaximumIndexHeroCanRecruitFromHero(party.LeaderHero, notable) : slots.Length;
                for (var i = 0; i < slots.Length; i++)
                {
                    var troop = slots[i];
                    var roles = TroopCatalog.RoleVector(troop);
                    if (roles == null) continue;
                    if (RecruitPreference.Fits(deficits, roles, minFit))
                    {
                        if (i < reachable) fittingOnOffer = true;
                    }
                    else
                    {
                        unwanted.Add(notable, i, troop);
                    }
                }
            }

            if (unwanted.Count == 0) return null;
            if (mode == RecruitMode.Prefer && !fittingOnOffer) return null;
            return unwanted;
        }

        /// <summary>The upgrade branch (index into UpgradeTargets) that best fills the template's gaps, or -1.</summary>
        public static int BestUpgradeBranch(PartyBase party, CharacterObject troop)
        {
            var mobile = party?.MobileParty;
            var template = TemplateOf(mobile);
            var targets = troop?.UpgradeTargets;
            if (template == null || targets == null || targets.Length < 2) return -1;
            var deficits = RecruitPreference.Deficits(template.Shares, Composition(mobile.MemberRoster), 0);
            var branches = new List<IReadOnlyList<double>>(targets.Length);
            foreach (var target in targets) branches.Add(TroopCatalog.RoleVector(target));
            return RecruitPreference.BestBranch(deficits, branches, UpgradeMargin);
        }

        /// <summary>Volunteer slots taken out of view for one recruiting call.</summary>
        internal sealed class HiddenVolunteers
        {
            [ThreadStatic] private static HiddenVolunteers _current;

            private readonly List<Hero> _heroes = new List<Hero>();
            private readonly List<int> _indices = new List<int>();
            private readonly List<CharacterObject> _troops = new List<CharacterObject>();
            private HiddenVolunteers _previous;
            private bool _active;

            /// <summary>The slots hidden for the recruiting call in progress on this thread, or null.</summary>
            public static HiddenVolunteers Current => _current;

            public int Count => _heroes.Count;

            public void Add(Hero hero, int index, CharacterObject troop)
            {
                _heroes.Add(hero);
                _indices.Add(index);
                _troops.Add(troop);
            }

            /// <summary>Empties the slots and makes this the current recruiting call's hidden set.</summary>
            public void Hide()
            {
                _previous = _current;
                _current = this;
                _active = true;
                for (var k = 0; k < _heroes.Count; k++) _heroes[k].VolunteerTypes[_indices[k]] = null;
            }

            /// <summary>Puts one notable's troops back into his slots that are still empty.</summary>
            public void RestoreHero(Hero hero)
            {
                if (hero == null) return;
                for (var k = 0; k < _heroes.Count; k++)
                {
                    if (ReferenceEquals(_heroes[k], hero)) RestoreAt(k);
                }
            }

            /// <summary>Puts the troops back into slots that are still empty (none of them was recruited) and ends the call.</summary>
            public void Restore()
            {
                if (_active)
                {
                    _active = false;
                    if (ReferenceEquals(_current, this)) _current = _previous;
                    _previous = null;
                }

                for (var k = 0; k < _heroes.Count; k++) RestoreAt(k);
            }

            private void RestoreAt(int k)
            {
                var slots = _heroes[k].VolunteerTypes;
                if (slots != null && _indices[k] < slots.Length && slots[_indices[k]] == null) slots[_indices[k]] = _troops[k];
            }
        }
    }

    /// <summary>
    /// Wraps the game's AI recruiting at a settlement: before it runs, the slots holding recruits the party should pass
    /// over are emptied; afterwards (always, via a finalizer) they are put back. The game's own code, and Coop's sync of
    /// the slots it empties when it recruits, run unchanged. Authority only (Coop runs recruiting only on the server).
    /// See <see cref="TemplateRecruitingApplyPatch"/> for how the hidden slots stay out of Coop's volunteer snapshots.
    /// </summary>
    [HarmonyPatch(typeof(RecruitmentCampaignBehavior), "RecruitVolunteersFromNotable")]
    internal static class TemplateRecruitingPatch
    {
        [HarmonyPriority(Priority.High)]
        private static void Prefix(MobileParty mobileParty, Settlement settlement, out TemplateRecruiting.HiddenVolunteers __state)
        {
            __state = null;
            if (!NetworkRole.IsAuthority || !Settings.On(K.ArmyTemplates)) return;
            try
            {
                __state = TemplateRecruiting.FindUnwanted(mobileParty, settlement);
                __state?.Hide();
            }
            catch (Exception ex)
            {
                __state?.Restore();
                __state = null;
                Log.Error("army.templates", ex, "recruit preference");
            }
        }

        private static void Finalizer(TemplateRecruiting.HiddenVolunteers __state)
        {
            if (__state == null) return;
            try
            {
                __state.Restore();
            }
            catch (Exception ex)
            {
                Log.Error("army.templates", ex, "recruit preference restore");
            }
        }
    }

    /// <summary>
    /// Puts a notable's hidden recruits back just before a recruit taken from him is applied. The game takes at most one
    /// recruit per notable in a recruiting call, so the rest of the call never looks at him again; and Coop's snapshot
    /// of his volunteers (taken while the recruit is applied, and sent to every client) then shows every troop he still
    /// has instead of the slots hidden for a moment. Does nothing outside a template recruiting call.
    /// </summary>
    [HarmonyPatch(typeof(RecruitmentCampaignBehavior), "ApplyInternal")]
    internal static class TemplateRecruitingApplyPatch
    {
        [HarmonyPriority(Priority.High)]
        private static void Prefix(Hero individual)
        {
            var hidden = TemplateRecruiting.HiddenVolunteers.Current;
            if (hidden == null) return;
            try
            {
                hidden.RestoreHero(individual);
            }
            catch (Exception ex)
            {
                Log.Error("army.templates", ex, "recruit preference restore before recruit");
            }
        }
    }
}
