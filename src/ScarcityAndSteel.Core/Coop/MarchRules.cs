using System;

namespace ScarcityAndSteel.Core.Coop
{
    /// <summary>The one thing the follower's game does on a march check (docs/features/coop.md, CO13-CO17).</summary>
    public enum MarchAction
    {
        /// <summary>Nothing this check (marching already, busy, or waiting for the player's order to finish).</summary>
        None = 0,

        /// <summary>Order our party to follow the leader's party: the call the game's own follow click makes.</summary>
        Escort = 1,

        /// <summary>Order our party to the leader's field battle: the call a click on that battle makes (once per battle).</summary>
        JoinBattle = 2,

        /// <summary>The leader went into a town, castle or village: stop where we are (the call a click on our own party makes).</summary>
        WaitOutside = 3,

        /// <summary>The player's own order is running: the march is paused until it is done.</summary>
        Pause = 4,

        /// <summary>End the march; <see cref="MarchDecision.Reason"/> says why.</summary>
        Stop = 5
    }

    /// <summary>Why a march ends.</summary>
    public enum MarchStopReason
    {
        None = 0,

        /// <summary>This game is no longer a co-op client (the session ended).</summary>
        SessionEnded = 1,

        /// <summary>coop.march.enabled was turned off.</summary>
        FeatureOff = 2,

        /// <summary>The leader is dead, captured, no longer a player, or has no active party.</summary>
        LeaderGone = 3,

        /// <summary>Our faction and the leader's are at war.</summary>
        AtWar = 4,

        /// <summary>The leader's party is in an army.</summary>
        LeaderInArmy = 5,

        /// <summary>The leader's party is in a siege.</summary>
        LeaderInSiege = 6,

        /// <summary>Our own party is in an army.</summary>
        OwnPartyInArmy = 7,

        /// <summary>The player chose "I will go my own way now." (or typed the stop command).</summary>
        PlayerChoice = 8,

        /// <summary>The leader's party follows ours: two parties following each other would stand still.</summary>
        LeaderFollowsUs = 9
    }

    /// <summary>What the follower's game sees on one check. Filled by the game side; no game types here.</summary>
    public sealed class MarchFacts
    {
        public bool CoopClient { get; set; }
        public bool FeatureOn { get; set; }

        /// <summary>The leader is alive, still a human player and leads an active party.</summary>
        public bool LeaderPresent { get; set; }

        public bool AtWar { get; set; }
        public bool LeaderInArmy { get; set; }
        public bool LeaderInSiege { get; set; }
        public bool OwnPartyInArmy { get; set; }

        /// <summary>
        /// Our party may not be given orders now: it is in a map event, an encounter, a settlement, a conversation, a
        /// menu, a siege or a mission, or is inactive.
        /// </summary>
        public bool Busy { get; set; }

        /// <summary>Our party's order is "follow the leader's party".</summary>
        public bool EscortingLeader { get; set; }

        /// <summary>Our party's order is "go to the leader's party" and the march gave it (to join a battle).</summary>
        public bool OurEngageOrder { get; set; }

        /// <summary>Our party has nothing to do: holding, or its order is done.</summary>
        public bool Idle { get; set; }

        /// <summary>Real seconds our party has been idle while the campaign was running.</summary>
        public double IdleSeconds { get; set; }

        /// <summary>coop.march.resume_seconds.</summary>
        public double ResumeSeconds { get; set; }

        /// <summary>The leader's party is inside a settlement.</summary>
        public bool LeaderInSettlement { get; set; }

        /// <summary>Our party could walk (or sail) to the leader's party as a click there would.</summary>
        public bool CanReachLeader { get; set; }

        /// <summary>coop.march.join_battles.</summary>
        public bool JoinBattlesOn { get; set; }

        /// <summary>The leader's party is in a field battle on land.</summary>
        public bool LeaderInFieldBattle { get; set; }

        /// <summary>The march already sent our party to this battle once.</summary>
        public bool BattleAlreadyTried { get; set; }

        /// <summary>The leader's party follows ours (its order is "follow" with our party as the target).</summary>
        public bool LeaderFollowsUs { get; set; }

        /// <summary>
        /// When both parties follow each other, ours is the one that lets go. Both games decide it the same way (the
        /// player whose hero id sorts later lets go), so exactly one of the two marches ends.
        /// </summary>
        public bool YieldsOnMutualFollow { get; set; }

        /// <summary>Map distance from our party to the leader's.</summary>
        public double Distance { get; set; }

