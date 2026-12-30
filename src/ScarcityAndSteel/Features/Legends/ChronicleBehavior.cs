using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Legends;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Legends
{
    /// <summary>
    /// The chronicler (authority only): listens to the campaign, writes what is worth it into the book, counts deeds, keeps
    /// the rivalries and gives lords their names. The book is saved as text, so a save opens without the mod too.
    /// </summary>
    internal sealed class ChronicleBehavior : CampaignBehaviorBase
    {
        private const string SaveKey = "sns_legends_v1";

        /// <summary>An enemy's own clan needs this many soldiers in a battle before beating them says something.</summary>
        private const int LeastEnemies = 30;

        private readonly HashSet<string> _storms = new HashSet<string>(StringComparer.Ordinal);
        private Chronicle _book = new Chronicle();
        private bool _failed;

        internal static ChronicleBehavior Current { get; private set; }

        internal Chronicle Book => _book;

        private static bool Writes => NetworkRole.IsAuthority && Settings.On(K.Legends);

        private static int Today => (int)CampaignTime.Now.ToDays;

        public override void RegisterEvents()
        {
            Current = this;
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, battle => Guard("a battle", () => OnBattle(battle)));
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this,
                (settlement, _, now, before, captor, detail) => Guard("a fief's new owner", () => OnFief(settlement, now, before, detail)));
            CampaignEvents.WarDeclared.AddNonSerializedListener(this, (one, two, detail) => Guard("a war", () => OnWar(one, two, detail)));
            CampaignEvents.MakePeace.AddNonSerializedListener(this, (one, two, _) => Guard("a peace", () => OnPeace(one, two)));
            CampaignEvents.OnAllianceStartedEvent.AddNonSerializedListener(this, (one, two) => Guard("an alliance", () => OnAlliance(one, two, true)));
            CampaignEvents.OnAllianceEndedEvent.AddNonSerializedListener(this, (one, two) => Guard("an alliance's end", () => OnAlliance(one, two, false)));
            CampaignEvents.KingdomCreatedEvent.AddNonSerializedListener(this, realm => Guard("a new realm", () => OnRealm(realm, true)));
            CampaignEvents.KingdomDestroyedEvent.AddNonSerializedListener(this, realm => Guard("a fallen realm", () => OnRealm(realm, false)));
            CampaignEvents.RulingClanChanged.AddNonSerializedListener(this, (realm, clan) => Guard("a new ruler", () => OnRuler(realm, clan)));
            CampaignEvents.OnClanChangedKingdomEvent.AddNonSerializedListener(this,
                (clan, from, to, detail, _) => Guard("a clan's new realm", () => OnClan(clan, from, to, detail)));
            CampaignEvents.HeroKilledEvent.AddNonSerializedListener(this, (victim, killer, detail, _) => Guard("a death", () => OnDeath(victim, killer, detail)));
            CampaignEvents.BeforeHeroesMarried.AddNonSerializedListener(this, (one, two, _) => Guard("a wedding", () => OnWedding(one, two)));
            CampaignEvents.OnGivenBirthEvent.AddNonSerializedListener(this, (mother, children, _) => Guard("a birth", () => OnBirth(mother, children)));
            CampaignEvents.HeroPrisonerTaken.AddNonSerializedListener(this, (captor, prisoner) => Guard("a prisoner", () => OnPrisoner(captor, prisoner)));
            CampaignEvents.HeroPrisonerReleased.AddNonSerializedListener(this,
                (prisoner, party, captor, detail, _) => Guard("an escape", () => OnReleased(prisoner, detail)));
            CampaignEvents.TournamentFinished.AddNonSerializedListener(this, (winner, _, town, __) => Guard("a tournament", () => OnTournament(winner?.HeroObject, town)));
            CampaignEvents.RaidCompletedEvent.AddNonSerializedListener(this, (winner, raid) => Guard("a raid", () => OnRaid(winner, raid)));
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, () => Ready());
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, () => Guard("the day", OnDay));
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                string text = null;
                if (dataStore.IsSaving)
                {
                    _book.Trim();
                    text = _book.Write();
                }

                SavedTextStore.Sync(dataStore, SaveKey, ref text);
                if (!dataStore.IsLoading) return;
                _book = Chronicle.Read(text, out var unreadable);
                if (unreadable > 0) Log.Warn("[" + LegendsFeature.FeatureId + "] " + unreadable + " lines of the chronicle couldn't be read.");
            }
            catch (Exception ex)
            {
                Log.Error(LegendsFeature.FeatureId, ex, "SyncData");
            }
        }

        internal static void Forget() => Current = null;

        internal static string Describe()
        {
            var book = Current?._book;
            return book == null || book.Begun <= 0
                ? "not begun"
                : "begun " + ChronicleDate.Long(book.Begun) + "; " + book.Entries.Count + " entries, " + book.Battles.Count + " battles, " +
                  book.Lords.Values.Count(each => each.Epithet.Length > 0) + " names, " + book.Rivals.Count(each => each.Level > 0 && !each.Ended) + " rivals";
        }

        /// <summary>The book, begun if it wasn't: the first time with what the campaign itself still remembers.</summary>
        internal Chronicle Ready()
        {
            if (_book.Begun > 0 || !Writes || Campaign.Current == null) return _book;
            _book.Begun = Math.Max(1, Today);
            Guard("the elders' tales", () => EldersTales.Tell(_book, Today));
            Guard("the realms", () => TakeStanding());
            Guard("the first names", GiveNames);
            Log.Info("[" + LegendsFeature.FeatureId + "] the chronicle is " + Describe() + ".");
            return _book;
        }

        /// <summary>Extra daily troop XP of a rival's party (AiTroopXpFeature).</summary>
        internal static double DrillFactor(Hero lord)
        {
            var book = Current?._book;
            if (lord == null || book == null || book.Rivals.Count == 0 || !Settings.On(K.Legends) || !Settings.On(K.LegendsRivals)) return 1;
            var level = 0;
            foreach (var rival in book.Rivals) if (!rival.Ended && rival.LordId == lord.StringId) level = Math.Max(level, rival.Level);
            return Rivalry.DrillFactor(level, Settings.Int(K.LegendsRivalsDrill));
        }

        // -------------------------------------------------------------------------------------------------- battles

        private void OnBattle(MapEvent battle)
        {
            if (battle == null || !battle.HasWinner || battle.DiplomaticallyFinished || battle.IsHideoutBattle || battle.IsRaid || battle.IsForcingSupplies || battle.IsForcingVolunteers) return;
            var attackers = battle.AttackerSide;
            var defenders = battle.DefenderSide;
            var facts = new BattleFacts
            {
                Day = Today, Sort = LegendTexts.Sort(battle), Attackers = Strength(attackers), Defenders = Strength(defenders), AttackersLost = Lost(attackers),
                DefendersLost = Lost(defenders), AttackerWon = battle.WinningSide == BattleSideEnum.Attacker,
            };
            facts.AttackersLost = Math.Min(facts.AttackersLost, facts.Attackers);
            facts.DefendersLost = Math.Min(facts.DefendersLost, facts.Defenders);
            var players = LegendTexts.PlayersIn(attackers).Concat(LegendTexts.PlayersIn(defenders)).ToList();
            var least = Settings.Int(K.LegendsMinBattle);
            if (players.Count > 0) least /= 3;
            var attacker = LegendTexts.Commander(attackers);
            var defender = LegendTexts.Commander(defenders);
            var winner = facts.AttackerWon ? attacker : defender;
            var loser = facts.AttackerWon ? defender : attacker;
            facts.Place = LegendTexts.Place(battle);
            if (battle.IsSiegeAssault && facts.AttackerWon && facts.IsWorthAName(least)) _storms.Add(battle.MapEventSettlement?.StringId ?? "");

            if (facts.Losers >= LeastEnemies)
            {
                Count(winner, Deed.Won);
                if (facts.AgainstOdds) Count(winner, Deed.AgainstOdds);
                if (facts.Total >= BattleProse.Great) Count(winner, Deed.GreatWon);
                if (facts.Sort == BattleSort.Storm) Count(winner, facts.AttackerWon ? Deed.Taken : Deed.Held);
            }

            if (facts.Winners >= LeastEnemies) Count(loser, Deed.Lost);
            foreach (var player in players) Settle(player, facts, battle, attackers, defenders, attacker, defender);

            if (!facts.IsWorthAName(least) || facts.Place.Length == 0) return;
            facts.Attacker = LegendTexts.Name(attacker);
            facts.Defender = LegendTexts.Name(defender);
            facts.AttackerRealm = LegendTexts.Realm(attackers.MapFaction);
            facts.DefenderRealm = LegendTexts.Realm(defenders.MapFaction);
            var clans = LegendTexts.Clans(new[] { attacker?.Clan, defender?.Clan }.Concat(players.Select(each => each.Clan)).ToArray());
            var name = BattleProse.Name(facts, _book.Battles.Select(each => each.Name));
            _book.Battles.Add(new GreatBattle
            {
                Day = facts.Day, Name = name, Attacker = BattleProse.Side(facts.Attacker, facts.AttackerRealm), Defender = BattleProse.Side(facts.Defender, facts.DefenderRealm),
                Attackers = facts.Attackers, Defenders = facts.Defenders, AttackersLost = facts.AttackersLost, DefendersLost = facts.DefendersLost,
                AttackerWon = facts.AttackerWon, Clans = clans,
            });
            Write(facts.Sort == BattleSort.Storm ? ChronicleKind.Siege : ChronicleKind.Battle, BattleProse.Weight(facts) + (players.Count > 0 ? 25 : 0), clans,
                BattleProse.Tell(facts, name));
            if (players.Count > 0) Log.Info("[" + LegendsFeature.FeatureId + "] a players' battle is in the book: " + name + ", " + facts.Attackers + " against " + facts.Defenders + ".");
        }

        private static int Strength(MapEventSide side) => side == null ? 0 : side.Parties.Sum(each => Math.Max(0, each?.HealthyManCountAtStart ?? 0));

        private static int Lost(MapEventSide side)
            => side == null ? 0 : side.Parties.Sum(each => each == null ? 0 : (each.DiedInBattle?.TotalManCount ?? 0) + (each.WoundedInBattle?.TotalManCount ?? 0));

        /// <summary>What a battle means between a player and the lord who led the other side.</summary>
        private void Settle(Hero player, BattleFacts facts, MapEvent battle, MapEventSide attackers, MapEventSide defenders, Hero attacker, Hero defender)
        {
            var onAttack = attackers.Parties.Any(each => each?.Party?.LeaderHero == player);
            var enemy = onAttack ? defender : attacker;
            if (enemy == null || !enemy.IsLord || PlayerHeroes.IsPlayerLike(enemy)) return;
            var won = onAttack == facts.AttackerWon;
            if (!won) Count(enemy, Deed.PlayersBeaten);
            if (!Settings.On(K.LegendsRivals)) return;
            var rival = _book.RivalryBetween(enemy.StringId, LegendTexts.Name(enemy), player.StringId, LegendTexts.FirstName(player));
            var level = rival.Level;
            if (won) rival.PlayerWins++;
            else rival.LordWins++;
            rival.LordWonLast = !won;
            rival.LastDay = facts.Day;
            rival.LastPlace = facts.Place;
            if (rival.LordWins >= 3)
            {
                var lord = _book.Lord(enemy.StringId, LegendTexts.Name(enemy));
                if (lord != null && lord.BaneOf.Length == 0) lord.BaneOf = LegendTexts.FirstName(player);
            }

            if (won && level > 0 && player.Clan != null)
            {
                var renown = Rivalry.Renown(level, Settings.Int(K.LegendsRivalsRenown));
                if (renown > 0) GainRenownAction.Apply(player, renown);
                Log.Info("[" + LegendsFeature.FeatureId + "] " + player.StringId + " beat rival " + enemy.StringId + " (level " + level + "): " + renown + " renown.");
            }

            Tell(rival, enemy, player);
        }

        /// <summary>Writes a rivalry's new level into the book, once each.</summary>
        internal void Tell(Rivalry rival, Hero lord, Hero player)
        {
            var level = rival.Level;
            if (level <= rival.Told) return;
            rival.Told = level;
            var who = LegendTexts.WithRealm(lord);
            var text = level == 1 ? who + " and " + rival.PlayerName + " will not forget each other. They are rivals now."
                : level == 2 ? who + " has sworn, before witnesses, to see " + rival.PlayerName + " brought low."
                : "There is no peace left between " + who + " and " + rival.PlayerName + ". Whole provinces know better than to stand between them.";
            Write(ChronicleKind.Rival, 60 + 10 * level, LegendTexts.Clans(lord.Clan, player.Clan), text);
        }

        // ---------------------------------------------------------------------------------------------------- realms

        private void OnFief(Settlement settlement, Hero now, Hero before, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            if (settlement == null || !settlement.IsFortification || now?.Clan == null) return;
            var clans = LegendTexts.Clans(now.Clan, before?.Clan);
            var place = Chronicle.Clean(settlement.Name?.ToString());
            var town = settlement.IsTown ? 12 : 0;
            switch (detail)
            {
                case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege:
                    if (_storms.Remove(settlement.StringId)) return; // the storm itself is in the book
                    Write(ChronicleKind.Fief, 40 + town, clans, LegendTexts.WithRealm(now) + " took " + place + (before == null ? "." : " from " + LegendTexts.WithRealm(before) + "."));
                    return;
                case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByRebellion:
                    if (Ashen.AshenRealm.IsHost(now.Clan.Kingdom)) return;
                    Write(ChronicleKind.Fief, 55 + town, clans, place + " rose against " + LegendTexts.WithRealm(before) + " and shut its gates. " + LegendTexts.Name(now) + " speaks for it now.");
                    return;
                case ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.ByKingDecision:
                    if (LegendTexts.IsNotable(now)) Write(ChronicleKind.Fief, 20 + town, clans, place + " was granted to " + LegendTexts.Name(now) + ".");
                    return;
            }
        }

        private void OnWar(IFaction one, IFaction two, DeclareWarAction.DeclareWarDetail detail)
        {
            if (!Matters(one) || !Matters(two)) return;
            var text = detail == DeclareWarAction.DeclareWarDetail.CausedByCallToWarAgreement
                ? "Bound by their word to an ally, the " + LegendTexts.Realm(one) + " went to war with the " + LegendTexts.Realm(two) + "."
                : StableChoice.Of(new[]
                {
                    "The " + LegendTexts.Realm(one) + " declared war on the " + LegendTexts.Realm(two) + ".",
                    "Riders left at dawn: the " + LegendTexts.Realm(one) + " and the " + LegendTexts.Realm(two) + " are at war.",
                    "The " + LegendTexts.Realm(one) + " called their banners against the " + LegendTexts.Realm(two) + ".",
                }, one.StringId + two.StringId + Today);
            Write(ChronicleKind.War, 62, LegendTexts.Clans(one.Leader?.Clan, two.Leader?.Clan), text);
        }

        private void OnPeace(IFaction one, IFaction two)
        {
            if (!Matters(one) || !Matters(two)) return;
            var text = StableChoice.Of(new[]
            {
                "The " + LegendTexts.Realm(one) + " and the " + LegendTexts.Realm(two) + " made peace.",
                "The " + LegendTexts.Realm(one) + " and the " + LegendTexts.Realm(two) + " laid down their arms, and the roads filled with men walking home.",
            }, one.StringId + two.StringId + Today);
            Write(ChronicleKind.Peace, 58, LegendTexts.Clans(one.Leader?.Clan, two.Leader?.Clan), text);
        }

        private static bool Matters(IFaction faction)
            => faction is Kingdom && !Ashen.AshenRealm.IsHost(faction) || faction is Clan clan && clan.Kingdom == null && PlayerHeroes.IsPlayerLike(clan.Leader);

        private void OnAlliance(Kingdom one, Kingdom two, bool began)
        {
            if (one == null || two == null) return;
            Write(ChronicleKind.Peace, 45, LegendTexts.Clans(one.RulingClan, two.RulingClan), AllianceText(one, two, began));
        }

        internal static string AllianceText(Kingdom one, Kingdom two, bool began)
            => "The " + LegendTexts.Realm(one) + " and the " + LegendTexts.Realm(two) + (began ? " swore an alliance." : " are allies no longer.");

        private void OnRealm(Kingdom realm, bool rose)
        {
            if (realm == null || Ashen.AshenRealm.IsHost(realm)) return; // its own feature tells that story
            Write(ChronicleKind.Realm, 98, LegendTexts.Clans(realm.RulingClan), rose
                ? "A new realm stands in Calradia: the " + LegendTexts.Realm(realm) + ", under " + LegendTexts.Name(realm.Leader) + "."
                : "The " + LegendTexts.Realm(realm) + " are no more. Their last banner was taken down and nobody raised another.");
        }

        private void OnRuler(Kingdom realm, Clan clan)
        {
            if (realm == null || clan?.Leader == null || Ashen.AshenRealm.IsHost(realm)) return;
            Write(ChronicleKind.Realm, 75, LegendTexts.Clans(clan), LegendTexts.Name(clan.Leader) + " now rules the " + LegendTexts.Realm(realm) + ".");
        }

        private void OnClan(Clan clan, Kingdom from, Kingdom to, ChangeKingdomAction.ChangeKingdomActionDetail detail)
        {
            if (clan?.Leader == null || clan.IsUnderMercenaryService || Ashen.AshenRealm.IsHost(to) || Ashen.AshenRealm.IsHost(from)) return;
            var name = Chronicle.Clean(clan.Name?.ToString());
            var weight = PlayerHeroes.IsPlayerLike(clan.Leader) ? 80 : 35;
            if (detail == ChangeKingdomAction.ChangeKingdomActionDetail.JoinKingdomByDefection && from != null && to != null)
                Write(ChronicleKind.House, weight + 10, LegendTexts.Clans(clan), "The clan " + name + " turned its back on the " + LegendTexts.Realm(from) + " and swore to the " + LegendTexts.Realm(to) + ".");
            else if (detail == ChangeKingdomAction.ChangeKingdomActionDetail.JoinKingdom && to != null)
                Write(ChronicleKind.House, weight, LegendTexts.Clans(clan), "The clan " + name + " swore to the " + LegendTexts.Realm(to) + ".");
            else if (detail == ChangeKingdomAction.ChangeKingdomActionDetail.LeaveWithRebellion && from != null)
                Write(ChronicleKind.House, weight + 15, LegendTexts.Clans(clan), "The clan " + name + " broke with the " + LegendTexts.Realm(from) + " and kept its lands.");
        }

        // ---------------------------------------------------------------------------------------------------- people

        private void OnDeath(Hero victim, Hero killer, KillCharacterAction.KillCharacterActionDetail detail)
        {
            if (victim == null) return;
            if (killer != null && killer != victim && victim.IsLord)
            {
                Count(killer, Deed.Slain);
                if (WasRuler(victim)) Count(killer, Deed.RulersSlain);
            }

            foreach (var rival in _book.Rivals.Where(each => !each.Ended && (each.LordId == victim.StringId || each.PlayerId == victim.StringId)))
            {
                rival.Ended = true;
                if (rival.LordId == victim.StringId && rival.Level >= 2)
                    Write(ChronicleKind.Rival, 78, LegendTexts.Clans(victim.Clan), "With " + LegendTexts.Name(victim) + " dies the feud with " + rival.PlayerName + ". They say " + rival.PlayerName + " was quiet that evening.");
            }

            if (!victim.IsLord && !PlayerHeroes.IsPlayerLike(victim)) return;
            var weight = PlayerHeroes.IsPlayerLike(victim) ? 88 : WasRuler(victim) ? 82 : _book.Lords.TryGetValue(victim.StringId, out var known) && known.Epithet.Length > 0 ? 60 : 32;
            Write(ChronicleKind.Death, weight, LegendTexts.Clans(victim.Clan, killer?.Clan), DeathText(victim, killer, detail));
        }

        private static bool WasRuler(Hero hero) => hero.Clan?.Kingdom != null && (hero.IsKingdomLeader || hero.Clan.Kingdom.RulingClan == hero.Clan && hero.IsClanLeader);

        internal static string DeathText(Hero victim, Hero killer, KillCharacterAction.KillCharacterActionDetail detail)
        {
            var who = LegendTexts.WithRealm(victim);
            var by = killer == null || killer == victim ? null : LegendTexts.Name(killer);
            var age = Math.Max(0, (int)victim.Age);
            switch (detail)
            {
                case KillCharacterAction.KillCharacterActionDetail.DiedInLabor:
                    return who + " died in childbed, aged " + age + ".";
                case KillCharacterAction.KillCharacterActionDetail.DiedOfOldAge:
                    return who + " died in bed at the age of " + age + ", which few lords can say.";
                case KillCharacterAction.KillCharacterActionDetail.DiedInBattle:
                case KillCharacterAction.KillCharacterActionDetail.WoundedInBattle:
                    return who + (by == null ? " fell in battle, aged " + age + "." : " fell in battle, aged " + age + ", by the hand of " + by + ".");
                case KillCharacterAction.KillCharacterActionDetail.Executed:
                case KillCharacterAction.KillCharacterActionDetail.ExecutionAfterMapEvent:
                    return who + (by == null ? " was put to death, aged " + age + "." : " knelt before " + by + " and did not rise. " + by + " will be remembered for it.");
                case KillCharacterAction.KillCharacterActionDetail.Murdered:
                    return who + " was found dead, aged " + age + ". Nobody saw anything.";
                default:
                    return who + " is dead, aged " + age + ".";
            }
        }

        private void OnWedding(Hero one, Hero two)
        {
            if (one == null || two == null || !one.IsLord && !two.IsLord) return;
            Write(ChronicleKind.Wedding, LegendTexts.IsNotable(one) || LegendTexts.IsNotable(two) ? 55 : 22, LegendTexts.Clans(one.Clan, two.Clan), WeddingText(one, two, Today));
        }

        internal static string WeddingText(Hero one, Hero two, int day)
            => BattleProse.Wedding(LegendTexts.Name(one), LegendTexts.Realm(one.MapFaction), LegendTexts.Name(two), LegendTexts.Realm(two.MapFaction), day);

        private void OnBirth(Hero mother, List<Hero> children)
        {
            if (mother == null || children == null || children.Count == 0 || !LegendTexts.IsNotable(mother) && !LegendTexts.IsNotable(mother.Spouse)) return;
            Write(ChronicleKind.Birth, 45, LegendTexts.Clans(mother.Clan, mother.Spouse?.Clan), BirthText(children, mother, children[0].Father));
        }

        internal static string BirthText(List<Hero> children, Hero mother, Hero father)
            => string.Join(" and ", children.Select(LegendTexts.Name)) + (children.Count == 1 ? " was" : " were") + " born to " + LegendTexts.Name(mother) +
               (father == null ? "" : " and " + LegendTexts.Name(father)) + ".";

        private void OnPrisoner(PartyBase captor, Hero prisoner)
        {
            var lord = captor?.LeaderHero;
            if (prisoner == null || !prisoner.IsLord && !PlayerHeroes.IsPlayerCharacter(prisoner) || lord == null || lord == prisoner) return;
            Count(lord, Deed.Captives);
            Capture(lord, prisoner);
            if (LegendTexts.IsNotable(prisoner) && (prisoner.IsKingdomLeader || PlayerHeroes.IsPlayerCharacter(prisoner)))
                Write(ChronicleKind.Captive, PlayerHeroes.IsPlayerCharacter(prisoner) ? 80 : 70, LegendTexts.Clans(lord.Clan, prisoner.Clan),
                    LegendTexts.WithRealm(prisoner) + " was taken in chains by " + LegendTexts.WithRealm(lord) + ".");
        }

        /// <summary>A capture between a player and a lord, which way round it was.</summary>
        internal void Capture(Hero captor, Hero prisoner)
        {
            if (!Settings.On(K.LegendsRivals)) return;
            var playerHeld = PlayerHeroes.IsPlayerCharacter(prisoner);
            var player = playerHeld ? prisoner : captor;
            var lord = playerHeld ? captor : prisoner;
            if (!PlayerHeroes.IsPlayerCharacter(player) || !lord.IsLord || PlayerHeroes.IsPlayerLike(lord)) return;
            var rival = _book.RivalryBetween(lord.StringId, LegendTexts.Name(lord), player.StringId, LegendTexts.FirstName(player));
            if (playerHeld) rival.LordCaptures++;
            else rival.PlayerCaptures++;
            if (rival.LastDay == 0) rival.LastDay = Today;
            Tell(rival, lord, player);
        }

        private void OnReleased(Hero prisoner, EndCaptivityDetail detail)
        {
            if (detail == EndCaptivityDetail.ReleasedAfterEscape && prisoner != null && prisoner.IsLord) Count(prisoner, Deed.Escapes);
        }

        private void OnTournament(Hero winner, Town town)
        {
            if (winner == null) return;
            Count(winner, Deed.Tournaments);
            if (PlayerHeroes.IsPlayerLike(winner))
                Write(ChronicleKind.Tournament, 42, LegendTexts.Clans(winner.Clan), LegendTexts.Name(winner) + " won the tournament at " + Chronicle.Clean(town?.Name?.ToString()) + ", and the crowd carried them out.");
        }

        private void OnRaid(BattleSideEnum winner, RaidEventComponent raid)
        {
            if (winner != BattleSideEnum.Attacker) return;
            Count(LegendTexts.Commander(raid?.MapEvent?.AttackerSide), Deed.Raids);
        }

        // ---------------------------------------------------------------------------------------------------- days

        private void OnDay()
        {
            Ready();
            _storms.Clear();
            var today = Today;
            if (ChronicleDate.DayOfSeason(today) == 1 && !_book.Standings.Any(each => each.Day == today)) TakeStanding();
            CloseYears(ChronicleDate.Year(today));
            GiveNames();
        }

        /// <summary>Gives every finished year its title, and says so.</summary>
        internal void CloseYears(int thisYear)
        {
            foreach (var year in _book.Years().Where(each => each < thisYear && !_book.YearTitles.ContainsKey(each)).ToList())
            {
                var title = YearReview.Title(_book, year);
                _book.YearTitles[year] = title;
                _book.Add(ChronicleDate.FirstDay(year + 1), ChronicleKind.Year, 90, "", "A new year. " + year + " will be remembered as " + char.ToLowerInvariant(title[0]) + title.Substring(1) + ".");
                Log.Info("[" + LegendsFeature.FeatureId + "] " + year + " is closed.");
            }
        }

        internal void TakeStanding()
        {
            var today = Today;
            foreach (var realm in Kingdom.All)
            {
                if (realm == null || realm.IsEliminated) continue;
                _book.Realms[realm.StringId] = new RealmName { Id = realm.StringId, Name = LegendTexts.Realm(realm), Color = realm.Color };
                var soldiers = realm.WarPartyComponents.Sum(each => each?.MobileParty?.MemberRoster?.TotalManCount ?? 0) +
                               realm.Fiefs.Sum(each => each.GarrisonParty?.MemberRoster?.TotalManCount ?? 0);
                _book.Standings.Add(new RealmStanding { Day = today, Realm = realm.StringId, Fiefs = realm.Fiefs.Count, Soldiers = soldiers });
            }
        }

        private void GiveNames()
        {
            var living = new List<KeyValuePair<LordRecord, Hero>>();
            foreach (var lord in _book.Lords.Values)
            {
                var hero = Campaign.Current.CampaignObjectManager.Find<Hero>(lord.Id);
                if (hero == null || !hero.IsAlive) continue;
                lord.Seatless = PlayerHeroes.IsPlayerLike(hero);
                living.Add(new KeyValuePair<LordRecord, Hero>(lord, hero));
            }

            var worn = living.Select(each => each.Key.Epithet).ToList();
            Epithets.GiveAll(living.Select(each => each.Key));
            for (var i = 0; i < living.Count; i++)
            {
                var lord = living[i].Key;
                var hero = living[i].Value;
                var before = worn[i];
                var text = Epithets.Text(lord.Epithet, hero.IsFemale, lord.BaneOf);
                LegendNames.Apply(lord, hero);
                if (lord.Epithet == before || text.Length == 0) continue;
                Write(ChronicleKind.Legend, 50 + 3 * Epithets.Rank(lord.Epithet), LegendTexts.Clans(hero.Clan),
                    "They have begun to call " + lord.Name + " " + (hero.Clan == null ? "" : "of the clan " + Chronicle.Clean(hero.Clan.Name?.ToString()) + " ") + "\"" + text + "\": " + Epithets.Reason(lord.Epithet) + ".");
            }
        }

        // ---------------------------------------------------------------------------------------------------- pen

        internal void Count(Hero hero, Deed deed)
        {
            if (hero == null || !hero.IsLord && !PlayerHeroes.IsPlayerLike(hero)) return;
            var lord = _book.Lord(hero.StringId, LegendTexts.Name(hero));
            if (lord != null) lord[deed]++;
        }

        private void Write(ChronicleKind kind, int weight, string clans, string text) => _book.Add(Today, kind, weight, clans, text);

        /// <summary>Another feature's story for the book.</summary>
        internal void Note(ChronicleKind kind, int weight, string clans, string text)
        {
            if (Writes && !_failed) Write(kind, weight, clans, text);
        }

        private void Guard(string what, Action write)
        {
            if (_failed || !Writes) return;
            try
            {
                write();
            }
            catch (Exception ex)
            {
                // The history must never cost the campaign: it stops writing until the next session.
                _failed = true;
                Log.Error(LegendsFeature.FeatureId, ex, "writing down " + what + "; the chronicle rests until the campaign is loaded again");
            }
        }
    }
}
