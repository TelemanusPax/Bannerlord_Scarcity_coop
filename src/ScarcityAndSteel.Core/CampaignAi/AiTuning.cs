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

        public bool AnyEnabled => Cohesion || Frontline || SmallParty;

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
    }
}
