using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Ashen;
using ScarcityAndSteel.Core.Legends;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.CampaignAi;
using ScarcityAndSteel.Features.Legends;
using ScarcityAndSteel.Features.Skills;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.MapEvents;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;

namespace ScarcityAndSteel.Features.Ashen
{
    /// <summary>
    /// The war of the Ashen Host in the campaign (authority only): the signs, the landings, its lords and places, who beats
    /// whom, the relics and the beacons. Its state is saved as text; the realm itself is an ordinary one (AshenRealm).
    /// </summary>
    internal sealed class AshenBehavior : CampaignBehaviorBase
    {
        private const string SaveKey = "sns_ashen_v1";

        /// <summary>Coin and renown for the player who ends a Host, and for each captain.</summary>
        private const int WarlordGold = 50000;

        private const int CaptainGold = 12000;
        private const int WarlordRenown = 150;
        private const int CaptainRenown = 40;

        private AshenState _state = new AshenState();
        private int _errors;

        internal static AshenBehavior Current { get; private set; }

        internal AshenState State => _state;

        private static bool Acts => NetworkRole.IsAuthority && Campaign.Current != null;

        internal static int Today => (int)CampaignTime.Now.ToDays;

        internal static AshenRules Rules => new AshenRules
        {
            FirstOmenDays = Settings.Int(K.AshenFirstOmenDays), OmenDays = Settings.Int(K.AshenOmenDays), Waves = Settings.Int(K.AshenWaves),
            WaveDays = Settings.Int(K.AshenWaveDays), ReturnYears = Settings.Int(K.AshenReturnYears),
        };

        public override void RegisterEvents()
        {
            Current = this;
            CampaignEvents.DailyTickEvent.AddNonSerializedListener(this, () => Guard("the day", OnDay));
            CampaignEvents.HourlyTickEvent.AddNonSerializedListener(this, () => Guard("the hour", OnHour));
            CampaignEvents.MapEventEnded.AddNonSerializedListener(this, battle => Guard("a battle", () => OnBattle(battle)));
            CampaignEvents.OnSettlementOwnerChangedEvent.AddNonSerializedListener(this, (place, _, now, before, __, detail) => Guard("a place's new owner", () => OnFief(place, now, before, detail)));
            CampaignEvents.HeroKilledEvent.AddNonSerializedListener(this, (victim, killer, _, __) => Guard("a death", () => OnDeath(victim, killer)));
            CampaignEvents.RaidCompletedEvent.AddNonSerializedListener(this, (winner, raid) => Guard("a raid", () => OnRaid(winner, raid)));
            // The game ends a realm the moment it has no place left. This one still has an army, and its end is the story's to tell.
            CampaignEvents.CanKingdomBeDiscontinuedEvent.AddNonSerializedListener(this, (Kingdom realm, ref bool can) => can &= !(_state.IsAshore && AshenRealm.IsHost(realm)));
            // The dice of a battle don't kill whom only a player, or a third defeat, may bring down.
            CampaignEvents.CanHeroDieEvent.AddNonSerializedListener(this, (Hero hero, KillCharacterAction.KillCharacterActionDetail how, ref bool can) => can &= !IsSpared(hero, how));
            CampaignEvents.AiHourlyTickEvent.AddNonSerializedListener(this, (party, thoughts) => Guard("the beacons", () => AshenBeacons.Think(_state, party, thoughts)));
        }

        public override void SyncData(IDataStore dataStore)
        {
            try
            {
                var text = dataStore.IsSaving ? _state.Write() : null;
                SavedTextStore.Sync(dataStore, SaveKey, ref text);
                if (!dataStore.IsLoading) return;
                _state = AshenState.Read(text, out var unreadable);
                if (unreadable > 0) Log.Warn("[" + AshenFeature.FeatureId + "] " + unreadable + " lines of the Host's story couldn't be read.");
            }
            catch (Exception ex)
            {
                Log.Error(AshenFeature.FeatureId, ex, "SyncData");
            }
        }

