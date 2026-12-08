using System;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// The authority's side of co-op manual spending. A player's request arrives as a tagged chat message
    /// (<see cref="SkillRequests"/>) at Coop's ServerChatHandler.RouteMessage (game thread); the one prefix there
    /// (ServerChatRoutePatch, shared with the recruiting-rights messages) hands it here first. The request is checked
    /// against the game: the sender plays the hero, or the hero belongs to the sender's player clan and no other player
    /// plays it; the hero pools XP; the skill exists and the pool pays for its next level (<see cref="SkillPool"/>
    /// maths). It is then spent with the calls the single-player Skill pool window makes
    /// (<see cref="SkillPoolService.TryRaise"/>, <see cref="SkillPoolService.AutoInvest"/>), which write the vanilla
    /// HeroDeveloper data Coop replicates like any level-up. The sender always gets a system chat line with the result
    /// or the problem, every request is logged on one line, and the request itself is never routed to anyone.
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
                CoopChat.ErrorOnce("RouteMessage: skill pool request", ex, FeatureId);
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
            var skill = request.IsAuto ? null : FindSkill(request.SkillId);
            var heroName = hero?.Name?.ToString();
            var skillName = skill?.Name?.ToString();
            var problem = SkillRequests.Check(request, Facts(request, hero, sender));
            if (problem != SkillRequestProblem.None)
            {
                Refuse(handler, peer, sender, Describe(request), problem, heroName, skillName);
                return;
            }

            if (request.IsAuto) SpendAutomatically(handler, peer, sender, hero, heroName);
            else Raise(handler, peer, sender, hero, skill, request.Levels, heroName, skillName);
        }

        private static SkillRequestFacts Facts(SkillSpendRequest request, Hero hero, string sender)
        {
            var heroController = hero == null ? null : CoopChat.ControllerOf(hero);
            var clanController = hero?.Clan == null ? null : CoopChat.ControllerOfClan(hero.Clan);
            var facts = new SkillRequestFacts
            {
                RequestsOn = Settings.On(K.SkillsPoolCoopRequests),
                PoolOn = Settings.On(K.SkillsPool),
                CanSpend = NetworkRole.IsAuthority && SkillPoolService.Available,
                HeroFound = hero != null && hero.IsAlive && hero.HeroDeveloper != null,
                SenderPlaysHero = heroController != null && heroController == sender,
                HeroIsOtherPlayer = heroController != null && heroController != sender,
                SenderLeadsHeroClan = clanController != null && clanController == sender,
                HeroPooled = hero != null && PlayerHeroes.IsPlayerLike(hero)
            };
            if (!facts.HeroFound) return facts;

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
            => request.IsAuto
                ? "automatic spending for " + request.HeroId
                : request.SkillId + " +" + request.Levels.ToString(CultureInfo.InvariantCulture) + " for " + request.HeroId;

        private static string PoolLeft(Hero hero)
            => SkillPoolService.PoolOf(hero).ToString("N0", CultureInfo.InvariantCulture);
    }
}
