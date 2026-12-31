using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Xml;
using HarmonyLib;
using Helpers;
using SandBox.CampaignBehaviors;
using ScarcityAndSteel.Core.Guild;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ComponentInterfaces;
using TaleWorlds.CampaignSystem.Encounters;
using TaleWorlds.CampaignSystem.GameMenus;
using TaleWorlds.CampaignSystem.GameState;
using TaleWorlds.CampaignSystem.Inventory;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Roster;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ObjectSystem;

namespace ScarcityAndSteel.Features.Guild
{
    /// <summary>
    /// The Merchant's Guild (DECISIONS MG1-MG8): a store with all the game's gear at standard prices. Story campaigns keep
    /// their training field, renamed, with the store in its menu. Sandbox and co-op campaigns have none, so the Guild is a
    /// settlement of the mod's own, made on every machine at every start and load, that goes from city to city (<see cref="GuildTravel"/>).
    /// </summary>
    public sealed class GuildFeature : Feature
    {
        internal const string FeatureId = "guild";

        public override string Id => FeatureId;

        public override string ToggleKey => K.Guild;

        // The object is made whether or not the store is open: co-op needs the same settlements on every machine, and a
        // save that has it must find it.
        public override void OnRegisterObjects(bool isSavedCampaign) => GuildPlace.Create();

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            if (GameWorld.MiddleEarth) return;
            starter.AddModel(new GuildEncounterMenuModel());
            starter.AddBehavior(new GuildBehavior());
        }

        public override void OnGameEnd(Game game)
        {
            GuildStore.Reset();
            GuildTravel.Reset();
            GuildCaravanView.Reset();
        }

        /// <summary>Every frame, also while the campaign stands still: its own tick rests then, and a place just loaded has to be where it belongs.</summary>
        public override void OnApplicationTick(float dt)
        {
            if (GameWorld.MiddleEarth || !GuildTravel.Ready || Campaign.Current?.MapSceneWrapper == null) return;
            GuildTravel.Tick();
            if (NetworkRole.HasLocalPlayer) GuildCaravanView.Tick(dt);
        }