        private bool IsSpared(Hero hero, KillCharacterAction.KillCharacterActionDetail how)
        {
            if (!_state.IsAshore || how != KillCharacterAction.KillCharacterActionDetail.DiedInBattle) return false;
            var lord = _state.LordOf(hero?.StringId);
            return lord != null && !lord.Fallen && (lord.IsWarlord || lord.IsCaptain);
        }

        internal static void Forget() => Current = null;

        internal static string Describe()
        {
            var state = AshenClient.Now;
            return state == null ? "no campaign running"
                : state.Phase + ", coming " + state.Coming + ", " + state.Men + " soldiers, " + state.Fiefs.Count + " places taken, " + state.Relics.Count + " relics out, " + state.Calls.Count + " lords called";
        }

        // --------------------------------------------------------------------------------------------------- the story

        /// <summary>For the automated test: the day's work, now.</summary>
        internal void DayNow() => Guard("the day", OnDay);

        private void OnDay()
        {
            var today = Today;
            var on = Settings.On(K.Ashen);
            if (_state.Since == 0 && _state.Phase == AshenPhase.Quiet && _state.Coming == 0)
            {
                if (!on) return;
                AshenPlan.Begin(_state, today, Rules);
            }

            Look();
            Heirs();
            if (!on && _state.Phase != AshenPhase.War) return;
            var sight = Sight();
            var step = AshenPlan.Next(_state, today, Rules, sight);
            if (!on && step != AshenStep.Break) step = AshenStep.Nothing;
            switch (step)
            {
                case AshenStep.Omen:
                    Omen(today);
                    break;
                case AshenStep.Land:
                    Land(today);
                    break;
                case AshenStep.Wave:
                    Wave(today);
                    break;
                case AshenStep.Break:
                    if (!IsBusy()) Break(today, null);
                    break;
                case AshenStep.Rise:
                    AshenPlan.Rise(_state, today);
                    break;
            }

            if (_state.IsAshore && on) Keep(today);
        }

        private void Omen(int today)
        {
            var coast = Coast();
            var index = AshenPlan.OmenTold(_state, today, Rules);
            _state.SeatName = coast;
            var told = AshenLore.Omen(index, _state.Coming, coast);
            _state.Tell(today, told.Value);
            ChronicleBehavior.Current?.Note(ChronicleKind.Realm, 66 + index, "", told.Value);
            Log.Info("[" + AshenFeature.FeatureId + "] sign " + (index + 1) + " of Host " + _state.Coming + ".");
        }

        /// <summary>A player doesn't want to wait: the signs are skipped and it lands with the next day. Null when done, else why not.</summary>
        internal string Hasten(string who)
        {
            if (!Settings.On(K.Ashen)) return "the Ashen Host is switched off in this campaign (ashen.enabled)";
            if (_state.Phase == AshenPhase.War) return "the Host is ashore already";
            if (_state.Phase != AshenPhase.Omens)
            {
                if (_state.Phase == AshenPhase.Broken) AshenPlan.Rise(_state, Today);
                AshenPlan.OmenTold(_state, Today, Rules);
                _state.SeatName = Coast();
            }

            _state.OmensTold = AshenPlan.Omens;
            _state.Next = Today;
            _state.Tell(Today, who + " lit a fire on the shore for the Ashen Host to see. It will not wait any longer.");
            Log.Info("[" + AshenFeature.FeatureId + "] a player calls the Host: it lands with the next day.");
            return null;
        }

        /// <summary>The place the signs speak of; the landing chooses again, in case it has changed hands.</summary>
        private static string Coast()
        {
            var seat = AshenRealm.ChooseSeat(PlayerParties.Of(Campaign.Current));
            return seat == null ? "the coast" : LegendTexts.Name(seat);
        }

