using System;
using System.Collections.Generic;
using HarmonyLib;
using SandBox;
using SandBox.View.Map;
using SandBox.View.Map.Managers;
using SandBox.ViewModelCollection.Nameplate;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Core;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;
using TaleWorlds.MountAndBlade.View;

namespace ScarcityAndSteel.Features.Guild
{
    /// <summary>
    /// What a player sees of the travelling Guild, drawn by this machine only: the camp's tents while it rests, and on the
    /// road a string of riders, pack animals and wagons that follow one another round the bends.
    /// </summary>
    internal static class GuildCaravanView
    {
        private const float Small = 0.3f; // the map's scale for people and animals
        private const float Depth = 60f;

        private sealed class Member
        {
            public AgentVisuals Rider;
            public AgentVisuals Mount;
            public GameEntity Wagon;
            public float Behind;

            public IEnumerable<GameEntity> Entities()
            {
                if (Rider != null) yield return Rider.GetEntity();
                if (Mount != null) yield return Mount.GetEntity();
                if (Wagon != null) yield return Wagon;
            }
        }

        private static readonly List<Member> Caravan = new List<Member>();
        private static Scene _scene;
        private static bool _failed;
        private static bool? _campShown;
        private static bool? _caravanShown;
        private static double _alongBefore;

        internal static int Members => Caravan.Count;

        internal static void Reset()
        {
            // The map's scene goes with the campaign, and everything in it.
            Caravan.Clear();
            _scene = null;
            _failed = false;
            _campShown = null;
            _caravanShown = null;
        }

        internal static void Tick(float dt)
        {
            if (_failed || Mission.Current != null || MapScreen.Instance == null) return;
            try
            {
                var scene = (Campaign.Current?.MapSceneWrapper as MapScene)?.Scene;
                var place = Settlement.Find(GuildPlace.OwnId);
                if (scene == null || place == null) return;
                if (scene != _scene)
                {
                    Reset();
                    _scene = scene;
                }

                var entity = SettlementVisualManager.Current?.GetSettlementVisual(place)?.StrategicEntity;
                if (entity == null) return;
                var moving = GuildTravel.Travels && !GuildTravel.Now.Resting;
                var at = place.Position.AsVec3();
                var frame = entity.GetFrame();
                if (frame.origin.DistanceSquared(at) > 0.0001f)
                {
                    frame.origin = at;
                    entity.SetFrame(ref frame);
                }

                if (_campShown != !moving)
                {
                    // Down under the ground and up again, all but the invisible ball the cursor finds the place by: parts that were
                    // hidden while the place moved didn't come back when they were shown.
                    var step = moving ? -Depth : _campShown == false ? Depth : 0f;
                    _campShown = !moving;
                    if (step != 0f)
                        foreach (var child in entity.GetChildren())
                        {
                            if (child.Name == "_bo") continue;
                            var part = child.GetFrame();
                            part.origin.z += step;
                            child.SetFrame(ref part);
                        }
                }

                var show = moving && place.IsVisible;
                if (show && Caravan.Count == 0) Gather(scene);
                if (_caravanShown != show)
                {
                    _caravanShown = show;
                    foreach (var member in Caravan)
                        foreach (var each in member.Entities()) each?.SetVisibilityExcludeParents(show);
                }

                if (show) March(dt);
            }
            catch (Exception ex)
            {
                _failed = true;
                Log.Error(GuildFeature.FeatureId, ex, "drawing the caravan; the map shows the Guild without it");
            }
        }

        private static void Gather(Scene scene)
        {
            var objects = Game.Current.ObjectManager;
            var master = objects.GetObject<CharacterObject>("caravan_master_empire");
            var guard = objects.GetObject<CharacterObject>("caravan_guard_empire") ?? master;
            var mule = objects.GetObject<ItemObject>("mule");
            var load = objects.GetObject<ItemObject>("mule_load_a");
            var load2 = objects.GetObject<ItemObject>("mule_load_b") ?? load;
            var camel = objects.GetObject<ItemObject>("pack_camel_unmountable") ?? mule;
            var camelLoad = objects.GetObject<ItemObject>("camel_saddle_a") ?? load;
            var behind = -1.9f;
            void Add(Member member, float room)
            {
                member.Behind = behind;
                behind += room;
                Caravan.Add(member);
            }

            Add(Rider(scene, master), 0.75f);
            Add(new Member { Mount = Beast(scene, mule, load) }, 0.6f);
            Add(new Member { Mount = Beast(scene, mule, null) }, 0.55f);
            Add(new Member { Wagon = Wagon(scene, "mi_cart_b_full") }, 0.75f);
            Add(new Member { Mount = Beast(scene, camel, camelLoad) }, 0.65f);
            Add(new Member { Mount = Beast(scene, mule, load2) }, 0.55f);
            Add(new Member { Wagon = Wagon(scene, "mi_cart_a") }, 0.75f);
            Add(Rider(scene, guard), 0.6f);
            Caravan.RemoveAll(member => member.Mount == null && member.Rider == null && member.Wagon == null);
            Log.Info("[" + GuildFeature.FeatureId + "] the caravan is on the map: " + Caravan.Count + " riders, animals and wagons.");
        }

