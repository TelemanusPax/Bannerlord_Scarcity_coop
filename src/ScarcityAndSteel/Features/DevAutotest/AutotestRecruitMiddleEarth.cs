using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Recruitment;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Features.Siege;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// Middle-earth's part of /sns_autotest_recruit, and the forced recruits of both worlds:
    /// <list type="number">
    /// <item>A player's fiefs (DECISIONS ME18): closed to other clans by default even with a good relation; open to a lord
    ///   while he, his clan or his realm is allowed; an opened fief follows the rule (relation above 20).</item>
    /// <item>AI lords among themselves: a lord of the realm recruits at relation 0, an outsider at relation 30 with the place's
    ///   lord or with the realm's ruler, not at 20, and an enemy not at all. Relations are set for the check and put back.</item>
    /// <item>Over the run's days, every recruit a lord of another clan takes is checked against the rule written out here
    ///   once more; one against it fails the run.</item>
    /// <item>A town given to a clan of another culture changes culture within hours (DECISIONS ME21) and keeps its number
    ///   of recruits (ME6).</item>
    /// <item>Both worlds: a village gives its full number once, then none at once, its share after ten days and all again
    ///   after a year (DECISIONS RE46), and the menu option says so.</item>
    /// </list>
    /// </summary>
    internal static partial class AutotestRecruit
    {
        private static readonly List<(Hero, Hero, int)> KeptRelations = new List<(Hero, Hero, int)>();
        private static readonly Dictionary<string, int> Seen = new Dictionary<string, int>(StringComparer.Ordinal);
        private static readonly List<string> Against = new List<string>();
        private static int _others;
        private static int _broken;

        private static Settlement _conquered;
        private static string _newCulture;
        private static int _recruitsBefore;
        private static double _givenAt;
        private static bool _conquestOver;

        private static void BeginMiddleEarth(Clan clan, Settlement town, Settlement village, RecruitmentCampaignBehavior behavior)
        {
            try
            {
                CheckOwnFiefs(clan, town, village, behavior);
                CheckRealms(behavior);
            }
            finally
            {
                RestoreRelations();
            }

            // The days that follow: first all of the player's fiefs open to the rule, then closed again (Tick).
            Ask(clan.Leader, FiefRecruitingTable.AllFiefs, false, null);
            StartConquest();
        }

        // ------------------------------------------------------------------ a player's fiefs

        private static void CheckOwnFiefs(Clan clan, Settlement town, Settlement village, RecruitmentCampaignBehavior behavior)
        {
            if (!FiefRecruiting.IsClosed(village) || !FiefRecruiting.IsClosed(town)) Wrong(clan.Name + "'s fiefs aren't closed to other clans from the start");
            var guest = FindGuest(clan, town, village);
            if (guest == null)
            {
                Wrong("no lord of another clan at peace whom Tales from the Age of Men lets recruit in " + village.Name + " and " + town.Name);
                return;
            }

            var hero = guest.LeaderHero;
            SetRelation(hero, clan.Leader, 50);
            Expect(behavior, "closed from the start, relation 50", guest, village, false);
            Expect(behavior, "closed from the start, relation 50", guest, town, false);
            var names = new List<(AllowKind, string)> { (AllowKind.Lord, hero.StringId), (AllowKind.Clan, hero.Clan.StringId) };
            if (hero.Clan.Kingdom != null) names.Add((AllowKind.Realm, hero.Clan.Kingdom.StringId));
            foreach (var (kind, id) in names)
            {
                Allow(clan.Leader, kind, id, true, null);
                Expect(behavior, "his " + kind.ToString().ToLowerInvariant() + " allowed", guest, village, true);
                Expect(behavior, "his " + kind.ToString().ToLowerInvariant() + " allowed", guest, town, true);
                Allow(clan.Leader, kind, id, false, null);
                Expect(behavior, "his " + kind.ToString().ToLowerInvariant() + " denied again", guest, village, false);
            }

            // One village opened: the rule there, the town stays closed.
            Ask(clan.Leader, village.StringId, false, null);
            SetRelation(hero, clan.Leader, 30);
            Expect(behavior, "the village opened, relation 30", guest, village, true);
            Expect(behavior, "the village opened, relation 30, the town still closed", guest, town, false);
            SetRelation(hero, clan.Leader, 20);
            Expect(behavior, "the village opened, relation 20", guest, village, RuleFor(hero, village) != null);
            Ask(clan.Leader, village.StringId, true, null);

            if (!RightsService.Check(clan.Leader, village, true).CanRecruit) Wrong("the owner may not recruit in their own closed village");
            // A request changes only its sender's own clan's list, so another clan's leader can't open the player's fiefs.
            FiefRecruiting.HandleAllowRequest(new SnsRequest(FiefRecruiting.AllowTopic, RecruitAllowTable.Key(AllowKind.Lord, hero.StringId), FiefRecruiting.Allow, hero, false));
            if (FiefRecruiting.Allows(clan, hero)) Wrong("another clan's request allowed " + hero.Name + " in " + clan.Name + "'s fiefs");
            FiefRecruiting.Allowed.Set(hero.Clan.StringId, AllowKind.Lord, hero.StringId, false);
            Allow(clan.Leader, AllowKind.Lord, "no_such_lord", true, "");
            Allow(clan.Leader, AllowKind.Clan, hero.Clan.StringId, true, null);
            var copy = RecruitAllowTable.Parse(FiefRecruiting.Allowed.Serialize(), out var problem);
            if (problem != null || !copy.Allows(clan.StringId, hero.StringId, hero.Clan.StringId, hero.Clan.Kingdom?.StringId))
                Wrong("the saved list of whom " + clan.Name + " allows reads back differently: " + problem);
            Allow(clan.Leader, AllowKind.Clan, hero.Clan.StringId, false, null);
        }

        /// <summary>The nearest lord of another clan at peace with the player whom TAOM lets recruit there (its alignment rules come first).</summary>
        private static MobileParty FindGuest(Clan clan, Settlement town, Settlement village)
        {
            Ask(clan.Leader, FiefRecruitingTable.AllFiefs, false, null);
            MobileParty found = null;
            foreach (var party in Lords(p => p.ActualClan != clan && !FactionManager.IsAtWarAgainstFaction(p.MapFaction, clan.MapFaction), village).Take(25))
            {
                SetRelation(party.LeaderHero, clan.Leader, 30);
                var lets = MaxIndex(party.LeaderHero, village) >= 0 && MaxIndex(party.LeaderHero, town) >= 0;
                RestoreRelations();
                if (!lets) continue;
                found = party;
                break;
            }

            Ask(clan.Leader, FiefRecruitingTable.AllFiefs, true, null);
            return found;
        }

        private static void Allow(Hero sender, AllowKind kind, string id, bool allowed, string refusal)
        {
            var answer = FiefRecruiting.HandleAllowRequest(new SnsRequest(FiefRecruiting.AllowTopic, RecruitAllowTable.Key(kind, id),
                allowed ? FiefRecruiting.Allow : FiefRecruiting.Deny, sender, false));
            var what = (allowed ? "allow " : "deny ") + kind + " " + id;
            if (refusal == null && answer != null) Wrong("the owner's request to " + what + " was refused: " + answer);
            if (refusal == null) return;
            if (answer == null) Wrong("a request of " + sender?.Name + " to " + what + " was accepted");
            else Log.Info("[autotest] recruiting check: a request of " + sender?.Name + " to " + what + " is refused: " + answer + ".");
        }

        // ------------------------------------------------------------------ AI lords among themselves

        private static void CheckRealms(RecruitmentCampaignBehavior behavior)
        {
            var place = Settlement.All
                .Where(s => IsOpenVillage(s) && s.OwnerClan?.Leader != null && !PlayerHeroes.IsPlayersClan(s.OwnerClan) && s.MapFaction is Kingdom && s.Party?.MapEvent == null)
                .OrderByDescending(s => s.Notables.Count(n => n.IsAlive && n.CanHaveRecruits))
                .FirstOrDefault();
            if (place == null)
            {
                Wrong("no village of an AI realm to check the rule in");
                return;
            }

            var kingdom = (Kingdom)place.MapFaction;
            var owner = place.OwnerClan.Leader;
            var ruler = kingdom.Leader != owner ? kingdom.Leader : null;
            Log.Info("[autotest] recruiting check: Middle-earth's rule at " + place.Name + " of " + place.OwnerClan.Name + " (" + kingdom.Name + ", ruler " + kingdom.Leader?.Name + ").");

            var member = Lords(p => p.ActualClan != place.OwnerClan && p.ActualClan.Kingdom == kingdom && p.ActualClan != ruler?.Clan, place).FirstOrDefault();
            if (member == null) Log.Info("[autotest] recruiting check: no other clan's lord of " + kingdom.Name + " free to check.");
            else
            {
                SetRelation(member.LeaderHero, owner, 0);
                if (ruler != null) SetRelation(member.LeaderHero, ruler, 0);
                Expect(behavior, "of the realm, relation 0", member, place, true);
            }

            MobileParty outsider = null;
            foreach (var party in Lords(p => p.ActualClan.Kingdom != kingdom && !FactionManager.IsAtWarAgainstFaction(p.MapFaction, kingdom), place).Take(25))
            {
                SetRelation(party.LeaderHero, owner, 30);
                if (MaxIndex(party.LeaderHero, place) >= 0)
                {
                    outsider = party;
                    break;
                }

                RestoreRelations(party.LeaderHero);
            }

            if (outsider == null) Log.Info("[autotest] recruiting check: no lord of another realm at peace whom Tales from the Age of Men lets recruit in " + place.Name + ".");
            else
            {
                var hero = outsider.LeaderHero;
                if (ruler != null) SetRelation(hero, ruler, 0);
                Expect(behavior, "another realm, relation 30 with the lord", outsider, place, true);
                SetRelation(hero, owner, 20);
                Expect(behavior, "another realm, relation 20 with the lord", outsider, place, false);
                if (ruler != null)
                {
                    SetRelation(hero, ruler, 30);
                    Expect(behavior, "another realm, relation 20 with the lord and 30 with the ruler", outsider, place, true);
                }
            }

            var enemy = Lords(p => FactionManager.IsAtWarAgainstFaction(p.MapFaction, kingdom), place).FirstOrDefault();
            if (enemy != null)
            {
                SetRelation(enemy.LeaderHero, owner, 50);
                Expect(behavior, "at war, relation 50", enemy, place, false);
            }
        }

        private static IEnumerable<MobileParty> Lords(Func<MobileParty, bool> which, Settlement near)
            => MobileParty.AllLordParties
                .Where(p => p.IsActive && p.LeaderHero != null && p.ActualClan != null && !MercenaryCaptures.IsPlayers(p.ActualClan) && p.MapEvent == null && p.Army == null &&
                            p.BesiegerCamp == null && !p.IsDisbanding && !p.Party.IsStarving && which(p))
                .OrderBy(p => p.Position.DistanceSquared(near.GatePosition));

        private static int MaxIndex(Hero hero, Settlement place)
        {
            var model = Campaign.Current.Models.VolunteerModel;
            var best = -1;
            foreach (var notable in place.Notables.Where(n => n.IsAlive && n.CanHaveRecruits)) best = Math.Max(best, model.MaximumIndexHeroCanRecruitFromHero(hero, notable, -101));
            return best;
        }

        /// <summary>Sets the relation the rule reads (the game counts clan leaders' relations) and keeps the old one.</summary>
        private static void SetRelation(Hero requester, Hero lord, int value)
        {
            foreach (var (a, b) in new[] { (requester, lord), (requester.Clan?.Leader ?? requester, lord.Clan?.Leader ?? lord) })
            {
                if (a == b) continue;
                if (!KeptRelations.Any(k => k.Item1 == a && k.Item2 == b)) KeptRelations.Add((a, b, CharacterRelationManager.GetHeroRelation(a, b)));
                CharacterRelationManager.SetHeroRelation(a, b, value);
            }

            var now = lord.GetRelation(requester);
            if (now != value) Log.Info("[autotest] recruiting check: the relation of " + requester.Name + " with " + lord.Name + " is " + now + ", not " + value + ".");
        }

        private static void RestoreRelations(Hero only = null)
        {
            for (var i = KeptRelations.Count - 1; i >= 0; i--)
            {
                var (a, b, value) = KeptRelations[i];
                if (only != null && a != only && a != only.Clan?.Leader) continue;
                CharacterRelationManager.SetHeroRelation(a, b, value);
                KeptRelations.RemoveAt(i);
            }
        }

        // ------------------------------------------------------------------ the campaign by itself

        /// <summary>
        /// Middle-earth's rule written out once more, apart from the mod's own code: why this lord may take volunteers from
        /// the notables here, or null.
        /// </summary>
        private static string RuleFor(Hero hero, Settlement settlement)
        {
            var ownerClan = settlement.OwnerClan;
            var owner = ownerClan?.Leader;
            if (ownerClan == null || hero.Clan == ownerClan) return "his own clan's";
            if (owner == null || !owner.IsAlive) return "nobody's";
            if (hero.MapFaction != null && settlement.MapFaction != null && hero.MapFaction != settlement.MapFaction &&
                FactionManager.IsAtWarAgainstFaction(hero.MapFaction, settlement.MapFaction)) return null;
            if (FiefRecruiting.Allows(ownerClan, hero)) return "allowed by name";
            if (FiefRecruiting.IsClosed(settlement)) return null;
            var kingdom = settlement.MapFaction as Kingdom;
            if (kingdom != null && hero.Clan?.Kingdom == kingdom && !(PlayerHeroes.IsHumanPlayer(hero) && hero.Clan.IsUnderMercenaryService)) return "a lord of the realm";
            var needed = Settings.Int(K.RecruitRightsRealmRelation);
            if (owner.GetRelation(hero) > needed) return "a friend of the place's lord";
            var ruler = kingdom?.Leader;
            if (ruler != null && ruler != hero && ruler != owner && ruler.GetRelation(hero) > needed) return "a friend of the ruler";
            return null;
        }

        /// <summary>A lord's recruits: from a notable by the rule, from the tavern unless the owner keeps the town to their clan.</summary>
        private static void Comply(Hero recruiter, Settlement settlement, Hero source, int count)
        {
            if (_clan == null || recruiter == null || settlement == null || count <= 0) return;
            if (!(settlement.IsTown || settlement.IsCastle || settlement.IsVillage) || recruiter.Clan == settlement.OwnerClan) return;
            string why;
            if (source != null) why = RuleFor(recruiter, settlement);
            else why = !FiefRecruiting.IsClosed(settlement) || FiefRecruiting.Allows(settlement.OwnerClan, recruiter) ? "the tavern" : null;
            _others += count;
            var key = why ?? "against the rule";
            Seen.TryGetValue(key, out var had);
            Seen[key] = had + count;
            if (why != null) return;
            _broken += count;
            if (Against.Count < 6)
                Against.Add(recruiter.Name + " (" + recruiter.Clan?.Name + " of " + recruiter.MapFaction?.Name + ") took " + count + (source == null ? " from the tavern" : string.Empty) +
                            " at " + settlement.Name + " (" + settlement.OwnerClan?.Name + " of " + settlement.MapFaction?.Name + "), relation " +
                            (settlement.OwnerClan?.Leader?.GetRelation(recruiter) ?? 0) + ", closed " + FiefRecruiting.IsClosed(settlement));
        }

        private static void EndMiddleEarth()
        {
            // The checks' own visits above count too: those allowed by name are theirs, as nobody else allows anybody here.
            Log.Info("[autotest] recruiting check, Middle-earth's rule over the run: " + _others + " men recruited by lords outside the owner's clan (" +
                     string.Join(", ", Seen.OrderByDescending(p => p.Value).Select(p => p.Key + " " + p.Value)) + "; the checks' own visits included)" +
                     (FiefRecruiting.Allowed.IsEmpty ? string.Empty : "; " + FiefRecruiting.Allowed.Count + " allow entries left") + ".");
            if (!FiefRecruiting.Allowed.IsEmpty) Log.Error(Feature, "recruiting check: the checks left " + FiefRecruiting.Allowed.Count + " allow entries behind.");
            if (_others == 0) Log.Error(Feature, "recruiting check: no lord recruited outside his own clan's fiefs in all the run; the check heard nothing.");
            if (_broken > 0) Log.Error(Feature, "recruiting check: " + _broken + " men recruited against Middle-earth's rule: " + string.Join("; ", Against) + ".");
            if (_conquered != null && !_conquestOver) Log.Error(Feature, "conquest check: " + _conquered.Name + " never changed culture.");
        }

        // ------------------------------------------------------------------ a conquest

        private static void StartConquest()
        {
            if (!TaomConversion.Found)
            {
                Wrong("Tales from the Age of Men's culture conversion wasn't found");
                return;
            }

            if (!ConvertedFiefRecruitsPatch.Installed) Wrong("the recruits aren't kept through Tales from the Age of Men's conversion (the patch isn't on)");
            foreach (var town in Town.AllTowns.Select(t => t.Settlement)
                         .Where(s => s.SiegeEvent == null && s.Party?.MapEvent == null && s.OwnerClan?.Kingdom != null && !PlayerHeroes.IsPlayersClan(s.OwnerClan))
                         .OrderByDescending(s => RecruitsAround(s, out _)))
            {
                var kingdom = town.OwnerClan.Kingdom;
                var clan = Clan.NonBanditFactions
                    .Where(c => !c.IsEliminated && c.Kingdom != null && c.Leader != null && c.Leader.IsAlive && c.Culture != null && c.Culture != town.Culture && !PlayerHeroes.IsPlayersClan(c))
                    .OrderBy(c => c.Kingdom == kingdom ? 0 : FactionManager.IsAtWarAgainstFaction(c.Kingdom, kingdom) ? 2 : 1)
                    .FirstOrDefault();
                if (clan == null) continue;
                _recruitsBefore = RecruitsAround(town, out _);
                _newCulture = clan.Culture.StringId;
                _givenAt = CampaignTime.Now.ToDays;
                _conquered = town;
                Log.Info("[autotest] conquest check: " + town.Name + " (" + town.Culture?.Name + ", " + _recruitsBefore + " recruits with its villages) goes to " + clan.Name +
                         " (" + clan.Culture.Name + ", " + clan.Kingdom.Name + ").");
                ChangeOwnerOfSettlementAction.ApplyByGift(town, clan.Leader);
                return;
            }

            Wrong("no town to give to a clan of another culture");
        }

        /// <summary>Every tick while the days run, until the town has changed culture (within six hours) or not.</summary>
        private static void WatchConquest()
        {
            if (_conquered == null || _conquestOver) return;
            var hours = (CampaignTime.Now.ToDays - _givenAt) * 24;
            if (_conquered.Culture?.StringId != _newCulture)
            {
                if (hours <= 6) return;
                _conquestOver = true;
                Wrong(_conquered.Name + " didn't change culture within six hours of the conquest");
                return;
            }

            _conquestOver = true;
            var after = RecruitsAround(_conquered, out var room);
            var text = _conquered.Name + " changed culture " + hours.ToString("0.0", System.Globalization.CultureInfo.InvariantCulture) + " hours after the conquest, with " + after +
                       " recruits (" + _recruitsBefore + " before, room for " + room + ")";
            if (after < Math.Min(_recruitsBefore, room)) Wrong(text + "; recruits were lost");
            else Log.Info("[autotest] conquest check: " + text + ". As it should be.");
        }

        private static int RecruitsAround(Settlement fortification, out int room)
        {
            var places = new List<Settlement> { fortification };
            if (fortification.BoundVillages != null) places.AddRange(fortification.BoundVillages.Select(v => v.Settlement));
            var slots = RecruitSlotsState.SlotCount;
            var filled = 0;
            room = 0;
            foreach (var notable in places.SelectMany(p => p.Notables).Where(n => CastleRecruits.CanHoldRecruits(n) && n.VolunteerTypes != null))
            {
                filled += notable.VolunteerTypes.Count(t => t != null);
                room += Math.Min(notable.VolunteerTypes.Length, slots);
            }

            return filled;
        }

        // ------------------------------------------------------------------ forced recruits (both worlds)

        private static void CheckForced()
        {
            if (!ForcedRecruitsState.On)
            {
                Log.Info("[autotest] forced recruits check: switched off in this game's settings.");
                return;
            }

            if (!ForcedRecruitsGamePatch.Applied) Wrong("the game's forced-volunteers consequence isn't patched");
            if (NetworkRole.CoopEnabled && !CoopForcedRecruitsPatch.Applied) Wrong("Coop's forced-volunteers outcome isn't patched");
            var village = Settlement.All.Where(s => s.IsVillage && s.Village.VillageState == Village.VillageStates.Normal && !ForcedRecruitsState.Ledger.LastDay(s.StringId).HasValue)
                .OrderByDescending(s => s.Village.Hearth).FirstOrDefault();
            if (village == null)
            {
                Wrong("no village to force recruits from");
                return;
            }

            var party = MobileParty.MainParty;
            var full = ForcedRecruitsState.FullCount(village, party);
            var refill = ForcedRecruitsState.RefillDays;
            var share = ForcedRecruits.Allowed(full, 10, refill);
            var steps = new List<string>();
            try
            {
                Step(steps, "the first time", ForcedRecruitsState.Take(village, full, "autotest"), full);
                var shut = Option(village, party);
                if (shut.IsEnabled || !(shut.Tooltip?.ToString() ?? string.Empty).Contains("has none to give now")) Wrong("the option to force recruits is open right after " + village.Name + " gave: " + shut.Tooltip);
                ForcedRecruitsState.Ledger.Put(village.StringId, ForcedRecruitsState.Today - 10);
                var open = Option(village, party);
                var line = "can give " + share + " of its " + full + " recruits";
                if (share >= 1 && (!open.IsEnabled || !(open.Tooltip?.ToString() ?? string.Empty).Contains(line))) Wrong("ten days later the option doesn't say it " + line + ": " + open.Tooltip);
                Step(steps, "ten days later", ForcedRecruitsState.Take(village, full, "autotest"), share);
                ForcedRecruitsState.Ledger.Put(village.StringId, ForcedRecruitsState.Today - refill);
                Step(steps, "a year later", ForcedRecruitsState.Take(village, full, "autotest"), full);
            }
            finally
            {
                ForcedRecruitsState.Ledger.Put(village.StringId, null);
            }

            Log.Info("[autotest] forced recruits check at " + village.Name + " (hearth " + village.Village.Hearth.ToString("0") + "): " + string.Join(", ", steps) + "; the option greyed out in between. As it should be.");
        }

        private static void Step(List<string> steps, string when, int given, int expected)
        {
            if (given != expected) Wrong("forced recruits " + when + ": " + given + ", not " + expected);
            steps.Add(when + " " + given);
        }

        private static MenuCallbackArgs Option(Settlement village, MobileParty party)
        {
            var args = new MenuCallbackArgs((MenuContext)null, null);
            ForcedRecruitsConditionPatch.Judge(args, village, party);
            return args;
        }
    }
}
