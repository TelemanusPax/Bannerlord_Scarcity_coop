using System;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// A co-op client's side of the skill tree. The window's level buttons, "Spend automatically" and perk "Take"
    /// buttons become a request tag sent through Coop's chat (direct channel, no recipient: only the server's hook
    /// takes it); nothing is ever spent or picked on the client. The host answers with a system chat line starting
    /// with "Skill tree: ", which is shown in the window; the new levels, XP and perks arrive through Coop's normal
    /// sync and the window refreshes when they change. One request at a time (or until <see cref="AnswerTimeout"/>
    /// passes). When the host says requests are off, or Coop's own router bounces the request because the host has no
    /// hook, the window turns read-only for the rest of the session.
    /// </summary>
    internal static class SkillRequestClient
    {
        internal static readonly TimeSpan AnswerTimeout = TimeSpan.FromSeconds(10);

        /// <summary>
        /// Coop's answers (v0.1.8 and v0.1.9) to a direct message without a recipient that no hook took: what our request gets from
        /// a host without the hook (the chat box sends direct messages to a chosen player, so it rarely gets them).
        /// Only counted while a request waits.
        /// </summary>
        private static readonly string[] CoopBounces =
        {
            "Choose a player before sending a direct message.",
            "That chat channel is not available."
        };

        private static bool _waiting;
        private static DateTime _sentAt;
        private static string _refusal;

        internal static void Reset()
        {
            _waiting = false;
            _sentAt = DateTime.MinValue;
            _refusal = null;
        }

        /// <summary>The host turned requests down for this session (its note), or null.</summary>
        internal static string Refusal => _refusal;

        internal static bool HostRefused => _refusal != null;

        /// <summary>A request is on its way and unanswered (for at most <see cref="AnswerTimeout"/>).</summary>
        internal static bool Waiting => _waiting;

        /// <summary>
        /// This co-op client spends by sending requests: players may spend by hand (<see cref="CoopSkillSpending"/>)
        /// and Coop's chat can carry them (send path resolved, local controller id known).
        /// </summary>
        internal static bool Active
        {
            get
            {
                if (!NetworkRole.IsCoopClient || !CoopSkillSpending.ManualAllowed || !CoopChat.ClientReady) return false;
                try
                {
                    return !string.IsNullOrEmpty(CoopChat.LocalControllerId());
                }
                catch (Exception ex)
                {
                    CoopChat.ErrorOnce("skill tree requests: local controller id", ex, SkillRequestServer.FeatureId);
                    return false;
                }
            }
        }

        /// <summary>Note for a co-op client whose host leaves pools to the players but which can't send requests.</summary>
        internal const string CannotSendText =
            "Your game can't send spending requests to the host right now (Coop's chat isn't ready; see the Scarcity & Steel log).";

        /// <summary>
        /// Whether the local player may ask to spend this hero's pool: the pool is on, and the hero is their own
        /// character or a hero of their clan that no other player plays (the host checks the same, and the cost, again).
        /// </summary>
        internal static bool CanRequest(Hero hero, out string reason)
        {
            if (!Settings.On(K.SkillsPool) && hero?.HeroDeveloper != null && hero.IsAlive)
            {
                reason = "The skill XP pool is switched off in the settings.";
                return false;
            }

            return MayDevelop(hero, "spend this pool", out reason);
        }

        /// <summary>Whether the local player may ask for a perk for this hero (same ownership rules; no pool needed).</summary>
        internal static bool CanRequestPerk(Hero hero, out string reason) => MayDevelop(hero, "pick its perks", out reason);

        private static bool MayDevelop(Hero hero, string what, out string reason)
        {
            reason = null;
            if (hero?.HeroDeveloper == null || !hero.IsAlive)
            {
                reason = "No hero selected.";
                return false;
            }

            string local, controller;
            try
            {
                local = CoopChat.LocalControllerId();
                controller = CoopChat.ControllerOf(hero);
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce("skill tree requests: player registry", ex, SkillRequestServer.FeatureId);
                reason = CannotSendText;
                return false;
            }

            var own = hero == Hero.MainHero || (controller != null && controller == local);
            if (!own && controller != null)
            {
                reason = "Another player plays " + hero.Name + "; only they can " + what + ".";
                return false;
            }

            // The local hero's current clan: after Coop's "join clan" Clan.PlayerClan names the old one until the
            // player rejoins (CO23).
            var clan = Hero.MainHero?.Clan ?? Clan.PlayerClan;
            if (!own && (clan == null || hero.Clan != clan))
            {
                reason = "Only your own clan's heroes can be developed here.";
                return false;
            }

            if (!SkillRequests.IsSafeId(hero.StringId))
            {
                reason = "This character's id can't be sent to the host, so it can't be developed from here.";
                return false;
            }

            return true;
        }

        /// <summary>Sends a request. False (with the reason) if it can't be sent now.</summary>
        internal static bool Send(SkillSpendRequest request, out string problem)
        {
            problem = null;
            if (_waiting)
            {
                problem = "Waiting for the host's answer to the last request.";
                return false;
            }

            var tag = SkillRequests.FormatTag(request);
            if (tag == null)
            {
                problem = "That request can't be sent (unusual character, skill or perk id).";
                return false;
            }

            if (!CoopChat.TrySendToServer(tag))
            {
                problem = "The request couldn't be sent: Coop's chat isn't ready.";
                return false;
            }

            _waiting = true;
            _sentAt = DateTime.UtcNow;
            Log.Debug("[" + SkillRequestServer.FeatureId + "] sent " + tag + ".");
            return true;
        }

        /// <summary>
        /// Coop's ChatService.Receive (client, game thread), before the chat box shows the line. The host's answers
        /// ("Skill tree: ...") go to the window; a bounce from Coop's own router while a request is waiting means the
        /// host has no hook: requests stop for the session and the bounce line is replaced by an explanation.
        /// </summary>
        internal static void OnReceive(object[] args)
        {
            var message = args == null || args.Length == 0 ? null : args[0];
            if (message == null || !CoopChat.IsSystemMessage(message)) return;
            var text = CoopChat.ChatText(message);
            if (string.IsNullOrEmpty(text)) return;

            if (SkillRequests.IsNote(text))
            {
                _waiting = false;
                if (SkillRequests.ClosesRequests(text)) Close(text, "the host answered \"" + text + "\"");
                SkillTreeVM.ShowHostAnswer(text);
                return;
            }

            if (!_waiting || Array.IndexOf(CoopBounces, text.Trim()) < 0) return;
            _waiting = false;
            Close(SkillRequests.HostIgnoredText, "Coop's own router answered \"" + text + "\" (the host's chat hook isn't running)");
            args[0] = CoopChat.WithChatText(message, SkillRequests.HostIgnoredText);
            SkillTreeVM.ShowHostAnswer(SkillRequests.HostIgnoredText);
        }

        /// <summary>Every frame on a co-op client: answer timeout, and the open window's refresh when synced values change.</summary>
        internal static void Tick()
        {
            try
            {
                if (_waiting && DateTime.UtcNow - _sentAt >= AnswerTimeout)
                {
                    _waiting = false;
                    SkillTreeVM.ShowHostAnswer(null);
                }

                SkillTreeVM.RefreshOpenIfChanged();
            }
            catch (Exception ex)
            {
                CoopChat.ErrorOnce("skill tree requests tick", ex, SkillRequestServer.FeatureId);
            }
        }

        private static void Close(string note, string why)
        {
            if (_refusal == null) Log.Warn("[" + SkillRequestServer.FeatureId + "] skill tree requests are off for this session: " + why + ".");
            _refusal = note;
        }
    }
}
