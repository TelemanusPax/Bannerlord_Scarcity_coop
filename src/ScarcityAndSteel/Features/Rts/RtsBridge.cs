extern alias RtsCameraAsm;
extern alias RtsCommandAsm;
using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.Rts;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using ScarcityAndSteel.Rts;
using TaleWorlds.Core;
using TaleWorlds.InputSystem;
using TaleWorlds.MountAndBlade;
using Cam = RTSCamera.Config;
using CamKeys = RtsCameraAsm::MissionSharedLibrary.Config.HotKey;
using Cmd = RTSCamera.CommandSystem.Config;
using CmdKeys = RtsCommandAsm::MissionSharedLibrary.Config.HotKey;

namespace ScarcityAndSteel.Features.Rts
{
    /// <summary>
    /// Runs RTS Camera and its Command System inside the mod (DECISIONS RT1-RT6): tells the RTS code (through
    /// <see cref="RtsHost"/>) which parts run, where its options come from and what co-op allows, before the RTS
    /// submodules listed after the mod's own in SubModule.xml load. The options are personal settings (areas "RTS camera"
    /// and "RTS commands"), read from this machine's local defaults like the mod's own hotkeys, and copied into the RTS
    /// config objects whenever they change.
    /// </summary>
    internal static class RtsBridge
    {
        private static readonly string[] StandaloneModules = { "RTSCamera", "RTSCamera.CommandSystem" };

        /// <summary>Called from the mod's OnSubModuleLoad, after the local settings are read.</summary>
        public static void Configure()
        {
            RtsHost.Hosted = true;
            RtsHost.ExternalConfig = true;
            RtsHost.Error = (where, ex) => Log.Error("rts", ex, where);
            RtsHost.FillConfig = Fill;
            RtsHost.TimeControlsAllowed = () => RtsRules.TimeControlsAllowed(NetworkRole.CoopActive);
            RtsHost.CampaignChangesAllowed = () => RtsRules.CampaignChangesAllowed(NetworkRole.CoopActive);
            // Coop's puppets (the agents another player's machine runs) have no controller on this machine.
            RtsHost.CanControl = agent => RtsRules.CanTakeControl(NetworkRole.CoopActive, agent.Controller == AgentControllerType.None);
            RtsHost.FeaturesAllowed = mission => RtsRules.FeaturesAllowed(NetworkRole.CoopActive, IsBattle(mission), TaomBattles.OwnCamera);
            RtsHost.CoopLoaded = NetworkRole.CoopEnabled;

            var standalone = LoadedStandaloneModule();
            var values = SettingsService.LocalDefaults;
            // The vanilla baseline (DevFlags.Vanilla) and /sns_rts_off measure battles without the RTS code.
            var parts = RtsRules.Decide(values.GetBool(K.RtsCamera), values.GetBool(K.RtsCommand),
                DevFlags.Vanilla || DevFlags.Has("/sns_rts_off"), NetworkRole.LaunchedAsServer, standalone, GameWorld.MiddleEarth);
            RtsHost.Suppressed = standalone != null;
            RtsHost.CameraOn = parts.Camera;
            RtsHost.CommandOn = parts.Command;
            RtsHost.KeepCommandAfterFall = values.GetBool(K.RtsKeepCommandAfterFall);
            SettingsService.LocalDefaultsChanged += Refill;

            Log.Info("RTS: camera " + (parts.Camera ? "on" : "off") + ", command system " + (parts.Command ? "on" : "off") +
                     (parts.Reason != null ? " (" + parts.Reason + "; DECISIONS RT1)" : string.Empty) + ".");
        }

        /// <summary>The RTS free camera is the view in this mission right now (for the battle performance log).</summary>
        public static bool FreeCameraOn(Mission mission) => RtsHost.Started && RtsHost.CameraOn && FreeCameraOnCore(mission);

