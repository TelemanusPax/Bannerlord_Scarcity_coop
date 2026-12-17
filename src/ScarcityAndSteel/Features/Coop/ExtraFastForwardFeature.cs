using System;
using System.Collections.Generic;
using System.Reflection;
using HarmonyLib;
using ScarcityAndSteel.Core.Coop;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Coop
{
    /// <summary>
    /// Extra Fast Forward in co-op (DECISIONS CO42). Tales from the Age of Men has a fourth time button on the map bar, twice
    /// as fast as fast-forward. A co-op player's game doesn't show it, because only the server's clock counts in a session.
    /// Here it does: a press goes to the server, which presses the same button of its own, so the host's TAOM settings say
    /// how fast it is, and the campaign runs faster for everybody. Whether time runs at all stays Coop's business; this only
    /// adds how fast fast-forward is. The other fast-forward button goes back to the ordinary speed. Each player's game asks for
    /// the server's speed while time runs fast, so both map bars light the same button and the map keeps up (CO40).
    /// TAOM's key for it (E) has no effect in co-op, as TAOM has it: it also turns the camera, and would start the time
    /// for everybody.
    /// </summary>
    public sealed class ExtraFastForwardFeature : Feature
    {
        public override string Id => ExtraFastForward.FeatureId;

        public override void OnLoad(Harmony harmony)
        {
            if (!GameWorld.MiddleEarth || !NetworkRole.CoopEnabled) return;
            SnsNet.OnRequest(ExtraFastForward.Topic, ExtraFastForward.OnPressed);
            SnsNet.OnQuery(ExtraFastForward.Topic, ExtraFastForward.Answer);
            SnsNet.StateReceived -= ExtraFastForward.OnStateReceived;
            SnsNet.StateReceived += ExtraFastForward.OnStateReceived;
        }

        public override void OnApplicationTick(float dt)
        {
            if (GameWorld.MiddleEarth && NetworkRole.IsCoopClient && CampaignState.Started) ExtraFastForward.PlayerTick();
        }

        public override void OnGameEnd(Game game) => ExtraFastForward.Forget();

        public override string Describe() => !GameWorld.MiddleEarth ? "Middle-earth only" : ExtraFastForward.Describe();
    }

    internal static class ExtraFastForward
    {
        internal const string FeatureId = "coop.extra_fast_forward";
        internal const string Topic = "time.speed";

        private const string ExtraKey = "extra";
        private const string OrdinaryKey = "ordinary";
        private const string SpeedKey = "now";

        /// <summary>How often a player's game asks for the server's speed while time runs fast: the other player may have changed it.</summary>
        private const int QuerySpacingMs = 5000;

        private static bool _extra;

        private static bool _running;
        private static int _askedTick;

        /// <summary>A player's game: the server's fast-forward, as it last said.</summary>
        internal static MapSpeed Known { get; private set; }

        // ------------------------------------------------------------------ the server's game

        /// <summary>A player pressed one of the two buttons.</summary>
        internal static string OnPressed(SnsRequest request)
        {
            var extra = string.Equals(request.Key, ExtraKey, StringComparison.Ordinal);
            if (!extra && !string.Equals(request.Key, OrdinaryKey, StringComparison.Ordinal)) return "the host's game doesn't know this speed";
            if (!PlayersMaySetTime())
            {
                // Coop has told the player so already.
                Log.Info("[" + FeatureId + "] a player's time button is ignored: Coop's settings keep the time to the host.");
                return null;
            }

            if (!TaomTime.Press(extra)) return "Extra Fast Forward wasn't found in the host's game";
            if (extra != _extra)
                Log.Info("[" + FeatureId + "] a player chose " + (extra ? "Extra Fast Forward" : "the ordinary fast-forward") + ": " + new MapSpeed(Campaign.Current.SpeedUpMultiplier, false) + " times the normal speed.");
            _extra = extra;
            return null;
        }

        internal static string Answer(SnsRequest request) => Campaign.Current == null ? null : new MapSpeed(Campaign.Current.SpeedUpMultiplier, _extra).ToString();

        /// <summary>Coop's option allowClientTimeControls (on unless the host changed it).</summary>
        private static bool PlayersMaySetTime()
        {
            var options = AccessTools.Field(AccessTools.TypeByName("GameInterface.Configuration.ModConfigProvider"), "ModOptions")?.GetValue(null);
            return !(options != null && AccessTools.Property(options.GetType(), "AllowClientTimeControls")?.GetValue(options, null) is bool allowed) || allowed;
        }

        // ------------------------------------------------------------------ a player's game

        internal static bool IsOffered => NetworkRole.IsCoopClient && CampaignState.Started && SnsNet.Available;

        internal static bool IsActive => NetworkRole.IsCoopClient && Known.IsExtra && Campaign.Current != null && PaceFeature.FastForward(Campaign.Current);

        internal static void Press(bool extra)
        {
            if (!IsOffered) return;
            var problem = SnsNet.Send(Topic, extra ? ExtraKey : OrdinaryKey, string.Empty);
            if (problem == null) Ask();
            else if (extra) InformationManager.DisplayMessage(new InformationMessage("Extra Fast Forward: " + problem, Colors.Red));
        }

        internal static void PlayerTick()
        {
            if (!PaceFeature.FastForward(Campaign.Current))
            {
                _running = false;
                return;
            }

            if ((_running && unchecked(Environment.TickCount - _askedTick) < QuerySpacingMs) || !SnsNet.Available) return;
            _running = true;
            Ask();
        }

        private static void Ask()
        {
            _askedTick = Environment.TickCount;
            SnsNet.Query(Topic, SpeedKey);
        }

        internal static void OnStateReceived(string topic, string key)
        {
            if (!string.Equals(topic, Topic, StringComparison.Ordinal) || !NetworkRole.IsCoopClient) return;
            if (!MapSpeed.TryParse(SnsNet.Cached(topic, key), out var speed) || speed.Equals(Known)) return;
            Known = speed;
            PaceFeature.Aim(speed.Times);
            Log.Info("[" + FeatureId + "] the server's fast-forward runs at " + new MapSpeed(speed.Times, false) + " times the normal speed" + (speed.IsExtra ? " (Extra Fast Forward)." : "."));
        }

        internal static void Forget()
        {
            _extra = false;
            _running = false;
            Known = default;
        }

        internal static string Describe()
        {
            if (!TaomTime.Found) return "off: TAOM's time buttons were not found";
            if (NetworkRole.IsCoopServer) return "the players chose " + (_extra ? "Extra Fast Forward" : "the ordinary fast-forward");
            if (!NetworkRole.IsCoopClient) return "for co-op; in single-player the button is TAOM's alone";
            return Known.Times <= 0 ? "the server's speed isn't known yet" : "the server's fast-forward runs at " + Known + " (times the normal speed)";
        }
    }

    /// <summary>TAOM hides the button in a co-op player's game; with this mod on the server it works there.</summary>
    [HarmonyPatch]
    internal static class ExtraFastForwardOfferedPatch
    {
        private static bool Prepare() => NetworkRole.CoopEnabled && TaomTime.Found;

        private static MethodBase TargetMethod() => TaomTime.IsOffered;

        private static void Postfix(ref bool __result)
        {
            if (!__result && ExtraFastForward.IsOffered) __result = true;
        }
    }

    /// <summary>A player's own speed follows the server's pace (CO40), so it doesn't tell which button is on.</summary>
    [HarmonyPatch]
    internal static class ExtraFastForwardActivePatch
    {
        private static bool Prepare() => NetworkRole.CoopEnabled && TaomTime.Found;

        private static MethodBase TargetMethod() => TaomTime.IsActive;

        private static void Postfix(ref bool __result)
        {
            if (NetworkRole.IsCoopClient) __result = ExtraFastForward.IsActive;
        }
    }

    /// <summary>In a co-op player's game TAOM does nothing in these two; the click then asks Coop for fast-forward as always.</summary>
    [HarmonyPatch]
    internal static class FastForwardPressedPatch
    {
        private static bool Prepare() => NetworkRole.CoopEnabled && TaomTime.Found;

        private static IEnumerable<MethodBase> TargetMethods()
        {
            yield return TaomTime.ExtraPressed;
            yield return TaomTime.OrdinaryPressed;
        }

        private static void Postfix(MethodBase __originalMethod)
        {
            if (NetworkRole.IsCoopClient) ExtraFastForward.Press(__originalMethod.Name == TaomTime.ExtraPressed.Name);
        }
    }
}
