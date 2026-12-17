using System;

namespace ScarcityAndSteel.Core.Recruitment
{
    public enum RightsOutcome
    {
        Free = 0,
        Paid = 1,
        Refused = 2
    }

    public enum RightsRefusal
    {
        None = 0,
        /// <summary>A human player whose clan is below the minimum tier (towns and villages are closed to them).</summary>
        ClanTier = 1,
        /// <summary>The requester's realm is at war with the settlement's realm.</summary>
        AtWar = 2,
        /// <summary>The settlement's lord doesn't like the requester enough, even for a fee.</summary>
        Relation = 3,
        /// <summary>
        /// The settlement belongs to the other human player, who refused in-game (or, while they haven't decided,
        /// the partner policy is "never grant").
        /// </summary>
        PartnerRefuses = 4,
        /// <summary>The owner keeps this fief to their own clan (the Clan screen's Fiefs page, DECISIONS RE45).</summary>
        FiefClosed = 5,
        /// <summary>
        /// Middle-earth's rule (DECISIONS ME18): the requester is no lord of the settlement's realm and their relation with
        /// its lord is not above the line.
        /// </summary>
        NotRealmOrRelation = 6
    }

    /// <summary>Order matches the choice list of recruit.rights.partner_policy.</summary>
    public enum PartnerPolicy
    {
        RelationBased = 0,
        AlwaysGrant = 1,
        NeverGrant = 2
    }

    /// <summary>Facts about one recruiting request, read from synchronised game state.</summary>
    public struct RightsRequest
    {
        /// <summary>The requester is a human player (the clan-tier gate and partner policy apply).</summary>
        public bool RequesterIsPlayer;
        public int RequesterClanTier;
        /// <summary>The requester belongs to the clan that owns the settlement.</summary>
        public bool RequesterClanOwnsSettlement;
        /// <summary>The settlement has an owner clan with a living leader.</summary>
        public bool HasOwner;
        public bool AtWar;
        /// <summary>The settlement's lord is the other human player.</summary>
        public bool OwnerIsOtherPlayer;
        /// <summary>
        /// What the other human player decided in-game for this requester and settlement (settlement-specific
        /// answer, else their "all my fiefs" answer); <c>None</c> if they haven't.
        /// </summary>
        public PartnerDecision PartnerDecision;
        /// <summary>The settlement lord's relation with the requester.</summary>
        public int Relation;
        /// <summary>The owner keeps this fief to their own clan (<see cref="FiefRecruitingTable"/>).</summary>
        public bool ClosedByOwner;
        /// <summary>
        /// The requester's clan is a vassal or the ruler of the settlement's realm, not a mercenary in its service
        /// (Middle-earth's rule).
        /// </summary>
        public bool RequesterIsRealmMember;
        /// <summary>
        /// The owner, a human player, allows the requester by name, by clan or by realm (Middle-earth's list on the Clan
        /// screen's Fiefs page, <see cref="RecruitAllowTable"/>).
        /// </summary>
        public bool AllowedByOwner;
        /// <summary>
        /// Middle-earth: the relation of the ruler of the settlement's realm with the requester, when the ruler is someone
        /// other than the settlement's lord and the requester; a good relation with the realm counts like one with its lord.
        /// </summary>
        public int? RulerRelation;
    }

    /// <summary>The rule settings.</summary>
    public struct RightsRules
    {
        public int PlayerMinTier;
        public int FreeRelation;
        public int PaidRelation;
        /// <summary>Fee per recruit in percent of the recruit's price.</summary>
        public double FeePercent;
        /// <summary>What applies at the other human player's fiefs while they haven't decided in-game.</summary>
        public PartnerPolicy Partner;
        /// <summary>The other human player's in-game answers count (recruit.rights.partner_requests).</summary>
        public bool PartnerRequests;
        /// <summary>
        /// Middle-earth's simpler rule (DECISIONS ME18) instead of the relation bands: lords of the settlement's realm, and
        /// others whose relation with its lord is above <see cref="RealmRelation"/>; no fee, no clan tier, no partner policy.
        /// </summary>
        public bool Simple;
        /// <summary>Simple rule: the relation above which a lord lets those outside his realm recruit (recruit.rights.realm_relation).</summary>
        public int RealmRelation;

