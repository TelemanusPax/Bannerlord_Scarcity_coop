using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Legends;
using ScarcityAndSteel.Features.Skills;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Legends
{
    /// <summary>The names the chronicle uses for the game's people, realms and places.</summary>
    internal static class LegendTexts
    {
        internal static string Name(Hero hero) => Chronicle.Clean(hero?.Name?.ToString());

        internal static string Name(Settlement place) => Chronicle.Clean(place?.Name?.ToString());

        internal static string FirstName(Hero hero) => Chronicle.Clean((hero?.FirstName ?? hero?.Name)?.ToString());

        /// <summary>As the game says it after "the": "Khuzaits", "Southern Empire"; "clan Comnos" for those without a realm.</summary>
        internal static string Realm(IFaction faction)
        {
            var name = faction is Kingdom kingdom ? kingdom.InformalName ?? kingdom.Name : faction?.Name;
            var text = Chronicle.Clean(name?.ToString());
            if (faction is Clan clan && !clan.IsBanditFaction) return BattleProse.House(text);
            return text.StartsWith("the ", System.StringComparison.OrdinalIgnoreCase) ? text.Substring(4) : BattleProse.Capital(text);
        }

        /// <summary>"Haqan the Bold of the Khuzaits".</summary>
        internal static string WithRealm(Hero hero) => BattleProse.Side(Name(hero), Realm(hero?.MapFaction));

        internal static Settlement Nearest(Vec2 position)
        {
            Settlement best = null;
            var distance = float.MaxValue;
            foreach (var settlement in Settlement.All)
            {
                if (!settlement.IsFortification && !settlement.IsVillage) continue;
                var here = settlement.GatePosition.DistanceSquared(position);
                if (here >= distance) continue;
                distance = here;
                best = settlement;
            }

            return best;
        }

        internal static string Place(MapEvent battle)
            => Chronicle.Clean((battle.MapEventSettlement ?? Nearest(battle.Position.ToVec2()))?.Name?.ToString());

        /// <summary>Who commands a side: its leading party's hero, else the hero with the most men.</summary>
        internal static Hero Commander(MapEventSide side)
            => side?.LeaderParty?.LeaderHero ?? side?.Parties.Where(each => each?.Party?.LeaderHero != null).OrderByDescending(each => each.Party.NumberOfAllMembers)
                .Select(each => each.Party.LeaderHero).FirstOrDefault();

        internal static BattleSort Sort(MapEvent battle)
            => battle.IsNavalMapEvent ? BattleSort.Sea : battle.IsSiegeAssault ? BattleSort.Storm : battle.IsSallyOut || battle.IsSiegeAmbush ? BattleSort.SallyOut : battle.IsSiegeOutside ? BattleSort.Relief : BattleSort.Field;

        internal static string Clans(params Clan[] clans) => string.Join(",", clans.Where(each => each != null).Select(each => each.StringId).Distinct());

        internal static IEnumerable<Hero> PlayersIn(MapEventSide side)
            => side == null ? Enumerable.Empty<Hero>() : side.Parties.Select(each => each?.Party?.LeaderHero).Where(PlayerHeroes.IsPlayerCharacter);

        /// <summary>Whose weddings, births and deaths everybody hears of.</summary>
        internal static bool IsNotable(Hero hero)
            => hero != null && (PlayerHeroes.IsPlayerLike(hero) || hero.Clan?.Kingdom != null && hero.Clan.Kingdom.RulingClan == hero.Clan);
    }
}
