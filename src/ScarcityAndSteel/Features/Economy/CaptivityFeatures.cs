using System;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Economy;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CampaignBehaviors;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Economy
{
    /// <summary>
    /// Spec 2, ransom x5 for captured lords. RansomValueCalculationModel decorator (every machine, deterministic):
    /// ransom barters, selling prisoners, the prisoner screen, AI "let them go" scoring and prison-break prices all
    /// read it. Companions, regular troops and human players' own characters keep the vanilla value (DECISIONS RE19;
    /// Hero.IsLord is also true for player characters).
    /// </summary>
    public sealed class RansomFeature : Feature
    {
        internal const string FeatureId = "captivity.ransom";

        public override string Id => FeatureId;
        public override string ToggleKey => K.CaptivityRansom;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
            => starter.AddModel(new SnsRansomModel());

        public override string Describe() => "lord ransom x" + Settings.Double(K.CaptivityRansomMult).ToString("0.##");
    }

    public sealed class SnsRansomModel : RansomValueCalculationModel
    {
        public override int PrisonerRansomValue(CharacterObject prisoner, Hero sellerHero = null)
        {
            var value = BaseModel.PrisonerRansomValue(prisoner, sellerHero);
            try
            {
                if (Settings.On(K.CaptivityRansom) && prisoner != null && prisoner.IsHero && prisoner.HeroObject != null
                    && prisoner.HeroObject.IsLord && !PlayerHeroes.IsHumanPlayer(prisoner.HeroObject))
                    return EconomyMath.ScaleInt(value, Settings.Double(K.CaptivityRansomMult));
            }
            catch (Exception ex)
            {
                Log.Error(RansomFeature.FeatureId, ex, "PrisonerRansomValue");
            }
            return value;
        }
    }

    /// <summary>
    /// Spec 2, captured lords escape x3 slower from a party and x10 slower from a castle or town dungeon.
    /// Vanilla rolls a prisoner hero's escape once a day in PrisonerReleaseCampaignBehavior.DailyHeroTick (server
    /// only in co-op). The prefix lets that roll happen only with probability 1 / mult, so the daily chance becomes
    /// p / mult and the expected captivity is mult times longer (<see cref="EscapeMath"/>). Human players' own
    /// captivity is left vanilla.
    /// </summary>
    public sealed class EscapeFeature : Feature
    {
        internal const string FeatureId = "captivity.escape";

        public override string Id => FeatureId;
        public override string ToggleKey => K.CaptivityEscape;

        public override string Describe()
            => "escape time x" + Settings.Double(K.CaptivityEscapePartyMult).ToString("0.##") + " in parties, x"
               + Settings.Double(K.CaptivityEscapeDungeonMult).ToString("0.##") + " in dungeons";
    }

    /// <summary>
    /// Skips the day's escape roll for a captured lord with probability 1 - 1/mult. Returning false is intended:
    /// on those days the escape must not happen at all, and Coop does not patch this method (its escape sync lives in
    /// EndCaptivityAction, which is then simply not called).
    /// </summary>
    [HarmonyPatch(typeof(PrisonerReleaseCampaignBehavior), "DailyHeroTick")]
    internal static class HeroEscapePatch
    {
        private static bool Prefix(Hero hero)
        {
            if (!Settings.On(K.CaptivityEscape) || !NetworkRole.IsAuthority) return true;
            try
            {
                if (hero == null || !hero.IsPrisoner || !hero.IsLord || PlayerHeroes.IsHumanPlayer(hero)) return true;
                var captor = hero.PartyBelongedToAsPrisoner;
                if (captor == null) return true;
                var mult = captor.IsSettlement
                    ? Settings.Double(K.CaptivityEscapeDungeonMult)
                    : Settings.Double(K.CaptivityEscapePartyMult);
                return MBRandom.RandomFloat < EscapeMath.PassProbability(mult);
            }
            catch (Exception ex)
            {
                Log.Error(EscapeFeature.FeatureId, ex, "DailyHeroTick");
                return true;
            }
        }
    }

    /// <summary>
    /// Tales from the Age of Men rolls a second time for the lords of a realm that rallies, and its dungeon menus print the
    /// day's chance; both work the game's chance out anew. This slows them alike (DECISIONS ME9), so that the menu tells
    /// the real chance and a rally helps by as much as TAOM means it to.
    /// </summary>
    [HarmonyPatch]
    internal static class TaomEscapeChancePatch
    {
        private const string Snapshot = "TAOM.Adapters.PrisonerEscapeSnapshot";
        private const string Without = "its dungeon menus show the game's chance of escape instead of the slower one, and lords of a rallying realm escape faster";

        private static MethodBase _target;
        private static Func<object, bool> _heldByParty;

        private static bool Prepare()
        {
            if (!GameWorld.MiddleEarth) return false;
            if (_target == null) _target = TaomMethods.Find("TAOM.Features.WarChronicle.Effects.WarEscapeService", "VanillaChance", Without);
            if (_heldByParty == null) _heldByParty = TaomMethods.Property<bool>(Snapshot, "CaptorIsMobile", Without);
            return _target != null && _heldByParty != null;
        }

        private static MethodBase TargetMethod() => _target;

        private static void Postfix(object __0, ref float __result)
        {
            try
            {
                if (__0 == null || __result <= 0f || !Settings.On(K.CaptivityEscape)) return;
                var mult = Settings.Double(_heldByParty(__0) ? K.CaptivityEscapePartyMult : K.CaptivityEscapeDungeonMult);
                __result *= (float)EscapeMath.PassProbability(mult);
            }
            catch (Exception ex)
            {
                Log.Error(EscapeFeature.FeatureId, ex, "TAOM's chance of escape");
            }
        }
    }
}