        internal bool Land(int today)
        {
            var seat = AshenRealm.ChooseSeat(PlayerParties.Of(Campaign.Current));
            if (seat == null)
            {
                _state.Next = today + 2;
                return false;
            }

            var men = AshenPlan.LandingMen(AshenRealm.FieldMen(out var realms), realms, Settings.Int(K.AshenStrength));
            if (_state.Coming == 0) _state.Coming = 1;
            var before = seat.OwnerClan?.Kingdom;
            _state.Next = today + 30; // should it fail; Landed sets the real one
            if (!AshenRealm.Land(_state, seat, men))
            {
                Log.Warn("[" + AshenFeature.FeatureId + "] the Host couldn't land: this game lacks a lord, a culture or a town for it. It tries again in a month.");
                return false;
            }

            AshenPlan.Landed(_state, today, men, Rules);
            Look();
            var told = AshenLore.Landing(_state.Coming, _state.SeatName, men);
            _state.Tell(today, told.Value);
            ChronicleBehavior.Current?.Note(ChronicleKind.Realm, 100, "", told.Value);
            Log.Info("[" + AshenFeature.FeatureId + "] Host " + _state.Coming + " landed at " + seat.StringId + ": " + men + " soldiers planned, " + _state.Men + " ashore, " + _state.Lords.Count + " lords, " + Parties(AshenRealm.Find(_state)).Sum(each => each.Ships.Count) + " ships, realm " + _state.RealmId + ".");
            Truce(before);
            return true;
        }

        private void Wave(int today)
        {
            var realm = AshenRealm.Find(_state);
            var port = realm?.Settlements.FirstOrDefault(each => each.StringId == _state.SeatId) ?? realm?.Settlements.FirstOrDefault(each => each.IsTown);
            if (port == null) return;
            var men = AshenPlan.WaveMen(_state.Landed, Rules.Waves);
            var parties = Parties(realm).ToList();
            foreach (var lord in _state.Lords.Where(each => !each.Fallen))
            {
                var hero = Find(lord.Id);
                if (hero == null || !hero.IsAlive || hero.IsPrisoner || hero.PartyBelongedTo != null) continue;
                var party = AshenRealm.Raise(hero, port, 40);
                if (party != null) parties.Add(party);
            }

            if (parties.Count == 0) return;
            foreach (var party in parties) if (party.MapEvent == null) AshenRealm.Fill(party.MemberRoster, men / parties.Count);
            AshenPlan.WaveLanded(_state, today, men, Rules);
            var told = AshenLore.Wave(_state.WavesLanded, LegendTexts.Name(port), men);
            _state.Tell(today, told);
            ChronicleBehavior.Current?.Note(ChronicleKind.Realm, 74, "", told);
            Log.Info("[" + AshenFeature.FeatureId + "] landing " + _state.WavesLanded + ": " + men + " soldiers for " + parties.Count + " parties.");
            Look();
        }

        /// <summary>What a day ashore does for its parties: they eat, are paid, and mend in their own places.</summary>
        private void Keep(int today)
        {
            var realm = AshenRealm.Find(_state);
            if (realm == null) return;
            AshenRealm.WarOnAll(realm);
            var target = AshenPlan.LandingMen(0, 0, Settings.Int(K.AshenStrength));
            target = Math.Max(target, _state.Landed);
            foreach (var lord in _state.Lords.Where(each => !each.Fallen))
            {
                var hero = Find(lord.Id);
                if (hero == null || !hero.IsAlive) continue;
                if (hero.Gold < 20000) hero.ChangeHeroGold(20000);
                var party = hero.PartyBelongedTo;
                if (party == null)
                {
                    // The game brings lords back with a handful of men; the Host's find some more at its own places.
                    if (hero.IsActive && !hero.IsPrisoner && today % 4 == 0 && realm.Settlements.FirstOrDefault(each => each.IsTown) is Settlement town)
                        AshenRealm.Raise(hero, town, (int)(target * AshenPlan.Share(lord.Rank, AshenRealm.Captains, AshenRealm.Seconds) * 0.35));
                    continue;
                }

                if (party.LeaderHero != hero) continue;
                AshenRealm.Feed(party);
                if (party.MapEvent == null) AshenRealm.Arm(_state, lord, hero);
                if (party.MapEvent != null || party.CurrentSettlement?.OwnerClan?.Kingdom != realm) continue;
                var full = (int)(target * AshenPlan.Share(lord.Rank, AshenRealm.Captains, AshenRealm.Seconds));
                var missing = full - party.MemberRoster.TotalManCount;
                if (missing > 10) AshenRealm.Fill(party.MemberRoster, Math.Max(8, missing / 8));
            }

            if (realm.RulingClan != null && realm.RulingClan.Influence < 1500) ChangeClanInfluenceAction.Apply(realm.RulingClan, 200f);
            foreach (var place in realm.Settlements)
                if (place.Town != null && place.Town.FoodStocks < 20 && !place.IsUnderSiege) place.Town.FoodStocks = place.Town.FoodStocksUpperLimit() * 0.5f;
        }