        /// <summary>The spec defaults (DECISIONS F2).</summary>
        public static RightsRules Defaults => new RightsRules
        {
            PlayerMinTier = 2,
            FreeRelation = 10,
            PaidRelation = -10,
            FeePercent = 100,
            Partner = PartnerPolicy.RelationBased,
            PartnerRequests = true,
            RealmRelation = 20
        };

        /// <summary>Middle-earth's defaults: the simple rule with relation above 20 (DECISIONS ME18).</summary>
        public static RightsRules MiddleEarthDefaults
        {
            get
            {
                var rules = Defaults;
                rules.Simple = true;
                return rules;
            }
        }
    }

    public struct RightsDecision
    {
        public RightsOutcome Outcome;
        public RightsRefusal Refusal;
        /// <summary>Fee as a fraction of the recruit price (only for <see cref="RightsOutcome.Paid"/>).</summary>
        public double FeeFraction;

        public bool CanRecruit => Outcome != RightsOutcome.Refused;

        public static RightsDecision Free() => new RightsDecision { Outcome = RightsOutcome.Free };

        public static RightsDecision Paid(double feeFraction)
            => feeFraction > 0
                ? new RightsDecision { Outcome = RightsOutcome.Paid, FeeFraction = feeFraction }
                : Free();

        public static RightsDecision Refused(RightsRefusal reason)
            => new RightsDecision { Outcome = RightsOutcome.Refused, Refusal = reason };

        public override string ToString()
            => Outcome == RightsOutcome.Paid ? "Paid(" + FeeFraction.ToString("0.##") + ")"
                : Outcome == RightsOutcome.Refused ? "Refused(" + Refusal + ")" : "Free";
    }

    /// <summary>
    /// Recruiting rights (spec 1). Who decides is the settlement's own lord (its owner clan's leader), never the
    /// faction leader unless that is the same person. Order of the rules:
    /// <list type="number">
    /// <item>the owner's clan always has rights at its own settlements;</item>
    /// <item>a fief its owner keeps to their own clan is closed to everybody else, except a human player the owner has
    ///   granted rights in-game;</item>
    /// <item>human players below the minimum clan tier can't recruit from towns or villages at all;</item>
    /// <item>a settlement without an owner has nobody to refuse;</item>
    /// <item>at war: refused;</item>
    /// <item>the other human player's settlement: their in-game answer (granted: free; refused: refused) when
    ///   answers count; with no answer, the partner policy, unless it is "relation based";</item>
    /// <item>relation at least the free threshold: free; at least the paid threshold: paid (fee to the lord);
    ///   otherwise refused.</item>
    /// </list>
    /// Middle-earth uses <see cref="DecideSimple"/> instead (<see cref="RightsRules.Simple"/>).
    /// </summary>
    public static class RecruitingRights
    {
        public static RightsDecision Decide(RightsRequest request, RightsRules rules)
        {
            if (rules.Simple) return DecideSimple(request, rules);
            if (request.RequesterClanOwnsSettlement) return RightsDecision.Free();
            if (IsClosedTo(request, rules)) return RightsDecision.Refused(RightsRefusal.FiefClosed);
            if (request.RequesterIsPlayer && request.RequesterClanTier < rules.PlayerMinTier)
                return RightsDecision.Refused(RightsRefusal.ClanTier);
            if (!request.HasOwner) return RightsDecision.Free();
            if (request.AtWar) return RightsDecision.Refused(RightsRefusal.AtWar);

            if (request.RequesterIsPlayer && request.OwnerIsOtherPlayer)
            {
                if (rules.PartnerRequests)
                {
                    if (request.PartnerDecision == PartnerDecision.Granted) return RightsDecision.Free();
                    if (request.PartnerDecision == PartnerDecision.Refused) return RightsDecision.Refused(RightsRefusal.PartnerRefuses);
                }

                if (rules.Partner == PartnerPolicy.AlwaysGrant) return RightsDecision.Free();
                if (rules.Partner == PartnerPolicy.NeverGrant) return RightsDecision.Refused(RightsRefusal.PartnerRefuses);
            }

            if (request.Relation >= rules.FreeRelation) return RightsDecision.Free();
            if (request.Relation >= rules.PaidRelation) return RightsDecision.Paid(Math.Max(0, rules.FeePercent) / 100.0);
            return RightsDecision.Refused(RightsRefusal.Relation);
        }

