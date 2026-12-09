namespace ScarcityAndSteel.Core.Settings
{
    // Owner: sieges & ammunition work package. Defender advantage in siege assaults (battles, auto-resolve, AI).
    public static partial class K
    {
        public const string SiegeDefence = "siege.defender.enabled";
        public const string SiegeDefenderHealthMult = "siege.defender.health_mult";
        public const string SiegeDefenderDamageMult = "siege.defender.damage_mult";
        public const string SiegeDefenceNotify = "siege.defender.notify";
        public const string SiegeAutoResolve = "siege.autoresolve.enabled";
        public const string SiegeAutoResolveRatio = "siege.autoresolve.defender_ratio";
        public const string SiegeAi = "siege.ai.enabled";
        public const string SiegeAiAssaultRatio = "siege.ai.assault_ratio";
        public const string SiegeAiRequireEngine = "siege.ai.require_engine";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterSiege()
        {
            const string a = AreaNames.Siege;
            Bool(a, K.SiegeDefence, true, "Stronger defenders in siege battles",
                "In a siege assault the besieged side (troops, heroes and players) has more health and deals more damage to the attackers. Sally-outs and battles outside the walls are ordinary battles.");
            Float(a, K.SiegeDefenderHealthMult, 2, 1, 5, "Defender health (x)",
                "Health of the defenders in a siege assault, as a multiple of normal. Heroes keep their normal health bar and take damage divided by this instead, so their wounds carry over to the campaign correctly.");
            Float(a, K.SiegeDefenderDamageMult, 2, 1, 5, "Defender damage (x)",
                "Damage the defenders deal to attackers in a siege assault, as a multiple of normal. Walls, gates, siege engines and shields take normal damage.");
            Bool(a, K.SiegeDefenceNotify, true, "Siege battle message",
                "At the start of a siege assault, a message says how much stronger the defenders are.");
            Bool(a, K.SiegeAutoResolve, true, "Siege auto-resolve ratio",
                "Auto-resolved siege assaults count every defender as worth several attackers of the same kind (the ratio below), in place of the game's own wall, siege-engine and troop-type advantages.");
            Float(a, K.SiegeAutoResolveRatio, 2, 1, 5, "Attackers per defender",
                "In an auto-resolved siege assault, this many attackers are an even match for one defender of the same kind.");
            Bool(a, K.SiegeAi, true, "AI assaults only when strong enough",
                "Besieging AI lords storm the walls only with the strength below; until then they keep the siege up and let the defenders go hungry.");
            Float(a, K.SiegeAiAssaultRatio, 2, 0.5, 10, "AI assault strength ratio",
                "The besiegers' strength must be at least this many times the defenders' before the AI assaults.");
            Bool(a, K.SiegeAiRequireEngine, true, "AI waits for a ram or siege tower",
                "The AI assaults only once it has built a battering ram or a siege tower, or a wall section is down.");
        }
    }
}
