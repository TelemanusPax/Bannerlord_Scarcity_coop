// Part of Scarcity & Steel, not of upstream RTS Camera: the link between the mod and the RTS Camera code it carries.
using System;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Rts
{
    /// <summary>
    /// Set by Scarcity &amp; Steel before the RTS Camera submodules load (DECISIONS RT1-RT6). Upstream RTS Camera has no
    /// such class; every change made to its code for the mod reads one of these members, so with <see cref="Hosted"/> false
    /// the code would behave as upstream does. These assemblies only ever load inside the mod, so Hosted starts true and
    /// the parts start off: if the mod never configures them (its start-up failed), the RTS code stays idle.
    /// </summary>
    public static class RtsHost
    {
        /// <summary>The RTS code runs inside Scarcity &amp; Steel (not as the standalone RTS Camera modules).</summary>
        public static bool Hosted = true;

        /// <summary>
        /// The standalone RTS Camera or Command System module is loaded too: the mod's copy stays off entirely (no patches,
        /// no views), so the two never patch the same methods twice.
        /// </summary>
        public static bool Suppressed;

        /// <summary>The RTS camera part runs this session (its switch was on when the game started).</summary>
        public static bool CameraOn;

        /// <summary>The command system part runs this session (its switch was on when the game started).</summary>
        public static bool CommandOn;

        /// <summary>At least one RTS part initialised its shared library, so missions get the RTS views and logics.</summary>
        public static bool Started;

        /// <summary>Options come from the mod's settings: configs never read or write files under Documents\...\Configs.</summary>
        public static bool ExternalConfig = true;

        /// <summary>
        /// When the player's character falls in a battle, switch to the RTS camera and keep commanding every formation
        /// (DECISIONS RT3). Kept current by the mod's settings.
        /// </summary>
        public static bool KeepCommandAfterFall;

        /// <summary>Fills a new config object (RTS camera, command system or hotkeys) from the mod's settings.</summary>
        public static Action<object> FillConfig;

        /// <summary>Pause, slow motion and fast forward: false in co-op battles (DECISIONS RT4). Null: allowed.</summary>
        public static Func<bool> TimeControlsAllowed;

        /// <summary>
        /// Campaign changes the RTS code makes (skill experience for using the camera, the "command the battle" menu
        /// option): single-player only, since in co-op the campaign is the server's (DECISIONS RT5). Null: allowed.
        /// </summary>
        public static Func<bool> CampaignChangesAllowed;

        /// <summary>
        /// Whether this machine may take control of the agent (switching to it, or making it the main agent after the
        /// player falls). In Coop, agents another machine runs are puppets and must stay theirs (DECISIONS RT3). Null: any.
        /// </summary>
        public static Func<Agent, bool> CanControl;

        /// <summary>
        /// Coop is enabled (its module loaded) this session. The two RTS prefixes that could skip a game method Coop also
        /// patches are left out (town doors for the free camera, leaving a battle in Command Mode), and Command Mode is
        /// not offered (DECISIONS RT6; tools/dev/check-coop.ps1).
        /// </summary>
        public static bool CoopLoaded;

        /// <summary>
        /// Whether the free camera and taking over troops are available in this mission. In a co-op session only in
        /// battles: town and arena missions are Coop's shared locations (DECISIONS RT3). Null: everywhere.
        /// </summary>
        public static Func<Mission, bool> FeaturesAllowed;

        /// <summary>The mod's log (errors); null writes nothing.</summary>
        public static Action<string, Exception> Error;

        /// <summary>
        /// Counted for test runs (DECISIONS RT8): the agents whose removal the RTS camera handled, by their state then (the
        /// index is the game's AgentState), and how often the RTS code left the engine alone at a removal: outlines (none to
        /// take off, or no body left on the field) and the Command System's ground markers (no body left).
        /// </summary>
        public static readonly int[] RemovalsByState = new int[8];

        /// <summary>See <see cref="RemovalsByState"/>.</summary>
        public static int OutlineCallsSkipped, OutlineCallsMade, MarkerCallsSkipped;

        /// <summary>The RTS code should do anything at all this session.</summary>
        public static bool Runs(bool partOn) => !Hosted || (!Suppressed && partOn);

        public static bool AllowsTimeControls() => TimeControlsAllowed == null || Safe(TimeControlsAllowed);

        public static bool AllowsCampaignChanges() => CampaignChangesAllowed == null || Safe(CampaignChangesAllowed);

        public static bool AllowsControl(Agent agent) =>
            agent != null && (CanControl == null || Safe(CanControl, agent)) && AllowsFeatures(agent.Mission);

        public static bool AllowsFeatures(Mission mission) => mission == null || FeaturesAllowed == null || Safe(FeaturesAllowed, mission);

        public static void Fill(object config)
        {
            if (config == null || FillConfig == null) return;
            try
            {
                FillConfig(config);
            }
            catch (Exception e)
            {
                Error?.Invoke("filling " + config.GetType().Name + " from the settings", e);
            }
        }

        private static bool Safe<T>(Func<T, bool> check, T argument)
        {
            try
            {
                return check(argument);
            }
            catch (Exception e)
            {
                Error?.Invoke("RTS host check", e);
                return false;
            }
        }

        private static bool Safe(Func<bool> check)
        {
            try
            {
                return check();
            }
            catch (Exception e)
            {
                Error?.Invoke("RTS host check", e);
                return false;
            }
        }
    }
}
