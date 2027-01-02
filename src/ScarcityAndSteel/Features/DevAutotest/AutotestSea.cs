using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using HarmonyLib;
using Helpers;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Naval;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.ObjectSystem;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_sea (War Sails only, DECISIONS WS1): the field battles of a run are fought at sea instead. Both parties
    /// get three ships and are put on the water off the nearest port; after the battle the ships go and the player's party
    /// stands where it stood. With -Join the server gives the ships and the joined player fights it. War Sails' own types are only reached by name, as the mod has no reference to the DLC.
    /// </summary>
    internal static class AutotestSea
    {
        internal static readonly bool Enabled = DevFlags.Autotest && DevFlags.Has("/sns_autotest_sea");

        /// <summary>Share of the test army that sails: about what three ships carry.</summary>
        internal const float ArmyShare = 0.5f;

        private static readonly string[] Hulls = { "northern_trade_ship", "nord_medium_ship", "vlandia_heavy_ship" };

        private static CampaignVec2 _ashore;
        private static bool _away;
        private static int _shots;

        /// <summary>Puts both parties on ships at sea; returns what went wrong, or null.</summary>
        internal static string SetSail(MobileParty main, MobileParty enemy)
        {
            var hulls = Hulls.Select(id => MBObjectManager.Instance.GetObject<ShipHull>(id)).ToArray();
            if (hulls.Any(hull => hull == null)) return "no ship hulls in this game: is War Sails on?";
            var port = Settlement.All.Where(s => s.HasPort).OrderBy(s => s.GatePosition.DistanceSquared(main.Position)).FirstOrDefault();
            if (port == null) return "no port on this map";
            var water = NavigationHelper.FindPointAroundPosition(port.PortPosition, MobileParty.NavigationType.Naval, 12f, 4f);
            if (water.IsOnLand) return "no water found off " + port.Name;

            _ashore = main.Position;
            _away = true;
            foreach (var party in new[] { main, enemy })
            {
                foreach (var hull in hulls) ChangeShipOwnerAction.ApplyByMobilePartyCreation(party.Party, new Ship(hull));
                party.Position = water;
                party.IsCurrentlyAtSea = true;
            }

            Log.Info("[autotest] at sea off " + port.Name + " (" + water.X.ToString("0") + ", " + water.Y.ToString("0") + "): " + main.Ships.Count + " ships against " + enemy.Ships.Count + ".");
            return null;
        }

        /// <summary>The server's word to a joined player on where the battle at sea is, for its answer.</summary>
        internal static string Where(MobileParty party) =>
            ";sea=" + party.Position.X.ToString("0.000", CultureInfo.InvariantCulture) + "," + party.Position.Y.ToString("0.000", CultureInfo.InvariantCulture) +
            ";ships=" + party.Ships.Count.ToString(CultureInfo.InvariantCulture);

        /// <summary>
        /// A joined player's game: once the ships the server gave have come, both parties go where the server put them (a
        /// player's own party moves by its own game). Says what Coop had brought over by itself; null while still waiting.
        /// </summary>
        internal static string Follow(MobileParty main, MobileParty enemy, string where, string ships)
        {
            if (main.Ships.Count.ToString(CultureInfo.InvariantCulture) != ships || enemy.Ships.Count.ToString(CultureInfo.InvariantCulture) != ships) return null;
            var at = where.Split(',');
            var water = new CampaignVec2(new Vec2(float.Parse(at[0], CultureInfo.InvariantCulture), float.Parse(at[1], CultureInfo.InvariantCulture)), false);
            var found = "the ships came over (" + main.Ships.Count + " and " + enemy.Ships.Count + "); at sea in this game before the test's own move: player " +
                        (main.IsCurrentlyAtSea ? "yes" : "no") + ", opponents " + (enemy.IsCurrentlyAtSea ? "yes" : "no");
            _ashore = main.Position;
            _away = true;
            foreach (var party in new[] { main, enemy })
            {
                party.Position = water;
                party.IsCurrentlyAtSea = true;
            }

            return found;
        }

        /// <summary>The player's party back on land, without ships; those of a joined player are the server's to take.</summary>
        internal static string ComeAshore(MobileParty main, bool takeShips = true)
        {
            if (!_away || main == null) return null;
            _away = false;
            // Ashore first: a party that loses its last ship at sea drifts on a raft and can't fight.
            main.IsCurrentlyAtSea = false;
            main.Position = _ashore;
            if (!takeShips) return "the party is ashore again";
            var ships = main.Ships.ToList();
            foreach (var ship in ships) DestroyShipAction.Apply(ship);
            return ships.Count + " ship(s) taken away, the party is ashore again";
        }

        /// <summary>The ship order of a formation ("Engage", "Stop" ...), or null for one without a ship.</summary>
        internal static string ShipOrderOf(Mission mission, Formation formation)
        {
            var logic = mission.MissionBehaviors.FirstOrDefault(b => b.GetType().Name == "NavalShipsLogic");
            if (logic == null) return null;
            foreach (var ship in (IEnumerable)Traverse.Create(logic).Property("AllShips").GetValue())
            {
                var it = Traverse.Create(ship);
                if (it.Property("Formation").GetValue() != formation) continue;
                return it.Property("ShipOrder").Property("MovementOrderEnum").GetValue()?.ToString();
            }

            return null;
        }

        /// <summary>One line on the ships of a battle: whose, how damaged, sunk or not, and the men aboard or overboard.</summary>
        internal static string Describe(Mission mission)
        {
            var logic = mission.MissionBehaviors.FirstOrDefault(b => b.GetType().Name == "NavalShipsLogic");
            if (logic == null) return "no ships in the mission";
            var ships = new List<string>();
            foreach (var ship in (IEnumerable)Traverse.Create(logic).Property("AllShips").GetValue())
            {
                var it = Traverse.Create(ship);
                var formation = it.Property("Formation").GetValue() as Formation;
                ships.Add((formation == null ? "nobody's" : formation.Team.Side + " " + ((int)formation.FormationIndex + 1) + " with " + formation.CountOfUnits + " men") +
                          " (hull " + it.Property("HitPoints").GetValue() + ", order " + it.Property("ShipOrder").Property("MovementOrderEnum").GetValue() + ")");
            }

            var men = mission.Agents.Where(a => a.IsHuman && a.IsActive()).ToList();
            return ships.Count + " ships: " + string.Join("; ", ships) + "; " + men.Count + " men, " + men.Count(a => a.IsInWater()) + " in the water";
        }

        internal static void Shot(string what)
        {
            var path = Path.Combine(Path.GetDirectoryName(Log.FilePath) ?? "", "sns_ui_sea_" + ++_shots + "_" + what + ".png");
            if (File.Exists(path)) File.Delete(path);
            TaleWorlds.Engine.Utilities.TakeScreenshot(path);
        }
    }
}
