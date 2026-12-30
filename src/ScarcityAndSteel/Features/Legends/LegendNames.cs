using ScarcityAndSteel.Core.Legends;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Legends
{
    /// <summary>
    /// Writes a lord's epithet into their name, through the call the game's own renaming uses, which the co-op mod carries
    /// to every player. The name before it is kept in the book, so switching the feature off gives it back.
    /// </summary>
    internal static class LegendNames
    {
        internal static void Apply(LordRecord lord, Hero hero)
        {
            var now = LegendTexts.Name(hero);
            if (lord.Applied.Length > 0 && now != lord.Applied)
            {
                lord.Name = now; // renamed by a player since: that is their name now
                lord.Applied = "";
            }
            else if (lord.Applied.Length == 0 && now.Length > 0) lord.Name = now;

            var wears = lord.Epithet.Length > 0 && Settings.On(K.LegendsNames) && !Epithets.HasOwnByname(lord.Name) &&
                        (Settings.On(K.LegendsNamesPlayers) ? true : !PlayerHeroes.IsPlayerLike(hero));
            var wanted = wears ? lord.FullName(hero.IsFemale) : lord.Name;
            if (wanted.Length == 0) return;
            lord.Applied = wears ? wanted : "";
            if (wanted == now) return;
            var first = hero.FirstName ?? new TextObject("{=!}" + lord.Name);
            hero.SetName(new TextObject("{=!}" + wanted), first);
            var army = hero.PartyBelongedTo?.Army;
            if (army != null && army.LeaderParty?.LeaderHero == hero) army.UpdateName();
            Log.Info("[" + LegendsFeature.FeatureId + "] " + hero.StringId + (wears ? " is now called by a name: " + lord.Epithet : " has their own name back") + ".");
        }
    }
}