        /// <summary>Realms with the Host at their gates stop fighting each other. Realms a player rules decide for themselves.</summary>
        private void Truce(Kingdom struck)
        {
            if (struck == null || struck.IsEliminated || !Settings.On(K.AshenTruce) || struck.Leader == null || PlayerHeroes.IsPlayerLike(struck.Leader)) return;
            foreach (var other in Kingdom.All.ToList())
            {
                if (other == struck || other.IsEliminated || AshenRealm.IsHost(other) || !struck.IsAtWarWith(other) || other.Leader == null || PlayerHeroes.IsPlayerLike(other.Leader)) continue;
                if (Campaign.Current.Models.DiplomacyModel.IsAtConstantWar(struck, other)) continue;
                if (!_state.Fiefs.Any(each => Clan.All.FirstOrDefault(clan => clan.StringId == each.ClanId)?.Kingdom == other)) continue;
                MakePeaceAction.Apply(struck, other);
                _state.Tell(Today, "The " + LegendTexts.Realm(struck) + " and the " + LegendTexts.Realm(other) + " have put their quarrel aside until the Host is gone.");
            }
        }

        internal void Break(int today, string by)
        {
            var place = _state.WarlordNear;
            by = by ?? _state.BrokenBy;
            var coming = _state.Coming;
            AshenRealm.Scatter(_state);
            // What nobody won goes down with it, until another Host brings it back.
            _state.Relics.RemoveAll(each => _state.LordOf(each.BearerId) != null);
            AshenPlan.Broken(_state, today, by);
            var told = AshenLore.Broken(coming, by, place);
            _state.Tell(today, told.Value);
            ChronicleBehavior.Current?.Note(ChronicleKind.Realm, 100, "", told.Value);
            Log.Info("[" + AshenFeature.FeatureId + "] Host " + coming + " is broken.");
        }

        // -------------------------------------------------------------------------------------------------- the hours

        private void OnHour()
        {
            if (!_state.IsAshore) return;
            foreach (var lord in _state.Lords.Where(each => each.Fallen).ToList())
            {
                if (lord.IsWarlord)
                {
                    if (IsBusy()) continue;
                    Break(Today, _state.BrokenBy);
                    return;
                }

                var hero = Find(lord.Id);
                if (hero == null || !hero.IsAlive || hero.PartyBelongedTo?.MapEvent != null) continue;

                KillCharacterAction.ApplyByBattle(hero, Find(_state.RelicOf(RelicOfRank(lord.Rank))?.BearerId), true);
            }

            AshenBeacons.Hour(_state, Today);
        }

        /// <summary>A player is fighting some of it, or one of its places is being stormed: it ends an hour later.</summary>
        private bool IsBusy()
        {
            var realm = AshenRealm.Find(_state);
            return realm != null && (realm.Settlements.Any(each => each.Party?.MapEvent != null) ||
                                     Parties(realm).Any(each => each.MapEvent != null && each.MapEvent.InvolvedParties.Any(party => PlayerHeroes.IsPlayerParty(party?.MobileParty))));
        }

