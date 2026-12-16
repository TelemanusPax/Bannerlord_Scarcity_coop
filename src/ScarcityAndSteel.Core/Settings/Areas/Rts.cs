namespace ScarcityAndSteel.Core.Settings
{
    // Owner: RTS work package (DECISIONS RT1-RT6). The options of RTS Camera and its Command System, built into the mod
    // from their MIT-licensed source. Both areas are personal, like Interface: each player's camera, keys and order
    // display are their own, read from this machine's local defaults, never from the campaign.
    public static partial class K
    {
        public const string RtsCamera = "rts.camera.enabled";
        public const string RtsKeepCommandAfterFall = "rts.camera.keep_command_after_fall";
        public const string RtsControlAllyAfterDeath = "rts.camera.control_ally_after_death";
        public const string RtsPreferSameFormation = "rts.camera.prefer_same_formation";
        public const string RtsPartyTroopsOnly = "rts.camera.party_troops_only";
        public const string RtsHeroesOnly = "rts.camera.heroes_only";
        public const string RtsIgnoreRetreating = "rts.camera.ignore_retreating";
        public const string RtsDefaultToFreeCamera = "rts.camera.default_free_camera";
        public const string RtsRaisedHeight = "rts.camera.raised_height";
        public const string RtsCharacterControl = "rts.camera.character_control";
        public const string RtsPlayerFormation = "rts.camera.player_formation";
        public const string RtsAssignPlayerFormation = "rts.camera.assign_player_formation";
        public const string RtsConstantSpeed = "rts.camera.constant_speed";
        public const string RtsHeightFollowsTerrain = "rts.camera.height_follows_terrain";
        public const string RtsIgnoreTerrain = "rts.camera.ignore_terrain";
        public const string RtsIgnoreBoundaries = "rts.camera.ignore_boundaries";
        public const string RtsLimitDistance = "rts.camera.limit_distance";
        public const string RtsFollowFacing = "rts.camera.follow_facing";
        public const string RtsSwitchOnOrdering = "rts.camera.switch_on_ordering";
        public const string RtsOrderOnSwitching = "rts.camera.order_on_switching";
        public const string RtsKeepOrderUiFree = "rts.camera.keep_order_ui_free";
        public const string RtsKeepOrderUiElevated = "rts.camera.keep_order_ui_elevated";
        public const string RtsElevatedTrigger = "rts.camera.elevated_trigger";
        public const string RtsElevatedDelay = "rts.camera.elevated_delay";
        public const string RtsElevatedDuration = "rts.camera.elevated_duration";
        public const string RtsElevatedOffDuration = "rts.camera.elevated_off_duration";
        public const string RtsHotkeyHint = "rts.camera.hotkey_hint";
        public const string RtsMessages = "rts.camera.messages";
        public const string RtsSlowMotionFactor = "rts.camera.slow_motion_factor";
        public const string RtsSlowMotionInFreeCamera = "rts.camera.slow_motion_in_free_camera";
        public const string RtsSlowMotionKeyMode = "rts.camera.slow_motion_key_mode";
        public const string RtsOverrideFastForward = "rts.camera.override_fast_forward";
        public const string RtsFastForwardSpeed = "rts.camera.fast_forward_speed";
        public const string RtsFastForwardKeyMode = "rts.camera.fast_forward_key_mode";
        public const string RtsFastForwardHideout = "rts.camera.fast_forward_hideout";
        public const string RtsShipControl = "rts.camera.ship_control";
        public const string RtsShipSteering = "rts.camera.ship_steering";
        public const string RtsSwapRetreatDelegate = "rts.camera.swap_retreat_delegate";
        public const string RtsKeyFreeCamera = "rts.camera.key_free_camera";
        public const string RtsKeyControlTroop = "rts.camera.key_control_troop";
        public const string RtsKeySelectCharacter = "rts.camera.key_select_character";
        public const string RtsKeyToggleHud = "rts.camera.key_toggle_hud";
        public const string RtsKeyPause = "rts.camera.key_pause";
        public const string RtsKeySlowMotion = "rts.camera.key_slow_motion";
        public const string RtsKeyFastForward = "rts.camera.key_fast_forward";

        public const string RtsCommand = "rts.command.enabled";
        public const string RtsClickSelect = "rts.command.click_select";
        public const string RtsAttackFormation = "rts.command.attack_formation";
        public const string RtsDisableNativeAttack = "rts.command.disable_native_attack";
        public const string RtsAfterTargetEliminated = "rts.command.after_target_eliminated";
        public const string RtsHighlightCharacterMode = "rts.command.highlight_character_mode";
        public const string RtsHighlightRtsMode = "rts.command.highlight_rts_mode";
        public const string RtsHighlightWithIndicators = "rts.command.highlight_with_indicators";
        public const string RtsHighlightWithoutFormation = "rts.command.highlight_without_formation";
        public const string RtsTargetStyleCharacterMode = "rts.command.target_style_character_mode";
        public const string RtsTargetStyleRtsMode = "rts.command.target_style_rts_mode";
        public const string RtsTargetFadeOut = "rts.command.target_fade_out";
        public const string RtsQueueFlags = "rts.command.queue_flags";
        public const string RtsQueueArrows = "rts.command.queue_arrows";
        public const string RtsQueueShapes = "rts.command.queue_shapes";
        public const string RtsFormationLock = "rts.command.formation_lock";
        public const string RtsSpeedSync = "rts.command.speed_sync";
        public const string RtsHollowSquare = "rts.command.hollow_square";
        public const string RtsSquareCornerFix = "rts.command.square_corner_fix";
        public const string RtsCircleSpacing = "rts.command.circle_spacing";
        public const string RtsClickableOrders = "rts.command.clickable_orders";
        public const string RtsClickableOrdersTargets = "rts.command.clickable_orders_targets";
        public const string RtsFaceEnemyByDefault = "rts.command.face_enemy_by_default";
        public const string RtsDisembarkFix = "rts.command.disembark_fix";
        public const string RtsOverrideMountedSpacing = "rts.command.override_mounted_spacing";
        public const string RtsMountedSpacing = "rts.command.mounted_spacing";
        public const string RtsDefensiveHold = "rts.command.defensive_hold";
        public const string RtsAttackIfHit = "rts.command.attack_if_hit";
        public const string RtsThrowingFix = "rts.command.throwing_fix";
        public const string RtsThrowingFixAi = "rts.command.throwing_fix_ai";
        public const string RtsThrowerRatio = "rts.command.thrower_ratio";
        public const string RtsRemainingAmmoRatio = "rts.command.remaining_ammo_ratio";
        public const string RtsShortenRange = "rts.command.shorten_range";
        public const string RtsVolley = "rts.command.volley";
        public const string RtsVolleyPreAim = "rts.command.volley_pre_aim";
        public const string RtsVolleyReadyRatio = "rts.command.volley_ready_ratio";
        public const string RtsVolleyMaxAimTime = "rts.command.volley_max_aim_time";
        public const string RtsAutoVolleyBows = "rts.command.auto_volley_bows";
        public const string RtsAutoVolleyThrown = "rts.command.auto_volley_thrown";
        public const string RtsKeyAutoVolley = "rts.command.key_auto_volley";
        public const string RtsKeyManualVolley = "rts.command.key_manual_volley";
        public const string RtsKeyVolleyFire = "rts.command.key_volley_fire";
    }

    /// <summary>
    /// The keys the RTS hotkey settings offer: every one is unbound in the game's own key layout and none is an F key, so
    /// none can clash with the game or with the mod's own hotkeys (F5-F12 with a modifier). Index 0 is "no hotkey".
    /// </summary>
    public static class RtsKeys
    {
        /// <summary>What the settings screen shows.</summary>
        public static readonly string[] Labels =
        {
            "Off", "M", "' (apostrophe)", "; (semicolon)", ", (comma)", ". (full stop)", "/ (slash)", "[", "]",
            "Home", "End", "Insert", "Delete", "Page Up", "Page Down", "Numpad 0", "Numpad 5", "Numpad 6", "Numpad 7",
            "Numpad 8", "Numpad 9"
        };

        /// <summary>The game's InputKey names, by the same index ("" for Off).</summary>
        public static readonly string[] InputKeyNames =
        {
            "", "M", "Apostrophe", "SemiColon", "Comma", "Period", "Slash", "OpenBraces", "CloseBraces",
            "Home", "End", "Insert", "Delete", "PageUp", "PageDown", "Numpad0", "Numpad5", "Numpad6", "Numpad7",
            "Numpad8", "Numpad9"
        };

        public const int M = 1, Apostrophe = 2, SemiColon = 3, Comma = 4, Period = 5, Slash = 6, Home = 9, End = 10,
            Insert = 11, Delete = 12;
    }

    public static partial class SettingsCatalog
    {
        private const string Personal = " Personal: saved on this machine only.";
        private const string Restart = " Takes effect the next time the game starts.";
        private const string NotInCoop = " Not in co-op battles, where every player's machine runs its own troops (DECISIONS RT4).";

        static partial void RegisterRts()
        {
            RegisterRtsCamera();
            RegisterRtsCommands();
        }

        private static void RegisterRtsCamera()
        {
            const string a = AreaNames.RtsCamera;
            var keys = RtsKeys.Labels;
            Bool(a, K.RtsCamera, true, "RTS camera",
                "RTS Camera by Li Zhenhuan, built into the mod: a free camera to watch and command the battle from above, taking over any of your troops, and commanding on after your character falls. Off: none of it loads. In Middle-earth it stands in for the Seat of Seeing (Q) and the Marshal's Word of Tales from the Age of Men, which come back when it is off; the command system below is then off too." + Restart + Personal);

            // After you fall
            Bool(a, K.RtsKeepCommandAfterFall, true, "Keep commanding after you fall",
                "When your character falls in a battle, the view switches to the free camera and you keep commanding every formation you commanded, until the battle ends. One of your troops stands in for you (the AI fights with it) so the game does not hand your formations to the AI. In co-op each player keeps commanding their own troops." + Personal);
            Choice(a, K.RtsControlAllyAfterDeath, 1, new[] { "Never", "In the free camera only", "Always" }, "Take over a troop when you fall",
                "Without the option above: when you fall, take over one of your troops at once: never, only if you were in the free camera, or always. You can also take over a troop at any time with the control-troop key." + Personal);
            Bool(a, K.RtsPreferSameFormation, true, "Prefer troops of your formation",
                "When looking for a troop to take over, prefer one from the formation your character was in." + Personal);
            Bool(a, K.RtsPartyTroopsOnly, false, "Only troops of your party",
                "Take over only troops of your own party, not an allied lord's." + Personal);
            Bool(a, K.RtsHeroesOnly, false, "Only heroes",
                "Take over only heroes (companions and lords), not ordinary troops." + Personal);
            Bool(a, K.RtsIgnoreRetreating, true, "Skip retreating troops",
                "Never take over a troop that is fleeing the battle." + Personal);

            // Camera
            Choice(a, K.RtsDefaultToFreeCamera, 1, new[] { "Never", "During deployment", "Always" }, "Start in the free camera",
                "When a battle starts in the free camera: never, while you deploy your troops, or always." + Personal);
            Float(a, K.RtsRaisedHeight, 10, 0, 50, "Free camera height",
                "How many metres the camera rises when you switch to the free camera." + Personal);
            Choice(a, K.RtsCharacterControl, 1, new[] { "Nobody (stands still)", "The AI", "You" }, "Your character in the free camera",
                "Who controls your character while you are in the free camera: nobody, the AI (it fights and follows orders like your troops), or your own movement keys." + Personal);
            Choice(a, K.RtsPlayerFormation, 8, new[] { "Infantry", "Ranged", "Cavalry", "Horse archers", "Skirmishers", "Heavy infantry", "Light cavalry", "Heavy cavalry", "General (none)" },
                "Your character's formation", "The formation your character joins (see the next setting)." + Personal);
            Choice(a, K.RtsAssignPlayerFormation, 1, new[] { "Default, or general", "Always the default", "The formation above" }, "Formation at deployment",
                "Which formation your character joins at deployment: the game's choice or the general formation, always the game's choice, or the formation chosen above." + Personal);
            Bool(a, K.RtsConstantSpeed, false, "Same camera speed at every height",
                "The free camera moves at the same speed however high it is." + Personal);
            Bool(a, K.RtsHeightFollowsTerrain, false, "Camera height follows the ground",
                "The free camera keeps its height above the ground, except over walls, houses and rocks." + Personal);
            Bool(a, K.RtsIgnoreTerrain, false, "Camera passes through the ground",
                "The free camera is not stopped by the ground and buildings." + Personal);
            Bool(a, K.RtsIgnoreBoundaries, false, "Camera leaves the battlefield",
                "The free camera is not held inside the battlefield's edges." + Personal);
            Bool(a, K.RtsLimitDistance, false, "Limit camera distance by skill",
                "The free camera stays within a distance of your troops that grows with your Tactics and Scouting skills (campaign only)." + Personal);
            Choice(a, K.RtsFollowFacing, 1, new[] { "Never", "Only for a new troop", "Always" }, "Turn the view when leaving the free camera",
                "Whether the view turns to where your character faces when you leave the free camera." + Personal);

            // Orders
            Bool(a, K.RtsSwitchOnOrdering, false, "Free camera while ordering",
                "Opening the order menu switches to the free camera, and closing it switches back." + Personal);
            Bool(a, K.RtsOrderOnSwitching, true, "Order menu in the free camera",
                "Switching to the free camera opens the order menu, and switching back closes it." + Personal);
            Bool(a, K.RtsKeepOrderUiFree, true, "Keep the order menu open (free camera)",
                "In the free camera the order menu stays open after an order." + Personal);
            Bool(a, K.RtsKeepOrderUiElevated, false, "Keep the order menu open (raised view)",
                "With the raised order view the order menu stays open after an order." + Personal);
            Choice(a, K.RtsElevatedTrigger, 1, new[] { "Never", "On opening the order menu", "On a movement order" }, "Raised view for orders",
                "When the view rises while you give orders from your character: never, when the order menu opens, or when you place a movement order." + Personal);
            Float(a, K.RtsElevatedDelay, 0.35, 0.01, 2, "Raised view: delay",
                "Seconds before the raised view starts to rise." + Personal);
            Float(a, K.RtsElevatedDuration, 0.7, 0.01, 3, "Raised view: rise time",
                "Seconds the raised view takes to rise." + Personal);
            Float(a, K.RtsElevatedOffDuration, 1, 0.01, 3, "Raised view: return time",
                "Seconds the raised view takes to come back down." + Personal);

            // Messages
            Bool(a, K.RtsHotkeyHint, true, "Key hints in the free camera",
                "Shows the RTS camera's keys while you are in the free camera." + Personal);
            Bool(a, K.RtsMessages, true, "RTS camera messages",
                "Shows the RTS camera's messages (switching camera, taking over a troop)." + Personal);

            // Time
            Float(a, K.RtsSlowMotionFactor, 0.2, 0.05, 1, "Slow motion speed",
                "Battle speed in slow motion (0.2 = a fifth of normal speed)." + NotInCoop + Personal);
            Bool(a, K.RtsSlowMotionInFreeCamera, false, "Slow motion in the free camera",
                "The battle slows down whenever you are in the free camera." + NotInCoop + Personal);
            Choice(a, K.RtsSlowMotionKeyMode, 0, new[] { "Press to switch", "Hold" }, "Slow motion key",
                "Whether the slow motion key switches slow motion on and off, or slows the battle only while held." + Personal);
            Bool(a, K.RtsOverrideFastForward, false, "Own fast forward speed",
                "Fast forward runs at the speed below instead of the game's ten times." + Restart + Personal);
            Float(a, K.RtsFastForwardSpeed, 3, 2, 10, "Fast forward speed",
                "Battle speed in fast forward, with the setting above on." + NotInCoop + Personal);
            Choice(a, K.RtsFastForwardKeyMode, 0, new[] { "Press to switch", "Hold" }, "Fast forward key",
                "Whether the fast forward key switches fast forward on and off, or speeds the battle only while held." + Personal);
            Choice(a, K.RtsFastForwardHideout, 0, new[] { "Never", "Until the boss fight", "Always" }, "Fast forward hideouts",
                "Hideout fights run in fast forward with the AI controlling your character: never, until the duel with the bandit leader, or always." + NotInCoop + Personal);

            // Naval (War Sails)
            Choice(a, K.RtsShipControl, 1, new[] { "Nobody", "The AI", "You" }, "Your ship in the free camera",
                "War Sails: who steers your ship while you are in the free camera." + Personal);
            Choice(a, K.RtsShipSteering, 0, new[] { "Nobody", "A soldier", "Delegated command" }, "When you stop steering",
                "War Sails: who steers your ship when you let go of the helm." + Personal);
            Bool(a, K.RtsSwapRetreatDelegate, true, "Swap Retreat and Delegate Command",
                "War Sails: swaps the keys and buttons of the Retreat and Delegate Command orders, so Delegate Command is on F6." + Personal);

            // Keys
            Choice(a, K.RtsKeyFreeCamera, RtsKeys.M, keys, "Key: free camera",
                "Switches between the free camera and your character. Keys typed into a text box (chat) never count." + Personal);
            Choice(a, K.RtsKeyControlTroop, RtsKeys.Apostrophe, keys, "Key: take over a troop",
                "In the free camera: takes over the troop the camera follows, or the nearest of your troops; with the order menu open, moves the camera to the selected formation." + Personal);
            Choice(a, K.RtsKeySelectCharacter, RtsKeys.SemiColon, keys, "Key: pick a troop",
                "Pick a troop with the mouse, to follow it with the camera or take it over." + Personal);
            Choice(a, K.RtsKeyToggleHud, RtsKeys.Home, keys, "Key: hide the interface",
                "Hides and shows the battle interface (Home always brings it back)." + Personal);
            Choice(a, K.RtsKeyPause, RtsKeys.Slash, keys, "Key: pause",
                "Pauses and resumes the battle." + NotInCoop + Personal);
            Choice(a, K.RtsKeySlowMotion, RtsKeys.Comma, keys, "Key: slow motion",
                "Slow motion (see Slow motion key)." + NotInCoop + Personal);
            Choice(a, K.RtsKeyFastForward, RtsKeys.Period, keys, "Key: fast forward",
                "Fast forward (see Fast forward key)." + NotInCoop + Personal);
        }

        private static void RegisterRtsCommands()
        {
            const string a = AreaNames.RtsCommands;
            var keys = RtsKeys.Labels;
            var showModes = new[] { "Never", "In the free camera only", "Always" };
            Bool(a, K.RtsCommand, true, "RTS command system",
                "RTS Camera's Command System by Li Zhenhuan, built into the mod: select formations with the mouse, order attacks on one enemy formation, queue orders, move formations together, volley fire and formation shape fixes. Off: none of it loads." + Restart + Personal);

            // Selecting and attacking
            Bool(a, K.RtsClickSelect, true, "Select formations with the mouse",
                "With the order menu open, a middle click on one of your formations selects it (Ctrl adds or removes it)." + Personal);
            Bool(a, K.RtsAttackFormation, true, "Attack one enemy formation",
                "With the order menu open, a middle click on an enemy formation orders the selected formations to charge it (hold Alt to keep their movement order and only focus their attacks)." + Personal);
            Bool(a, K.RtsDisableNativeAttack, false, "No attack from formation icons",
                "Clicking an enemy formation's icon no longer orders an attack, so attacks are not ordered by accident." + Personal);
            Choice(a, K.RtsAfterTargetEliminated, 1, new[] { "Charge", "Hold" }, "When the attacked formation is gone",
                "What formations ordered to attack one enemy formation do once it is gone: charge the rest, or hold where they are." + Personal);

            // Highlights and markers
            var highlight = new[] { "None", "Outline", "Ground marker" };
            Choice(a, K.RtsHighlightCharacterMode, 2, highlight, "Troop highlight (your character)",
                "How selected troops are marked while you command from your character." + Personal);
            Choice(a, K.RtsHighlightRtsMode, 2, highlight, "Troop highlight (free camera)",
                "How selected troops are marked while you command from the free camera." + Personal);
            Choice(a, K.RtsHighlightWithIndicators, 2, showModes, "Highlight with the indicator key",
                "Whether holding the game's show-indicators key (Alt) also marks the troops." + Personal);
            Bool(a, K.RtsHighlightWithoutFormation, false, "Highlight troops without a formation",
                "Troops outside any formation can be marked too." + Personal);
            var target = new[] { "The game's", "New marker only", "Always visible" };
            Choice(a, K.RtsTargetStyleCharacterMode, 1, target, "Movement target (your character)",
                "How the target of a movement order is shown while you command from your character." + Personal);
            Choice(a, K.RtsTargetStyleRtsMode, 2, target, "Movement target (free camera)",
                "How the target of a movement order is shown while you command from the free camera." + Personal);
            Float(a, K.RtsTargetFadeOut, 0.5, 0, 2, "Movement target fade-out",
                "Seconds the movement target marker takes to fade out." + Personal);

            // Order queue and moving formations together
            Choice(a, K.RtsQueueFlags, 1, showModes, "Order queue: flags",
                "When the targets of queued orders (hold Shift while ordering) are marked with flags." + Personal);
            Choice(a, K.RtsQueueArrows, 1, showModes, "Order queue: arrows",
                "When queued orders are joined by arrows." + Personal);
            Choice(a, K.RtsQueueShapes, 2, showModes, "Order queue: formation shapes",
                "When the formation's shape is shown at each queued movement target." + Personal);
            Choice(a, K.RtsFormationLock, 2, new[] { "Never", "While Alt is held", "Unless Alt is held" }, "Move formations as a block",
                "When moving or turning several formations at once keeps their positions relative to each other. Hold Ctrl while dragging to keep their widths too." + Personal);
            Choice(a, K.RtsSpeedSync, 3, new[] { "Off", "Linear", "Catch up", "Wait for the last formation" }, "Formations move together",
                "How formations moved together keep pace: not at all, by adjusting speeds evenly, by letting slower ones catch up, or by waiting for the last one." + Personal);

            // Formation shapes
            Bool(a, K.RtsHollowSquare, true, "Hollow square formation",
                "Your square formations are hollow, and can be resized." + Personal);
            Bool(a, K.RtsSquareCornerFix, true, "Square formation corners face out",
                "Soldiers at the corners of a square formation face diagonally outwards, so no side is left open." + Personal);
            Choice(a, K.RtsCircleSpacing, 1, new[] { "Minimum", "Tight", "Loose" }, "Circle formation",
                "How closely soldiers stand in a circle formation." + Personal);
            Bool(a, K.RtsOverrideMountedSpacing, false, "Own spacing rule for mounted troops",
                "Uses the share below instead of the game's: above that share of mounted soldiers, a formation keeps the wider spacing of horsemen." + Restart + Personal);
            Float(a, K.RtsMountedSpacing, 0.1, 0.01, 0.5, "Mounted share for wide spacing",
                "With the setting above on: the share of mounted soldiers above which a formation keeps horsemen's spacing (game: 0.1)." + Personal);
            Bool(a, K.RtsFaceEnemyByDefault, false, "Face the enemy at the start",
                "Your formations face the enemy when the battle starts." + Personal);

            // Order menu
            Bool(a, K.RtsClickableOrders, false, "Clickable order menu",
                "Order buttons and troop cards can be clicked with the mouse. This makes the game load every screen from its XML files instead of its built-in versions, which can slow screens down, so it is off by default (DECISIONS RT6)." + Restart + Personal);
            Bool(a, K.RtsClickableOrdersTargets, false, "Clickable order menu: pick targets",
                "With the clickable order menu: hold Alt while giving a facing or engage order, then click its target." + Personal);

            // Throwing weapons and defensive hold
            Bool(a, K.RtsThrowingFix, true, "Engage order for throwers",
                "Formations with throwing weapons keep their distance under the Engage order and throw, instead of running into melee." + Personal);
            Bool(a, K.RtsThrowingFixAi, false, "Engage order for throwers: AI too",
                "The setting above applies to the AI's formations too." + Personal);
            Float(a, K.RtsThrowerRatio, 0.5, 0, 1, "Throwers needed",
                "Share of a formation that must carry throwing weapons for it to keep its distance." + Personal);
            Float(a, K.RtsRemainingAmmoRatio, 0.1, 0, 1, "Throwing ammunition needed",
                "Share of their throwing weapons the throwers must have left for the formation to keep its distance." + Personal);
            Bool(a, K.RtsShortenRange, false, "Closer as ammunition runs out",
                "The less throwing ammunition is left, the closer the formation stands." + Personal);
            Bool(a, K.RtsDefensiveHold, false, "Defensive hold order",
                "Adds an order that keeps troops in a shield wall or square in place with their shields up, instead of leaving the line to fight." + Personal);
            Bool(a, K.RtsAttackIfHit, true, "Defensive hold: strike back",
                "Troops on defensive hold attack an enemy who hits them." + Personal);

            // Volley
            Bool(a, K.RtsVolley, true, "Volley fire",
                "Ranged formations can fire in volleys: auto volley (they fire together when most are ready), manual volley (they fire on your command), and the volley fire key." + Personal);
            Choice(a, K.RtsVolleyPreAim, 1, new[] { "In auto volley only", "In auto and manual volley" }, "Volley: aim while waiting",
                "Whether archers keep aiming while they wait for the volley." + Personal);
            Float(a, K.RtsVolleyReadyRatio, 0.8, 0.1, 1, "Auto volley: ready share",
                "Share of the formation that must be ready before an auto volley." + Personal);
            Float(a, K.RtsVolleyMaxAimTime, 1.5, 0.1, 10, "Volley: longest aim",
                "Seconds archers aim before they lower their bows while waiting." + Personal);
            Bool(a, K.RtsAutoVolleyBows, true, "Auto volley for bows and crossbows",
                "Formations with bows or crossbows start in auto volley." + Personal);
            Bool(a, K.RtsAutoVolleyThrown, false, "Auto volley for throwers",
                "Formations with throwing weapons start in auto volley." + Personal);

            // Naval (War Sails)
            Bool(a, K.RtsDisembarkFix, true, "Keep orders while disembarking",
                "War Sails: troops rejoining their formation as they leave a ship in a naval raid keep its land movement order." + Personal);

            // Keys
            Choice(a, K.RtsKeyAutoVolley, RtsKeys.Insert, keys, "Key: auto volley",
                "Switches auto volley for the selected ranged formations." + Personal);
            Choice(a, K.RtsKeyManualVolley, RtsKeys.Delete, keys, "Key: manual volley",
                "Switches manual volley for the selected ranged formations." + Personal);
            Choice(a, K.RtsKeyVolleyFire, RtsKeys.End, keys, "Key: volley fire",
                "Orders the selected formations in manual volley to fire." + Personal);
        }
    }
}
