using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Diplomacy
{
    /// <summary>One side's claims against the other side of a war, counted against who holds each town now.</summary>
    public struct ClaimTally
    {
        /// <summary>The side's claims on the other side: this war's claims plus "Reunify the Empire" claims on its towns.</summary>
        public int Total;

        /// <summary>Of those, still held by the other side.</summary>
        public int Open;

        /// <summary>Of this war's claims, held by the side now.</summary>
        public int Taken;

        /// <summary>Open claims the side made when it started the war (an attacker's goals; not counter-claims).</summary>
        public int OpenDeclared;
    }

    /// <summary>
    /// How exhaustion and war goals bend the game's own war and peace decisions. The game scores war and peace
    /// (DiplomacyModel) and a kingdom proposes when the score passes its "decision threshold" (the value of its
    /// settlements / 6). The mod adds biases measured in that threshold, so they mean the same for any realm, and
    /// adds two refusals to "is peace suitable" (the other side's consent). All pure; the model decorator supplies the
    /// numbers.
    /// </summary>
    public static class WarDecisions
    {
        /// <summary>
        /// Floor of the threshold unit (the game's own smallest meaningful benefit value), so landless realms still
        /// feel the biases. Technical, not a tuning value.
        /// </summary>
        public const float MinUnit = 10000f;

        public static float Unit(float decisionThreshold) =>
            float.IsNaN(decisionThreshold) || decisionThreshold < MinUnit ? MinUnit : decisionThreshold;

        /// <summary>
        /// Counts <paramref name="side"/>'s claims against <paramref name="other"/>: the war's claims by the side
        /// (<paramref name="war"/> may be null) and the reunify claims on towns the other side holds
        /// (<paramref name="reunifyOnOther"/>, may be null). <paramref name="ownerOf"/> gives a town's holder now.
        /// </summary>
        public static ClaimTally Tally(string side, string other, WarRecord war, IEnumerable<string> reunifyOnOther,
            Func<string, string> ownerOf)
        {
            var t = new ClaimTally();
            if (war != null && war.IsBetween(side, other))
            {
                foreach (var c in war.Claims)
                {
                    if (!string.Equals(c.Claimant, side, StringComparison.Ordinal)) continue;
                    t.Total++;
                    var state = c.StateFor(ownerOf?.Invoke(c.Settlement));
                    if (state == ClaimState.Taken)
                    {
                        t.Taken++;
                    }
                    else if (state == ClaimState.Held)
                    {
                        t.Open++;
                        if (c.Kind == ClaimKind.War) t.OpenDeclared++;
                    }
                }
            }

            if (reunifyOnOther != null)
            {
                foreach (var town in reunifyOnOther)
                {
                    if (war != null && war.HasClaim(side, town)) continue;
                    t.Total++;
                    t.Open++;
                }
            }

            return t;
        }

        /// <summary>
        /// Bias (in threshold units) added to a kingdom's score of making peace: from the seek-peace exhaustion it
        /// wants peace (weight at that exhaustion, twice the weight at 100); below it a fresh kingdom leans towards
        /// fighting on (the full fight-on weight at 0, fading to nothing). Claims add between -claims weight (all
        /// still held by the enemy) and +claims weight (all taken).
        /// </summary>
        public static float PeaceBias(float ownExhaustion, in ClaimTally own, WarTuning t)
        {
            if (t == null || !t.AiDecisions) return 0f;
            var b = 0f;
            if (t.Exhaustion)
            {
                var e = WarExhaustion.Clamp(ownExhaustion);
                if (e >= t.PeaceAt)
                {
                    var span = Math.Max(1f, WarExhaustion.Max - t.PeaceAt);
                    b += t.SeekPeaceWeight * (1f + (e - t.PeaceAt) / span);
                }
                else if (t.PeaceAt > 0f)
                {
                    b -= t.FightOnWeight * (t.PeaceAt - e) / t.PeaceAt;
                }
            }

            if ((t.Claims || t.Reunify) && own.Total > 0)
                b += t.ClaimsWeight * (own.Taken - own.Open) / own.Total;
            return b;
        }

        /// <summary>
        /// Whether the other side (<paramref name="refuser"/>) refuses peace: two empire kingdoms make no peace while
        /// both are below the imperial peace exhaustion; and a side that started the war refuses while its declared
        /// claims are untaken, it is below the seek-peace exhaustion and the proposer is below the surrender
        /// exhaustion (a beaten enemy gets its peace even if the claims were never taken). Both need exhaustion on,
        /// since exhaustion is what eventually ends such a war.
        /// </summary>
        public static bool RefusesPeace(bool imperialPair, float proposerExhaustion, float refuserExhaustion, in ClaimTally refuser,
            WarTuning t)
        {
            if (t == null || !t.AiDecisions || !t.Exhaustion) return false;
            if (imperialPair && t.Reunify && proposerExhaustion < t.ImperialPeaceAt && refuserExhaustion < t.ImperialPeaceAt)
                return true;
            return t.Claims && refuser.OpenDeclared > 0 && refuserExhaustion < t.PeaceAt
                   && WarExhaustion.Clamp(proposerExhaustion) < t.SurrenderAt;
        }

        /// <summary>A side's war goals are met: it has claims, has taken at least one, and none is still held by the enemy.</summary>
        public static bool GoalsMet(in ClaimTally own) => own.Total > 0 && own.Open == 0 && own.Taken > 0;

        /// <summary>
        /// Whether the other side (<paramref name="accepter"/>) accepts the peace whatever the game would say: unless
        /// it <see cref="RefusesPeace">refuses</see>, it accepts once its war goals are met, once the proposer is
        /// beaten (the surrender exhaustion) or once it seeks peace itself. The game's own consent test asks how
        /// little the accepter wants peace, and a winning kingdom never wants it: in a 90-day soak a kingdom at 100
        /// exhaustion stayed at war with one that had taken both its claims and four towns.
        /// </summary>
        public static bool AcceptsPeace(bool imperialPair, float proposerExhaustion, float accepterExhaustion, in ClaimTally accepter,
            WarTuning t)
        {
            if (t == null || !t.AiDecisions) return false;
            if (RefusesPeace(imperialPair, proposerExhaustion, accepterExhaustion, accepter, t)) return false;
            if ((t.Claims || t.Reunify) && GoalsMet(accepter)) return true;
            if (!t.Exhaustion) return false;
            return WarExhaustion.Clamp(proposerExhaustion) >= t.SurrenderAt || WarExhaustion.Clamp(accepterExhaustion) >= t.PeaceAt;
        }

        /// <summary>
        /// Whether an empire kingdom wants war with another empire kingdom (Reunify the Empire): while the exhaustion
        /// left from their last war is below the new-war line and no war it is fighting has brought it to the
        /// seek-peace exhaustion. Without exhaustion it always does.
        /// </summary>
        public static bool WantsImperialWar(bool imperialPair, float residualVsTarget, float worstOngoingExhaustion, WarTuning t)
        {
            if (t == null || !t.AiDecisions || !imperialPair || !t.Reunify) return false;
            if (!t.Exhaustion) return true;
            return WarExhaustion.Clamp(residualVsTarget) < t.ImperialRewarBelow
                   && WarExhaustion.Clamp(worstOngoingExhaustion) < t.PeaceAt;
        }

        /// <summary>
        /// Bias (in threshold units) added to a kingdom's score of declaring war on another. An empire kingdom that
        /// <see cref="WantsImperialWar">wants war</see> with another gets the imperial weight; exhaustion (left from
        /// a recent war with the target, or from the kingdom's worst ongoing war) holds any kingdom back.
        /// </summary>
        public static float WarBias(bool imperialPair, float residualVsTarget, float worstOngoingExhaustion, WarTuning t)
        {
            if (t == null || !t.AiDecisions) return 0f;
            var b = 0f;
            if (WantsImperialWar(imperialPair, residualVsTarget, worstOngoingExhaustion, t)) b += t.ImperialWarWeight;
            if (t.Exhaustion)
                b -= t.ExhaustedWarWeight * Math.Max(WarExhaustion.Clamp(residualVsTarget), WarExhaustion.Clamp(worstOngoingExhaustion))
                     / WarExhaustion.Max;
            return b;
        }

        /// <summary>
        /// The score of declaring war after our rules. When an empire kingdom wants war with another, the game's
        /// reasons against it (another war it is fighting, the rival's strength) are set aside: a negative game
        /// score counts as 0, so the bias alone clears the game's threshold. Otherwise the bias is added to the
        /// game's score. <paramref name="unit"/> is the game's decision threshold (<see cref="Unit"/>).
        /// </summary>
        public static float WarScore(float baseScore, float unit, bool imperialPair, float residualVsTarget, float worstOngoingExhaustion,
            WarTuning t)
        {
            if (WantsImperialWar(imperialPair, residualVsTarget, worstOngoingExhaustion, t) && baseScore < 0f) baseScore = 0f;
            return baseScore + WarBias(imperialPair, residualVsTarget, worstOngoingExhaustion, t) * unit;
        }

        /// <summary>Whether a kingdom seeks peace in a war: its exhaustion in it has reached the seek-peace line.</summary>
        public static bool SeeksPeace(float ownExhaustion, WarTuning t) =>
            t != null && t.AiDecisions && t.Exhaustion && WarExhaustion.Clamp(ownExhaustion) >= t.PeaceAt;

        /// <summary>
        /// The score of making peace after our rules. From the seek-peace exhaustion the game's reasons to fight on
        /// are set aside (a negative game score counts as 0), so an exhausted kingdom proposes peace even in a war
        /// the game would carry on; below it the bias is added to the game's score.
        /// </summary>
        public static float PeaceScore(float baseScore, float unit, float ownExhaustion, in ClaimTally own, WarTuning t)
        {
            if (SeeksPeace(ownExhaustion, t) && baseScore < 0f) baseScore = 0f;
            return baseScore + PeaceBias(ownExhaustion, own, t) * unit;
        }

        /// <summary>Share of the game's daily tribute still paid when the receiver has taken claimed towns from the payer.</summary>
        public static float TributeFactor(int claimsTakenByReceiver, WarTuning t)
        {
            if (t == null || !t.Claims || claimsTakenByReceiver <= 0) return 1f;
            return Math.Max(0f, 1f - t.TributeCutPerClaim * claimsTakenByReceiver);
        }

        /// <summary>The tribute after <paramref name="factor"/>, rounded down to tens like the game's own.</summary>
        public static int ScaleTribute(int tribute, float factor)
        {
            if (tribute <= 0 || factor >= 1f) return tribute;
            if (factor <= 0f) return 0;
            return (int)(tribute * factor) / 10 * 10;
        }
    }
}
