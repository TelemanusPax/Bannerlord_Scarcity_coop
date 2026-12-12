namespace ScarcityAndSteel.Core.Settings
{
    // Owner: cavalry work package. Spec section 6.
    public static partial class K
    {
        public const string CavGallop = "cav.gallop.enabled";
        public const string CavGallopDistance = "cav.gallop.distance";
        public const string CavLance = "cav.lance.enabled";
        public const string CavLanceSpeed = "cav.lance.speed";
        public const string CavCycle = "cav.cycle.enabled";
        public const string CavCycleReformDistance = "cav.cycle.reform_distance";
        public const string CavSpread = "cav.spread.enabled";
        public const string CavPush = "cav.push.enabled";
        public const string CavFollow = "cav.follow.enabled";
        public const string CavImpact = "cav.impact.enabled";
        public const string CavImpactSpeedFactor = "cav.impact.speed_factor";
        public const string CavKnockdown = "cav.knockdown.enabled";
        public const string CavWeight = "cav.weight.enabled";
        public const string CavFear = "cav.fear.enabled";
        public const string CavHorseDamage = "cav.horse_damage.enabled";
        public const string CavHorseDamagePolearmMult = "cav.horse_damage.polearm_mult";
        public const string CavHorseDamageMissileMult = "cav.horse_damage.missile_mult";
        public const string CavHorseDamageJavelinMult = "cav.horse_damage.javelin_mult";

        // AI update rate
        public const string CavTickInterval = "cav.ai.tick_interval";

        // Full gallop
        public const string CavGallopHysteresis = "cav.gallop.hysteresis";

        // Lance switch
        public const string CavLanceCooldown = "cav.lance.cooldown";

        // Cycle charge
        public const string CavCycleMinLancers = "cav.cycle.min_lancers";
        public const string CavCycleClashRadius = "cav.cycle.clash_radius";
        public const string CavCycleClearMargin = "cav.cycle.clear_margin";
        public const string CavCycleArriveRadius = "cav.cycle.arrive_radius";
        public const string CavCycleSlowRadius = "cav.cycle.slow_radius";
        public const string CavCycleReadyFraction = "cav.cycle.ready_fraction";
        public const string CavCycleRegroupTimeout = "cav.cycle.regroup_timeout";
        public const string CavCycleFileSpacing = "cav.cycle.file_spacing";
        public const string CavCycleRankSpacing = "cav.cycle.rank_spacing";
        public const string CavCycleMaxFiles = "cav.cycle.max_files";
        public const string CavCycleBoundaryMargin = "cav.cycle.boundary_margin";
        public const string CavCycleThreatRadius = "cav.cycle.threat_radius";
        public const string CavCycleThreatCount = "cav.cycle.threat_count";
        public const string CavCycleThreatClearTime = "cav.cycle.threat_clear_time";

        // Spread targets
        public const string CavSpreadPerTarget = "cav.spread.per_target";
        public const string CavSpreadMaxLateral = "cav.spread.max_lateral";
        public const string CavSpreadDepthWeight = "cav.spread.depth_weight";

        // Push through crowds
        public const string CavPushRadius = "cav.push.radius";
        public const string CavPushCount = "cav.push.count";
        public const string CavPushSpeed = "cav.push.speed";
        public const string CavPushDuration = "cav.push.duration";
        public const string CavPushDistance = "cav.push.distance";

        // Follow Me
        public const string CavFollowBackOffset = "cav.follow.back_offset";
        public const string CavFollowFileSpacing = "cav.follow.file_spacing";
        public const string CavFollowRankSpacing = "cav.follow.rank_spacing";
        public const string CavFollowMaxFiles = "cav.follow.max_files";
        public const string CavFollowLeadTime = "cav.follow.lead_time";
        public const string CavFollowSlowRadius = "cav.follow.slow_radius";
        public const string CavFollowMovingSpeed = "cav.follow.moving_speed";

        // Charge impact
        public const string CavImpactMinSpeed = "cav.impact.min_speed";
        public const string CavImpactGallopSpeed = "cav.impact.gallop_speed";

        // Knockdown and push-back
        public const string CavKnockdownStrength = "cav.knockdown.strength";
        public const string CavKnockdownPushAngle = "cav.knockdown.push_angle";

        // Weight and speed
        public const string CavWeightRefWeight = "cav.weight.ref_weight";
        public const string CavWeightRefSpeed = "cav.weight.ref_speed";
        public const string CavWeightAngleGain = "cav.weight.angle_gain";
        public const string CavWeightMaxAngle = "cav.weight.max_angle";
        public const string CavWeightKnockdownMomentum = "cav.weight.knockdown_momentum";

        // Charge fear
        public const string CavFearChanceRecruit = "cav.fear.chance_recruit";
        public const string CavFearChanceVeteran = "cav.fear.chance_veteran";
        public const string CavFearSideMult = "cav.fear.side_mult";
        public const string CavFearRearMult = "cav.fear.rear_mult";
        public const string CavFearFormationMult = "cav.fear.formation_mult";
        public const string CavFearPushMult = "cav.fear.push_mult";
        public const string CavFearMinDuration = "cav.fear.min_duration";
        public const string CavFearMaxDuration = "cav.fear.max_duration";
        public const string CavFearFleeDistance = "cav.fear.flee_distance";
        public const string CavFearKnockdownDelay = "cav.fear.knockdown_delay";

        // Horse crashes (1.3.0)
        public const string CavCrash = "cav.crash.enabled";
        public const string CavCrashGallopShare = "cav.crash.gallop_share";
        public const string CavCrashFullShare = "cav.crash.full_gallop_share";
        public const string CavCrashStopSpeed = "cav.crash.stop_speed";
        public const string CavCrashStopTime = "cav.crash.stop_time";
        public const string CavCrashThrowChance = "cav.crash.throw_chance";
        public const string CavCrashDamageMult = "cav.crash.damage_mult";
        public const string CavCrashRidingLow = "cav.crash.riding_low";
        public const string CavCrashRidingHigh = "cav.crash.riding_high";
        public const string CavCrashMen = "cav.crash.men";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterCavalry()
        {
            const string a = AreaNames.Cavalry;

            // AI cavalry behaviour
            Float(a, K.CavTickInterval, 0.1, 0.05, 0.5, "Cavalry AI update interval (s)",
                "How often the cavalry behaviours re-evaluate riders. Smaller reacts faster but costs more.");

            Bool(a, K.CavGallop, true, "Full gallop", "Charging AI cavalry breaks into a full gallop near the enemy.");
            Float(a, K.CavGallopDistance, 70, 10, 300, "Gallop distance (m)", "Distance to the enemy at which charging cavalry gallops.");
            Float(a, K.CavGallopHysteresis, 10, 0, 50, "Gallop hysteresis (m)",
                "Once galloping, riders only rein in again when the enemy is this much further than the gallop distance.");

            Bool(a, K.CavLance, true, "Lance switch", "AI riders switch to a couchable lance once the horse is fast enough.");
            Float(a, K.CavLanceSpeed, 6, 0, 20, "Lance switch speed (m/s)", "Horse speed above which AI riders switch to a couchable lance.");
            Float(a, K.CavLanceCooldown, 4, 0.5, 30, "Lance switch pause (s)",
                "Shortest time between two lance switches of the same rider, so riders do not keep swapping weapons.");

            Bool(a, K.CavCycle, true, "Cycle charge", "After the clash, cavalry rides through, re-forms and charges again.");
            Float(a, K.CavCycleReformDistance, 80, 20, 300, "Re-form distance (m)", "How far beyond the enemy cavalry re-forms before charging again.");
            Int(a, K.CavCycleMinLancers, 3, 1, 100, "Cycle charge: minimum lancers",
                "A formation cycles only with at least this many riders carrying a couchable lance.");
            Float(a, K.CavCycleClashRadius, 5, 1, 20, "Cycle charge: clash distance (m)",
                "A rider counts as having clashed when an enemy is this close; he then rides through.");
            Float(a, K.CavCycleClearMargin, 10, 0, 60, "Cycle charge: clear distance (m)",
                "How far past the enemy's rear a rider rides straight on before turning to his re-form place.");
            Float(a, K.CavCycleArriveRadius, 8, 2, 30, "Cycle charge: arrival distance (m)",
                "A rider within this distance of his re-form place counts as re-formed.");
            Float(a, K.CavCycleSlowRadius, 20, 5, 80, "Cycle charge: rein-in distance (m)",
                "Riders stop spurring their horses when this close to their re-form place.");
            Float(a, K.CavCycleReadyFraction, 0.6, 0.1, 1, "Cycle charge: share re-formed",
                "Share of cycling riders that must have re-formed before the next charge.");
            Float(a, K.CavCycleRegroupTimeout, 15, 3, 60, "Cycle charge: longest wait (s)",
                "After the first rider has gone through, charge again after this long even if fewer have re-formed.");
            Float(a, K.CavCycleFileSpacing, 3, 1, 10, "Cycle charge: spacing across (m)", "Side-by-side spacing in the re-form line.");
            Float(a, K.CavCycleRankSpacing, 5, 2, 15, "Cycle charge: rank spacing (m)", "Front-to-back spacing between ranks in the re-form line.");
            Int(a, K.CavCycleMaxFiles, 15, 1, 60, "Cycle charge: line width (riders)", "Most riders side by side in the re-form line.");
            Float(a, K.CavCycleBoundaryMargin, 15, 0, 60, "Cycle charge: map edge margin (m)",
                "Re-form places outside the battle area are pulled this far back inside it.");
            Float(a, K.CavCycleThreatRadius, 35, 5, 150, "Cycle charge: cavalry threat distance (m)",
                "Enemy cavalry this close counts as attacking the formation.");
            Int(a, K.CavCycleThreatCount, 8, 1, 200, "Cycle charge: cavalry threat size",
                "With at least this many enemy riders close by, no new cycle starts and the riders fight back.");
            Float(a, K.CavCycleThreatClearTime, 3, 0, 30, "Cycle charge: threat clear time (s)",
                "The enemy cavalry must have been gone this long before a new cycle starts.");

            Bool(a, K.CavSpread, true, "Spread targets", "Each rider charges the enemy in front of him instead of piling onto one man.");
            Int(a, K.CavSpreadPerTarget, 1, 1, 10, "Spread targets: riders per enemy", "Most riders sent at the same enemy in one charge.");
            Float(a, K.CavSpreadMaxLateral, 12, 1, 50, "Spread targets: sideways reach (m)",
                "A rider only picks enemies at most this far to the side of his line of charge.");
            Float(a, K.CavSpreadDepthWeight, 0.25, 0, 2, "Spread targets: depth weight",
                "How much an enemy deeper in the formation counts against him compared with one off to the side.");

            Bool(a, K.CavPush, true, "Push through crowds", "Riders hemmed in by foot soldiers during a cycle charge spur their horses on.");
            Float(a, K.CavPushRadius, 4, 1, 15, "Push through: crowd distance (m)", "Foot soldiers this close count towards a crowd.");
            Int(a, K.CavPushCount, 3, 1, 30, "Push through: crowd size", "This many foot soldiers close by hem a rider in.");
            Float(a, K.CavPushSpeed, 3, 0, 15, "Push through: stuck speed (m/s)", "A rider slower than this counts as stuck.");
            Float(a, K.CavPushDuration, 1.5, 0.2, 10, "Push through: spur time (s)", "How long a stuck rider spurs straight on.");
            Float(a, K.CavPushDistance, 12, 2, 50, "Push through: spur distance (m)", "How far ahead a stuck rider aims while spurring on.");

            Bool(a, K.CavFollow, true, "Follow Me", "Cavalry keeps up with the player's gallop and halts right behind him.");
            Float(a, K.CavFollowBackOffset, 6, 1, 40, "Follow Me: distance behind (m)", "Gap between the player and the first rank following him.");
            Float(a, K.CavFollowFileSpacing, 2.5, 1, 10, "Follow Me: spacing across (m)", "Side-by-side spacing of riders following the player.");
            Float(a, K.CavFollowRankSpacing, 4, 1, 15, "Follow Me: rank spacing (m)", "Front-to-back spacing of riders following the player.");
            Int(a, K.CavFollowMaxFiles, 5, 1, 40, "Follow Me: column width (riders)", "Most riders side by side behind the player.");
            Float(a, K.CavFollowLeadTime, 0.6, 0, 3, "Follow Me: lead time (s)",
                "Riders aim this far ahead of the moving player so they keep pace instead of trailing.");
            Float(a, K.CavFollowSlowRadius, 12, 2, 60, "Follow Me: rein-in distance (m)",
                "Riders further than this from their place behind the player ride at full speed.");
            Float(a, K.CavFollowMovingSpeed, 1, 0.1, 5, "Follow Me: moving speed (m/s)", "The player counts as moving above this speed.");

            // Horse charges (every horse, both sides)
            Bool(a, K.CavImpact, true, "Charge impact", "Galloping horses hit harder.");
            Float(a, K.CavImpactSpeedFactor, 1.08, 1, 2, "Charge speed factor", "1.08 gives about 17% more impact at a gallop.");
            Float(a, K.CavImpactMinSpeed, 4, 0, 20, "Charge impact: no-bonus speed (m/s)", "Horses at or below this speed get no extra impact.");
            Float(a, K.CavImpactGallopSpeed, 7, 0.5, 25, "Charge impact: gallop speed (m/s)",
                "Horses at or above this speed get the full speed factor; between the two speeds it ramps up.");

            Bool(a, K.CavKnockdown, true, "Knockdown and push-back", "Charging horses knock infantry down and push them aside more easily.");
            Float(a, K.CavKnockdownStrength, 1.5, 0.5, 5, "Knockdown strength", "How easily a charging horse knocks a man down (1 = vanilla).");
            Float(a, K.CavKnockdownPushAngle, 60, 10, 89, "Push-back angle (deg)",
                "A man hit within this angle of the horse's heading is pushed aside (vanilla about 46).");

            Bool(a, K.CavWeight, true, "Weight and speed", "Horse, horse armour and rider armour weight, and speed, decide how men are knocked aside.");
            Float(a, K.CavWeightRefWeight, 450, 100, 1500, "Weight and speed: reference weight (kg)",
                "Horse plus horse armour plus rider armour of an ordinary rider.");
            Float(a, K.CavWeightRefSpeed, 8, 1, 20, "Weight and speed: reference speed (m/s)", "Speed of an ordinary charge.");
            Float(a, K.CavWeightAngleGain, 40, 0, 120, "Weight and speed: glancing push (deg)",
                "Extra push-back angle per unit of momentum above an ordinary rider's.");
            Float(a, K.CavWeightMaxAngle, 85, 10, 89, "Weight and speed: widest push-back (deg)", "Widest push-back angle the heaviest riders reach.");
            Float(a, K.CavWeightKnockdownMomentum, 1, 0.1, 5, "Weight and speed: knockdown momentum",
                "Momentum, relative to an ordinary rider at the reference speed, needed to bowl a man over.");

            Bool(a, K.CavFear, false, "Charge fear (experimental)", "Foot soldiers bowled over by a charge may panic briefly and run.");
            Float(a, K.CavFearChanceRecruit, 0.5, 0, 1, "Charge fear: recruit chance", "Chance that a recruit knocked down from the front panics.");
            Float(a, K.CavFearChanceVeteran, 0.05, 0, 1, "Charge fear: veteran chance", "Chance that a veteran (tier 6) knocked down from the front panics.");
            Float(a, K.CavFearSideMult, 1.5, 0, 5, "Charge fear: side hit factor", "Chance multiplier for hits from the side.");
            Float(a, K.CavFearRearMult, 2, 0, 5, "Charge fear: rear hit factor", "Chance multiplier for hits from behind.");
            Float(a, K.CavFearFormationMult, 0.4, 0, 1, "Charge fear: shield wall and square factor",
                "Chance multiplier for men standing in a shield wall or a square.");
            Float(a, K.CavFearPushMult, 0.6, 0, 1, "Charge fear: pushed-only factor", "Chance multiplier for men pushed aside but not knocked down.");
            Float(a, K.CavFearMinDuration, 2, 0.5, 30, "Charge fear: shortest panic (s)", "Shortest time a panicked man runs before returning to ranks.");
            Float(a, K.CavFearMaxDuration, 5, 0.5, 30, "Charge fear: longest panic (s)", "Longest time a panicked man runs before returning to ranks.");
            Float(a, K.CavFearFleeDistance, 12, 2, 50, "Charge fear: run distance (m)", "How far away from the horse a panicked man runs.");
            Float(a, K.CavFearKnockdownDelay, 2, 0, 6, "Charge fear: get-up time (s)", "A man knocked down starts running only after this long.");

            Bool(a, K.CavHorseDamage, true, "Horse vulnerability", "Horses take extra damage from spear, pike and lance points, thrown javelins, arrows and bolts.");
            Float(a, K.CavHorseDamagePolearmMult, 6, 0, 20, "Horse damage from spears, pikes and lances", "Multiplier on damage horses take from spears, pikes and lances.");
            Float(a, K.CavHorseDamageMissileMult, 3.5, 0, 20, "Horse damage from arrows and bolts", "Multiplier on damage horses take from arrows and bolts.");
            Float(a, K.CavHorseDamageJavelinMult, 6, 0, 20, "Horse damage from javelins",
                "Multiplier on damage horses take from thrown javelins and throwing spears; the same as spears and lances by default. A javelin's thrust in melee counts as a spear.");

            // Horse crashes (every horse with a rider, both sides)
            Bool(a, K.CavCrash, true, "Horse crashes",
                "A galloping horse that runs into a tree, rock, wall or fence, or onto a braced pike or a couched lance, and stops dead takes damage, and its rider may be thrown off. Protection is the average of three equal parts: the horse's tier, the saddle's tier and the rider's Riding. Tier 0 or 1 and Riding at or below the no-protection skill give none; tier 6 and Riding at or above the full-protection skill give all of it, so a tier 6 horse with a tier 6 saddle and a master rider takes no damage and keeps his seat.");
            Float(a, K.CavCrashGallopShare, 0.6, 0.3, 1, "Crash: gallop speed (share of top speed)",
                "A horse counts as galloping above this share of its top speed (and above 5 m/s); only a galloping horse can crash.");
            Float(a, K.CavCrashFullShare, 0.9, 0.5, 1, "Crash: full gallop (share of top speed)",
                "From this share of its top speed a crash throws riders at the highest chance below; slower crashes throw less often (with the square of the speed). The damage already grows with the square of the speed.");
            Float(a, K.CavCrashStopSpeed, 1.5, 0.2, 5, "Crash: stopped below (m/s)", "Below this speed the horse has stopped.");
            Float(a, K.CavCrashStopTime, 0.5, 0.1, 2, "Crash: stop time (s)",
                "A crash is a stop from a gallop within this time. A rider reining in takes longer, so he never crashes.");
            Float(a, K.CavCrashThrowChance, 0.95, 0, 1, "Crash: highest throw chance",
                "Chance that the rider is thrown at full gallop with no protection: a tier 0 or 1 horse, a tier 0 or 1 saddle (or none) and Riding at or below the no-protection skill.");
            Float(a, K.CavCrashDamageMult, 1, 0, 10, "Crash: horse damage factor",
                "1 = the damage the horse's own charge would deal to an unarmoured man at that speed (with the charge impact bonus when that is on). No protection takes all of it, full protection none.");
            Int(a, K.CavCrashRidingLow, 25, 0, 500, "Crash: Riding with no protection", "A rider at or below this Riding skill adds no protection.");
            Int(a, K.CavCrashRidingHigh, 200, 1, 1000, "Crash: Riding with full protection", "A rider at or above this Riding skill adds full protection.");
            Bool(a, K.CavCrashMen, false, "Crash: count men and horses",
                "Also count a dead stop against soldiers or horses (a charge into a shield wall). Off: only trees, rocks, walls, fences, pikes and lances.");
        }
    }
}
