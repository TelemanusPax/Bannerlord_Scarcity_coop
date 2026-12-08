using ScarcityAndSteel.Core.Cavalry;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;

namespace ScarcityAndSteel.Features.Cavalry
{
    /// <summary>Snapshot of the cavalry AI settings, read once per logic tick so changes apply immediately.</summary>
    internal struct CavalryTuning
    {
        public bool Gallop, Lance, Cycle, Spread, Push, Follow, Fear;

        public float TickInterval;
        public float GallopDistance, GallopHysteresis;
        public float LanceSpeed, LanceCooldown;

        public float ReformDistance, ClashRadius, ClearMargin, ArriveRadius, SlowRadius, FileSpacing, RankSpacing, BoundaryMargin;
        public int MaxFiles, MinLancers, ThreatCount;
        public float ThreatRadius;
        public CycleTuning Machine;

        public int PerTarget;
        public float MaxLateral, DepthWeight;

        public float PushRadius, PushSpeed, PushDuration, PushDistance;
        public int PushCount;

        public float FollowBack, FollowFileSpacing, FollowRankSpacing, FollowLead, FollowSlowRadius, FollowMovingSpeed;
        public int FollowMaxFiles;

        public FearTuning FearChances;
        public float FearMin, FearMax, FearDistance, FearKnockdownDelay;

        /// <summary>Any behaviour that steers riders is on.</summary>
        public bool AnySteering => Gallop || Lance || Cycle || Spread || Push || Follow;

        /// <summary>A charge session (spread targets and/or cycle) is worth running.</summary>
        public bool AnyChargeSession => Cycle || Spread;

        public static CavalryTuning Read()
        {
            var t = new CavalryTuning
            {
                Gallop = Settings.On(K.CavGallop),
                Lance = Settings.On(K.CavLance),
                Cycle = Settings.On(K.CavCycle),
                Spread = Settings.On(K.CavSpread),
                Push = Settings.On(K.CavPush),
                Follow = Settings.On(K.CavFollow),
                Fear = Settings.On(K.CavFear),

                TickInterval = Settings.Float(K.CavTickInterval),
                GallopDistance = Settings.Float(K.CavGallopDistance),
                GallopHysteresis = Settings.Float(K.CavGallopHysteresis),
                LanceSpeed = Settings.Float(K.CavLanceSpeed),
                LanceCooldown = Settings.Float(K.CavLanceCooldown),

                ReformDistance = Settings.Float(K.CavCycleReformDistance),
                ClashRadius = Settings.Float(K.CavCycleClashRadius),
                ClearMargin = Settings.Float(K.CavCycleClearMargin),
                ArriveRadius = Settings.Float(K.CavCycleArriveRadius),
                SlowRadius = Settings.Float(K.CavCycleSlowRadius),
                FileSpacing = Settings.Float(K.CavCycleFileSpacing),
                RankSpacing = Settings.Float(K.CavCycleRankSpacing),
                BoundaryMargin = Settings.Float(K.CavCycleBoundaryMargin),
                MaxFiles = Settings.Int(K.CavCycleMaxFiles),
                MinLancers = Settings.Int(K.CavCycleMinLancers),
                ThreatCount = Settings.Int(K.CavCycleThreatCount),
                ThreatRadius = Settings.Float(K.CavCycleThreatRadius),
                Machine = new CycleTuning
                {
                    ReadyFraction = Settings.Float(K.CavCycleReadyFraction),
                    RegroupTimeout = Settings.Float(K.CavCycleRegroupTimeout),
                    ThreatClearTime = Settings.Float(K.CavCycleThreatClearTime),
                },

                PerTarget = Settings.Int(K.CavSpreadPerTarget),
                MaxLateral = Settings.Float(K.CavSpreadMaxLateral),
                DepthWeight = Settings.Float(K.CavSpreadDepthWeight),

                PushRadius = Settings.Float(K.CavPushRadius),
                PushSpeed = Settings.Float(K.CavPushSpeed),
                PushDuration = Settings.Float(K.CavPushDuration),
                PushDistance = Settings.Float(K.CavPushDistance),
                PushCount = Settings.Int(K.CavPushCount),

                FollowBack = Settings.Float(K.CavFollowBackOffset),
                FollowFileSpacing = Settings.Float(K.CavFollowFileSpacing),
                FollowRankSpacing = Settings.Float(K.CavFollowRankSpacing),
                FollowLead = Settings.Float(K.CavFollowLeadTime),
                FollowSlowRadius = Settings.Float(K.CavFollowSlowRadius),
                FollowMovingSpeed = Settings.Float(K.CavFollowMovingSpeed),
                FollowMaxFiles = Settings.Int(K.CavFollowMaxFiles),

                FearChances = new FearTuning
                {
                    RecruitChance = Settings.Float(K.CavFearChanceRecruit),
                    VeteranChance = Settings.Float(K.CavFearChanceVeteran),
                    SideMult = Settings.Float(K.CavFearSideMult),
                    RearMult = Settings.Float(K.CavFearRearMult),
                    FormationMult = Settings.Float(K.CavFearFormationMult),
                    PushOnlyMult = Settings.Float(K.CavFearPushMult),
                },
                FearMin = Settings.Float(K.CavFearMinDuration),
                FearMax = Settings.Float(K.CavFearMaxDuration),
                FearDistance = Settings.Float(K.CavFearFleeDistance),
                FearKnockdownDelay = Settings.Float(K.CavFearKnockdownDelay),
            };
            return t;
        }
    }
}