        /// <summary>coop.march.join_distance.</summary>
        public double JoinDistance { get; set; }
    }

    /// <summary>The action of one check and, for <see cref="MarchAction.Stop"/>, why.</summary>
    public readonly struct MarchDecision
    {
        public MarchDecision(MarchAction action, MarchStopReason reason = MarchStopReason.None)
        {
            Action = action;
            Reason = action == MarchAction.Stop ? reason : MarchStopReason.None;
        }

        public MarchAction Action { get; }
        public MarchStopReason Reason { get; }

        public static MarchDecision None => new MarchDecision(MarchAction.None);

        public static MarchDecision Stop(MarchStopReason reason) => new MarchDecision(MarchAction.Stop, reason);

        public override string ToString() => Action == MarchAction.Stop ? "Stop(" + Reason + ")" : Action.ToString();
    }

    /// <summary>
    /// The march rules (pure): facts in, one action out. Stop conditions come first, then nothing while our party is
    /// busy, then the battle, then keeping or resuming the follow order. Orders the march gives are only ever the calls
    /// the player's own clicks make for their own party.
    /// </summary>
    public static class MarchRules
    {
        public static MarchDecision Decide(MarchFacts f)
        {
            if (f == null) return MarchDecision.None;
            if (!f.CoopClient) return MarchDecision.Stop(MarchStopReason.SessionEnded);
            if (!f.FeatureOn) return MarchDecision.Stop(MarchStopReason.FeatureOff);
            if (!f.LeaderPresent) return MarchDecision.Stop(MarchStopReason.LeaderGone);
            if (f.AtWar) return MarchDecision.Stop(MarchStopReason.AtWar);
            if (f.LeaderInArmy) return MarchDecision.Stop(MarchStopReason.LeaderInArmy);
            if (f.LeaderInSiege) return MarchDecision.Stop(MarchStopReason.LeaderInSiege);
            if (f.OwnPartyInArmy) return MarchDecision.Stop(MarchStopReason.OwnPartyInArmy);

            // Two parties following each other would stand still: a march that isn't following yet gives way to the
            // leader's own follow order; when both already follow each other, one player gives way (the same one in
            // both games).
            if (f.LeaderFollowsUs && (!f.EscortingLeader || f.YieldsOnMutualFollow))
                return MarchDecision.Stop(MarchStopReason.LeaderFollowsUs);

            // Never an order while the party is in a battle, encounter, settlement, conversation, menu or siege.
            if (f.Busy) return MarchDecision.None;

            if (f.LeaderInFieldBattle)
            {
                if (f.OurEngageOrder) return MarchDecision.None; // on the way; the encounter opens the join menu

                // Only while the march itself runs (following, or idle past the resume delay): an order of the
                // player's own comes first and pauses the march, battle or not.
                if (ShouldJoin(f) && (f.EscortingLeader || (f.Idle && f.IdleSeconds >= f.ResumeSeconds)))
                    return new MarchDecision(MarchAction.JoinBattle);
            }
            else if (f.OurEngageOrder)
            {
                // The battle is over before we arrived: going to the leader's party now would open a conversation.
                return new MarchDecision(f.CanReachLeader && !f.LeaderInSettlement ? MarchAction.Escort : MarchAction.WaitOutside);
            }

            if (f.EscortingLeader)
                return f.LeaderInSettlement ? new MarchDecision(MarchAction.WaitOutside) : MarchDecision.None;

            if (f.Idle)
            {
                if (f.LeaderInSettlement || !f.CanReachLeader) return MarchDecision.None;
                return f.IdleSeconds >= f.ResumeSeconds ? new MarchDecision(MarchAction.Escort) : MarchDecision.None;
            }

            return new MarchDecision(MarchAction.Pause);
        }

        /// <summary>Move to the leader's battle: switched on, not tried for this battle yet, close enough and reachable.</summary>
        public static bool ShouldJoin(MarchFacts f)
            => f != null && f.JoinBattlesOn && f.LeaderInFieldBattle && !f.BattleAlreadyTried && f.CanReachLeader
               && f.Distance >= 0 && f.Distance <= f.JoinDistance;

        // ---------------------------------------------------------------- texts

        public const string Tag = " (Scarcity & Steel)";

        /// <summary>Typed in Coop's chat box by the follower: stops the march wherever the leader is.</summary>
        public const string StopCommand = "!march stop";