        /// <summary>
        /// Middle-earth's rule (DECISIONS ME18), the same for players and AI lords, never a fee:
        /// <list type="number">
        /// <item>the owner's clan always recruits at its own settlements, and a settlement without an owner refuses nobody;</item>
        /// <item>at war: refused;</item>
        /// <item>whom the owner (a human player) allows by name, clan or realm, or has granted rights in-game: free;
        ///   refused in-game: refused;</item>
        /// <item>a fief its owner keeps to their own clan (every human player's fief until they open it): refused;</item>
        /// <item>a vassal or the ruler of the settlement's realm (a player not as a mercenary): free;</item>
        /// <item>relation with the settlement's lord, or with its realm's ruler, above <see cref="RightsRules.RealmRelation"/>:
        ///   free; otherwise refused.</item>
        /// </list>
        /// </summary>
        /// <summary>
        /// Middle-earth: the requester counts as a lord of the settlement's realm when their clan is in it, a player's clan
        /// not as a mercenary (the user named mercenaries for players only; an AI mercenary clan serves the realm too).
        /// </summary>
        public static bool IsRealmMember(bool sameRealm, bool mercenary, bool requesterIsPlayer)
            => sameRealm && !(requesterIsPlayer && mercenary);

        public static RightsDecision DecideSimple(RightsRequest request, RightsRules rules)
        {
            if (request.RequesterClanOwnsSettlement || !request.HasOwner) return RightsDecision.Free();
            if (request.AtWar) return RightsDecision.Refused(RightsRefusal.AtWar);
            var answers = request.RequesterIsPlayer && request.OwnerIsOtherPlayer && rules.PartnerRequests;
            if (request.AllowedByOwner || (answers && request.PartnerDecision == PartnerDecision.Granted)) return RightsDecision.Free();
            if (answers && request.PartnerDecision == PartnerDecision.Refused) return RightsDecision.Refused(RightsRefusal.PartnerRefuses);
            if (request.ClosedByOwner) return RightsDecision.Refused(RightsRefusal.FiefClosed);
            if (request.RequesterIsRealmMember || request.Relation > rules.RealmRelation
                || (request.RulerRelation.HasValue && request.RulerRelation.Value > rules.RealmRelation)) return RightsDecision.Free();
            return RightsDecision.Refused(RightsRefusal.NotRealmOrRelation);
        }

        /// <summary>
        /// The owner keeps the fief to their own clan and this requester has no exception: only the owner's own in-game
        /// answer to another human player makes one.
        /// </summary>
        private static bool IsClosedTo(RightsRequest request, RightsRules rules)
            => request.ClosedByOwner && !(request.RequesterIsPlayer && request.OwnerIsOtherPlayer && rules.PartnerRequests
                                          && request.PartnerDecision == PartnerDecision.Granted);

        /// <summary>The fee for one recruit whose normal price is <paramref name="recruitPrice"/>.</summary>
        public static int Fee(int recruitPrice, double feeFraction)
        {
            if (recruitPrice <= 0 || !(feeFraction > 0)) return 0;
            var fee = Math.Round(recruitPrice * feeFraction, MidpointRounding.AwayFromZero);
            return fee >= int.MaxValue ? int.MaxValue : (int)fee;
        }

        /// <summary>Maps the partner-policy setting value (a choice index) to the enum; unknown values are relation based.</summary>
        public static PartnerPolicy PolicyFromSetting(int value)
            => value == 1 ? PartnerPolicy.AlwaysGrant : value == 2 ? PartnerPolicy.NeverGrant : PartnerPolicy.RelationBased;