        // Kept apart so the RTS camera's types are only touched when it runs.
        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static bool FreeCameraOnCore(Mission mission)
        {
            var logic = RTSCamera.Logic.RTSCameraLogic.Instance;
            return logic != null && logic.Mission == mission && logic.SwitchFreeCameraLogic?.IsSpectatorCamera == true;
        }

        /// <summary>
        /// A field battle, siege or sally out: a mission with the game's battle-end logic. War Sails' sea battles are none of
        /// those and end by logic of their own, so the game's own mark for them counts too (DECISIONS WS2).
        /// </summary>
        internal static bool IsBattle(Mission mission) =>
            mission.CombatType == Mission.MissionCombatType.Combat &&
            (mission.IsFieldBattle || mission.IsSiegeBattle || mission.IsSallyOutBattle || mission.IsNavalBattle || mission.IsNavalRaidBattle ||
             mission.GetMissionBehavior<BattleEndLogic>() != null);

        private static string LoadedStandaloneModule()
        {
            try
            {
                foreach (var id in TaleWorlds.Engine.Utilities.GetModulesNames())
                {
                    foreach (var standalone in StandaloneModules)
                    {
                        if (string.Equals(id, standalone, StringComparison.OrdinalIgnoreCase)) return standalone;
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("rts", ex, "reading the module list");
            }

            return null;
        }

        /// <summary>Copies the settings into the RTS config objects that exist, and applies the hotkeys again.</summary>
        private static void Refill()
        {
            try
            {
                RtsHost.KeepCommandAfterFall = SettingsService.LocalDefaults.GetBool(K.RtsKeepCommandAfterFall);
                if (RtsHost.CameraOn)
                {
                    Fill(Cam.RTSCameraConfig.Instance);
                    if (Cam.HotKey.GameKeyConfig.Instance != null)
                    {
                        Fill(Cam.HotKey.GameKeyConfig.Instance);
                        Cam.HotKey.RTSCameraGameKeyCategory.Category?.Load();
                    }
                }

                if (RtsHost.CommandOn)
                {
                    Fill(Cmd.CommandSystemConfig.Instance);
                    if (Cmd.HotKey.CommandSystemGameKeyConfig.Instance != null)
                    {
                        Fill(Cmd.HotKey.CommandSystemGameKeyConfig.Instance);
                        Cmd.HotKey.CommandSystemGameKeyCategory.Category?.Load();
                    }
                }
            }
            catch (Exception ex)
            {
                Log.Error("rts", ex, "applying changed RTS settings");
            }
        }

        private static void Fill(object config)
        {
            if (config == null) return;
            var v = SettingsService.LocalDefaults;
            switch (config)
            {
                case Cam.RTSCameraConfig c:
                    FillCamera(c, v);
                    break;
                case Cmd.CommandSystemConfig c:
                    FillCommand(c, v);
                    break;
                case Cam.HotKey.GameKeyConfig c:
                    c.Category = CameraKeys(v);
                    break;
                case Cmd.HotKey.CommandSystemGameKeyConfig c:
                    c.Category = CommandKeys(v);
                    break;
                // MissionLibrary's own configs (its options menu, which the mod leaves out) keep their defaults.
            }
        }

        private static void FillCamera(Cam.RTSCameraConfig c, SettingsValues v)
        {
            c.TimingOfControlAllyAfterDeath = (Cam.ControlAllyAfterDeathTiming)v.GetInt(K.RtsControlAllyAfterDeath);
            c.PreferUnitsInSameFormation = v.GetBool(K.RtsPreferSameFormation);
            c.ControlTroopsInPlayerPartyOnly = v.GetBool(K.RtsPartyTroopsOnly);
            c.ControlHeroOnly = v.GetBool(K.RtsHeroesOnly);
            c.IgnoreRetreatingTroops = v.GetBool(K.RtsIgnoreRetreating);
            c.DefaultToFreeCamera = (Cam.DefaultToFreeCamera)v.GetInt(K.RtsDefaultToFreeCamera);
            c.RaisedHeight = v.GetFloat(K.RtsRaisedHeight);
            // None, AI, Player: the choice order is the game's AgentControllerType order.
            c.PlayerControllerInFreeCamera = v.GetInt(K.RtsCharacterControl);
            // Infantry .. HeavyCavalry, then General: the choice order is the game's FormationClass order.
            c.PlayerFormation = (FormationClass)v.GetInt(K.RtsPlayerFormation);
            c.AssignPlayerFormation = (Cam.AssignPlayerFormation)v.GetInt(K.RtsAssignPlayerFormation);
            // Measured battles (LAG.md): the test's camera follows the AI-controlled character, so the character stays with
            // the general as it does without the RTS camera. With the RTS default it joins the cavalry, so the camera would
            // show another part of the battle than in the runs without the RTS camera.
            if (DevFlags.Autotest && DevFlags.Has("/sns_autotest_perf")) c.AssignPlayerFormation = Cam.AssignPlayerFormation.DefaultOrGeneralFormation;
            c.ConstantSpeed = v.GetBool(K.RtsConstantSpeed);
            c.CameraHeightFollowsTerrain = v.GetBool(K.RtsHeightFollowsTerrain);
            c.IgnoreTerrain = v.GetBool(K.RtsIgnoreTerrain);
            c.IgnoreBoundaries = v.GetBool(K.RtsIgnoreBoundaries);
            c.LimitCameraDistance = v.GetBool(K.RtsLimitDistance);
            c.FollowFaceDirection = (Cam.FollowFaceDirection)v.GetInt(K.RtsFollowFacing);
            c.SwitchCameraOnOrdering = v.GetBool(K.RtsSwitchOnOrdering);
            c.OrderOnSwitchingCamera = v.GetBool(K.RtsOrderOnSwitching);
            c.KeepOrderUIOpenInFreeCamera = v.GetBool(K.RtsKeepOrderUiFree);
            c.KeepOrderUIOpenInElevatedCamera = v.GetBool(K.RtsKeepOrderUiElevated);
            c.ElevatedCameraTriggerMode = (Cam.ElevatedCameraTriggerMode)v.GetInt(K.RtsElevatedTrigger);
            c.ElevatedCameraDelay = v.GetFloat(K.RtsElevatedDelay);
            c.ElevatedCameraDuration = v.GetFloat(K.RtsElevatedDuration);
            c.ElevatedCameraOffDuration = v.GetFloat(K.RtsElevatedOffDuration);
            c.ShowHotKeyHint = v.GetBool(K.RtsHotkeyHint);
            c.DisplayMessage = v.GetBool(K.RtsMessages);
            c.SlowMotionFactor = v.GetFloat(K.RtsSlowMotionFactor);
            c.SlowMotionOnRtsView = v.GetBool(K.RtsSlowMotionInFreeCamera);
            c.SlowMotionHotkeyMode = (Cam.HotkeyMode)v.GetInt(K.RtsSlowMotionKeyMode);
            c.OverrideFastForwardSpeed = v.GetBool(K.RtsOverrideFastForward);
            c.FastForwardSpeed = v.GetFloat(K.RtsFastForwardSpeed);
            c.FastForwardHotkeyMode = (Cam.HotkeyMode)v.GetInt(K.RtsFastForwardKeyMode);
            c.FastForwardHideout = (Cam.FastForwardHideout)v.GetInt(K.RtsFastForwardHideout);
            c.PlayerShipControllerInFreeCamera = (Cam.PlayerShipController)v.GetInt(K.RtsShipControl);
            c.SteeringModeWhenPlayerStopsPiloting = (Cam.SteeringMode)v.GetInt(K.RtsShipSteering);
            c.SwitchNavalRetreatAndDelegateCommand = v.GetBool(K.RtsSwapRetreatDelegate);
            // The settings decide these, so the RTS code never asks or shows its first-battle hint; its cheats stay off.
            c.HasHintDisplayed = true;
            c.IsControlAllyAfterDeathPrompted = true;
            c.FastForwardHideoutPrompted = true;
            c.DisableDeathHotkeyEnabled = false;
            c.SwitchTeamHotkeyEnabled = false;
        }

        private static void FillCommand(Cmd.CommandSystemConfig c, SettingsValues v)
        {
            c.ClickToSelectFormation = v.GetBool(K.RtsClickSelect);
            c.AttackSpecificFormation = v.GetBool(K.RtsAttackFormation);
            c.DisableNativeAttack = v.GetBool(K.RtsDisableNativeAttack);
            c.BehaviorAfterCharge = (Cmd.BehaviorAfterCharge)v.GetInt(K.RtsAfterTargetEliminated);
            c.TroopHighlightStyleInCharacterMode = (Cmd.TroopHighlightStyle)v.GetInt(K.RtsHighlightCharacterMode);
            c.TroopHighlightStyleInRTSMode = (Cmd.TroopHighlightStyle)v.GetInt(K.RtsHighlightRtsMode);
            c.HighlightTroopsWhenShowingIndicators = (Cmd.ShowMode)v.GetInt(K.RtsHighlightWithIndicators);
            c.HighlightTroopsWithoutFormation = v.GetBool(K.RtsHighlightWithoutFormation);
            c.MovementTargetHighlightStyleInCharacterMode = (Cmd.MovementTargetHighlightStyle)v.GetInt(K.RtsTargetStyleCharacterMode);
            c.MovementTargetHighlightStyleInRTSMode = (Cmd.MovementTargetHighlightStyle)v.GetInt(K.RtsTargetStyleRtsMode);
            c.MovementTargetFadeOutDuration = v.GetFloat(K.RtsTargetFadeOut);
            c.CommandQueueFlagShowMode = (Cmd.ShowMode)v.GetInt(K.RtsQueueFlags);
            c.CommandQueueArrowShowMode = (Cmd.ShowMode)v.GetInt(K.RtsQueueArrows);
            c.CommandQueueFormationShapeShowMode = (Cmd.ShowMode)v.GetInt(K.RtsQueueShapes);
            c.FormationLockCondition = (Cmd.FormationLockCondition)v.GetInt(K.RtsFormationLock);
            c.FormationSpeedSyncMode = (Cmd.FormationSpeedSyncMode)v.GetInt(K.RtsSpeedSync);
            c.HollowSquare = v.GetBool(K.RtsHollowSquare);
            c.SquareFormationCornerFix = v.GetBool(K.RtsSquareCornerFix);
            c.CircleFormationUnitSpacingPreference = (Cmd.CircleFormationUnitSpacingPreference)v.GetInt(K.RtsCircleSpacing);
            c.OrderUIClickable = v.GetBool(K.RtsClickableOrders);
            c.OrderUIClickableExtension = v.GetBool(K.RtsClickableOrdersTargets);
            c.FacingEnemyByDefault = v.GetBool(K.RtsFaceEnemyByDefault);
            c.PreventNavalRaidMoveOrderReset = v.GetBool(K.RtsDisembarkFix);
            c.OverrideMountedUnitsIntervalThreshold = v.GetBool(K.RtsOverrideMountedSpacing);
            c.MountedUnitsIntervalThreshold = v.GetFloat(K.RtsMountedSpacing);
            c.AddDefensiveHoldOrder = v.GetBool(K.RtsDefensiveHold);
            c.AttackIfHit = v.GetBool(K.RtsAttackIfHit);
            c.FixAdvaneOrderForThrowing = v.GetBool(K.RtsThrowingFix);
            c.ApplyAdvanceOrderFixForAI = v.GetBool(K.RtsThrowingFixAi);
            c.ThrowerRatioThreshold = v.GetFloat(K.RtsThrowerRatio);
            c.RemainingAmmoRatioThreshold = v.GetFloat(K.RtsRemainingAmmoRatio);
            c.ShortenRangeBasedOnRemainingAmmo = v.GetBool(K.RtsShortenRange);
            c.EnableVolleyRelatedFeatures = v.GetBool(K.RtsVolley);
            c.VolleyPreAimingMode = (Cmd.VolleyPreAimingMode)v.GetInt(K.RtsVolleyPreAim);
            c.ReadyRatioInAutoVolley = v.GetFloat(K.RtsVolleyReadyRatio);
            c.MaxAimingTime = v.GetFloat(K.RtsVolleyMaxAimTime);
            c.AutoVolleyByWeaponTypeForNonThrown = v.GetBool(K.RtsAutoVolleyBows);
            c.AutoVolleyByWeaponTypeForThrown = v.GetBool(K.RtsAutoVolleyThrown);
            c.HasHintDisplayed = true;
        }

        private static CamKeys.SerializedGameKeyCategory CameraKeys(SettingsValues v)
        {
            var category = new CamKeys.SerializedGameKeyCategory { CategoryId = Cam.HotKey.RTSCameraGameKeyCategory.CategoryId };
            void Add(string id, string key)
            {
                var keys = new List<InputKey>();
                if (TryKey(v, key, out var k)) keys.Add(k);
                category.GameKeySequences.Add(new CamKeys.SerializedGameKeySequence
                {
                    StringId = id,
                    GameKeyAlternatives = new List<CamKeys.SerializedGameKeySequenceAlternative>
                    {
                        new CamKeys.SerializedGameKeySequenceAlternative { KeyboardKeys = keys }
                    }
                });
            }

            Add(nameof(Cam.HotKey.GameKeyEnum.FreeCamera), K.RtsKeyFreeCamera);
            Add(nameof(Cam.HotKey.GameKeyEnum.ControlTroop), K.RtsKeyControlTroop);
            Add(nameof(Cam.HotKey.GameKeyEnum.SelectCharacter), K.RtsKeySelectCharacter);
            Add(nameof(Cam.HotKey.GameKeyEnum.ToggleHUD), K.RtsKeyToggleHud);
            Add(nameof(Cam.HotKey.GameKeyEnum.Pause), K.RtsKeyPause);
            Add(nameof(Cam.HotKey.GameKeyEnum.SlowMotion), K.RtsKeySlowMotion);
            Add(nameof(Cam.HotKey.GameKeyEnum.Fastforward), K.RtsKeyFastForward);
            return category;
        }

        private static CmdKeys.SerializedGameKeyCategory CommandKeys(SettingsValues v)
        {
            var category = new CmdKeys.SerializedGameKeyCategory { CategoryId = Cmd.HotKey.CommandSystemGameKeyCategory.CategoryId };
            void Add(string id, string key)
            {
                var keys = new List<InputKey>();
                if (TryKey(v, key, out var k)) keys.Add(k);
                category.GameKeySequences.Add(new CmdKeys.SerializedGameKeySequence
                {
                    StringId = id,
                    GameKeyAlternatives = new List<CmdKeys.SerializedGameKeySequenceAlternative>
                    {
                        new CmdKeys.SerializedGameKeySequenceAlternative { KeyboardKeys = keys }
                    }
                });
            }

            Add(nameof(Cmd.HotKey.GameKeyEnum.AutoVolley), K.RtsKeyAutoVolley);
            Add(nameof(Cmd.HotKey.GameKeyEnum.ManualVolley), K.RtsKeyManualVolley);
            Add(nameof(Cmd.HotKey.GameKeyEnum.VolleyFire), K.RtsKeyVolleyFire);
            return category;
        }

        private static bool TryKey(SettingsValues v, string settingKey, out InputKey key)
        {
            key = default;
            var index = v.GetInt(settingKey);
            if (index <= 0 || index >= RtsKeys.InputKeyNames.Length) return false;
            if (Enum.TryParse(RtsKeys.InputKeyNames[index], out key)) return true;
            Log.Warn("RTS: the key " + RtsKeys.InputKeyNames[index] + " (" + settingKey + ") is not a key this game knows; left unbound.");
            return false;
        }
    }
}
