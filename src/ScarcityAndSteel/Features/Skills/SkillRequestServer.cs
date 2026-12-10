using System;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// The authority's side of the co-op skill tree. A player's request arrives as a tagged chat message
    /// (<see cref="SkillRequests"/>) at Coop's ServerChatHandler.RouteMessage (game thread); the one prefix there
    /// (ServerChatRoutePatch, shared with the recruiting-rights messages) hands it here first. The request is checked
    /// against the game: the sender plays the hero, or the hero belongs to the sender's player clan and no other player
    /// plays it; for spending the hero pools XP, the skill exists and the pool pays for its next level
    /// (<see cref="SkillPool"/> maths); for a perk the hero's level in the perk's skill reaches it, the other perk of
    /// the pair is not taken and the tier below has a pick (<see cref="SkillTree.CheckPick"/>, the window's own rule).
    /// It is then applied with the calls the single-player skill tree makes (<see cref="SkillPoolService.TryRaise"/>,
    /// <see cref="SkillPoolService.AutoInvest"/>, <see cref="SkillPerks.TryPick"/>), which write the vanilla
    /// HeroDeveloper data Coop replicates like any level-up or perk. The sender always gets a system chat line with the
    /// result or the problem, every request is logged on one line, and the request itself is never routed to anyone.
    /// </summary>
    internal static class SkillRequestServer
    {
        internal const string FeatureId = "skills.pool.requests";

        private static bool _routerChecked;
        private static bool _routerPatched;

        /// <summary>
        /// Coop's chat router carries the mod's prefix in this process and the pool can be spent. On the server this
        /// decides whether players spend by hand; on a client (same Coop and mod build as the host) it tells what the
        /// host runs.
        /// </summary>
        internal static bool HookReady => CoopChat.ServerHooked && RouterPatched() && SkillPoolService.Available;

        /// <summary>The router's prefix really is installed (Harmony's own record; checked once after module load).</summary>
        internal static bool RouterPatched()
        {
            if (_routerChecked) return _routerPatched;
            _routerChecked = true;
            try
            {
                var method = CoopChat.RouteMessageMethod;
                var info = method == null ? null : Harmony.GetPatchInfo(method);
                _routerPatched = info != null && info.Prefixes.Any(p => p.owner == FeatureHost.HarmonyId);
                if (CoopChat.ServerHooked && !_routerPatched)
                    Log.Warn("[" + FeatureId + "] Coop's chat router was found but the mod's prefix isn't installed (see the Harmony lines above); "
                             + "in co-op the host spends every skill pool automatically.");
            }
            catch (Exception ex)
            {
                _routerPatched = false;
                Log.Error(FeatureId, ex, "checking the chat router patch");
            }

            return _routerPatched;
        }

        /// <summary>
        /// Null when the message carries no skill pool request (the next handler decides). Otherwise the request was
        /// handled here and false is returned, so Coop routes nothing. Never throws.
        /// </summary>
        internal static bool? Route(object handler, object[] args)
        {
            string text;
            try
            {
                text = args == null || args.Length < 2 || args[1] == null ? null : CoopChat.SendText(args[1]);
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce("RouteMessage: reading a chat message", ex, FeatureId);
                return null;
            }

            if (!SkillRequests.MightContainRequest(text)) return null;
            try
            {
                Handle(handler, args[0], text);
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce("RouteMessage: skill tree request", ex, FeatureId);
            }

            return false;
        }

        private static void Handle(object handler, object peer, string text)
        {
            var sender = CoopChat.SenderController(handler, peer);
            if (string.IsNullOrEmpty(sender))
            {
                // Coop ignores messages from unregistered peers too; nobody to answer.
                Log.Debug("[" + FeatureId + "] ignored a skill pool request from an unregistered peer.");
                return;
            }

            if (!SkillRequests.TryParse(text, out var request))
            {
                Refuse(handler, peer, sender, "an unreadable request",
                    Settings.On(K.SkillsPoolCoopRequests) ? SkillRequestProblem.Unreadable : SkillRequestProblem.RequestsOff, null, null);
                return;
            }

            var hero = Hero.Find(request.HeroId);
            var perk = request.IsPerk ? SkillPerks.Find(request.PerkId) : null;
            var skill = request.IsAuto || request.IsPerk ? null : FindSkill(request.SkillId);
            var heroName = hero?.Name?.ToString();
            // For perk problems the note names the perk where it names the skill otherwise.
            var skillName = request.IsPerk ? perk?.Name?.ToString() : skill?.Name?.ToString();
            var problem = SkillRequests.Check(request, Facts(request, hero, perk, sender));
            if (problem != SkillRequestProblem.None)
            {
                Refuse(handler, peer, sender, Describe(request), problem, heroName, skillName);
                return;
            }

            if (request.IsSecondPerk) PickSecondPerk(handler, peer, sender, hero, perk, request.Cost, heroName);
            else if (request.IsPerk) PickPerk(handler, peer, sender, hero, perk, heroName);
            else if (request.IsAuto) SpendAutomatically(handler, peer, sender, hero, heroName);
            else Raise(handler, peer, sender, hero, skill, request.Levels, heroName, skillName);
        }

        private static SkillRequestFacts Facts(SkillSpendRequest request, Hero hero, PerkObject perk, string sender)
        {
            var heroController = hero == null ? null : CoopChat.ControllerOf(hero);
            var clanController = hero?.Clan == null ? null : CoopChat.ControllerOfClan(hero.Clan);
            var senderHero = CoopChat.HeroOfController(sender);
            var facts = new SkillRequestFacts
            {
                RequestsOn = Settings.On(K.SkillsPoolCoopRequests),
                PoolOn = Settings.On(K.SkillsPool),
                CanSpend = NetworkRole.IsAuthority && SkillPoolService.Available,
                CanPickPerks = NetworkRole.IsAuthority,
                SecondPerksOn = Settings.On(K.SkillsTreeBothPerks),
                HeroFound = hero != null && hero.IsAlive && hero.HeroDeveloper != null,
                SenderPlaysHero = heroController != null && heroController == sender,
                HeroIsOtherPlayer = heroController != null && heroController != sender,
                SenderLeadsHeroClan = clanController != null && clanController == sender,
                SenderInHeroClan = hero?.Clan != null && senderHero?.Clan == hero.Clan,
                HeroPooled = hero != null && PlayerHeroes.IsPlayerLike(hero)
            };
            if (!facts.HeroFound) return facts;
            if (request.IsPerk)
            {
                if (perk?.Skill == null) return facts;
                var tiers = SkillPerks.TiersOf(perk.Skill);
                facts = SkillRequests.WithPerkFacts(facts, request, tiers, hero.GetSkillValue(perk.Skill), SkillPerks.PickedBy(hero));
                if (!request.IsSecondPerk) return facts;
                return SkillRequests.WithSecondPerkPrice(facts, request, tiers, SkillPoolService.ReadSlots(hero, SkillPoolService.AllSkills()),
                    SkillPoolService.Curve(), Settings.Int(K.SkillsTreeSecondPerkPercent));
            }

            var slots = SkillPoolService.ReadSlots(hero, SkillPoolService.AllSkills());
            return SkillRequests.WithPoolFacts(facts, request, slots, SkillPoolService.Curve(),
                SnsCharacterDevelopmentModel.CurrentMaxLevel(), SkillPoolService.CurrentAutoMode());
        }

        private static void Raise(object handler, object peer, string sender, Hero hero, SkillObject skill, int levels, string heroName, string skillName)
        {
            var before = hero.GetSkillValue(skill);
            var raised = SkillPoolService.TryRaise(hero, skill, levels, out var reason);
            if (raised <= 0)
            {
                Log.Info("[" + FeatureId + "] " + sender + ": nothing spent on " + skill.StringId + " +" + levels + " for " + hero.StringId
                         + " (" + reason + ").");
                Note(handler, peer, SkillRequests.NotePrefix + (string.IsNullOrEmpty(reason) ? "nothing was spent." : reason));
                return;
            }

            var now = hero.GetSkillValue(skill);
            Log.Info("[" + FeatureId + "] " + sender + " spent " + hero.StringId + "'s pool: " + skill.StringId + " +" + raised
                     + " (" + before + " -> " + now + "), " + PoolLeft(hero) + " XP left.");
            Note(handler, peer, SkillRequests.RaisedText(heroName, skillName, raised, now));
        }

        private static void PickPerk(object handler, object peer, string sender, Hero hero, PerkObject perk, string heroName)
        {
            var perkName = perk.Name?.ToString();
            if (!SkillPerks.TryPick(hero, perk, out var reason))
            {
                Log.Info("[" + FeatureId + "] " + sender + ": perk " + perk.StringId + " not picked for " + hero.StringId + " (" + reason + ").");
                Note(handler, peer, SkillRequests.NotePrefix + (string.IsNullOrEmpty(reason) ? "nothing was picked." : reason));
                return;
            }

            Log.Info("[" + FeatureId + "] " + sender + " picked perk " + perk.StringId + " (" + perk.Skill?.StringId + " "
                     + ((int)perk.RequiredSkillValue).ToString(CultureInfo.InvariantCulture) + ") for " + hero.StringId + ".");
            Note(handler, peer, SkillRequests.PerkPickedText(heroName, perkName));
        }

        private static void PickSecondPerk(object handler, object peer, string sender, Hero hero, PerkObject perk, long offered, string heroName)
        {
            var perkName = perk.Name?.ToString();
            if (!SkillPerks.TryPickSecond(hero, perk, offered, out var cost, out var reason))
            {
                Log.Info("[" + FeatureId + "] " + sender + ": second perk " + perk.StringId + " not taken for " + hero.StringId + " (" + reason + ").");
                Note(handler, peer, SkillRequests.NotePrefix + (string.IsNullOrEmpty(reason) ? "nothing was taken." : reason));
                return;
            }

            Log.Info("[" + FeatureId + "] " + sender + " took perk " + perk.StringId + " as a second perk for " + hero.StringId + " ("
                     + cost.ToString(CultureInfo.InvariantCulture) + " XP), " + PoolLeft(hero) + " XP left.");
            Note(handler, peer, SkillRequests.SecondPerkPickedText(heroName, perkName, cost));
        }

        private static void SpendAutomatically(object handler, object peer, string sender, Hero hero, string heroName)
        {
            var raised = SkillPoolService.AutoInvest(hero, true);
            if (raised <= 0)
            {
                Log.Info("[" + FeatureId + "] " + sender + ": nothing spent automatically for " + hero.StringId + ".");
                Note(handler, peer, SkillRequests.ProblemText(SkillRequestProblem.NothingToSpend, heroName));
                return;
            }

            Log.Info("[" + FeatureId + "] " + sender + " spent " + hero.StringId + "'s pool automatically: " + raised + " level(s), "
                     + PoolLeft(hero) + " XP left.");
            Note(handler, peer, SkillRequests.AutoSpentText(heroName, raised));
        }

        private static void Refuse(object handler, object peer, string sender, string what, SkillRequestProblem problem, string heroName, string skillName)
        {
            Log.Info("[" + FeatureId + "] refused " + what + " from " + sender + ": " + problem + ".");
            Note(handler, peer, SkillRequests.ProblemText(problem, heroName, skillName));
        }

        /// <summary>A system line to the sender only, without a recipient (Coop then opens no direct-chat tab).</summary>
        private static void Note(object handler, object peer, string text)
            => CoopChat.SendSystemNote(handler, peer, string.Empty, text, FeatureId);

        private static SkillObject FindSkill(string skillId)
        {
            foreach (var skill in SkillPoolService.AllSkills())
            {
                if (skill != null && string.Equals(skill.StringId, skillId, StringComparison.Ordinal)) return skill;
            }

            return null;
        }

        private static string Describe(SkillSpendRequest request)
        {
            if (request.IsSecondPerk)
                return "second perk " + request.PerkId + " (up to " + request.Cost.ToString(CultureInfo.InvariantCulture) + " XP) for " + request.HeroId;
            if (request.IsPerk) return "perk " + request.PerkId + " for " + request.HeroId;
            return request.IsAuto
                ? "automatic spending for " + request.HeroId
                : request.SkillId + " +" + request.Levels.ToString(CultureInfo.InvariantCulture) + " for " + request.HeroId;
        }

        private static string PoolLeft(Hero hero)
            => SkillPoolService.PoolOf(hero).ToString("N0", CultureInfo.InvariantCulture);
    }
}
