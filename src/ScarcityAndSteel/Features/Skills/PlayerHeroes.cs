using System;
using System.Linq.Expressions;
using System.Reflection;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// "The player, companions and family": every hero of a player's clan.
    ///  * Single-player: members of <see cref="Clan.PlayerClan"/> (main hero, companions, spouse, children).
    ///  * Co-op: Coop registers each player's hero in its PlayerManager; a clan counts when its leader is registered
    ///    (Coop's own rule for player clans). Read by reflection (no compile-time dependency on Coop). The server has
    ///    no player clan of its own, so Clan.PlayerClan is never used there.
    /// Deterministic on a given machine; only the authority's answer changes campaign state.
    /// </summary>
    internal static class PlayerHeroes
    {
        private static Func<object, bool> _coopLookup;
        private static volatile bool _coopLookupSearched;

        public static bool IsPlayerLike(Hero hero)
        {
            if (hero == null) return false;
            var clan = hero.Clan;
            if (!NetworkRole.CoopActive)
            {
                var playerClan = Clan.PlayerClan;
                return playerClan != null && clan == playerClan;
            }

            var lookup = CoopLookup();
            if (lookup != null)
            {
                try
                {
                    if (lookup(hero)) return true;
                    if (clan != null && lookup(clan)) return true;
                }
                catch (Exception ex)
                {
                    Log.Error("skills", ex, "Coop player lookup");
                }
            }

            // A client always knows its own clan; other players' clans are only needed for display there. The main
            // hero's current clan: Clan.PlayerClan stays the old one after Coop's "join clan" until rejoining (CO23).
            if (NetworkRole.IsCoopClient)
            {
                var own = Hero.MainHero?.Clan ?? Clan.PlayerClan;
                return own != null && clan == own;
            }

            return false;
        }

        /// <summary>
        /// The character a human player plays (not their companions or family): single-player the main hero; co-op a
        /// hero in Coop's player registry (a client also knows its own main hero). "Companions and family" automatic
        /// spending leaves exactly these heroes to their players.
        /// </summary>
        public static bool IsPlayerCharacter(Hero hero)
        {
            if (hero == null) return false;
            if (!NetworkRole.CoopActive) return hero == Hero.MainHero;
            if (NetworkRole.IsCoopClient && hero == Hero.MainHero) return true;
            var lookup = CoopLookup();
            if (lookup == null) return false;
            try
            {
                return lookup(hero);
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "Coop player lookup");
                return false;
            }
        }

        /// <summary>A lord outside the players' clans who learns by the players' rules (skills.lords.enabled, DECISIONS SK49).</summary>
        public static bool IsLearningLord(Hero hero)
            => hero != null && hero.IsLord && Settings.On(K.SkillsLords) && !IsPlayerLike(hero);

        /// <summary>A party a human player leads: single-player the main party; co-op a party in Coop's player registry.</summary>
        public static bool IsPlayerParty(MobileParty party)
        {
            if (party == null) return false;
            if (!NetworkRole.CoopActive) return party == MobileParty.MainParty;
            if (NetworkRole.IsCoopClient && party == MobileParty.MainParty) return true;
            var lookup = CoopLookup();
            if (lookup == null) return false;
            try
            {
                return lookup(party);
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "Coop player lookup");
                return false;
            }
        }

        private static Func<object, bool> CoopLookup()
        {
            // The map's AI thread may ask as well (MapReactions), so "searched" is set only once the search is over.
            if (_coopLookupSearched) return _coopLookup;
            try
            {
                foreach (var asm in AppDomain.CurrentDomain.GetAssemblies())
                {
                    Type type;
                    try
                    {
                        type = asm.GetType("GameInterface.Services.Players.PlayerManager", false);
                    }
                    catch
                    {
                        continue;
                    }

                    var method = type?.GetMethod("TryGetControlledObjectInfo", BindingFlags.Public | BindingFlags.Static);
                    if (method == null || method.ReturnType != typeof(bool)) continue;
                    var parameters = method.GetParameters();
                    if (parameters.Length != 2 || parameters[0].ParameterType != typeof(object) || !parameters[1].ParameterType.IsByRef) continue;

                    var obj = Expression.Parameter(typeof(object), "obj");
                    var info = Expression.Variable(parameters[1].ParameterType.GetElementType(), "info");
                    var body = Expression.Block(typeof(bool), new[] { info }, Expression.Call(method, obj, info));
                    _coopLookup = Expression.Lambda<Func<object, bool>>(body, obj).Compile();
                    _coopLookupSearched = true;
                    Log.Info("Skills: using Coop's PlayerManager to find player clans.");
                    return _coopLookup;
                }
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "binding Coop's PlayerManager");
            }

            _coopLookupSearched = true;
            Log.Warn("Skills: Coop is active but its PlayerManager was not found; in co-op only the local player's clan counts as a player clan.");
            return null;
        }
    }
}