        public override string Describe()
            => GameWorld.MiddleEarth ? "not in Middle-earth" : (Settings.On(K.Guild) ? "open" : "closed") + ", " + (GuildPlace.Find()?.StringId ?? "no place") +
               ", " + GuildStore.Count + " items, " + GuildTravel.Describe();
    }

    /// <summary>Where the Guild stands.</summary>
    internal static class GuildPlace
    {
        internal const string OwnId = "sns_merchants_guild";
        internal const string TrainingFieldId = "tutorial_training_field";

        // The training field's own place, culture and picture (StoryMode's settlements.xml). The component is the game's
        // for "The Retreat", the only kind of place that is neither town, village nor hideout and can be saved.
        private const string Definition =
            "<Settlement id=\"" + OwnId + "\" name=\"{=sns_guild_name}Merchant's Guild\" posX=\"480\" posY=\"290\" gate_posX=\"480\" gate_posY=\"290\" " +
            "culture=\"Culture.empire\" text=\"{=sns_guild_text}Merchants of every land keep their stores together and take them from city to city.\">" +
            "<Components><CustomSettlementComponent id=\"sns_merchants_guild_component\" component_name=\"RetirementSettlementComponent\" " +
            "map_icon=\"bandit_hideout_b\" background_crop_position=\"0.0\" background_mesh=\"empire_twn_scene_bg\" wait_mesh=\"empire_twn_scene_bg\"/></Components>" +
            "<Locations complex_template=\"LocationComplexTemplate.retreat_complex\"/></Settlement>";

        private static readonly FieldInfo NameField = AccessTools.Field(typeof(Settlement), "_name");

        internal static void Create()
        {
            if (GameWorld.MiddleEarth || Campaign.Current?.GameMode != CampaignGameMode.Campaign) return;
            var objects = MBObjectManager.Instance;
            if (objects.GetObject<Settlement>(TrainingFieldId) != null) return;
            var document = new XmlDocument();
            document.LoadXml(Definition);
            objects.CreateObjectFromXmlNode(document.DocumentElement);
            Log.Info("[" + GuildFeature.FeatureId + "] the Merchant's Guild is on the map.");
        }

        internal static Settlement Find()
            => Campaign.Current == null ? null : Settlement.Find(OwnId) ?? Settlement.Find(TrainingFieldId);

        internal static bool IsOwn(Settlement settlement) => settlement?.StringId == OwnId;

        /// <summary>
        /// Shows the place while the store is open. Its visibility is game state that the co-op mod copies to the players,
        /// so only the authority sets it.
        /// </summary>
        internal static void Refresh()
        {
            var place = Settlement.Find(OwnId);
            if (place != null)
            {
                if (!NetworkRole.IsAuthority) return;
                var open = Settings.On(K.Guild);
                if (place.IsVisible != open) place.IsVisible = open;
                return;
            }

            // The story's training field: its name is read again from the game's files at every load.
            var field = Settlement.Find(TrainingFieldId);
            if (field != null && Settings.On(K.Guild)) NameField?.SetValue(field, new TextObject("{=sns_guild_name}Merchant's Guild"));
        }
    }

    /// <summary>The Guild's own place opens the Guild's menu, not the Retreat's, whose component it shares.</summary>
    internal sealed class GuildEncounterMenuModel : EncounterGameMenuModel
    {
        public override string GetEncounterMenu(PartyBase attackerParty, PartyBase defenderParty, out bool startBattle, out bool joinBattle)
        {
            var menu = BaseModel.GetEncounterMenu(attackerParty, defenderParty, out startBattle, out joinBattle);
            return menu == "retirement_place" && GuildPlace.IsOwn(MapEventHelper.GetEncounteredPartyBase(attackerParty, defenderParty)?.Settlement)
                ? GuildMenu.MenuId
                : menu;
        }

        public override string GetRaidCompleteMenu() => BaseModel.GetRaidCompleteMenu();

        public override string GetNewPartyJoinMenu(MobileParty newParty) => BaseModel.GetNewPartyJoinMenu(newParty);

        public override string GetGenericStateMenu()
        {
            var menu = BaseModel.GetGenericStateMenu();
            return menu == "retirement_place" && GuildPlace.IsOwn(MobileParty.MainParty?.CurrentSettlement) ? GuildMenu.MenuId : menu;
        }

        public override bool IsPlunderMenu(string menuId) => BaseModel.IsPlunderMenu(menuId);
    }

    /// <summary>Shows or hides the place and adds the menus. Saves nothing.</summary>
    internal sealed class GuildBehavior : CampaignBehaviorBase
    {
        public override void RegisterEvents()
        {
            CampaignEvents.OnSessionLaunchedEvent.AddNonSerializedListener(this, _ => Refresh());
            // Later than every module's own menus: the newest listener is called first, and StoryMode adds the training field's menu.
            CampaignEvents.OnAfterSessionLaunchedEvent.AddNonSerializedListener(this, OnAfterSessionLaunched);
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, Refresh);
        }

        public override void SyncData(IDataStore dataStore)
        {
        }

        private static void OnAfterSessionLaunched(CampaignGameStarter starter)
        {
            GuildTravel.Ready = true;
            if (!NetworkRole.HasLocalPlayer) return;
            try
            {
                GuildMenu.Add(starter);
            }
            catch (Exception ex)
            {
                Log.Error(GuildFeature.FeatureId, ex, "menus");
            }
        }

        private static void Refresh()
        {
            try
            {
                GuildPlace.Refresh();
            }
            catch (Exception ex)
            {
                Log.Error(GuildFeature.FeatureId, ex, "place");
            }
        }
    }

    /// <summary>The menus: which counter, then whose make; then the game's trade screen.</summary>
    internal static class GuildMenu
    {
        internal const string MenuId = "sns_guild";
        internal const string CultureMenuId = "sns_guild_make";
        private const string TrainingFieldMenu = "training_field_menu";

        private static readonly MethodInfo LeaveRetreat = AccessTools.Method(typeof(RetirementCampaignBehavior), "retirement_menu_on_leave");

        private static GuildCounter _counter;

        internal static void Add(CampaignGameStarter starter)
        {
            GuildStore.Build();
            starter.AddGameMenu(MenuId, "{=sns_guild_intro}Merchants of every land have joined their stores in the Guild. Whatever is worn, flown or " +
                                        "wielded between the western sea and the eastern steppe is for sale here, at the standard price and in any number.{SNS_GUILD_NOTE}", OnInit);
            AddCounter(starter, "sns_guild_weapons", "{=sns_guild_weapons}Weapons and ammunition", GuildCounter.Weapons);
            AddCounter(starter, "sns_guild_armour", "{=sns_guild_armour}Armour and clothing", GuildCounter.Armour);
            AddCounter(starter, "sns_guild_shields", "{=sns_guild_shields}Shields", GuildCounter.Shields);
            AddCounter(starter, "sns_guild_mounts", "{=sns_guild_mounts}Mounts and harness", GuildCounter.Mounts);
            AddCounter(starter, "sns_guild_banners", "{=sns_guild_banners}Banners", GuildCounter.Banners);
            starter.AddGameMenuOption(MenuId, "sns_guild_leave", "{=3sRdGQou}Leave", LeaveCondition, Leave, true);

            starter.AddGameMenu(CultureMenuId, "{=sns_guild_make}Whose make are you looking for?", OnInit);
            AddMake(starter, null, new TextObject("{=sns_guild_all}Everything"));
            foreach (var make in GuildStore.Makes) AddMake(starter, make, GuildStore.NameOf(make));
            starter.AddGameMenuOption(CultureMenuId, "sns_guild_back", "{=sns_guild_back}Back", LeaveCondition, _ => GameMenu.SwitchToMenu(MenuId), true);

            starter.AddGameMenuOption("town", "sns_guild_ask", "{=sns_guild_ask}Ask where the Merchant's Guild is", args =>
            {
                args.optionLeaveType = GameMenuOption.LeaveType.Conversation;
                return GuildTravel.Travels;
            }, _ => Ask(), false, 8);

            if (starter.GetPresumedGameMenu(TrainingFieldMenu)?.MenuOptions?.Any() == true)
                starter.AddGameMenuOption(TrainingFieldMenu, "sns_guild_enter", "{=sns_guild_enter}Visit the Merchant's Guild", EnterCondition,
                    _ => GameMenu.SwitchToMenu(MenuId), false, 0);
        }

        private static void Ask()
        {
            var text = GuildTravel.Whereabouts().ToString();
            for (var i = 0; i < GuildTravel.Stops; i++)
            {
                if (GuildTravel.Stop(i) != Settlement.CurrentSettlement) continue;
                var days = GuildTravel.DaysUntil(i);
                text += "\n \n" + (days <= 0
                    ? new TextObject("{=sns_guild_here}You find it just outside these walls.")
                    : new TextObject("{=sns_guild_comes}It is next here in {DAYS}.").SetTextVariable("DAYS", GuildTravel.Days(days)));
            }

            InformationManager.ShowInquiry(new InquiryData(new TextObject("{=sns_guild_name}Merchant's Guild").ToString(), text, true, false,
                new TextObject("{=oHaWR73d}Ok").ToString(), string.Empty, null, null));
        }

        private static void AddCounter(CampaignGameStarter starter, string id, string text, GuildCounter counter)
            => starter.AddGameMenuOption(MenuId, id, text, args =>
            {
                args.optionLeaveType = GameMenuOption.LeaveType.Trade;
                return Settings.On(K.Guild) && (counter != GuildCounter.Mounts || Settings.On(K.GuildMounts)) && GuildStore.Has(counter, null);
            }, _ =>
            {
                _counter = counter;
                GameMenu.SwitchToMenu(CultureMenuId);
            });

        private static void AddMake(CampaignGameStarter starter, string make, TextObject name)
            => starter.AddGameMenuOption(CultureMenuId, "sns_guild_make_" + (make ?? "all"), name.ToString(), args =>
            {
                args.optionLeaveType = GameMenuOption.LeaveType.Trade;
                return Settings.On(K.Guild) && GuildStore.Has(_counter, make);
            }, _ => GuildStore.Open(_counter, make));

        private static bool EnterCondition(MenuCallbackArgs args)
        {
            args.optionLeaveType = GameMenuOption.LeaveType.Trade;
            return Settings.On(K.Guild);
        }

        private static bool LeaveCondition(MenuCallbackArgs args)
        {
            args.optionLeaveType = GameMenuOption.LeaveType.Leave;
            return true;
        }

        private static void OnInit(MenuCallbackArgs args)
        {
            try
            {
                MBTextManager.SetTextVariable("SNS_GUILD_NOTE", Settings.On(K.Guild)
                    ? GuildTravel.Travels && GuildPlace.IsOwn(MobileParty.MainParty.CurrentSettlement) ? new TextObject("{=!}{newline} {newline}{WHERE}").SetTextVariable("WHERE", GuildTravel.Whereabouts()) : TextObject.GetEmpty()
                    : new TextObject("{=sns_guild_closed}{newline}The stores are closed today (Scarcity & Steel settings: Merchant's Guild)."));
                var place = MobileParty.MainParty.CurrentSettlement;
                if (!GuildPlace.IsOwn(place)) return;
                args.MenuContext.SetBackgroundMeshName(place.SettlementComponent.WaitMeshName);
                Campaign.Current.GameMenuManager.MenuLocations.Clear();
                if (PlayerEncounter.LocationEncounter != null) return;
                PlayerEncounter.EnterSettlement(); // as the Retreat's menu does
                PlayerEncounter.LocationEncounter = new RetirementEncounter(place);
            }
            catch (Exception ex)
            {
                Log.Error(GuildFeature.FeatureId, ex, "entering");
            }
        }

        private static void Leave(MenuCallbackArgs args)
        {
            if (!GuildPlace.IsOwn(MobileParty.MainParty?.CurrentSettlement))
            {
                if (MobileParty.MainParty?.CurrentSettlement?.StringId == GuildPlace.TrainingFieldId) GameMenu.SwitchToMenu(TrainingFieldMenu);
                else PlayerEncounter.Finish();
                return;
            }

            // The Retreat's own way out: the co-op mod turns it into a request to the host, which knows this kind of place.
            var behavior = Campaign.Current.GetCampaignBehavior<RetirementCampaignBehavior>();
            if (behavior != null && LeaveRetreat != null)
            {
                LeaveRetreat.Invoke(behavior, new object[] { args });
                return;
            }

            PlayerEncounter.LeaveSettlement();
            PlayerEncounter.Finish();
        }
    }

    /// <summary>The goods and the trade screen.</summary>
    internal static class GuildStore
    {
        /// <summary>How many of each item lie out. The store is filled again at every visit, so there is no end to them.</summary>
        internal const int StackSize = 1000;

        /// <summary>The make of goods without a culture, or of a people that isn't one of the main cultures.</summary>
        internal const string OtherMake = "other";

        private static readonly Dictionary<GuildCounter, List<ItemObject>> Goods = new Dictionary<GuildCounter, List<ItemObject>>();
        private static readonly List<string> MakeList = new List<string>();

        /// <summary>The trade the Guild's screen is open for, or was last (GuildTradePlacePatch).</summary>
        internal static InventoryLogic Trade { get; private set; }

        internal static IReadOnlyList<string> Makes => MakeList;

        internal static int Count => Goods.Values.Sum(goods => goods.Count);

        internal static void Reset()
        {
            Goods.Clear();
            MakeList.Clear();
            Trade = null;
        }

        internal static IEnumerable<ItemObject> All => Goods.Values.SelectMany(goods => goods);

        internal static void Build()
        {
            Reset();
            foreach (var item in Game.Current.ObjectManager.GetObjectTypeList<ItemObject>())
            {
                if (item == null) continue;
                var type = item.ItemType.ToString();
                var hasModel = !string.IsNullOrEmpty(item.MultiMeshName) || item.IsCraftedWeapon;
                if (!GuildStock.IsSold(item.StringId, item.Name?.ToString(), type, item.Value, item.IsCraftedByPlayer || item.MultiplayerItem, hasModel)) continue;
                var counter = GuildStock.CounterOf(type);
                if (!Goods.TryGetValue(counter, out var goods)) Goods[counter] = goods = new List<ItemObject>();
                goods.Add(item);
            }

            MakeList.AddRange(All.Select(MakeOf).Distinct().OrderBy(make => make == OtherMake ? 1 : 0).ThenBy(make => NameOf(make).ToString()));
            Log.Info("[" + GuildFeature.FeatureId + "] the store has " + Count + " items (" +
                     string.Join(", ", Goods.Select(counter => counter.Key + " " + counter.Value.Count)) + ") of " + MakeList.Count + " makes.");
        }

        internal static string MakeOf(ItemObject item) => item.Culture is CultureObject culture && culture.IsMainCulture ? culture.StringId : OtherMake;

        internal static TextObject NameOf(string make)
            => make == OtherMake
                ? new TextObject("{=sns_guild_other}Other makes")
                : Game.Current.ObjectManager.GetObject<CultureObject>(make)?.Name ?? new TextObject("{=!}" + make);

        internal static bool Has(GuildCounter counter, string make)
            => Goods.TryGetValue(counter, out var goods) && (make == null ? goods.Count > 0 : goods.Any(item => MakeOf(item) == make));

        internal static ItemRoster Stock(GuildCounter counter, string make)
        {
            var roster = new ItemRoster();
            if (!Goods.TryGetValue(counter, out var goods)) return roster;
            foreach (var item in goods)
                if (make == null || MakeOf(item) == make) roster.AddToCounts(new EquipmentElement(item), StackSize);
            return roster;
        }

        internal static bool Open(GuildCounter counter, string make)
        {
            var place = MobileParty.MainParty?.CurrentSettlement?.SettlementComponent;
            if (place == null) return false;
            try
            {
                // The game's own way to open a trade, with a merchant and prices of the Guild's own.
                var state = Game.Current.GameStateManager.CreateState<InventoryState>();
                state.InventoryMode = InventoryScreenHelper.InventoryMode.Trade;
                var trade = new InventoryLogic(place.Owner);
                Trade = trade;
                trade.Initialize(Stock(counter, make), PartyBase.MainParty.ItemRoster, PartyBase.MainParty.MemberRoster, true, true, CharacterObject.PlayerCharacter,
                    InventoryScreenHelper.InventoryCategoryType.None, new GuildPrices(), false, state.InventoryMode);
                trade.SetInventoryListener(new GuildMerchant(place));
                state.InventoryLogic = trade;
                Game.Current.GameStateManager.PushState(state);
                return true;
            }
            catch (Exception ex)
            {
                Log.Error(GuildFeature.FeatureId, ex, "opening the store");
                return false;
            }
        }
    }

    /// <summary>The Guild's prices: shares of an item's standard value, whatever the towns' markets ask.</summary>
    internal sealed class GuildPrices : IMarketData
    {
        public int GetPrice(ItemObject item, MobileParty tradingParty, bool isSelling, PartyBase merchantParty) => Of(item.Value, isSelling);

        public int GetPrice(EquipmentElement itemRosterElement, MobileParty tradingParty, bool isSelling, PartyBase merchantParty)
            => Of(itemRosterElement.ItemValue, isSelling);

        /// <summary><paramref name="isSelling"/>: the player sells to the Guild.</summary>
        private static int Of(int value, bool isSelling) => GuildStock.Price(value, Settings.Double(isSelling ? K.GuildSellPrice : K.GuildPrice));
    }

    /// <summary>The Guild's side of the trade. It has no purse: goods count against what the player buys, and it hands out no coin.</summary>
    internal sealed class GuildMerchant : InventoryListener
    {
        private readonly SettlementComponent _place;

        internal GuildMerchant(SettlementComponent place) => _place = place;

        public override int GetGold() => 0;

        public override TextObject GetTraderName() => new TextObject("{=sns_guild_name}Merchant's Guild");

        public override void SetGold(int gold)
        {
        }

        public override PartyBase GetOppositeParty() => _place.Owner;

        public override void OnTransaction()
        {
        }
    }

    /// <summary>
    /// A trade with the Guild names no settlement. The co-op mod sends the trade's settlement to the host by an id that only
    /// towns, villages and hideouts have, and drops a trade whose settlement it doesn't know; one without any goes through
    /// (DECISIONS MG6). The Guild needs none: it has no market and no purse.
    /// </summary>
    [HarmonyPatch(typeof(InventoryLogic), nameof(InventoryLogic.CurrentSettlementComponent), MethodType.Getter)]
    internal static class GuildTradePlacePatch
    {
        [HarmonyPostfix]
        private static void Postfix(InventoryLogic __instance, ref SettlementComponent __result)
        {
            if (GuildStore.Trade != null && ReferenceEquals(__instance, GuildStore.Trade)) __result = null;
        }
    }
}