        /// <summary>
        /// The spec's exact message: "Lord/Lady ____ has not granted you the rights to recruit from this fief/village."
        /// </summary>
        public static string NoRightsMessage(string ownerName, bool ownerIsFemale, bool isVillage)
            => (ownerIsFemale ? "Lady " : "Lord ") + (ownerName ?? "") + " has not granted you the rights to recruit from this "
               + (isVillage ? "village" : "fief") + ".";

        /// <summary>
        /// The separate message for the player clan-tier gate, in plain words and with the clan's current tier, so the
        /// player sees that the mod's rule (not the notable's relation) is what blocks recruiting.
        /// </summary>
        public static string ClanTierMessage(int requiredTier, int currentTier)
            => "Scarcity & Steel: your clan needs tier " + requiredTier + " to recruit in towns and villages; it is tier "
               + currentTier + " now (renown raises the clan tier).";

        /// <summary>
        /// Why the settlement's lord refuses, in plain words (shown after <see cref="NoRightsMessage"/>). Empty for
        /// <see cref="RightsRefusal.None"/> and <see cref="RightsRefusal.ClanTier"/> (that one has its own message).
        /// </summary>
        /// <param name="partnerAnswered">For <see cref="RightsRefusal.PartnerRefuses"/>: the other player refused in-game
        /// (otherwise the partner-policy setting refuses).</param>
        /// <param name="rulerName">Middle-earth: the realm's ruler, when someone else than the settlement's lord (or null).</param>
        /// <param name="rulerRelation">Middle-earth: the ruler's relation with the requester.</param>
        public static string RefusalReason(RightsRefusal refusal, bool ownerIsFemale, int relation, RightsRules rules,
            bool partnerAnswered, string rulerName = null, int rulerRelation = 0)
        {
            var he = ownerIsFemale ? "she" : "he";
            var him = ownerIsFemale ? "her" : "him";
            var his = ownerIsFemale ? "her" : "his";
            switch (refusal)
            {
                case RightsRefusal.AtWar:
                    return "Scarcity & Steel: you are at war with " + his + " realm.";
                case RightsRefusal.Relation:
                    return "Scarcity & Steel: your relation with " + him + " is " + relation + "; " + he
                           + " sells recruiting rights from " + rules.PaidRelation + " and grants them without a fee from "
                           + rules.FreeRelation + ".";
                case RightsRefusal.PartnerRefuses:
                    return partnerAnswered
                        ? "Scarcity & Steel: " + he + " refused your request for recruiting rights."
                        : "Scarcity & Steel: the setting \"Rights at the other player's fiefs\" is \"Never grant\".";
                case RightsRefusal.FiefClosed:
                    return rules.Simple
                        ? "Scarcity & Steel: " + he + " lets only " + his + " own clan and those " + he + " allows recruit here."
                        : "Scarcity & Steel: " + he + " lets only " + his + " own clan recruit here.";
                case RightsRefusal.NotRealmOrRelation:
                    return "Scarcity & Steel: " + he + " lets the lords of " + his + " realm recruit here, not its mercenaries, and others whose relation with "
                           + him + (string.IsNullOrEmpty(rulerName) ? "" : " or with " + rulerName) + " is above " + rules.RealmRelation
                           + "; yours is " + relation + (string.IsNullOrEmpty(rulerName) ? "" : " and " + rulerRelation) + ".";
                default:
                    return string.Empty;
            }
        }

        /// <summary>The full refusal shown to a human player: the spec's message plus the reason, or the clan-tier message.</summary>
        public static string RefusalMessage(RightsRefusal refusal, string ownerName, bool ownerIsFemale, bool isVillage,
            int relation, RightsRules rules, int clanTier, bool partnerAnswered, string rulerName = null, int rulerRelation = 0)
        {
            if (refusal == RightsRefusal.ClanTier) return ClanTierMessage(rules.PlayerMinTier, clanTier);
            var message = NoRightsMessage(ownerName, ownerIsFemale, isVillage);
            var reason = RefusalReason(refusal, ownerIsFemale, relation, rules, partnerAnswered, rulerName, rulerRelation);
            return reason.Length == 0 ? message : message + " " + reason;
        }
    }
}