        private static Member Rider(Scene scene, CharacterObject character)
        {
            var member = new Member();
            if (character == null) return member;
            var monster = TaleWorlds.Core.FaceGen.GetBaseMonsterFromRace(character.Race);
            var data = new AgentVisualsData().UseMorphAnims(true).Equipment(character.Equipment.Clone(false)).BodyProperties(character.GetBodyProperties(character.Equipment, -1))
                .SkeletonType(character.IsFemale ? SkeletonType.Female : SkeletonType.Male).Scale(Small).Frame(MatrixFrame.Identity)
                .ActionSet(MBGlobals.GetActionSetWithSuffix(monster, character.IsFemale, "_map")).Scene(scene).Monster(monster).PrepareImmediately(false)
                .RightWieldedItemIndex(-1).HasClippingPlane(true).UseScaledWeapons(true).ClothColor1(4291609515u).ClothColor2(4291609515u)
                .CharacterObjectStringId(character.StringId).AddColorRandomness(true).Race(character.Race);
            member.Rider = AgentVisuals.Create(data, "Guild rider", false, false, false);
            var horse = character.Equipment[EquipmentIndex.Horse].Item ?? Game.Current.ObjectManager.GetObject<ItemObject>("sumpter_horse");
            member.Mount = Beast(scene, horse, character.Equipment[EquipmentIndex.HorseHarness].Item ?? Game.Current.ObjectManager.GetObject<ItemObject>("light_harness"));
            return member;
        }

        private static AgentVisuals Beast(Scene scene, ItemObject animal, ItemObject load)
        {
            if (animal?.HorseComponent == null) return null;
            var monster = animal.HorseComponent.Monster;
            var equipment = new Equipment { [EquipmentIndex.Horse] = new EquipmentElement(animal), [EquipmentIndex.HorseHarness] = new EquipmentElement(load) };
            var data = new AgentVisualsData().Equipment(equipment).Scale(animal.ScaleFactor * Small).Frame(MatrixFrame.Identity)
                .ActionSet(MBGlobals.GetActionSet(monster.ActionSetCode + "_map")).Scene(scene).Monster(monster).PrepareImmediately(false).UseScaledWeapons(true)
                .HasClippingPlane(true).ClothColor1(4291609515u).ClothColor2(4291609515u).MountCreationKey(MountCreationKey.GetRandomMountKeyString(animal, animal.StringId.GetHashCode() & 0xffff));
            return AgentVisuals.Create(data, "Guild animal", false, false, false);
        }

        private static GameEntity Wagon(Scene scene, string mesh)
        {
            var model = MetaMesh.GetCopy(mesh, false, true);
            if (model == null) return null;
            var entity = GameEntity.CreateEmpty(scene);
            entity.AddMultiMesh(model);
            return entity;
        }

        private static void March(float dt)
        {
            var along = GuildTravel.Now.Along;
            var moving = Math.Abs(along - _alongBefore) > 1e-6; // not while the campaign stands still
            _alongBefore = along;
            if (!moving) dt = 0f;
            else if (Campaign.Current.TimeControlMode == CampaignTimeControlMode.StoppableFastForward || Campaign.Current.TimeControlMode == CampaignTimeControlMode.UnstoppableFastForward) dt *= 3f;
            // The game's own measure for how fast a party's animals step.
            var speed = Math.Min(0.325f * (float)GuildTravel.Speed / Small, 20f);
            foreach (var member in Caravan)
            {
                var spot = along - member.Behind;
                var here = GuildTravel.OnTheRoad(spot);
                var ahead = GuildTravel.OnTheRoad(spot + 0.35) - GuildTravel.OnTheRoad(spot - 0.35);
                if (ahead.LengthSquared < 1e-6f) continue;
                var frame = MatrixFrame.Identity;
                frame.origin = new CampaignVec2(here, true).AsVec3();
                frame.rotation.RotateAboutUp(ahead.RotationInRadians);
                if (member.Mount != null)
                {
                    member.Mount.Tick(null, dt, moving, speed);
                    Put(member.Mount, frame);
                }

                if (member.Rider != null)
                {
                    member.Rider.Tick(member.Mount, dt, moving, speed);
                    Put(member.Rider, frame);
                }

                member.Wagon?.SetFrame(ref frame);
            }
        }

        private static void Put(AgentVisuals visuals, MatrixFrame frame)
        {
            frame.rotation.ApplyScaleLocal(visuals.GetScale());
            visuals.GetEntity().SetFrame(ref frame);
        }
    }

    /// <summary>
    /// The name over the Guild goes with it: the game reads a place's position once, when the map opens. It also takes any place
    /// it doesn't know for a town and hangs the name as high as a town's walls need it, 4 more than over a camp.
    /// </summary>
    [HarmonyPatch(typeof(SettlementNameplateVM), "CalculatePosition")]
    internal static class GuildNameplatePatch
    {
        [HarmonyPrefix]
        private static void Prefix(SettlementNameplateVM __instance, Vec3 cameraPosition, ref Vec3 ____worldPos)
        {
            if (!GuildPlace.IsOwn(__instance.Settlement)) return;
            ____worldPos = __instance.Settlement.GetPositionAsVec3();
            ____worldPos.z -= 4f * MathF.Clamp(cameraPosition.z / 30f, 0f, 1f);
        }
    }
}