        /// <summary>Counts the Host again and notes where its warlord is.</summary>
        internal void Look()
        {
            if (!_state.IsAshore && _state.Lords.Count == 0) return;
            var realm = AshenRealm.Find(_state);
            _state.Men = realm == null ? 0 : Parties(realm).Sum(each => each.MemberRoster.TotalManCount);
            var warlord = Find(_state.Warlord?.Id);
            var party = warlord?.PartyBelongedTo;
            _state.WarlordMen = party?.MemberRoster.TotalManCount ?? 0;
            var near = party != null ? LegendTexts.Nearest(party.Position.ToVec2()) : warlord?.CurrentSettlement;
            if (near != null) _state.WarlordNear = LegendTexts.Name(near);
        }

        private AshenSight Sight()
        {
            if (!_state.IsAshore) return default;
            var realm = AshenRealm.Find(_state);
            var warlord = _state.Warlord;
            return new AshenSight
            {
                Towns = realm?.Settlements.Count(each => each.IsFortification) ?? 0,
                Men = _state.Men,
                WarlordAlive = realm != null && warlord != null && !warlord.Fallen && Find(warlord.Id)?.IsAlive == true,
            };
        }

        internal static IEnumerable<MobileParty> Parties(Kingdom realm)
            => realm == null ? Enumerable.Empty<MobileParty>() : realm.WarPartyComponents.Select(each => each?.MobileParty).Where(each => each != null && each.IsActive && each.IsLordParty);

        internal static Hero Find(string id) => string.IsNullOrEmpty(id) ? null : Campaign.Current?.CampaignObjectManager.Find<Hero>(id);

        private string RelicOfRank(int rank)
        {
            if (rank == 0) return AshenLore.WarlordOf(_state.Coming).RelicId;
            var relics = Relics.OfCaptains(_state.Coming, AshenRealm.Captains);
            return rank > 0 && rank <= relics.Length ? relics[rank - 1] : null;
        }

        // ------------------------------------------------------------------------------------------------ the battles

        private void OnBattle(MapEvent battle)
        {
            if (battle == null || !battle.HasWinner || battle.DiplomaticallyFinished) return;
            var won = battle.WinningSide == BattleSideEnum.Attacker ? battle.AttackerSide : battle.DefenderSide;
            var lost = battle.WinningSide == BattleSideEnum.Attacker ? battle.DefenderSide : battle.AttackerSide;
            if (won == null || lost == null) return;
            var players = won.Parties.Where(each => each?.Party != null && PlayerHeroes.IsPlayerCharacter(OwnerOf(each.Party))).OrderByDescending(each => each.ContributionToBattle).ToList();

            if (_state.IsAshore)
            {
                var host = lost.Parties.Where(each => each?.Party != null && AshenRealm.IsHost(each.Party.MapFaction)).ToList();
                if (host.Count > 0)
                {
                    Deeds(players, won, host);
                    foreach (var party in host)
                    {
                        var hero = OwnerOf(party.Party);
                        var lord = _state.LordOf(hero?.StringId);
                        if (lord == null || lord.Fallen || !lord.IsWarlord && !lord.IsCaptain) continue;
                        if (players.Count > 0) Falls(lord, OwnerOf(players[0].Party), players.Select(each => OwnerOf(each.Party)).ToList());
                        else Yields(lord, hero, won);
                    }
                }
            }

            // A lord who carries a relic loses it to the player who beats him.
            if (players.Count == 0) return;
            foreach (var party in lost.Parties)
            {
                var hero = party?.Party == null ? null : OwnerOf(party.Party);
                if (hero == null || PlayerHeroes.IsPlayerLike(hero) || _state.LordOf(hero.StringId) != null) continue;
                foreach (var relic in _state.Relics.Where(each => each.BearerId == hero.StringId).ToList()) Take(relic.Id, OwnerOf(players[0].Party), LegendTexts.Name(hero));
            }
        }

        private static Hero OwnerOf(PartyBase party) => party.LeaderHero ?? party.MobileParty?.LordPartyComponent?.Owner;