        /// <summary>
        /// The follower's chat line is the stop command ("!march stop", also "!march off" or "!unfollow"; any case,
        /// surrounding spaces ignored, one or more spaces between the words).
        /// </summary>
        public static bool IsStopCommand(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return false;
            var words = text.Trim().ToLowerInvariant().Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 1) return words[0] == "!unfollow";
            return words.Length == 2 && words[0] == "!march" && (words[1] == "stop" || words[1] == "off");
        }

        /// <summary>
        /// Answer to the stop command when no march runs here (also what the leader sees: only the player who follows
        /// can end a march).
        /// </summary>
        public static string NotMarching
            => "You are not following anyone's party. A march is ended by the player who follows: with " + StopCommand
               + " in the chat, or by talking to the leader again.";

        public static string OfferLine => "Let's march together: I will follow your party." + Tag;

        public static string LeaveLine => "I will go my own way now." + Tag;

        /// <param name="leader">The leader's name.</param>
        /// <param name="chatCommand">The stop command works in this game (Coop's chat box is hooked): name it.</param>
        public static string OfferReply(string leader, bool chatCommand = true)
            => "You will follow " + Name(leader) + "'s party when you leave this conversation. Any order you give pauses the "
               + "march; it resumes when that order is done. To stop, talk to " + Name(leader) + " again"
               + (chatCommand ? " or type " + StopCommand + " in the chat." : ".");

        public static string LeaveReply(string leader) => "You no longer follow " + Name(leader) + "'s party.";

        /// <summary>The plain direct chat line the follower's game sends to the leader.</summary>
        public static string LeaderNoticeStart(string follower) => Name(follower) + " marches with your party" + Tag;

        public static string LeaderNoticeStop(string follower) => Name(follower) + " goes their own way" + Tag;

        public static string Started(string leader, bool chatCommand = true)
            => "You march with " + Name(leader) + "'s party. Any order you give pauses the march; "
               + (chatCommand ? "type " + StopCommand + " in the chat to stop." : "talk to " + Name(leader) + " again to stop.");

        public static string Paused(string leader, bool chatCommand = true)
            => "March with " + Name(leader) + " paused: your own order comes first. It resumes when that order is done ("
               + (chatCommand ? StopCommand + " in the chat stops it)." : "talk to " + Name(leader) + " again to stop it).");

        /// <summary>
        /// After loading or rejoining, the party still had a follow order on another player's party (a march never
        /// outlives its session).
        /// </summary>
        public static string LeftoverReleased(string leader)
            => "Your party no longer follows " + Name(leader) + "'s party: a march together ends with the session. Talk to "
               + Name(leader) + " to march again.";

        public static string Resumed(string leader) => "You follow " + Name(leader) + "'s party again.";

        public static string Joining(string leader)
            => Name(leader) + " is in battle: your party moves there. Choose in the menu whether to join.";

        public static string Waiting(string leader, string settlement)
            => Name(leader) + " went into " + (string.IsNullOrEmpty(settlement) ? "a settlement" : settlement)
               + ": your party waits outside.";

        public static string Stopped(MarchStopReason reason, string leader)
        {
            var who = Name(leader);
            switch (reason)
            {
                case MarchStopReason.SessionEnded: return "March with " + who + " ended: the co-op session ended.";
                case MarchStopReason.FeatureOff: return "March with " + who + " ended: marching together is turned off in the settings.";
                case MarchStopReason.LeaderGone: return "March with " + who + " ended: their party is gone.";
                case MarchStopReason.AtWar: return "March with " + who + " ended: your factions are at war.";
                case MarchStopReason.LeaderInArmy: return "March with " + who + " ended: their party joined an army.";
                case MarchStopReason.LeaderInSiege: return "March with " + who + " ended: their party is in a siege.";
                case MarchStopReason.OwnPartyInArmy: return "March with " + who + " ended: your party is in an army.";
                case MarchStopReason.PlayerChoice: return "You go your own way and no longer follow " + who + "'s party.";
                case MarchStopReason.LeaderFollowsUs:
                    return "March with " + who + " ended: their party already follows yours, and two parties can't follow each other.";
                default: return "March with " + who + " ended.";
            }
        }

        /// <summary>
        /// A stop the leader should hear about: not when the session is gone, nor when the leader is (dead, captured or
        /// offline: Coop answers a line to an offline player with an error), nor when the leader follows us.
        /// </summary>
        public static bool TellsLeader(MarchStopReason reason)
            => reason != MarchStopReason.None && reason != MarchStopReason.SessionEnded && reason != MarchStopReason.LeaderGone
               && reason != MarchStopReason.LeaderFollowsUs;

        private static string Name(string name) => string.IsNullOrEmpty(name) ? "the other player" : name;
    }
}
