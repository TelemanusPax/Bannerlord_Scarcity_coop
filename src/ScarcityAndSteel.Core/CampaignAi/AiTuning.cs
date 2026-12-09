using ScarcityAndSteel.Core.Settings;

namespace ScarcityAndSteel.Core.CampaignAi
{
    /// <summary>
    /// The campaign AI settings in force, read once from an immutable <see cref="SettingsValues"/> snapshot.
    /// Distances are in days of travel; <see cref="AiRanges"/> converts them to map units.
    /// </summary>
    public sealed class AiTuning
    {
        private AiTuning(SettingsValues v)
        {
            Source = v;
            Cohesion = v.GetBool(K.AiCohesion);
            CohesionRadiusDays = v.GetFloat(K.AiCohesionRadiusDays);
            SafeDepthDays = v.GetFloat(K.AiCohesionSafeDepthDays);
            DangerRatio = v.GetFloat(K.AiCohesionDangerRatio);
            AlonePenalty = v.GetFloat(K.AiCohesionAlonePenalty);
            TogetherBonus = v.GetFloat(K.AiCohesionTogetherBonus);
            RegroupWeight = v.GetFloat(K.AiCohesionRegroupWeight);
            RegroupMaxDays = v.GetFloat(K.AiCohesionRegroupMaxDays);

            Frontline = v.GetBool(K.AiFrontline);
            DefendVillageMult = v.GetFloat(K.AiFrontlineDefendVillageMult);
            BorderPatrolMult = v.GetFloat(K.AiFrontlineBorderPatrolMult);
            BorderDepthDays = v.GetFloat(K.AiFrontlineBorderDepthDays);

            SmallParty = v.GetBool(K.AiSmallParty);
            SmallThreshold = v.GetInt(K.AiSmallPartyThreshold);
            SupportRadiusDays = v.GetFloat(K.AiSmallPartySupportRadiusDays);
            EnemyLandPenalty = v.GetFloat(K.AiSmallPartyEnemyLandPenalty);
            FollowWeight = v.GetFloat(K.AiSmallPartyFollowWeight);
            FollowMaxDays = v.GetFloat(K.AiSmallPartyFollowMaxDays);

            Goals = v.GetBool(K.AiGoals);
            ClaimSiegeMult = v.GetFloat(K.AiGoalsClaimSiegeMult);
            ClaimRaidMult = v.GetFloat(K.AiGoalsClaimRaidMult);
            DefendClaimedMult = v.GetFloat(K.AiGoalsDefendClaimedMult);
            OverextensionDays = v.GetFloat(K.AiGoalsOverextensionDays);
            OverextensionMult = v.GetFloat(K.AiGoalsOverextensionMult);
        }

        /// <summary>The settings snapshot these values were read from (used to detect changes).</summary>
        public SettingsValues Source { get; }

        public bool Cohesion { get; }
        public float CohesionRadiusDays { get; }
        public float SafeDepthDays { get; }
        public float DangerRatio { get; }
        public float AlonePenalty { get; }
        public float TogetherBonus { get; }
        public float RegroupWeight { get; }
        public float RegroupMaxDays { get; }

        public bool Frontline { get; }
        public float DefendVillageMult { get; }
        public float BorderPatrolMult { get; }
        public float BorderDepthDays { get; }

        public bool SmallParty { get; }
        public int SmallThreshold { get; }
        public float SupportRadiusDays { get; }
        public float EnemyLandPenalty { get; }
        public float FollowWeight { get; }
        public float FollowMaxDays { get; }

        /// <summary>War goals: claimed targets first, own claimed towns defended, deep unclaimed targets held back.</summary>
        public bool Goals { get; }
        public float ClaimSiegeMult { get; }
        public float ClaimRaidMult { get; }
        public float DefendClaimedMult { get; }
        public float OverextensionDays { get; }
        public float OverextensionMult { get; }

        /// <summary>Any of the three original rules (cohesion, front line, small parties).</summary>
        public bool AnyEnabled => Cohesion || Frontline || SmallParty;

        /// <summary>Any rule at all, war goals included: whether the receiver has work to do.</summary>
        public bool AnyActive => AnyEnabled || Goals;

        public static AiTuning From(SettingsValues values) => new AiTuning(values ?? SettingsValues.Defaults());
    }

    /// <summary>The tuning distances converted from days of travel to map units.</summary>
    public readonly struct AiRanges
    {
        public AiRanges(AiTuning t, float dayDistance)
        {
            Company = t.CohesionRadiusDays * dayDistance;
            SafeDepth = t.SafeDepthDays * dayDistance;
            Regroup = t.RegroupMaxDays * dayDistance;
            Border = t.BorderDepthDays * dayDistance;
            Support = t.SupportRadiusDays * dayDistance;
            Follow = t.FollowMaxDays * dayDistance;
            Overextension = t.OverextensionDays * dayDistance;
        }

        /// <summary>Friends within this distance of a place (or heading there) are company.</summary>
        public float Company { get; }

        /// <summary>Enemy lords within this distance make a place contested.</summary>
        public float SafeDepth { get; }

        public float Regroup { get; }

        /// <summary>Own settlements within this distance of an enemy settlement are on the front line.</summary>
        public float Border { get; }

        /// <summary>A strong friend within this distance means a small party is not alone.</summary>
        public float Support { get; }

        public float Follow { get; }

        /// <summary>Enemy settlements further than this from every own settlement are deep (overextension).</summary>
        public float Overextension { get; }
    }
}