        private void Deeds(IReadOnlyCollection<MapEventParty> players, MapEventSide won, IReadOnlyCollection<MapEventParty> host)
        {
            var slain = host.Sum(each => (each.DiedInBattle?.TotalManCount ?? 0) + (each.WoundedInBattle?.TotalManCount ?? 0));
            var all = Math.Max(1, won.Parties.Sum(each => Math.Max(0, each?.HealthyManCountAtStart ?? 0)));
            foreach (var player in players)
            {
                var deeds = _state.DeedsOf(OwnerOf(player.Party).StringId);
                deeds.Battles++;
                deeds.Slain += (int)(slain * (double)Math.Max(1, player.HealthyManCountAtStart) / all);
            }
        }

        /// <summary>A player's side beat him: he doesn't get up again, and his relic changes hands.</summary>
        private void Falls(AshenLord lord, Hero winner, IReadOnlyCollection<Hero> players)
        {
            lord.Fallen = true;
            foreach (var player in players)
            {
                if (lord.IsCaptain) _state.DeedsOf(player.StringId).Captains++;
                GiveGoldAction.ApplyBetweenCharacters(null, player, (lord.IsWarlord ? WarlordGold : CaptainGold) / players.Count, true);
                if (player.Clan != null) GainRenownAction.Apply(player, lord.IsWarlord ? WarlordRenown : CaptainRenown);
            }

            if (lord.IsWarlord)
            {
                _state.BrokenBy = LegendTexts.WithRealm(winner);
                foreach (var realm in Kingdom.All)
                    if (!realm.IsEliminated && !AshenRealm.IsHost(realm) && realm.Leader != null && realm.Leader != winner && !PlayerHeroes.IsPlayerLike(realm.Leader))
                        ChangeRelationAction.ApplyRelationChangeBetweenHeroes(winner, realm.Leader, 10, false);
            }

            Take(RelicOfRank(lord.Rank), winner, lord.Name);
            if (!lord.IsWarlord)
            {
                var told = lord.Name + " of the Ashen Host fell to " + LegendTexts.WithRealm(winner) + ".";
                _state.Tell(Today, told);
                ChronicleBehavior.Current?.Note(ChronicleKind.Battle, 85, winner.Clan?.StringId ?? "", told);
            }

            Log.Info("[" + AshenFeature.FeatureId + "] " + lord.Id + " (rank " + lord.Rank + ") fell to a player.");
        }

        /// <summary>Lords of the AI beat him: he gets away, a captain without his relic; the third time a warlord stays down.</summary>
        private void Yields(AshenLord lord, Hero hero, MapEventSide won)
        {
            var victor = won.LeaderParty == null ? null : OwnerOf(won.LeaderParty);
            if (victor == null || !victor.IsLord) return;
            lord.Beaten++;
            if (lord.IsWarlord)
            {
                if (lord.Beaten >= AshenPlan.WarlordLives)
                {
                    lord.Fallen = true;
                    _state.BrokenBy = LegendTexts.WithRealm(victor);
                    Take(RelicOfRank(0), victor, lord.Name);
                }
                else
                {
                    _state.Tell(Today, LegendTexts.WithRealm(victor) + " beat " + lord.Name + " in the field, but when the smoke cleared he was gone.".Replace("he was", AshenLore.IsWoman(lord.Name) ? "she was" : "he was"));
                }

                return;
            }

            if (_state.RelicOf(RelicOfRank(lord.Rank)) == null) Take(RelicOfRank(lord.Rank), victor, lord.Name);
        }

        private void Take(string relicId, Hero winner, string from)
        {
            if (relicId == null || winner == null || !Settings.On(K.AshenRelics)) return;
            var relic = _state.RelicOf(relicId);
            // A player who has it from an earlier Host keeps it.
            if (relic != null && Find(relic.BearerId) is Hero owner && owner.IsAlive && PlayerHeroes.IsPlayerLike(owner)) return;
            if (relic == null) _state.Relics.Add(relic = new AshenRelic { Id = relicId });
            relic.BearerId = winner.StringId;
            relic.BearerName = LegendTexts.Name(winner);
            relic.Day = Today;
            var told = LegendTexts.WithRealm(winner) + " took " + Relics.NameOf(relicId) + " from " + from + ".";
            _state.Tell(Today, told);
            ChronicleBehavior.Current?.Note(ChronicleKind.Legend, 82, winner.Clan?.StringId ?? "", told);
            Log.Info("[" + AshenFeature.FeatureId + "] relic " + relicId + " is with " + winner.StringId + ".");
        }

