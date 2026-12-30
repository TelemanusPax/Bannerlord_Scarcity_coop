namespace ScarcityAndSteel.Core.Settings
{
    // Owner: sieges work package. Defender advantage in siege assaults (battles, auto-resolve, AI).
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
        public const string SiegeAmmo = "siege.ammo.enabled";
        public const string SiegeAmmoLevel1 = "siege.ammo.level1_mult";
        public const string SiegeAmmoLevel3 = "siege.ammo.level3_mult";
        public const string SiegeHandStones = "siege.hand_stones.enabled";
        public const string SiegeHandStonesMaxHurt = "siege.hand_stones.max_hurt";
        public const string SiegeMercenaryCapture = "siege.mercenary_capture.enabled";
        public const string SiegeGateGuards = "siege.gate_guards.enabled";
        public const string SiegeGateGuardsCount = "siege.gate_guards.count";
        public const string SiegeLadderWatch = "siege.ladder_watch.enabled";
        public const string SiegeLadderForkSeconds = "siege.ladder_watch.fork_seconds";
        public const string SiegeLadderPushSpeed = "siege.ladder_watch.push_speed";
        public const string SiegeLadderPushHeight = "siege.ladder_watch.push_height";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterSiege()
        {
            const string a = AreaNames.Siege;
            Bool(a, K.SiegeDefence, true, "Stronger defenders in siege battles",
                "In a siege assault the besieged side (troops, heroes and players) has more health and deals more damage to the attackers. Sally-outs and battles outside the walls are ordinary battles.");
            Float(a, K.SiegeDefenderHealthMult, 1.25, 1, 5, "Defender health (x)",
                "Health of the defenders in a siege assault, as a multiple of normal. Heroes keep their normal health bar and take damage divided by this instead, so their wounds carry over to the campaign correctly.");
            Float(a, K.SiegeDefenderDamageMult, 1.1, 1, 5, "Defender damage (x)",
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
            Bool(a, K.SiegeAmmo, true, "More ammunition for defenders",
                "In a siege assault the defenders have several times the ammunition, more the stronger the walls: the " +
                "stone piles on the walls (stones and fire pots) and the defenders' catapults and ballistas start with " +
                "that many times their load, and every defender, players included, has that many quivers, bags of bolts " +
                "and stacks of throwing weapons in all (each is filled up again from the extra supply once it is down to " +
                "a third). The attackers' ammunition is unchanged.");
            Float(a, K.SiegeAmmoLevel1, 4, 1, 20, "Defender ammunition, walls level 1 (x)",
                "Ammunition of the defenders of a settlement whose walls are at level 1, as a multiple of normal. Level 2 " +
                "gets the value halfway to the level 3 setting.");
            Float(a, K.SiegeAmmoLevel3, 8, 1, 20, "Defender ammunition, walls level 3 (x)",
                "Ammunition of the defenders of a settlement whose walls are at level 3 (fully upgraded), as a multiple " +
                "of normal.");
            Bool(a, K.SiegeHandStones, true, "Hand-thrown stones hurt one or two men",
                "A stone a soldier throws by hand from the walls hurts at most the number of men below: the one it hits " +
                "and the others closest to where it lands, instead of everyone within about a metre. Stones from " +
                "catapults and fire pots, thrown or launched, are unchanged.");
            Int(a, K.SiegeHandStonesMaxHurt, 2, 1, 10, "Hand-thrown stones: most men hurt",
                "How many men one stone thrown by hand may hurt, the one it hits directly included.");
            Bool(a, K.SiegeGateGuards, true, "Defenders guard the main gate",
                "In a siege assault, men of AI commanders stand at the inner gate from the start. Enemies who get near it from " +
                "inside are met by them and by more men who come running, and a gate the attackers open is shut again at once.");
            Int(a, K.SiegeGateGuardsCount, 8, 0, 60, "Gate guards",
                "Men posted at the gate (at most one in ten defenders); up to twice as many when enemies are near it inside the " +
                "walls or it stands open. 0 = none are posted, but an opened gate is still shut.");
            Bool(a, K.SiegeLadderWatch, true, "Defenders are quick to push ladders off",
                "While a ladder is still being raised, the nearest man of an AI commander takes the fork and stands ready, so the " +
                "ladder is pushed off as soon as it touches the wall.");
            Float(a, K.SiegeLadderForkSeconds, 3, 0, 60, "New fork after (seconds)",
                "A new fork lies ready at a ladder this long after one was taken (10 in the game).");
            Float(a, K.SiegeLadderPushSpeed, 1.6, 1, 4, "Speed of pushing a ladder off (x)",
                "How fast an AI defender pushes a ladder off, as a multiple of normal.");
            Float(a, K.SiegeLadderPushHeight, 1.6, 1, 1.8, "Push ladders with men higher up (x)",
                "In the game a ladder can't be pushed off once a man is past 55% of its height, or several men together are high enough. " +
                "This multiplies both limits: 1.6 means a man up to 88%.");
            Bool(a, K.SiegeMercenaryCapture, true, "Mercenary players keep what they take",
                "A castle or town that you take while serving a kingdom as a mercenary is yours, not the kingdom's, when " +
                "nobody but players took part in the siege (in co-op the clan that led it gets it). It stays yours when " +
                "the contract ends. If a lord of the kingdom helped, the kingdom votes on an owner as usual.");
        }
    }
}
