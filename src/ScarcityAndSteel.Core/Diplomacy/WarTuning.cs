using ScarcityAndSteel.Core.Settings;

namespace ScarcityAndSteel.Core.Diplomacy
{
    /// <summary>The war and diplomacy settings in force, read once from an immutable <see cref="SettingsValues"/> snapshot.</summary>
    public sealed class WarTuning
    {
        private WarTuning(SettingsValues v)
        {
            Source = v;
            Exhaustion = v.GetBool(K.WarExhaustion);
            TownLost = v.GetFloat(K.WarExhaustionTownLost);
            CastleLost = v.GetFloat(K.WarExhaustionCastleLost);
            VillageLooted = v.GetFloat(K.WarExhaustionVillageLooted);
            Per1000Casualties = v.GetFloat(K.WarExhaustionPer1000Casualties);
            PerWeek = v.GetFloat(K.WarExhaustionPerWeek);
            FortTaken = v.GetFloat(K.WarExhaustionFortTaken);
            RecoveryPerWeek = v.GetFloat(K.WarExhaustionRecoveryPerWeek);

            Claims = v.GetBool(K.WarClaims);
            ClaimsPerWar = v.GetInt(K.WarClaimsPerWar);
            CounterClaims = v.GetInt(K.WarClaimsCounter);
            TributeCutPerClaim = v.GetFloat(K.WarClaimsTributeCut);

            Reunify = v.GetBool(K.WarReunify);

            AiDecisions = v.GetBool(K.WarAi);
            PeaceAt = v.GetFloat(K.WarAiPeaceAt);
            SurrenderAt = v.GetFloat(K.WarAiSurrenderAt);
            ImperialPeaceAt = v.GetFloat(K.WarAiImperialPeaceAt);
            SeekPeaceWeight = v.GetFloat(K.WarAiSeekPeaceWeight);
            FightOnWeight = v.GetFloat(K.WarAiFightOnWeight);
            ClaimsWeight = v.GetFloat(K.WarAiClaimsWeight);
            ImperialWarWeight = v.GetFloat(K.WarAiImperialWarWeight);
            ImperialRewarBelow = v.GetFloat(K.WarAiImperialRewarBelow);
            ExhaustedWarWeight = v.GetFloat(K.WarAiExhaustedWarWeight);

            Messages = v.GetBool(K.WarMessages);
        }

        /// <summary>The settings snapshot these values were read from (used to detect changes).</summary>
        public SettingsValues Source { get; }

        public bool Exhaustion { get; }
        public float TownLost { get; }
        public float CastleLost { get; }
        public float VillageLooted { get; }
        public float Per1000Casualties { get; }
        public float PerWeek { get; }
        public float FortTaken { get; }
        public float RecoveryPerWeek { get; }

        public bool Claims { get; }
        public int ClaimsPerWar { get; }
        public int CounterClaims { get; }
        public float TributeCutPerClaim { get; }

        public bool Reunify { get; }

        public bool AiDecisions { get; }
        public float PeaceAt { get; }
        public float SurrenderAt { get; }
        public float ImperialPeaceAt { get; }
        public float SeekPeaceWeight { get; }
        public float FightOnWeight { get; }
        public float ClaimsWeight { get; }
        public float ImperialWarWeight { get; }
        public float ImperialRewarBelow { get; }
        public float ExhaustedWarWeight { get; }

        public bool Messages { get; }

        public static WarTuning From(SettingsValues values) => new WarTuning(values ?? SettingsValues.Defaults());
    }
}
