using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.CampaignSystem.Siege;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// The siege for a siege assault of the battle smoke test (/sns_autotest_sieges:N). The player's party, with the test
    /// army, besieges the nearest town of another faction the way the town menu's "Besiege the town" does (war is declared
    /// first when needed, and peace made again afterwards). The siege camp's preparations are finished at once, so "Lead
    /// an assault" is open, and every free wall slot of the defenders gets an engine (mangonels and ballistas, finished the
    /// way the game finishes the ones the defenders build), so the assault has engines to raise as well as stone piles.
    /// Afterwards the siege is lifted the way the siege menu's "Leave" does.
    /// </summary>
    internal sealed class AutotestSiege
    {
        private IFaction _playerFaction;
        private IFaction _enemyFaction;
        private bool _declaredWar;

        public Settlement Town { get; private set; }

        public int WallLevel { get; private set; }

        /// <summary>Defender engines the test added for the assault.</summary>
        public int EnginesBuilt { get; private set; }

        /// <summary>Defender engines that already stood on the walls (the town's own).</summary>
        public int EnginesFound { get; private set; }

        public bool Lifted { get; private set; }

        /// <summary>Starts the siege and opens the siege menu; null when it is ready for the assault, otherwise why not.</summary>
        public string Start(MobileParty main)
        {
            _playerFaction = Clan.PlayerClan?.MapFaction;
            if (_playerFaction == null) return "the player has no clan";
            var from = main.Position;
            Town = Settlement.All
                .Where(s => s.IsTown && s.Town != null && !s.IsUnderSiege && s.SiegeEvent == null && s.Party?.MapEvent == null &&
                            s.MapFaction != null && s.MapFaction != _playerFaction)
                .OrderBy(s => AutotestAshen.Requested && Ashen.AshenRealm.IsHost(s.MapFaction) ? 0 : 1) // the Host's landing place, with -Ashen
                .ThenBy(s => s.GatePosition.DistanceSquared(from))
                .FirstOrDefault();
            if (Town == null) return "no town of another faction to besiege";
            _enemyFaction = Town.MapFaction;
            WallLevel = Town.Town.GetWallLevel();
            if (!FactionManager.IsAtWarAgainstFaction(_playerFaction, _enemyFaction))
            {
                DeclareWarAction.ApplyByDefault(_playerFaction, _enemyFaction);
                _declaredWar = true;
            }

            if (!FactionManager.IsAtWarAgainstFaction(_playerFaction, _enemyFaction)) return "war on " + _enemyFaction.Name + " was not declared";

            // As "Besiege the town" (from outside the gate): the siege, the player's side in it, then the siege menu.
            main.Position = Town.GatePosition;
            var siege = Campaign.Current.SiegeEventManager.StartSiegeEvent(Town, main);
            if (siege == null || main.BesiegerCamp == null) return "the siege did not start";
            PlayerSiege.StartPlayerSiege(BattleSideEnum.Attacker);
            var preparations = main.BesiegerCamp.SiegeEngines?.SiegePreparations;
            if (preparations == null) return "the siege camp has no preparations to finish";
            preparations.SetProgress(1f);
            BuildDefenderEngines(siege);
            PlayerSiege.StartSiegePreparation();
            return null;
        }

        public string Describe()
        {
            if (Town == null) return "no town picked";
            return "siege of " + Town.Name + " (" + (_enemyFaction?.Name?.ToString() ?? "no faction") + ", walls level " + WallLevel + ")" +
                   (_declaredWar ? ", war declared for it" : ", already at war") + ", preparations finished, " + EnginesBuilt +
                   " defender engine(s) built" + (EnginesFound > 0 ? " (" + EnginesFound + " already on the walls)" : string.Empty);
        }

        /// <summary>As the siege menu's "Leave" and "Go on": the party leaves the siege camp, the encounter or menu closes.</summary>
        public void Lift()
        {
            if (Lifted) return;
            Lifted = true;
            var main = MobileParty.MainParty;
            if (main?.BesiegerCamp == null) return;
            main.BesiegerCamp = null;
            if (PlayerEncounter.Current != null) PlayerEncounter.Finish(true);
            else if (Campaign.Current?.CurrentMenuContext != null) GameMenu.ExitToLast();
        }

        /// <summary>After the battle: the siege lifted if it still stands, peace made if the test declared the war.</summary>
        public string Finish()
        {
            var parts = new List<string>();
            try
            {
                if (MobileParty.MainParty?.BesiegerCamp != null)
                {
                    Lifted = false;
                    Lift();
                    parts.Add("siege lifted at the end");
                }

                if (Town != null)
                {
                    if (Town.MapFaction == _playerFaction) parts.Add(Town.Name + " CAPTURED by the assault");
                    else if (Town.IsUnderSiege) parts.Add(Town.Name + " STILL under siege");
                    else parts.Add("siege of " + Town.Name + " over");
                }

                parts.Add("player siege " + (PlayerSiege.PlayerSiegeEvent == null ? "closed" : "STILL OPEN"));
                if (_declaredWar && _enemyFaction != null && FactionManager.IsAtWarAgainstFaction(_playerFaction, _enemyFaction))
                {
                    MakePeaceAction.Apply(_playerFaction, _enemyFaction);
                    parts.Add("peace made with " + _enemyFaction.Name);
                }
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "ending the test siege");
                parts.Add("siege clean-up FAILED (exception)");
            }

            return string.Join(", ", parts);
        }

        /// <summary>
        /// An engine on every free wall slot of the defenders, built as the game builds one when its construction ends
        /// (deployed on the slot, then made a working engine with CreateSiegeObject).
        /// </summary>
        private void BuildDefenderEngines(SiegeEvent siege)
        {
            var defenders = siege.GetSiegeEventSide(BattleSideEnum.Defender);
            var slots = defenders?.SiegeEngines?.DeployedRangedSiegeEngines;
            if (slots == null) return;
            var types = new[] { DefaultSiegeEngineTypes.Catapult, DefaultSiegeEngineTypes.Ballista };
            for (var slot = 0; slot < slots.Length; slot++)
            {
                if (slots[slot] != null)
                {
                    EnginesFound++;
                    continue;
                }

                var type = types[slot % types.Length];
                var hitPoints = Campaign.Current.Models.SiegeEventModel.GetSiegeEngineHitPoints(siege, type, BattleSideEnum.Defender);
                var engine = new SiegeEvent.SiegeEngineConstructionProgress(type, 1f, hitPoints);
                defenders.SiegeEngines.DeploySiegeEngineAtIndex(engine, slot);
                siege.CreateSiegeObject(engine, defenders);
                EnginesBuilt++;
            }
        }
    }
}
