using System;
using System.Collections.Generic;
using System.Globalization;
using ScarcityAndSteel.Core.Characters;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Food;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.Core;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Characters
{
    /// <summary>Clicking a clan member's name on the Clan screen renames them (DECISIONS CH1).</summary>
    public sealed class CharacterRenameFeature : Feature
    {
        internal const string FeatureId = "characters.rename";

        public override string Id => FeatureId;

        public override string ToggleKey => K.CharactersRename;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter)
        {
            CharacterEdits.Register();
            ClanMemberPanel.Reset();
        }

        public override void OnApplicationTick(float dt) => ClanMemberPanel.Tick();

        public override void OnGameEnd(Game game) => ClanMemberPanel.Reset();
    }

    /// <summary>The "Edit appearance" button on the Clan screen (DECISIONS CH2, CH3).</summary>
    public sealed class CharacterAppearanceFeature : Feature
    {
        internal const string FeatureId = "characters.appearance";

        public override string Id => FeatureId;

        public override string ToggleKey => K.CharactersAppearance;

        public override void OnCampaignGameStart(Game game, CampaignGameStarter starter) => CharacterEdits.Register();

        public override void OnApplicationTick(float dt) => FaceWatch.Tick();

        public override void OnGameEnd(Game game) => FaceWatch.Reset();

        public override string Describe()
            => !Settings.On(K.CharactersAppearance) ? "off" : Settings.On(K.CharactersAppearanceGender) ? "on, gender too" : "on";
    }

    /// <summary>
    /// The edits themselves. A player's game asks (SnsNet: characters.name, characters.look, characters.age; key: the
    /// hero's StringId), the authority checks and writes the hero; the co-op mod carries the hero's name, face, weight,
    /// build and birthday to every player, and the game saves them with the hero.
    /// </summary>
    internal static class CharacterEdits
    {
        internal const string TopicName = "characters.name";
        internal const string TopicLook = "characters.look";
        internal const string TopicAge = "characters.age";
        internal const int MinAge = 18;
        internal const int MaxAge = 90;

        internal static void Register()
        {
            SnsNet.OnRequest(TopicName, OnName);
            SnsNet.OnRequest(TopicLook, OnLook);
            SnsNet.OnRequest(TopicAge, OnAge);
        }

        /// <summary>Why <paramref name="player"/> can't edit <paramref name="hero"/>, or null: own clan only, alive, and nobody else's own character.</summary>
        internal static string Refusal(Hero player, Hero hero)
        {
            if (hero == null) return Text("sns_char_unknown", "That character can't be found in the host's game.");
            if (!hero.IsAlive) return Text("sns_char_dead", "That character is dead.");
            if (player?.Clan == null || hero.Clan != player.Clan) return Text("sns_char_not_ours", "Only members of your own clan can be changed.");
            if (hero != player && FoodPlayers.IsHuman(hero)) return Text("sns_char_other_player", "Another player's character is theirs to change.");
            return null;
        }

        internal static bool IsGrown(Hero hero) => hero != null && !hero.IsChild && hero.Age >= MinAge;

        /// <summary>Gender decides marriage and parenthood, so it is offered only where neither is touched.</summary>
        internal static bool CanChangeGender(Hero hero)
            => Settings.On(K.CharactersAppearanceGender) && hero != null && hero.Spouse == null && !hero.IsPregnant && hero.Children.Count == 0;

        internal static CharacterLook LookOf(BodyProperties body, bool isFemale) => new CharacterLook
        {
            Keys = new[]
            {
                body.KeyPart1, body.KeyPart2, body.KeyPart3, body.KeyPart4, body.KeyPart5, body.KeyPart6, body.KeyPart7, body.KeyPart8,
            },
            Weight = body.Weight,
            Build = body.Build,
            IsFemale = isFemale,
        };

        private static string OnName(SnsRequest request)
        {
            if (!Settings.On(K.CharactersRename)) return Text("sns_char_rename_off", "Renaming is switched off.");
            var hero = Find(request.Key);
            var refusal = Refusal(request.Sender, hero);
            if (refusal != null) return refusal;
            var name = CharacterName.Clean(request.Body);
            if (!CharacterName.IsUsable(name)) return Text("sns_char_bad_name", "That name can't be used.");

            // The texts the game itself builds when a family member is renamed.
            var first = GameTexts.FindText("str_generic_character_firstname");
            first.SetTextVariable("CHARACTER_FIRSTNAME", new TextObject("{=!}" + name));
            var full = GameTexts.FindText("str_generic_character_name");
            full.SetTextVariable("CHARACTER_NAME", new TextObject("{=!}" + name));
            first.SetTextVariable("CHARACTER_GENDER", hero.IsFemale ? 1 : 0);
            full.SetTextVariable("CHARACTER_GENDER", hero.IsFemale ? 1 : 0);
            hero.SetName(full, first);
            var army = hero.PartyBelongedTo?.Army;
            if (army != null && army.LeaderParty?.LeaderHero == hero) army.UpdateName();
            Log.Info("[" + CharacterRenameFeature.FeatureId + "] " + hero.StringId + " has a new name.");
            return null;
        }

        private static string OnLook(SnsRequest request)
        {
            if (!Settings.On(K.CharactersAppearance)) return Text("sns_char_look_off", "Editing appearance is switched off.");
            var hero = Find(request.Key);
            var refusal = Refusal(request.Sender, hero);
            if (refusal != null) return refusal;
            if (!IsGrown(hero)) return Text("sns_char_child", "Children can't be edited until they are grown.");
            var look = CharacterLook.Read(request.Body);
            if (look == null) return Text("sns_char_bad_look", "The new appearance didn't arrive in one piece; nothing was changed.");

            var k = look.Keys;
            hero.StaticBodyProperties = new StaticBodyProperties(k[0], k[1], k[2], k[3], k[4], k[5], k[6], k[7]);
            hero.Weight = look.Weight;
            hero.Build = look.Build;
            if (look.IsFemale != hero.IsFemale && CanChangeGender(hero)) hero.IsFemale = look.IsFemale;
            Log.Info("[" + CharacterAppearanceFeature.FeatureId + "] " + hero.StringId + " has a new face.");
            return null;
        }

        private static string OnAge(SnsRequest request)
        {
            if (!Settings.On(K.CharactersAge)) return Text("sns_char_age_off", "Changing age is switched off.");
            var hero = Find(request.Key);
            var refusal = Refusal(request.Sender, hero);
            if (refusal != null) return refusal;
            if (!IsGrown(hero)) return Text("sns_char_child", "Children can't be edited until they are grown.");
            if (!TryAge(request.Body, out var age)) return AgeRange;
            hero.SetBirthDay(CampaignTime.Now - CampaignTime.Years(age));
            Log.Info("[" + K.CharactersAge + "] " + hero.StringId + " is now " + age + ".");
            return null;
        }

        internal static string AgeRange => new TextObject("{=sns_char_age_range}Enter a whole number from {MIN} to {MAX}.")
            .SetTextVariable("MIN", MinAge).SetTextVariable("MAX", MaxAge).ToString();

        internal static bool TryAge(string text, out int age)
            => int.TryParse((text ?? "").Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out age) && age >= MinAge && age <= MaxAge;

        private static Hero Find(string id) => string.IsNullOrEmpty(id) ? null : Campaign.Current?.CampaignObjectManager.Find<Hero>(id);

        internal static string Text(string id, string text) => new TextObject("{=" + id + "}" + text).ToString();
    }

    /// <summary>
    /// Each player's game: when a clan member's face changes (this player's edit or the partner's), the figure of the party
    /// they lead is drawn again on the map, as it is otherwise only when its equipment changes.
    /// </summary>
    internal static class FaceWatch
    {
        private const double Seconds = 1;

        private static readonly Dictionary<string, string> Seen = new Dictionary<string, string>(StringComparer.Ordinal);
        private static DateTime _next;
        private static bool _failed;

        internal static void Reset()
        {
            Seen.Clear();
            _failed = false;
        }

        internal static void Tick()
        {
            if (_failed || DateTime.UtcNow < _next) return;
            if (Campaign.Current == null || !Campaign.Current.GameStarted || Game.Current?.PlayerTroop == null) return; // still being made or loaded
            _next = DateTime.UtcNow.AddSeconds(Seconds);
            if (Campaign.Current == null || Game.Current == null || !NetworkRole.HasLocalPlayer || Hero.MainHero == null || MobileParty.All == null) return;
            try
            {
                foreach (var clan in Clan.NonBanditFactions)
                {
                    if (clan?.Leader == null || clan != Hero.MainHero.Clan && !FoodPlayers.IsHuman(clan.Leader)) continue;
                    foreach (var component in clan.WarPartyComponents)
                    {
                        var party = component?.MobileParty;
                        var leader = party?.LeaderHero;
                        if (leader == null) continue;
                        var face = Of(leader);
                        if (Seen.TryGetValue(leader.StringId, out var before) && before != face) party.Party.SetVisualAsDirty();
                        Seen[leader.StringId] = face;
                    }
                }
            }
            catch (Exception ex)
            {
                _failed = true;
                Log.Error(CharacterAppearanceFeature.FeatureId, ex, "watching faces");
            }
        }

        internal static string Of(Hero hero) => CharacterEdits.LookOf(hero.BodyProperties, hero.IsFemale).Write();
    }
}