        /// <summary>A player hands a relic to somebody of the clan. Null when done, else why not.</summary>
        internal string Give(string relicId, string toId, Hero giver)
        {
            var relic = _state.RelicOf(relicId);
            var bearer = Find(relic?.BearerId);
            var to = Find(toId);
            if (relic == null || bearer == null || giver == null || bearer.Clan == null || bearer.Clan != giver.Clan) return "that relic isn't your clan's";
            if (to == null || !to.IsAlive || to.IsChild || to.Clan != giver.Clan && !PlayerHeroes.IsPlayerCharacter(to)) return "it can only go to somebody of your clan or to another player";
            relic.BearerId = to.StringId;
            relic.BearerName = LegendTexts.Name(to);
            relic.Day = Today;
            return null;
        }

        /// <summary>A relic whose bearer has died goes to the head of the clan.</summary>
        private void Heirs()
        {
            foreach (var relic in _state.Relics)
            {
                var bearer = Find(relic.BearerId);
                if (bearer != null && bearer.IsAlive) continue;
                var heir = bearer?.Clan?.Leader;
                if (heir == null || !heir.IsAlive || heir == bearer) continue;
                relic.BearerId = heir.StringId;
                relic.BearerName = LegendTexts.Name(heir);
            }
        }

        // --------------------------------------------------------------------------------------------- places and people

        private void OnFief(Settlement place, Hero now, Hero before, ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail detail)
        {
            if (!_state.IsAshore || place == null || !place.IsFortification || now?.Clan == null) return;
            var realm = AshenRealm.Find(_state);
            if (realm == null) return;
            var name = LegendTexts.Name(place);
            if (now.Clan.Kingdom == realm && before?.Clan != null && before.Clan.Kingdom != realm)
            {
                AshenRealm.Settle(_state, place, before.Clan, realm.Culture, 0);
                _state.Tell(Today, name + " has fallen to the Ashen Host.");
                Truce(before.Clan.Kingdom);
            }
            else if (before?.Clan?.Kingdom == realm && now.Clan.Kingdom != realm && detail == ChangeOwnerOfSettlementAction.ChangeOwnerOfSettlementDetail.BySiege)
            {
                _state.Fiefs.RemoveAll(each => each.SettlementId == place.StringId); // should it fall again, it was theirs
                _state.Tell(Today, LegendTexts.WithRealm(now) + " took " + name + " back from the Ashen Host.");
            }
        }

        private void OnDeath(Hero victim, Hero killer)
        {
            var lord = _state.IsAshore ? _state.LordOf(victim?.StringId) : null;
            if (lord == null) return;
            if (lord.IsWarlord && _state.BrokenBy.Length == 0 && killer != null && killer != victim) _state.BrokenBy = LegendTexts.WithRealm(killer);
            lord.Fallen = true;
        }

        private void OnRaid(BattleSideEnum winner, RaidEventComponent raid)
        {
            if (!_state.IsAshore || winner != BattleSideEnum.Attacker || !AshenRealm.IsHost(raid?.MapEvent?.AttackerSide?.MapFaction)) return;
            _state.VillagesBurnt++;
            var name = LegendTexts.Name(raid.MapEventSettlement);
            if (_state.VillagesBurnt <= 3 || _state.VillagesBurnt % 5 == 0) _state.Tell(Today, "The Host burned " + name + " to the ground: the " + BattleProse.Ordinal(_state.VillagesBurnt) + " village since it landed.");
        }

        private void Guard(string what, Action act)
        {
            if (!Acts || GameWorld.MiddleEarth) return;
            try
            {
                act();
            }
            catch (Exception ex)
            {
                if (_errors++ < 5) Log.Error(AshenFeature.FeatureId, ex, what);
            }
        }
    }
}
