using System;
using System.Collections.Generic;
using System.Linq;
using SandBox;
using SandBox.View.Map;
using ScarcityAndSteel.Core.Ashen;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Engine;
using TaleWorlds.Library;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.Ashen
{
    /// <summary>
    /// Fire on the campaign map, drawn by this machine only: the places the Host holds burn, smoke goes with its warlord, and
    /// for a day lit beacons stand on the castles around the player who lit them. The game's own particles, a handful of them.
    /// </summary>
    internal static class AshenMapFire
    {
        private sealed class Fire
        {
            public readonly List<KeyValuePair<GameEntity, Vec3>> Entities = new List<KeyValuePair<GameEntity, Vec3>>();
            public string Kind;
        }

        private const int MostPlaces = 14;
        private const int BeaconPlaces = 7;

        private static readonly Dictionary<string, Fire> Fires = new Dictionary<string, Fire>(StringComparer.Ordinal);
        private static Scene _scene;
        private static DateTime _next;
        private static bool _failed;
        private static Hero _warlord;

        internal static int Count => Fires.Count;

        internal static void Clear()
        {
            if (_scene != null && Campaign.Current?.MapSceneWrapper is MapScene map && map.Scene == _scene)
                foreach (var fire in Fires.Values) Remove(fire);
            Fires.Clear();
            _scene = null;
            _warlord = null;
            _failed = false;
        }

        internal static void Tick(AshenState state)
        {
            if (_failed || Mission.Current != null || MapScreen.Instance == null) return;
            try
            {
                var scene = (Campaign.Current?.MapSceneWrapper as MapScene)?.Scene;
                if (scene == null) return;
                if (scene != _scene)
                {
                    Fires.Clear();
                    _scene = scene;
                }

                Follow(state);
                if (DateTime.UtcNow < _next) return;
                _next = DateTime.UtcNow.AddSeconds(2);
                Settle(state);
            }
            catch (Exception ex)
            {
                _failed = true;
                Log.Error(AshenFeature.FeatureId, ex, "fire on the map; none is drawn until the campaign is loaded again");
            }
        }

        /// <summary>Which fires should burn now; the rest go out.</summary>
        private static void Settle(AshenState state)
        {
            var wanted = new Dictionary<string, KeyValuePair<string, Vec3>>(StringComparer.Ordinal);
            var how = SettingsService.LocalDefaults.GetInt(K.UiAshenFire);
            if (how > 0 && state.Phase == AshenPhase.War)
            {
                var realm = AshenRealm.Find(state);
                if (realm != null)
                {
                    foreach (var place in realm.Settlements.Where(each => each.IsFortification).Take(MostPlaces)) wanted[place.StringId] = Pair("town", At(place));
                    var warlord = Warlord(state);
                    if (warlord != null && warlord.IsVisible) wanted["warlord"] = Pair("warlord", At(warlord));
                }

                var days = Settings.Int(K.AshenBeaconDays);
                var today = AshenBehavior.Today;
                foreach (var caller in state.Calls.Where(each => each.Until - days + 1 >= today).Select(each => each.CallerId).Distinct())
                {
                    var party = AshenBehavior.Find(caller)?.PartyBelongedTo;
                    if (party == null) continue;
                    foreach (var place in Settlement.All.Where(each => each.IsFortification && !AshenRealm.IsHost(each.MapFaction)).OrderBy(each => each.GatePosition.DistanceSquared(party.Position)).Take(BeaconPlaces))
                        wanted["beacon " + place.StringId] = Pair("beacon", At(place) + new Vec3(0f, 0f, 1.2f));
                }
            }

            foreach (var id in Fires.Keys.Where(each => !wanted.TryGetValue(each, out var want) || want.Key != Fires[each].Kind).ToList())
            {
                Remove(Fires[id]);
                Fires.Remove(id);
            }

            foreach (var each in wanted)
                if (!Fires.ContainsKey(each.Key)) Fires[each.Key] = Light(each.Value.Key, each.Value.Value);
        }

        private static void Follow(AshenState state)
        {
            if (!Fires.TryGetValue("warlord", out var fire)) return;
            var party = Warlord(state);
            if (party == null) return;
            var at = At(party);
            foreach (var each in fire.Entities)
            {
                var frame = each.Key.GetGlobalFrame();
                frame.origin = at + each.Value;
                each.Key.SetGlobalFrame(in frame);
            }
        }

        private static MobileParty Warlord(AshenState state)
        {
            var id = state.Warlord?.Id;
            if (_warlord == null || _warlord.StringId != id) _warlord = AshenBehavior.Find(id); // asked every frame
            var party = _warlord?.PartyBelongedTo;
            return party != null && party.IsActive && party.CurrentSettlement == null ? party : null;
        }

        private static KeyValuePair<string, Vec3> Pair(string kind, Vec3 at) => new KeyValuePair<string, Vec3>(kind, at);

        private static Vec3 At(Settlement place) => place.Position.AsVec3();

        private static Vec3 At(MobileParty party) => party.Position.AsVec3();

        /// <summary>The game's battlefield fires at a size that shows from a map's height, and their light, which shows best at night.</summary>
        private static Fire Light(string kind, Vec3 at)
        {
            var fire = new Fire { Kind = kind };
            switch (kind)
            {
                case "town":
                    // Scattered over the town, so it burns in more than one place.
                    Add(fire, at, "battleground_fire_smoke_square", 0f, 0f, 0f, 0.7f);
                    Add(fire, at, "psys_battleground_env_fire", 0.9f, 0.5f, 0.1f, 1.3f);
                    Add(fire, at, "psys_battleground_env_fire", -1f, -0.7f, 0.1f, 1.3f);
                    Add(fire, at, "psys_battleground_env_fire", -0.6f, 1f, 0.1f, 1f);
                    Shine(fire, at, 1.5f, 9f, 60f);
                    break;
                case "warlord":
                    Add(fire, at, "psys_battleground_env_fire", 0f, 0f, 0f, 0.6f);
                    Shine(fire, at, 0.8f, 4f, 25f);
                    break;
                default:
                    Add(fire, at, "psys_battleground_env_fire", 0f, 0f, 0f, 1.3f);
                    Add(fire, at, "map_icon_village_plunder_fx", 0f, 0f, 0.5f, 1f);
                    Shine(fire, at, 1f, 7f, 60f);
                    break;
            }

            return fire;
        }

        private static GameEntity Place(Fire fire, Vec3 at, Vec3 offset, float size)
        {
            var entity = GameEntity.CreateEmpty(_scene);
            var frame = MatrixFrame.Identity;
            frame.origin = at + offset;
            frame.Scale(new Vec3(size, size, size));
            entity.SetGlobalFrame(in frame);
            fire.Entities.Add(new KeyValuePair<GameEntity, Vec3>(entity, offset));
            return entity;
        }

        private static void Add(Fire fire, Vec3 at, string particle, float x, float y, float z, float size)
        {
            var local = MatrixFrame.Identity;
            ParticleSystem.CreateParticleSystemAttachedToEntity(particle, Place(fire, at, new Vec3(x, y, z), size), ref local);
        }

        private static void Shine(Fire fire, Vec3 at, float height, float radius, float intensity)
        {
            var light = TaleWorlds.Engine.Light.CreatePointLight(radius);
            light.LightColor = new Vec3(1f, 0.45f, 0.14f);
            light.Intensity = intensity;
            light.SetLightFlicker(0.3f, 0.15f);
            Place(fire, at, new Vec3(0f, 0f, height), 1f).AddLight(light);
        }

        private static void Remove(Fire fire)
        {
            foreach (var each in fire.Entities) each.Key?.Remove(0);
            fire.Entities.Clear();
        }
    }
}
