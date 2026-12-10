namespace ScarcityAndSteel.Core.Settings
{
    // Owner: co-op march package (docs/features/coop.md, decisions CO11-CO19). Co-op uses the host's settings.
    public static partial class K
    {
        public const string CoopMarch = "coop.march.enabled";
        public const string CoopMarchJoinBattles = "coop.march.join_battles";
        public const string CoopMarchJoinDistance = "coop.march.join_distance";
        public const string CoopMarchCheckSeconds = "coop.march.check_seconds";
        public const string CoopMarchResumeSeconds = "coop.march.resume_seconds";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterCoop()
        {
            const string a = AreaNames.Coop;
            Bool(a, K.CoopMarch, true, "March together",
                "Co-op only. Start a conversation with the other player's party and pick \"Let's march together\": " +
                "when the conversation ends your party follows theirs on the map, as the game's own follow order does. " +
                "Any order you give pauses the march; it resumes when that order is done. Pick \"I will go my own way now\" " +
                "in a later conversation to stop. Nothing is saved: loading a save ends the march.");
            Bool(a, K.CoopMarchJoinBattles, true, "Marching: move to the leader's battles",
                "While you march with another player and their party fights a field battle near yours, your party moves to " +
                "that battle once, as clicking on it would. The game's join menu then opens and you choose whether and how to join.");
            Float(a, K.CoopMarchJoinDistance, 3f, 0.5f, 15f, "Marching: battle distance",
                "How close (map units) your party must be to the leader's field battle before it moves there. " +
                "3 is the game's own radius for parties joining a nearby encounter.");
            Float(a, K.CoopMarchCheckSeconds, 0.5f, 0.1f, 5f, "Marching: seconds between checks",
                "How often (real seconds) the follower's game checks the march. Lower follows battles and stops more quickly.");
            Float(a, K.CoopMarchResumeSeconds, 1f, 0f, 30f, "Marching: seconds before resuming",
                "After your own order is done (or the conversation ends), your party must stand idle this long, with the " +
                "campaign running, before it follows the leader again.");
        }
    }
}
