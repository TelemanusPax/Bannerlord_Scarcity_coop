using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using ScarcityAndSteel.Core.Ashen;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Legends;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using Helpers;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace ScarcityAndSteel.Features.Ashen
{
    /// <summary>
    /// Makes the Ashen Host out of the game's own parts, the way the game makes rebels and players make realms: clans,
    /// lords, a kingdom and their parties (DECISIONS AH2). Nothing of it is the mod's own kind of object, so Coop carries it
    /// to every player and a save opens without the mod. Authority only.
    /// </summary>
    internal static class AshenRealm
    {
        internal const string RealmId = "sns_ashen_host";
        internal const int Captains = 3;
        internal const int Seconds = 4;

        private const string CultureId = "sturgia";
        private const uint Black = 0xFF0B0C11;
        private const uint Ember = 0xFFEA4F00;
        /// <summary>The game's own banner icons: three tongues of fire for the warlord and the realm; a masked helm, a longship and a dragon for the captains.</summary>
        private static readonly int[] Emblems = { 218, 347, 332, 120 };

        /// <summary>Its soldiers: hard men of the north and the hills, some riders from the steppe, and how many of a hundred.</summary>
        private static readonly KeyValuePair<string, int>[] Muster =
        {
            Of("sturgian_veteran_warrior", 13), Of("sturgian_ulfhednar", 12), Of("sturgian_shock_troop", 9), Of("sturgian_spearman", 9), Of("battanian_veteran_falxman", 7),
            Of("battanian_wildling", 5), Of("sturgian_berzerker", 7), Of("sturgian_veteran_bowman", 10), Of("sturgian_archer", 9), Of("battanian_fian", 3),
            Of("sturgian_horse_raider", 5), Of("druzhinnik", 4), Of("khuzait_heavy_horse_archer", 4), Of("sturgian_hardened_brigand", 3),
        };

        private static readonly string[] WarlordGear = { "goggled_helmet_over_full_mail", "imperial_scale_armor", "armored_bearskin", "mail_mitten_h", "battania_warlord_boots", "aserai_2haxe_3_t5", "sturgia_2haxe_2_t5" };
        private static readonly string[] WarlordWomanGear = { "spiked_helmet_with_facemask", "sturgian_lamellar_fortified", "armored_bearskin", "mail_mitten_h", "battania_warlord_boots", "vlandia_2hsword_1_t5", "aserai_2haxe_3_t5" };
        private static readonly string[] CaptainGear = { "spiked_helmet_with_facemask", "sturgian_lamellar_base", "battania_warlord_pauldrons", "mail_mitten_h", "strapped_mail_chausses", "sturgia_2haxe_2_t5", "battania_2hsword_5_t5" };

        private static KeyValuePair<string, int> Of(string id, int share) => new KeyValuePair<string, int>(id, share);

        /// <summary>By its id, which every machine has the same, so it needs no knowledge of the story.</summary>
        /// <summary>
        /// Whether this is the Host's realm: by the saved story, which knows its number. Coop's server gives every realm made in a
        /// running campaign a number of its own in place of the one asked for ("Created_12").
        /// </summary>
        internal static bool IsHost(IFaction faction)
        {
            if (!(faction is Kingdom realm) || realm.StringId == null) return false;
            var id = AshenClient.RealmId ?? AshenBehavior.Current?.State.RealmId; // asked for every question about a war: no look-up here
            return !string.IsNullOrEmpty(id) && realm.StringId == id || realm.StringId.StartsWith(RealmId, StringComparison.Ordinal);
        }

        /// <summary>The Host makes no peace, with anybody (while the feature is on).</summary>
        internal static bool IsEndless(IFaction one, IFaction two)
        {
            one = one?.MapFaction; // a clan of the Host counts as the Host, and has no quarrel with it
            two = two?.MapFaction;
            return one != null && two != null && one != two && (IsHost(one) || IsHost(two)) && !one.IsEliminated && !two.IsEliminated && !one.IsBanditFaction && !two.IsBanditFaction && Settings.On(K.Ashen);
        }

        internal static Kingdom Find(AshenState state)
            => string.IsNullOrEmpty(state?.RealmId) || Campaign.Current == null ? null : Kingdom.All.FirstOrDefault(each => each.StringId == state.RealmId && !each.IsEliminated);

        /// <summary>
        /// A town of an AI clan, far from the middle of the land, that nobody besieges and no player is in or near: the Host
        /// comes over the sea, and Calradia's edges are its coasts.
        /// </summary>
        internal static Settlement ChooseSeat(IReadOnlyList<MobileParty> players)
        {
            var towns = Town.AllTowns.Where(each => each?.Settlement != null).Select(each => each.Settlement).ToList();
            if (towns.Count == 0) return null;
            var middle = new Vec2(towns.Average(each => each.GatePosition.X), towns.Average(each => each.GatePosition.Y));
            Settlement best = null;
            var most = float.MinValue;
            foreach (var town in towns)
            {
                if (town.OwnerClan == null || PlayerHeroes.IsPlayerLike(town.OwnerClan.Leader) || town.IsUnderSiege || town.Party?.MapEvent != null || town.OwnerClan.Leader == null) continue;
                // Not a realm's last place: that would end the realm in the same night.
                if (town.OwnerClan.Kingdom != null && town.OwnerClan.Kingdom.Settlements.Count(each => each.IsFortification) < 2) continue;
                if (players.Any(each => each.CurrentSettlement == town || each.BesiegedSettlement == town)) continue;
                var worth = town.GatePosition.Distance(middle);
                if (town.HasPort) worth += 60f;
                if (players.Any(each => each.Position.Distance(town.GatePosition) < 30f)) worth -= 100f;
                if (worth <= most) continue;
                // An island of War Sails' map would hold the Host, and players without a ship couldn't come to it (AH20).
                if (CampaignAi.LandRoute.CutOff(town)) continue;
                most = worth;
                best = town;
            }

            return best;
        }

        /// <summary>The men realms have in the field, for the size of the landing.</summary>
        internal static int FieldMen(out int realms)
        {
            realms = 0;
            var men = 0;
            foreach (var realm in Kingdom.All)
            {
                if (realm.IsEliminated || IsHost(realm)) continue;
                var here = realm.WarPartyComponents.Where(each => each?.MobileParty != null && each.MobileParty.IsLordParty).Sum(each => each.MobileParty.MemberRoster.TotalManCount);
                if (here < 100) continue;
                realms++;
                men += here;
            }

            return men;
        }

        /// <summary>False when it can't: whatever was made for it is gone again then.</summary>
        internal static bool Land(AshenState state, Settlement seat, int men)
        {
            try
            {
                if (Raise(state, seat, men)) return true;
            }
            catch (Exception ex)
            {
                Log.Error(AshenFeature.FeatureId, ex, "the landing");
            }

            Scatter(state);
            state.Lords.Clear();
            state.Fiefs.Clear();
            state.RealmId = "";
            return false;
        }

        private static bool Raise(AshenState state, Settlement seat, int men)
        {
            var culture = MBObjectManager.Instance.GetObject<CultureObject>(CultureId) ?? seat.Culture;
            var warlord = AshenLore.WarlordOf(state.Coming);
            var captains = AshenLore.CaptainsOf(state.Coming, Captains);
            var seconds = AshenLore.SecondsOf(state.Coming, Seconds);
            var houses = AshenLore.HousesOf(state.Coming, Captains + 1);
            var before = seat.OwnerClan;
            state.Lords.Clear();
            state.Fiefs.Clear();

            var clans = new List<Clan>();
            var lords = new List<Hero>();
            for (var i = 0; i <= Captains; i++)
            {
                var leader = MakeLord(culture, seat, i == 0 ? warlord.Name : captains[i - 1].Split(' ')[0], i == 0 ? warlord.FullName : captains[i - 1],
                    i == 0 ? warlord.IsWoman : AshenLore.IsWoman(captains[i - 1]), i == 0 ? 48 : 34 + i * 3, i == 0 ? 280 : 220,
                    i > 0 ? CaptainGear : warlord.IsWoman ? WarlordWomanGear : WarlordGear, i);
                if (leader == null) return false;
                var clan = Clan.CreateSettlementRebelClan(seat, leader, Emblems[i % Emblems.Length]);
                clan.ChangeClanName(Text(houses[i]), Text(houses[i]));
                clan.Culture = culture;
                clan.Color = Black;
                clan.Color2 = Ember;
                clan.Banner = Banner.CreateOneColoredBannerWithOneIcon(Black, Ember, Emblems[i % Emblems.Length]);
                clan.IsRebelClan = false;
                clan.IsNoble = true;
                clan.AddRenown(i == 0 ? 6500 : 4200, false);
                leader.Clan = clan;
                clans.Add(clan);
                lords.Add(leader);
                state.Lords.Add(new AshenLord { Id = leader.StringId, Name = LegendTexts.Name(leader), ClanId = clan.StringId, Rank = i });
            }

            for (var i = 0; i < Seconds; i++)
            {
                var second = MakeLord(culture, seat, seconds[i], seconds[i], AshenLore.IsWoman(seconds[i]), 24 + i * 4, 170, null, 100 + i);
                if (second == null) continue;
                second.Clan = clans[i % clans.Count];
                lords.Add(second);
                state.Lords.Add(new AshenLord { Id = second.StringId, Name = LegendTexts.Name(second), ClanId = second.Clan.StringId, Rank = 100 + i });
            }

            foreach (var lord in lords) lord.ChangeState(Hero.CharacterStates.Active);

            Campaign.Current.KingdomManager.CreateKingdom(Text(AshenLore.RealmName), Text(AshenLore.InformalName), culture, clans[0], null,
                Text("They came over the sea in burning ships. Nobody knows where from, and nobody who asked them has come back."), Text(AshenLore.RealmName),
                Text(warlord.IsWoman ? "Ash Queen" : "Ash King"), RealmId + "_" + state.Coming, Banner.CreateOneColoredBannerWithOneIcon(Black, Ember, Emblems[0]), Black, Ember);
            var realm = clans[0].Kingdom;
            if (realm == null) return false;
            state.RealmId = realm.StringId;
            state.RealmName = AshenLore.InformalName;
            for (var i = 1; i < clans.Count; i++) ChangeKingdomAction.ApplyByJoinToKingdom(clans[i], realm, CampaignTime.Never, false);
            WarOnAll(realm);

            // As the game does it when a town rebels: the garrison is gone, the town is theirs.
            Garrison(seat, culture, 0);
            ChangeOwnerOfSettlementAction.ApplyByRebellion(lords[0], seat);
            Settle(state, seat, before, culture, Math.Max(150, men / 10));

            foreach (var each in state.Lords)
            {
                var hero = lords.First(lord => lord.StringId == each.Id);
                hero.ChangeHeroGold(each.IsWarlord ? 200000 : 100000);
                Raise(hero, seat, (int)(men * AshenPlan.Share(each.Rank, Captains, Seconds)));
            }

            // The game dresses whoever becomes a ruler as one, on a horse.
            foreach (var each in state.Lords) Arm(state, each, lords.First(lord => lord.StringId == each.Id));
            foreach (var clan in clans) ChangeClanInfluenceAction.Apply(clan, 2500f);
            state.SeatId = seat.StringId;
            state.SeatName = LegendTexts.Name(seat);
            return true;
        }

        /// <summary>
        /// At war with every realm and with every clan of a player that has none. Asked of the war itself: IsAtWarWith is always true for the Host (IsEndless).
        /// </summary>
        internal static void WarOnAll(Kingdom realm)
        {
            foreach (var other in Kingdom.All.ToList())
                if (other != realm && !other.IsEliminated && !realm.GetStanceWith(other).IsAtWar) DeclareWarAction.ApplyByKingdomCreation(realm, other);
            foreach (var clan in Clan.NonBanditFactions.ToList())
                if (clan.Kingdom == null && !clan.IsEliminated && clan.Leader != null && PlayerHeroes.IsPlayerLike(clan.Leader) && !realm.GetStanceWith(clan).IsAtWar) DeclareWarAction.ApplyByDefault(realm, clan);
        }

        /// <summary>A place the Host has just taken: whose it was, and men, food and quiet in it.</summary>
        internal static void Settle(AshenState state, Settlement place, Clan before, CultureObject culture, int garrison)
        {
            if (before != null && !before.StringId.Contains("sns_ashen") && state.Fiefs.All(each => each.SettlementId != place.StringId) && state.Lords.All(each => each.ClanId != before.StringId))
                state.Fiefs.Add(new AshenFief { SettlementId = place.StringId, ClanId = before.StringId });
            if (place.Town == null) return;
            if (garrison > 0) Garrison(place, culture, garrison);
            place.Town.Loyalty = 100f;
            place.Town.InRebelliousState = false;
            place.Town.FoodStocks = place.Town.FoodStocksUpperLimit();
        }

        private static void Garrison(Settlement place, CultureObject culture, int men)
        {
            if (place.Town == null) return;
            if (place.Town.GarrisonParty == null) place.AddGarrisonParty();
            var roster = place.Town.GarrisonParty?.MemberRoster;
            if (roster == null) return;
            if (men <= 0) roster.Clear();
            else Fill(roster, men);
        }

        /// <summary>A lord's party at a place of the Host's, with so many soldiers and food for a month.</summary>
        internal static MobileParty Raise(Hero hero, Settlement at, int men)
        {
            var party = hero.PartyBelongedTo ?? MobilePartyHelper.SpawnLordParty(hero, at);
            if (party == null) return null;
            var roster = party.MemberRoster;
            foreach (var troop in roster.GetTroopRoster().Where(each => !each.Character.IsHero).ToList()) roster.AddToCounts(troop.Character, -troop.Number, false, -troop.WoundedNumber);
            Fill(roster, men);
            Feed(party);
            return party;
        }

        internal static void Fill(TroopRoster roster, int men)
        {
            var sorts = Muster.Select(each => new KeyValuePair<CharacterObject, int>(CharacterObject.Find(each.Key), each.Value)).Where(each => each.Key != null).ToList();
            var all = sorts.Sum(each => each.Value);
            if (all == 0) return;
            var left = men;
            foreach (var sort in sorts.Skip(1))
            {
                var number = men * sort.Value / all;
                if (number <= 0) continue;
                roster.AddToCounts(sort.Key, number);
                left -= number;
            }

            if (left > 0) roster.AddToCounts(sorts[0].Key, left);
        }

        internal static void Feed(MobileParty party)
        {
            var grain = DefaultItems.Grain;
            if (grain == null || party.GetNumDaysForFoodToLast() >= 15) return;
            party.ItemRoster.AddToCounts(grain, Math.Max(5, party.MemberRoster.TotalManCount / 2));
        }

        private static Hero MakeLord(CultureObject culture, Settlement seat, string first, string name, bool isWoman, int age, int skill, string[] gear, int rank)
        {
            var template = culture.LordTemplates.Where(each => each.IsFemale == isWoman).Skip(rank % 5).FirstOrDefault() ?? culture.LordTemplates.FirstOrDefault(each => each.IsFemale == isWoman) ?? culture.LordTemplates.FirstOrDefault();
            if (template == null) return null;
            var hero = HeroCreator.CreateSpecialHero(template, seat, null, null, age);
            hero.SetName(Text(name), Text(first));
            foreach (var each in new[] { DefaultSkills.OneHanded, DefaultSkills.TwoHanded, DefaultSkills.Polearm, DefaultSkills.Athletics, DefaultSkills.Tactics, DefaultSkills.Leadership, DefaultSkills.Riding })
                hero.HeroDeveloper.SetInitialSkillLevel(each, Math.Min(300, skill));
            hero.HeroDeveloper.SetInitialSkillLevel(DefaultSkills.Steward, 200);
            if (rank == 0)
            {
                hero.Weight = 0.95f;
                hero.Build = 1f;
            }

            if (gear != null) Dress(hero, gear);
            return hero;
        }

        /// <summary>The warlord and his captains in their own gear, on foot, should anything have changed it.</summary>
        internal static void Arm(AshenState state, AshenLord lord, Hero hero)
        {
            if (hero == null || !lord.IsWarlord && !lord.IsCaptain) return;
            var gear = lord.IsCaptain ? CaptainGear : AshenLore.WarlordOf(state.Coming).IsWoman ? WarlordWomanGear : WarlordGear;
            if (hero.BattleEquipment[EquipmentIndex.Horse].IsEmpty && hero.BattleEquipment[EquipmentIndex.Weapon0].Item?.StringId == gear[5]) return;
            Dress(hero, gear);
        }

        /// <summary>Slot by slot, as the game does it: Coop follows each slot.</summary>
        private static void Dress(Hero hero, string[] gear)
        {
            var slots = new[] { EquipmentIndex.Head, EquipmentIndex.Body, EquipmentIndex.Cape, EquipmentIndex.Gloves, EquipmentIndex.Leg, EquipmentIndex.Weapon0, EquipmentIndex.Weapon1 };
            for (var i = 0; i < slots.Length && i < gear.Length; i++)
            {
                var item = MBObjectManager.Instance.GetObject<ItemObject>(gear[i]);
                if (item != null) hero.BattleEquipment[slots[i]] = new EquipmentElement(item);
            }

            // They fight on foot, where everybody can get at them.
            hero.BattleEquipment[EquipmentIndex.Horse] = EquipmentElement.Invalid;
            hero.BattleEquipment[EquipmentIndex.HorseHarness] = EquipmentElement.Invalid;
            hero.BattleEquipment[EquipmentIndex.Weapon2] = EquipmentElement.Invalid;
            hero.BattleEquipment[EquipmentIndex.Weapon3] = EquipmentElement.Invalid;
        }

        /// <summary>The Host is broken: its places go back to who held them, its lords are gone.</summary>
        internal static void Scatter(AshenState state)
        {
            var realm = Find(state);
            // Named by the story, not by the realm: a clan that has left it is still one of theirs.
            var own = Clan.All.Where(each => state.Lords.Any(lord => lord.ClanId == each.StringId)).ToList();
            if (realm != null)
            {
                foreach (var place in realm.Settlements.Where(each => each.IsFortification).ToList())
                {
                    var owner = HeirOf(state, place);
                    if (owner == null) continue;
                    place.SiegeEvent?.FinalizeSiegeEvent();
                    ChangeOwnerOfSettlementAction.ApplyByGift(place, owner);
                }

                // Clans of others that swore to it walk away, a player's in peace; its own bands end before the realm does, the warlord's last.
                foreach (var clan in realm.Clans.Except(own).ToList())
                {
                    ChangeKingdomAction.ApplyByLeaveByKingdomDestruction(clan, false);
                    if (clan.Leader == null || !PlayerHeroes.IsPlayerLike(clan.Leader)) continue;
                    foreach (var other in Kingdom.All.ToList())
                        if (other != realm && !other.IsEliminated && clan.IsAtWarWith(other)) MakePeaceAction.Apply(clan, other);
                }

                foreach (var clan in own.Where(each => each != realm.RulingClan))
                    if (!clan.IsEliminated) DestroyClanAction.Apply(clan);
                if (!realm.IsEliminated) DestroyKingdomAction.Apply(realm);
            }

            foreach (var clan in own)
                if (!clan.IsEliminated) DestroyClanAction.Apply(clan);
        }

        /// <summary>
        /// On a co-op player's machine: the host has ended the realm, and Coop doesn't say so to the players, whose games would go on
        /// listing it as a realm at war with theirs. Marks it as gone here too; the host's campaign isn't touched.
        /// </summary>
        internal static void Bury(AshenState state)
        {
            if (_buried == state.RealmId || string.IsNullOrEmpty(state.RealmId)) return;
            _buried = state.RealmId;
            var realm = Kingdom.All.FirstOrDefault(each => each.StringId == state.RealmId);
            if (realm == null || realm.IsEliminated || EliminatedField == null) return;
            EliminatedField.SetValue(realm, true);
            foreach (var other in Kingdom.All) other.UpdateFactionsAtWarWith();
            foreach (var clan in Clan.All) if (!clan.IsEliminated) clan.UpdateFactionsAtWarWith();
            Log.Info("[" + AshenFeature.FeatureId + "] the host has ended " + realm.StringId + "; it is gone here too.");
        }

        /// <summary>A campaign ends.</summary>
        internal static void Forget() => _buried = null;

        private static readonly FieldInfo EliminatedField = typeof(Kingdom).GetField("_isEliminated", BindingFlags.Instance | BindingFlags.NonPublic);
        private static string _buried;

        private static Hero HeirOf(AshenState state, Settlement place)
        {
            // It opens its gates to a player who stands before them.
            var besieger = place.SiegeEvent?.BesiegerCamp?.LeaderParty?.LeaderHero;
            if (besieger != null && PlayerHeroes.IsPlayerLike(besieger) && besieger.Clan?.Leader != null) return besieger.Clan.Leader;
            var before = state.Fiefs.Find(each => each.SettlementId == place.StringId)?.ClanId;
            var clan = before == null ? null : Clan.All.FirstOrDefault(each => each.StringId == before);
            if (clan != null && !clan.IsEliminated && clan.Leader != null && clan.Leader.IsAlive) return clan.Leader;
            Kingdom nearest = null;
            var least = float.MaxValue;
            foreach (var realm in Kingdom.All)
            {
                if (realm.IsEliminated || realm.StringId == state.RealmId || realm.Leader == null || !realm.Leader.IsAlive) continue;
                foreach (var other in realm.Settlements)
                {
                    if (!other.IsFortification) continue;
                    var distance = other.GatePosition.DistanceSquared(place.GatePosition);
                    if (distance >= least) continue;
                    least = distance;
                    nearest = realm;
                }
            }

            return nearest?.Leader;
        }

        internal static TextObject Text(string text) => new TextObject("{=!}" + text);
    }
}
