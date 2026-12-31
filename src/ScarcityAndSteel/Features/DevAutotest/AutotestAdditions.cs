using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using ScarcityAndSteel.Core.Characters;
using ScarcityAndSteel.Core.Guild;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.CampaignAi;
using ScarcityAndSteel.Features.Characters;
using ScarcityAndSteel.Features.Food;
using ScarcityAndSteel.Features.Guild;
using ScarcityAndSteel.Features.Promotion;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Inventory;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using LoadingWindow = TaleWorlds.Engine.LoadingWindow;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_additions: the features of 1.11.0 as a player uses them, in single-player and as a co-op player
    /// (/sns_autotest_join). The player goes to one of the players' fiefs with empty stores and gives food, renames a
    /// clan member and gives them and themself another face, buys at the Merchant's Guild, and after a battle
    /// (<see cref="HoldForPromotion"/>) makes a soldier a companion. After each step the authority says what it has, which
    /// must be what the player's game shows. Every campaign start logs the clans' members, the fiefs' food and the Guild
    /// (<see cref="LogStanding"/>), so that a run on the save of an earlier one shows what was kept.
    /// </summary>
    internal static partial class AutotestAdditions
    {
        internal const string Topic = "autotest.additions";
        internal const string NewName = "Autotest Renamed";
        private const int Grain = 300;
        private const int Gold = 300000;
        private const double StepLimitSeconds = 90;

        internal static readonly bool Requested = DevFlags.Autotest && DevFlags.Has("/sns_autotest_additions");

        private static readonly List<KeyValuePair<string, Func<double, bool>>> Steps = new List<KeyValuePair<string, Func<double, bool>>>();
        private static int _index = -1;
        private static DateTime _since;
        private static int _acted;
        private static int _failed;
        private static int _passed;
        private static Settlement _fief;
        private static Hero _member;
        private static Hero _faceOf;
        private static string _faceBefore;
        private static float _stocksBefore;
        private static int _foodBefore;
        private static ItemObject _bought;
        private static int _goldBefore;
        private static int _price;
        private static bool _promotionDone;
        private static int _companionsBefore;
        private static DateTime _promotionSince;

        private static bool Coop => NetworkRole.IsCoopClient;

        /// <summary>The step that takes a picture of the game's own box.</summary>
        internal static bool KeepsPopups => Requested && _index >= 0 && _index < Steps.Count && Steps[_index].Key == "the rename box";

        internal static string Summary => _passed + " addition check(s) passed, " + _failed + " FAILED";

        // ------------------------------------------------------------------ the authority's side

        internal static void Prepare()
        {
            if (Requested) SnsNet.OnQuery(Topic, Answer);
        }

        private static string Answer(SnsRequest request)
        {
            var parts = request.Key.Split(':');
            var player = request.Sender;
            var party = player?.PartyBelongedTo;
            if (party == null) return "problem=no party";
            switch (parts[0])
            {
                case "prepare":
                    var fief = Town.AllFiefs.Where(FoodDonations.IsPlayersFief).OrderBy(t => t.IsTown ? 0 : 1).ThenBy(t => t.FoodStocks).FirstOrDefault()?.Settlement;
                    if (fief == null)
                    {
                        fief = Town.AllTowns.OrderBy(t => t.Settlement.GatePosition.DistanceSquared(party.Position)).First().Settlement;
                        ChangeOwnerOfSettlementAction.ApplyByDefault(player, fief);
                    }

                    var member = player.Clan.Heroes.FirstOrDefault(h => h != player && h.IsAlive && CharacterEdits.IsGrown(h) && !FoodPlayers.IsHuman(h));
                    if (member == null)
                    {
                        member = Promotions.Create(player.Culture.BasicTroop);
                        AddCompanionAction.Apply(player.Clan, member);
                        AddHeroToPartyAction.Apply(member, party, false);
                    }

                    party.ItemRoster.AddToCounts(DefaultItems.Grain, Grain);
                    if (player.Gold < Gold) GiveGoldAction.ApplyBetweenCharacters(null, player, Gold - player.Gold, true);
                    LogFief(fief.Town, "as found");
                    fief.Town.FoodStocks = 0;
                    return "fief=" + fief.StringId + ";member=" + member.StringId;
                case "fief":
                    var town = Settlement.Find(parts[1])?.Town;
                    return town == null ? "problem=no fief" : "stocks=" + Text(town.FoodStocks) + ";food=" + FoodDonations.Carried(party).Sum(each => each.Count);
                case "hero":
                    var hero = Campaign.Current.CampaignObjectManager.Find<Hero>(parts[1]);
                    return hero == null ? "problem=no hero" : "name=" + hero.Name + ";face=" + FaceWatch.Of(hero).Replace(';', ',').Replace('=', '-');
                case "item":
                    var item = Game.Current.ObjectManager.GetObject<ItemObject>(parts[1]);
                    return "count=" + party.ItemRoster.GetItemNumber(item) + ";gold=" + player.Gold + ";at=" + (party.CurrentSettlement?.StringId ?? "none");
                case "guild":
                    var guild = GuildPlace.Find();
                    return guild == null ? "problem=no Guild" : "x=" + Text(guild.Position.X) + ";y=" + Text(guild.Position.Y) + ";gate=" + Text(guild.GatePosition.X) + ";what=" + GuildTravel.Describe().Replace(';', ',');
                case "companions":
                    return "count=" + player.Clan.Companions.Count + ";names=" + string.Join(", ", player.Clan.Companions.Select(Describe)).Replace(';', ',').Replace('=', '-');
                case "perks":
                case "earn":
                case "raised":
                    return AnswerPerks(parts, player);
                default:
                    return "problem=?";
            }
        }

        private static string Describe(Hero hero)
            => hero.StringId + " (" + hero.Name + ", " + hero.Culture?.StringId + ", level " + hero.Level + ", one-handed " + hero.GetSkillValue(DefaultSkills.OneHanded) +
               ", polearm " + hero.GetSkillValue(DefaultSkills.Polearm) + ", bow " + hero.GetSkillValue(DefaultSkills.Bow) + ", " + hero.HitPoints + "/" + hero.MaxHitPoints + " hp, in " +
               (hero.PartyBelongedTo?.StringId ?? "no party") + ")";

        private static void LogFief(Town town, string when)
            => Log.Info("[autotest] fief " + town.Settlement.StringId + " (" + town.Name + ", " + when + "): stores " + Text(town.FoodStocks) + " of " + town.FoodStocksUpperLimit() + ", " +
                        Text(town.FoodChange) + " a day, garrison " + (town.GarrisonParty?.MemberRoster.TotalManCount ?? 0) + " (" + (town.GarrisonParty?.MemberRoster.TotalWounded ?? 0) +
                        " wounded), militia " + Text(town.Militia) + ", loyalty " + Text(town.Loyalty) + ", " + (town.IsUnderSiege ? "besieged, " : "") +
                        "grain and fish in its market " + (town.IsTown ? FoodMarkets.Goods(town).Sum(each => each.Value) : 0) + ".");

        /// <summary>At the start and every day: the players' fiefs; at the start also their clans and the Guild.</summary>
        internal static void LogStanding(string when)
        {
            if (!DevFlags.Autotest || Campaign.Current == null) return;
            try
            {
                foreach (var town in Town.AllFiefs.Where(FoodDonations.IsPlayersFief)) LogFief(town, when);
                Log.Info("[autotest] companions and family (" + when + "): " + Standing() + ".");
                if (when != "start" && when != "end") return;
                var guild = GuildPlace.Find();
                Log.Info("[autotest] Guild (" + when + "): " + (guild == null ? "none" : guild.StringId + " \"" + guild.Name + "\" at " + Text(guild.Position.X) + " " + Text(guild.Position.Y) +
                                                                         ", visible " + guild.IsVisible) + ".");
                foreach (var clan in Clan.NonBanditFactions.Where(c => c?.Leader != null && FoodPlayers.IsHuman(c.Leader)))
                    Log.Info("[autotest] clan of a player (" + when + "): " + string.Join("; ", clan.Heroes.Where(h => h.IsAlive).Select(h => Describe(h) + " face " + FaceWatch.Of(h).GetHashCode().ToString("x"))) + ".");
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "standing (" + when + ")");
            }
        }

        // ------------------------------------------------------------------ the player's side

        /// <summary>Every half second on the map (and in the windows it opens). True when everything was tried.</summary>
        internal static bool Tick()
        {
            if (!Requested) return true;
            if (_index < 0)
            {
                Build();
                Begin(0);
            }

            if (_index >= Steps.Count) return true;
            var step = Steps[_index];
            var seconds = (DateTime.UtcNow - _since).TotalSeconds;
            try
            {
                if (step.Value(seconds)) Begin(_index + 1);
                else if (seconds > StepLimitSeconds)
                {
                    Check(step.Key, false, "it took too long (" + AutotestFeature.DescribeState(GameStateManager.Current?.ActiveState) + ", menu " + Menu + ", window " + OverlayHost.MovieName + ")");
                    Begin(_index + 1);
                }
            }
            catch (Exception ex)
            {
                Check(step.Key, false, (ex.InnerException ?? ex).ToString());
                Begin(_index + 1);
            }

            if (_index < Steps.Count) return false;
            Log.Info("[autotest] additions: " + Summary + ".");
            return true;
        }

        private static void Begin(int index)
        {
            _index = index;
            _since = DateTime.UtcNow;
            _acted = 0;
        }

        private static void Step(string name, Func<double, bool> tick) => Steps.Add(new KeyValuePair<string, Func<double, bool>>(name, tick));

        private static void Build()
        {
            Step("preparing", s =>
            {
                if (!Ask("prepare", s, 2, out var answer)) return false;
                _fief = answer.TryGetValue("fief", out var id) ? Settlement.Find(id) : null;
                _member = answer.TryGetValue("member", out id) ? Campaign.Current.CampaignObjectManager.Find<Hero>(id) : null;
                Check("there is a fief of the players and a clan member", _fief != null && _member != null, string.Join(", ", answer.Select(each => each.Key + " " + each.Value)));
                return true;
            });

            BuildPerks();

            // Food for the fief.
            Step("going to the fief", s => _fief == null || GoTo(_fief, s));
            Step("the donation window", s =>
            {
                if (_fief == null) return true;
                if (FoodDonationWindow.Shown == null)
                {
                    if (s > 2 && Once(1)) Check("the fief's menu (" + Menu + ") offers to donate food", Click("sns_donate_food"), "no such option");
                    return s > 20 && Check("the donation window opened", false, "it didn't");
                }

                if (Once(2))
                {
                    _stocksBefore = _fief.Town.FoodStocks;
                    _foodBefore = FoodDonations.Carried(MobileParty.MainParty).Sum(each => each.Count);
                    FoodDonationWindow.Shown.ExecuteFill();
                }

                if (s < 5) return false;
                if (Once(3)) Shoot("donate_food");
                if (s < 8) return false;
                FoodDonationWindow.Shown?.ExecuteGive();
                return true;
            });
            Step("the donated food", s =>
            {
                if (_fief == null) return true;
                if (!Ask("fief:" + _fief.StringId, s, 5, out var there)) return false;
                var food = FoodDonations.Carried(MobileParty.MainParty).Sum(each => each.Count);
                Check("food given: the stores went from " + Text(_stocksBefore) + " to " + Text(_fief.Town.FoodStocks) + ", the party from " + _foodBefore + " to " + food +
                      " food (the authority has " + Get(there, "stocks") + " and " + Get(there, "food") + ")",
                    _fief.Town.FoodStocks > _stocksBefore && food < _foodBefore && Get(there, "food") == food.ToString(CultureInfo.InvariantCulture) &&
                    Math.Abs(Number(there, "stocks") - _fief.Town.FoodStocks) < 2, "that doesn't fit");
                OverlayHost.Close();
                return true;
            });
            Step("leaving the fief", Leave);

            // Names and faces.
            Step("the clan screen", s =>
            {
                if (Once(1))
                {
                    var states = Game.Current.GameStateManager;
                    states.PushState(states.CreateState<ClanState>());
                }

                if (TaleWorlds.Library.InformationManager.IsAnyInquiryActive()) TaleWorlds.Library.InformationManager.HideInquiry(); // TAOM's notices at a campaign's start
                if (s < 4) return false;
                if (Once(2)) AutotestFiefPanel.ShowMembers();
                if (s < 6) return false;
                var panel = ClanMemberPanel.ViewModel;
                Check("the members page has Rename and Edit appearance, and the name can be clicked", panel != null && panel.IsShown && panel.CanRename && panel.CanEdit && ClanMemberPanel.NameWidget() != null,
                    panel == null ? "no panel" : "shown " + panel.IsShown + ", rename " + panel.CanRename + ", edit " + panel.CanEdit + ", name " + (ClanMemberPanel.NameWidget() != null));
                Shoot("clan_member");
                return true;
            });
            Step("the rename box", s =>
            {
                if (s < 2) return false;
                if (Once(1)) ClanMemberPanel.ViewModel?.ExecuteRename();
                if (s < 4) return false;
                Check("Rename asks for the new name", TaleWorlds.Library.InformationManager.IsAnyInquiryActive(), "no box");
                Shoot("rename");
                return true;
            });
            Step("renaming", s =>
            {
                if (_member == null) return true;
                if (s < 2) return false;
                if (Once(1))
                {
                    TaleWorlds.Library.InformationManager.HideInquiry();
                    var problem = SnsNet.Send(CharacterEdits.TopicName, _member.StringId, NewName);
                    if (problem != null) Check("the new name was sent", false, problem);
                }

                if (!Ask("hero:" + _member.StringId, s, 5, out var there)) return false;
                Check("a clan member is renamed here and for the authority", _member.Name.ToString() == NewName && Get(there, "name") == NewName, "here " + _member.Name + ", there " + Get(there, "name"));
                return true;
            });
            Face("a clan member's", () => _member);
            Face("the player's own", () => Hero.MainHero);
            Step("closing the clan screen", s =>
            {
                if (s < 1) return false;
                if (Once(1)) AutotestFiefPanel.CloseClanScreen();
                return s > 3;
            });

            if (GameWorld.MiddleEarth) return; // no Guild there (DECISIONS MG2)

            // The Guild.
            Step("going to the Guild", s => GoTo(GuildPlace.Find(), s));
            Step("the story's training field", s =>
            {
                if (!AutotestStory.Requested) return true;
                if (s < 2) return false;
                Shoot("guild_training_field");
                Check("the story's training field, now \"" + GuildPlace.Find()?.Name + "\", offers the Guild", GuildPlace.Find()?.StringId == GuildPlace.TrainingFieldId && Click("sns_guild_enter"), "not in " + Menu);
                return true;
            });
            Step("the Guild's menus", s =>
            {
                if (s < 2) return false;
                if (Once(1))
                {
                    Shoot("guild_menu");
                    Check("the Guild opens its own menu", Menu == GuildMenu.MenuId, "it is " + Menu);
                }

                if (s < 4) return false;
                if (Once(2)) Click("sns_guild_armour");
                if (s < 6) return false;
                if (Once(3)) Shoot("guild_makes");
                if (s < 8) return false;
                Check("the Guild's armour counter opens", Click("sns_guild_make_all"), "no such option in " + Menu);
                return true;
            });
            Step("buying at the Guild", s =>
            {
                var state = GameStateManager.Current?.ActiveState as InventoryState;
                if (state?.InventoryLogic == null) return s > 40 && Check("the Guild's store opened", false, AutotestFeature.DescribeState(GameStateManager.Current?.ActiveState));
                if (Once(1)) Log.Info("[autotest] additions: the store opened after " + Text(s) + " s.");
                if (s < 5) return false;
                var logic = state.InventoryLogic;
                if (Once(2))
                {
                    var goods = logic.GetElementsInRoster(InventoryLogic.InventorySide.OtherInventory);
                    var wrong = goods.Where(e => logic.GetItemPrice(e.EquipmentElement, true) != GuildStock.Price(e.EquipmentElement.ItemValue, Settings.Double(K.GuildPrice))).Take(3)
                        .Select(e => e.EquipmentElement.Item.StringId + " " + logic.GetItemPrice(e.EquipmentElement, true) + " for " + e.EquipmentElement.ItemValue).ToList();
                    Check("the store shows " + goods.Count + " kinds of armour at their standard price", goods.Count > 200 && wrong.Count == 0, wrong.Count == 0 ? "too few" : string.Join(", ", wrong));
                    var row = goods.Where(e => e.EquipmentElement.ItemValue > 500 && MobileParty.MainParty.ItemRoster.GetItemNumber(e.EquipmentElement.Item) == 0).OrderBy(e => e.EquipmentElement.ItemValue).First();
                    _bought = row.EquipmentElement.Item;
                    _goldBefore = Hero.MainHero.Gold;
                    _price = logic.GetItemPrice(row.EquipmentElement, true);
                    logic.AddTransferCommand(TransferCommand.Transfer(2, InventoryLogic.InventorySide.OtherInventory, InventoryLogic.InventorySide.PlayerInventory, row,
                        EquipmentIndex.None, EquipmentIndex.None, CharacterObject.PlayerCharacter));
                }

                if (s < 8) return false;
                if (Once(3)) Shoot("guild_store");
                if (s < 10) return false;
                Helpers.InventoryScreenHelper.CloseScreen(false);
                return true;
            });
            Step("the goods bought", s =>
            {
                if (_bought == null) return true;
                if (!Ask("item:" + _bought.StringId, s, 5, out var there)) return false;
                var count = MobileParty.MainParty.ItemRoster.GetItemNumber(_bought);
                Check("two " + _bought.StringId + " for " + _price + " each: the party has " + count + ", gold " + _goldBefore + " -> " + Hero.MainHero.Gold + " (the authority has " + Get(there, "count") +
                      " and " + Get(there, "gold") + ")", count == 2 && Hero.MainHero.Gold == _goldBefore - 2 * _price && Get(there, "count") == "2" &&
                                                          Get(there, "gold") == Hero.MainHero.Gold.ToString(CultureInfo.InvariantCulture), "that doesn't fit");
                Check("back in the Guild's menu after the store", Menu == GuildMenu.CultureMenuId || Menu == GuildMenu.MenuId, "it is " + Menu);
                return true;
            });
            foreach (var counter in new[] { "weapons", "shields", "mounts", "banners" })
            {
                Step("the counter for " + counter, s =>
                {
                    if (s < 1) return false;
                    if (Once(1) && Menu == GuildMenu.CultureMenuId) Click("sns_guild_back");
                    if (s < 2.5) return false;
                    if (Once(2)) Click("sns_guild_" + counter);
                    if (s < 4) return false;
                    if (Once(3)) Click("sns_guild_make_all");
                    if (s < 8 || !(GameStateManager.Current?.ActiveState is InventoryState)) return false;
                    if (Once(4)) Shoot("guild_" + counter);
                    if (s < 10) return false;
                    Helpers.InventoryScreenHelper.CloseScreen(true);
                    Check("the counter for " + counter + " opened", true, null);
                    return true;
                });
            }

            Step("leaving the Guild", Leave);
            Step("out of the Guild", s =>
            {
                if (_bought == null) return true;
                if (!Ask("item:" + _bought.StringId + ":left", s, 3, out var there)) return false;
                Check("the party is out of the Guild for the authority, too", Get(there, "at") == "none" && MobileParty.MainParty.CurrentSettlement == null, "it is at " + Get(there, "at"));
                return true;
            });
            GuildOnTheMap();
        }

        /// <summary>The Guild on its round: the same place for both games, a picture of the camp and of the caravan, and a chase.</summary>
        private static void GuildOnTheMap()
        {
            Step("the Guild on its round", s =>
            {
                if (!Ask("guild:", s, 1, out var there)) return false;
                var guild = GuildPlace.Find();
                Check("the Guild is at " + Text(guild.Position.X) + ", " + Text(guild.Position.Y) + " (" + GuildTravel.Describe() + "); for the authority at " + Get(there, "x") + ", " + Get(there, "y"),
                    Math.Abs(Number(there, "x") - guild.Position.X) < 0.3 && Math.Abs(Number(there, "y") - guild.Position.Y) < 0.3, "they differ");
                return true;
            });
            if (Coop || AutotestStory.Requested) return;
            foreach (var what in new[] { "camp", "road", "road2" })
                Step("a picture of the Guild: " + what, s =>
                {
                    var guild = GuildPlace.Find();
                    if (Once(1))
                    {
                        var left = GuildTravel.Now.DaysLeft;
                        GuildTravel.DevShift += what == "camp" ? (GuildTravel.Now.Resting ? 0 : left + 0.5) : what == "road" ? (GuildTravel.Now.Resting ? left + 0.12 : 0) : left + Settings.Double(K.GuildRestDays) + 0.15;
                    }

                    if (s < 1) return false;
                    if (Once(2))
                    {
                        MobileParty.MainParty.Position = new CampaignVec2(guild.GatePosition.ToVec2() + new TaleWorlds.Library.Vec2(1.6f, -1.6f), true);
                        SandBox.View.Map.MapScreen.Instance.MapCameraView.TeleportCameraToMainParty();
                    }

                    if (s < 5) return false;
                    if (Once(3)) Shoot("guild_map_" + what);
                    if (s < 7) return false;
                    Log.Info("[autotest] additions: the Guild is " + GuildTravel.Describe() + ", " + GuildCaravanView.Members + " in the caravan; " + GuildTravel.Whereabouts());
                    return true;
                });
            Step("riding after the Guild", s =>
            {
                var party = MobileParty.MainParty;
                var guild = GuildPlace.Find();
                if (Once(1))
                {
                    party.Position = new CampaignVec2(guild.GatePosition.ToVec2() + new TaleWorlds.Library.Vec2(-3f, 3f), true);
                    party.SetMoveGoToSettlement(guild, MobileParty.NavigationType.Default, false);
                }

                if (Menu == null) Campaign.Current.TimeControlMode = CampaignTimeControlMode.StoppableFastForward;
                if (Menu == null && s < 40) return false;
                Check("a party that rides after the travelling Guild gets there", Menu == GuildMenu.MenuId && party.CurrentSettlement == guild, "after " + Text(s) + " s it is in " + Menu + ", " + Text(party.Position.ToVec2().Distance(guild.GatePosition.ToVec2())) + " away, going " + party.DefaultBehavior + " to " + party.TargetSettlement?.StringId + " at " + Text(party.Speed) + ", the time " + Campaign.Current.TimeControlMode + (Campaign.Current.TimeControlModeLock ? " locked" : ""));
                return true;
            });
            Step("the Guild's stalls on the road", s =>
            {
                if (s < 2) return false;
                if (Once(1)) Shoot("guild_reached");
                return s > 4;
            });
            Step("leaving the travelling Guild", Leave);
            Step("the camp put up again", s =>
            {
                var guild = GuildPlace.Find();
                if (Once(1)) GuildTravel.DevShift += GuildTravel.Now.DaysLeft + 0.3;
                if (s < 1) return false;
                if (Once(2))
                {
                    MobileParty.MainParty.Position = new CampaignVec2(guild.GatePosition.ToVec2() + new TaleWorlds.Library.Vec2(1.6f, -1.6f), true);
                    SandBox.View.Map.MapScreen.Instance.MapCameraView.TeleportCameraToMainParty();
                }

                if (s < 5) return false;
                if (Once(3)) Shoot("guild_camp_again");
                if (s < 7) return false;
                Check("after the road the Guild rests again: " + GuildTravel.Describe(), GuildTravel.Now.Resting, "it doesn't");
                return true;
            });
        }

        private static void Face(string whose, Func<Hero> who)
            => Step("the face editor: " + whose, s =>
            {
                var hero = who();
                if (hero == null) return true;
                if (s < 1) return false;
                if (Once(1))
                {
                    _faceOf = hero;
                    _faceBefore = FaceWatch.Of(hero);
                    if (!SnsAppearanceState.Open(hero)) return Check("the editor opens for " + whose + " face", false, "it didn't");
                }

                var screen = SnsAppearanceScreen.Shown;
                if (_acted < 3 && (screen == null || LoadingWindow.IsLoadingWindowActive)) return false;
                if (s < 8) return false;
                if (Once(2))
                {
                    screen.Editor.DataSource.ExecuteRandomize();
                    return false;
                }

                if (s < 11) return false;
                if (Once(3))
                {
                    Shoot("face_" + (hero == Hero.MainHero ? "player" : "member"));
                    return false;
                }

                if (s < 13) return false;
                if (Once(4)) screen.Editor.DataSource.ExecuteDone();
                if (!Ask("hero:" + hero.StringId + ":" + _index, s, 18, out var there)) return false;
                var face = FaceWatch.Of(_faceOf);
                Check(whose + " new face is the same here and for the authority", face != _faceBefore && Get(there, "face") == face.Replace(';', ',').Replace('=', '-'),
                    face == _faceBefore ? "it is the old one" : "they differ");
                return true;
            });

        /// <summary>
        /// After a test battle, once the loot is done and before the test army goes: waits for the window with the
        /// exceptional soldiers and promotes the first. True while that takes.
        /// </summary>
        internal static bool HoldForPromotion()
        {
            if (!Requested || _promotionDone || !NetworkRole.HasLocalPlayer) return false;
            var window = PromotionVM.Shown;
            if (_promotionSince == default)
            {
                if (window == null && PromotionQueue.Waiting == null)
                {
                    _promotionDone = true;
                    Check("a soldier qualified in the battle", false, VeteranCountLogic.LastSummary ?? "nothing was counted");
                    return false;
                }

                _promotionSince = DateTime.UtcNow;
                _companionsBefore = Clan.PlayerClan.Companions.Count;
                _acted = 0;
            }

            var seconds = (DateTime.UtcNow - _promotionSince).TotalSeconds;
            if (_acted < 2 && window == null)
            {
                if (seconds < 40) return true;
                _promotionDone = true;
                Check("the promotion window opened after the loot", false, "it didn't (" + AutotestFeature.DescribeState(GameStateManager.Current?.ActiveState) + ", menu " + Menu + ")");
                return false;
            }

            if (Once(1)) _promotionSince = DateTime.UtcNow;
            if ((DateTime.UtcNow - _promotionSince).TotalSeconds < 3) return true;
            if (Once(2))
            {
                Shoot("promotion");
                Log.Info("[autotest] additions: " + string.Join("; ", window.Rows.Select(r => r.NameText + ", " + r.DetailText + ", " + r.KillsText)) + ". " + window.PlacesText);
                return true;
            }

            if ((DateTime.UtcNow - _promotionSince).TotalSeconds < 5) return true;
            if (Once(3)) window?.Rows.FirstOrDefault(r => r.CanPromote)?.ExecutePromote();
            if (!Ask("companions", (DateTime.UtcNow - _promotionSince).TotalSeconds, 12, out var there)) return true;
            _promotionDone = true;
            Check("a promoted soldier is a companion here (" + _companionsBefore + " -> " + Clan.PlayerClan.Companions.Count + ": " + string.Join(", ", Clan.PlayerClan.Companions.Select(Describe)) + ") and for the authority (" +
                  Get(there, "count") + ": " + Get(there, "names") + ")",
                Clan.PlayerClan.Companions.Count == _companionsBefore + 1 && Get(there, "count") == Clan.PlayerClan.Companions.Count.ToString(CultureInfo.InvariantCulture), "that doesn't fit");
            if (PromotionVM.Shown != null) OverlayHost.Close();
            Log.Info("[autotest] additions: " + Summary + ".");
            return false;
        }

        // ------------------------------------------------------------------ helpers

        /// <summary>Does something at most once in a step, in the order of the numbers.</summary>
        private static bool Once(int number)
        {
            if (_acted >= number) return false;
            _acted = number;
            return true;
        }

        private static string Menu => Campaign.Current?.CurrentMenuContext?.GameMenu?.StringId;

        private static bool Click(string option)
        {
            var context = Campaign.Current?.CurrentMenuContext;
            var found = context?.GameMenu?.MenuOptions.FirstOrDefault(o => o.IdString == option);
            if (found == null || !found.GetConditionsHold(Game.Current, context) || !found.IsEnabled) return false;
            Log.Info("[autotest] additions: " + context.GameMenu.StringId + ": " + found.Text + ".");
            found.RunConsequence(context);
            return true;
        }

        private static readonly Dictionary<string, DateTime> Asked = new Dictionary<string, DateTime>(StringComparer.Ordinal);

        /// <summary>Asks the authority from <paramref name="from"/> seconds into the step on. True with the first answer to this question.</summary>
        private static bool Ask(string key, double seconds, double from, out Dictionary<string, string> answer)
        {
            answer = null;
            if (seconds < from) return false;
            if (!Asked.ContainsKey(key))
            {
                Asked[key] = DateTime.UtcNow;
                SnsNet.Query(Topic, key);
            }

            answer = AutotestServe.Read(Topic, key);
            return answer.Count > 0;
        }

        private static bool GoTo(Settlement place, double seconds)
        {
            var party = MobileParty.MainParty;
            if (place == null) return Check("there is a place to go to", false, "none");
            if (Menu != null && party.CurrentSettlement == place) return seconds > 3;
            if (!Coop)
            {
                if (Once(1))
                {
                    party.Position = place.GatePosition;
                    EncounterManager.StartSettlementEncounter(party, place);
                }

                return false;
            }

            if (Once(1))
            {
                var moved = AutotestMove.Teleport(party, LooterRules.FindPointAround(place.GatePosition, 3f, 1.5f), true);
                if (moved != null) return Check("the party was moved to " + place.Name, false, moved);
            }

            if (seconds < 3) return false;
            if (Menu == "encounter_meeting" || Menu == "encounter")
            {
                if (PlayerEncounter.Current != null) PlayerEncounter.Finish();
                return false;
            }

            if (Once(2 + (int)seconds / 10))
            {
                AutotestJoin.SetSpeed(Campaign.Current, 1);
                party.SetMoveGoToSettlement(place, MobileParty.NavigationType.Default, false);
            }

            return false;
        }

        private static bool Leave(double seconds)
        {
            if (Menu == null && MobileParty.MainParty.CurrentSettlement == null && PlayerEncounter.Current == null) return seconds > 1;
            if (seconds < 1) return false;
            if (!Once(1 + (int)seconds / 4)) return false;
            var context = Campaign.Current.CurrentMenuContext;
            var option = context?.GameMenu?.MenuOptions.FirstOrDefault(o => o.IsLeave && o.GetConditionsHold(Game.Current, context) && o.IsEnabled);
            if (option == null) return false;
            Log.Info("[autotest] additions: leaving " + context.GameMenu.StringId + " by " + option.IdString + ".");
            option.RunConsequence(context);
            return false;
        }

        /// <summary>Always true, so that a step can end with it.</summary>
        private static bool Check(string what, bool right, string wrong)
        {
            if (right)
            {
                _passed++;
                Log.Info("[autotest] addition ok: " + what + ".");
            }
            else
            {
                _failed++;
                Log.Error("dev.autotest", "addition FAILED: " + what + ": " + wrong + ".");
            }

            return true;
        }

        private static void Shoot(string name)
        {
            var path = Path.Combine(Path.GetDirectoryName(Log.FilePath) ?? ".", "sns_ui_add_" + (Coop ? "coop_" : "") + name + ".png");
            if (File.Exists(path)) File.Delete(path);
            TaleWorlds.Engine.Utilities.TakeScreenshot(path);
        }

        private static string Get(Dictionary<string, string> answer, string key) => answer.TryGetValue(key, out var value) ? value : "?";

        private static double Number(Dictionary<string, string> answer, string key)
            => double.TryParse(Get(answer, key), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) ? value : double.NaN;

        private static string Text(double value) => value.ToString("0.0", CultureInfo.InvariantCulture);
    }
}
