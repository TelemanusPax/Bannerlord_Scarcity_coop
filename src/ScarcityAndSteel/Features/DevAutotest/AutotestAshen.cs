using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ScarcityAndSteel.Core.Ashen;
using ScarcityAndSteel.Features.Ashen;
using ScarcityAndSteel.Features.Legends;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using SandBox.View.Map;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Actions;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View.Screens;
using TaleWorlds.ScreenSystem;
using Path = System.IO.Path;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_ashen: the Ashen Host lands at once (the player's own wish, as the button gives it), the War Table, its
    /// card and its fires are photographed, the beacons are lit, and the opponents of the battle test are its lords: a captain
    /// first, then the warlord, with relics in the player's hands. Checks what the map says after each.
    /// </summary>
    internal static class AutotestAshen
    {
        internal static readonly bool Requested = AutotestFeature.HasFlag("/sns_autotest_ashen");

        private static readonly HashSet<string> Taken = new HashSet<string>(StringComparer.Ordinal);
        private static bool _hastened;
        private static int _opponents;
        private static bool _broken;
        private static int _fallen;
        private static AshenBattle _battle;
        private static float _opened;
        private static int _battles;
        private static bool _hornTried;
        private static bool _heartTried;
        private static float _heartDue;
        private static Camera _camera;
        private static int _released;
        private static DateTime _openedAt;
        /// <summary>While a picture is taken, at normal speed.</summary>
        internal static bool IsLooking => _lookShot != null || _released > 0;

        private static bool _wasFast;
        private static Agent _looked;
        private static float _lookUntil;
        private static string _lookShot;

        internal static void AddTo(AutotestUiShots shots)
        {
            shots.Add("ashen_table_quiet", WarTable.Open, 9, true);
            shots.Add("ashen_hasten", () =>
            {
                var ashore = AshenClient.Now?.Phase == AshenPhase.War; // a save with the Host ashore
                Expect(WarTable.Shown != null && WarTable.Shown.CanHasten != ashore, "the War Table is open and " + (ashore ? "knows that the Host is ashore" : "offers to let them come"));
                OverlayHost.Close();
                var problem = SnsNet.Send(AshenNet.TopicNow, "", "");
                Expect(problem == null, "the wish to let them come was accepted (" + (problem ?? "yes") + ")");
            }, 6, false);
            shots.Add("ashen_ask", AshenClient.Ask, 5, false);
            shots.Add("ashen_ask_again", AshenClient.Ask, 4, true); // the card over the landing
            shots.Add("ashen_landed", CheckLanding, 12, false);
            shots.Add("ashen_town", () => Look(Seat(), 0.25f), 6, true);
            shots.Add("ashen_warlord", () => Look(AshenBehavior.Find(AshenClient.Now?.Warlord?.Id)?.PartyBelongedTo?.Position.AsVec3() ?? Seat(), 0.15f), 6, true);
            shots.Add("ashen_beacons", () =>
            {
                var problem = SnsNet.Send(AshenNet.TopicBeacon, "", "");
                Log.Info("[autotest] ashen: beacons: " + (problem ?? "lit") + ".");
                AshenClient.Ask();
            }, 6, false);
            shots.Add("ashen_beacon_view", () =>
            {
                AshenClient.Ask();
                Look(MobileParty.MainParty.Position.AsVec3(), 0.55f);
            }, 6, true);
            shots.Add("ashen_table", WarTable.Open, 5, true);
            shots.Add("ashen_table_check", () =>
            {
                var table = WarTable.Shown;
                Expect(table != null && table.HasLords && table.Lords.Count == AshenRealm.Captains + 1 && table.Relics.Count == Relics.All.Length, "the War Table lists the lords and the relics");
                Expect(WarMapMaker.Picture != null, "the map is painted");
                OverlayHost.Close();
            }, 1, false);
        }

        private static Vec3 Seat()
            => Settlement.All.FirstOrDefault(each => each.StringId == AshenClient.Now?.SeatId)?.Position.AsVec3() ?? MobileParty.MainParty.Position.AsVec3();

        private static void Look(Vec3 at, float zoom)
        {
            var map = MapScreen.Instance;
            if (map == null) return;
            map.FastMoveCameraToPosition(new CampaignVec2(at.AsVec2, true));
            Log.Info("[autotest] ashen: looking at " + at.x.ToString("0") + " " + at.y.ToString("0") + "; " + AshenMapFire.Count + " fires on the map.");
        }

        private static void CheckLanding()
        {
            var state = AshenClient.Now;
            var realm = AshenRealm.Find(state);
            Expect(state != null && state.Phase == AshenPhase.War, "the Host is ashore (" + state?.Phase + ")");
            Expect(realm != null, "its realm is known here as " + state?.RealmId);
            if (realm == null)
            {
                Log.Info("[autotest] ashen: realms here: " + string.Join(", ", Kingdom.All.Select(each => each.StringId + (each.IsEliminated ? " (gone)" : ""))) + ".");
                return;
            }

            var peace = Kingdom.All.Where(each => each != realm && !each.IsEliminated && !each.IsAtWarWith(realm)).Select(each => each.StringId).ToList();
            Expect(peace.Count == 0, "it is at war with every realm (" + string.Join(", ", peace) + ")");
            var men = AshenBehavior.Parties(realm).Sum(each => each.MemberRoster.TotalManCount);
            Expect(men > state.Landed * 0.8, men + " of " + state.Landed + " soldiers are here in " + AshenBehavior.Parties(realm).Count() + " parties");
            Expect(realm.Settlements.Any(each => each.StringId == state.SeatId), "it holds its landing place; garrison " + (realm.Settlements.FirstOrDefault(each => each.StringId == state.SeatId)?.Town?.GarrisonParty?.MemberRoster.TotalManCount ?? 0));
            Expect(realm.Clans.Count == AshenRealm.Captains + 1, realm.Clans.Count + " bands swore to it");
            foreach (var lord in state.Lords)
            {
                var hero = AshenBehavior.Find(lord.Id);
                Expect(hero != null && hero.IsAlive && hero.PartyBelongedTo != null, lord.Id + " (rank " + lord.Rank + ") leads " + (hero?.PartyBelongedTo?.MemberRoster.TotalManCount ?? 0) + ", limit " + (hero?.PartyBelongedTo?.Party.PartySizeLimit ?? 0));
            }

            Expect(AshenMapFire.Count > 0, AshenMapFire.Count + " fires burn on the map");
        }

        /// <summary>The battle test's opponents: a captain with about as many men as asked, then the warlord, then captains again.</summary>
        internal static MobileParty SpawnOpponents(MobileParty main, int men, out string clanId)
        {
            clanId = "none";
            var behavior = AshenBehavior.Current;
            var state = behavior?.State;
            if (state == null) return null;
            if (!state.IsAshore && !behavior.Land(AshenBehavior.Today)) return null;
            _opponents++;
            var lords = state.Lords.Where(each => !each.Fallen && each.Rank < 100).OrderBy(each => each.Rank).ToList();
            var lord = _opponents % 2 == 0 ? lords.FirstOrDefault() : lords.Skip(1).FirstOrDefault() ?? lords.FirstOrDefault();
            var hero = AshenBehavior.Find(lord?.Id);
            var realm = AshenRealm.Find(state);
            if (hero == null || realm == null) return null;
            var place = realm.Settlements.FirstOrDefault(each => each.IsTown) ?? Settlement.All.First(each => each.IsTown);
            var party = AshenRealm.Raise(hero, place, men);
            if (party == null) return null;
            // After some days ashore its lords march in one army and lay siege; the test takes this one out of both, as nothing in the game would.
            Log.Info("[autotest] ashen: " + hero.StringId + " was " + (party.Army == null ? "alone" : party.Army.LeaderParty == party ? "leading an army" : "in an army") + (party.BesiegerCamp == null ? "" : ", laying siege") + (party.MapEvent == null ? "" : ", fighting") + ".");
            if (party.Army != null)
            {
                if (party.Army.LeaderParty == party) DisbandArmyAction.ApplyByUnknownReason(party.Army);
                else party.Army = null;
            }

            if (party.BesiegerCamp != null) party.BesiegerCamp = null;
            if (party.CurrentSettlement != null) LeaveSettlementAction.ApplyForParty(party);
            party.Position = main.Position;
            party.SetMoveModeHold();
            party.Ai.SetDoNotMakeNewDecisions(true);
            AshenRealm.WarOnAll(realm);
            clanId = hero.Clan.StringId;
            if (_opponents == 2)
                foreach (var relic in new[] { Relics.Heart, Relics.Horn, Relics.Spurs, Relics.Standard, Relics.Eye })
                {
                    state.Relics.RemoveAll(each => each.Id == relic);
                    state.Relics.Add(new AshenRelic { Id = relic, BearerId = main.LeaderHero.StringId, BearerName = LegendTexts.Name(main.LeaderHero), Day = AshenBehavior.Today });
                }

            Log.Info("[autotest] ashen: the opponents are " + hero.StringId + " (rank " + lord.Rank + ") with " + party.MemberRoster.TotalManCount + " soldiers.");
            return party;
        }

        /// <summary>Every frame.</summary>
        internal static void Tick()
        {
            if (!Requested || Campaign.Current == null) return;
            var behavior = AshenBehavior.Current;
            if (NetworkRole.IsAuthority && behavior != null)
            {
                var state = behavior.State;
                if (!_hastened && state.Phase == AshenPhase.Omens && state.OmensTold >= AshenPlan.Omens)
                {
                    _hastened = true;
                    behavior.DayNow();
                }

                var fallen = state.Lords.Count(each => each.Fallen);
                if (fallen != _fallen && state.Phase == AshenPhase.War)
                {
                    _fallen = fallen;
                    Log.Info("[autotest] ashen: " + fallen + " of its lords have fallen; relics: " + string.Join(", ", state.Relics.Select(each => each.Id + " with " + each.BearerId)) + "; captains to players: " + state.Deeds.Values.Sum(each => each.Captains) + ".");
                }

                if (!_broken && state.Phase == AshenPhase.Broken)
                {
                    _broken = true;
                    Expect(AshenRealm.Find(state) == null, "its realm is gone");
                    Log.Info("[autotest] ashen: broken by " + (state.BrokenBy.Length > 0 ? state.BrokenBy : "nobody in particular") + ".");
                    Expect(state.Lords.All(each => AshenBehavior.Find(each.Id)?.IsAlive != true), "none of its lords is left alive (" + string.Join(", ", state.Lords.Where(each => AshenBehavior.Find(each.Id)?.IsAlive == true).Select(each => each.Id)) + ")");
                    Expect(!Settlement.All.Any(each => each.IsFortification && AshenRealm.IsHost(each.MapFaction)), "its places have owners again");
                    Expect(!MobileParty.All.Any(each => AshenRealm.IsHost(each.MapFaction)), "no party of it is left");
                }
            }

            if (AshenClient.Now?.Phase == AshenPhase.Broken && _victoryAt == default && AshenClient.CardIsShown && Mission.Current == null) _victoryAt = DateTime.UtcNow.AddSeconds(6);
            if (_victoryAt != default && !_victoryTaken && DateTime.UtcNow > _victoryAt)
            {
                _victoryTaken = true;
                var path = Path.Combine(Path.GetDirectoryName(Log.FilePath) ?? "", "sns_ui_ashen_battle_victory.png");
                if (File.Exists(path)) File.Delete(path);
                Utilities.TakeScreenshot(path);
                Log.Info("[autotest] ashen: photographed " + path + ".");
            }

            TickBattle();
        }

        private static DateTime _victoryAt;
        private static bool _victoryTaken;

        private static void TickBattle()
        {
            Diary();
            var mission = Mission.Current;
            var battle = AshenBattle.Current;
            if (battle == null || mission == null)
            {
                _battle = null;
                _camera = null;
                return;
            }

            if (battle != _battle)
            {
                _battle = battle;
                _battles++;
                _opened = -1;
                _hornTried = _heartTried = false;
                _looked = null;
            }

            if (_opened < 0)
            {
                if (!mission.IsDeploymentFinished) return;
                _opened = mission.CurrentTime;
                _openedAt = DateTime.UtcNow;
                Log.Info("[autotest] ashen: battle " + _battles + " began.");
                return;
            }

            var screen = ScreenManager.TopScreen as MissionScreen;
            if (_released > 0 && screen != null && --_released == 0) screen.CustomCamera = null; // the picture is taken a frame or two later
            if (_lookShot != null && screen != null) Follow(screen, mission);
            var since = mission.CurrentTime - _opened;
            var champion = battle.Foremost;
            if (_released > 0) return;
            var real = (DateTime.UtcNow - _openedAt).TotalSeconds; // the title card takes its time
            if (_lookShot == null && real > 8 && mission.Agents.FirstOrDefault(each => each.IsHuman && each.IsActive() && battle.IsBurning(each)) is Agent alight) Shot(alight, "burning_torch", mission);
            if (_lookShot == null && real > 2 && mission.Agents.FirstOrDefault(each => each.IsHuman && each.IsActive() && battle.IsTorchBearer(each)) is Agent torch) Shot(torch, "torch", mission);
            if (_lookShot == null && real > 11 && champion != null) Shot(champion, "host", mission);
            if (_lookShot == null && real > 14 && champion != null) Shot(champion, "fight", mission);
            if (_lookShot == null && champion != null && battle.Seen.ContainsKey("turn 1")) Shot(champion, "turn1", mission);
            if (_lookShot == null && champion != null && battle.Seen.ContainsKey("turn 2")) Shot(champion, "turn2", mission);
            if (_lookShot == null && battle.Seen.ContainsKey("warlord down") && Agent.Main != null) Shot(Agent.Main, "fallen", mission);

            var own = Agent.Main;
            if (own == null || !own.IsActive()) return;
            if (!_hornTried && since > 25 && battle.Carries(own, Relics.Horn))
            {
                _hornTried = true;
                battle.Sound(own);
                Expect(battle.Seen.ContainsKey("the horn"), "the horn sounds");
            }

            if (!_heartTried && since > 32 && battle.Carries(own, Relics.Heart))
            {
                _heartTried = true;
                _heartDue = mission.CurrentTime + 2;
                battle.Scorch(own, 5000, null, false);
                Log.Info("[autotest] ashen: a blow of 5,000 at the bearer of the Heart leaves " + own.Health.ToString("0.0") + ".");
                Expect(own.IsActive() && battle.Seen.ContainsKey("the Heart"), "the Heart of the Pyre keeps its bearer up");
            }
        }

        /// <summary>Every third day of a long run: what the Host has and does, and how the realms stand.</summary>
        private static void Diary()
        {
            if (Campaign.Current == null || Mission.Current != null || !NetworkRole.IsAuthority) return;
            var today = (int)CampaignTime.Now.ToDays;
            if (today == _diaryDay || today % 3 != 0) return;
            _diaryDay = today;
            var state = AshenBehavior.Current?.State;
            var realm = state == null ? null : AshenRealm.Find(state);
            if (realm == null)
            {
                Log.Info("[autotest] ashen diary, day " + today + ": " + (state == null ? "no story" : state.Phase + ", signs " + state.OmensTold) + ".");
                return;
            }

            var parties = Kingdom.All.Where(each => !each.IsEliminated).Select(each => each.StringId + " " + each.Fiefs.Count + "/" + each.WarPartyComponents.Where(one => one?.MobileParty != null && one.MobileParty.IsLordParty).Sum(one => one.MobileParty.MemberRoster.TotalManCount));
            Log.Info("[autotest] ashen diary, day " + today + ": " + string.Join(", ", realm.Fiefs.Select(each => each.StringId + " (garrison " + (each.GarrisonParty?.MemberRoster.TotalManCount ?? 0) + ", food " + each.FoodStocks.ToString("0") + (each.Settlement.IsUnderSiege ? ", besieged" : "") + ")")) +
                     "; lords " + string.Join(", ", state.Lords.Select(each => AshenBehavior.Find(each.Id)).Where(each => each != null).Select(each => (!each.IsAlive ? "dead" : each.IsPrisoner ? "captive" : each.PartyBelongedTo == null ? "away" : each.PartyBelongedTo.MemberRoster.TotalManCount + " " + each.PartyBelongedTo.DefaultBehavior + (each.PartyBelongedTo.TargetSettlement != null ? ">" + each.PartyBelongedTo.TargetSettlement.StringId : "") + (each.PartyBelongedTo.Army != null ? " army" : "")))) +
                     "; fiefs/men " + string.Join(", ", parties) + ".");
        }

        private static int _diaryDay = -1;

        private static void Shot(Agent at, string name, Mission mission)
        {
            name = _battles + "_" + name;
            if (!Taken.Add(name)) return;
            _looked = at;
            _lookShot = name;
            // At the speed of a player's battle, so that fire looks as it will.
            _wasFast = mission.IsFastForward;
            if (_wasFast) mission.SetFastForwardingFromUI(false);
            _lookUntil = mission.CurrentTime + 1.6f;
        }

        /// <summary>A camera of the test's own beside the fighter, for a second, then the picture.</summary>
        private static void Follow(MissionScreen screen, Mission mission)
        {
            if (_camera == null)
            {
                _camera = Camera.CreateCamera();
                _camera.SetFovVertical(0.9f, Screen.AspectRatio, 0.1f, 2000f);
            }

            var target = _looked.Position + new Vec3(0f, 0f, 1.5f);
            var side = _looked.LookDirection.AsVec2.Normalized();
            var from = target + (_lookShot.EndsWith("torch", StringComparison.Ordinal) ? new Vec3(side.x * 2.6f + side.y * 3f, side.y * 2.6f - side.x * 3f, 1.2f) : new Vec3(side.x * 6f - side.y * 3f, side.y * 6f + side.x * 3f, 2.6f));
            _camera.LookAt(from, target, Vec3.Up);
            // The game takes the place of such a camera from its entity only.
            var frame = _camera.Frame;
            if (_camera.Entity == null) _camera.Entity = GameEntity.CreateEmpty(mission.Scene);
            _camera.Entity.SetGlobalFrame(in frame);
            screen.CustomCamera = _camera;
            if (mission.CurrentTime < _lookUntil) return;
            var path = Path.Combine(Path.GetDirectoryName(Log.FilePath) ?? "", "sns_ui_ashen_battle_" + _lookShot + ".png");
            if (File.Exists(path)) File.Delete(path);
            Utilities.TakeScreenshot(path);
            Log.Info("[autotest] ashen: photographed " + path + "; seen so far: " + string.Join(", ", _battle.Seen.Select(each => each.Key + " " + each.Value)) + ".");
            _released = 6;
            if (_wasFast) mission.SetFastForwardingFromUI(true);
            _lookShot = null;
        }

        private static void Expect(bool holds, string what)
        {
            if (holds) Log.Info("[autotest] ashen: " + what + ".");
            else Log.Error("dev.autotest", "ashen: NOT " + what + ".");
        }
    }
}
