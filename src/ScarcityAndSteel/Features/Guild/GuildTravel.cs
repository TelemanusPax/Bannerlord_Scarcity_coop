using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using HarmonyLib;
using ScarcityAndSteel.Core.Guild;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;
using TaleWorlds.Library;
using TaleWorlds.Localization;

namespace ScarcityAndSteel.Features.Guild
{
    /// <summary>
    /// The Guild's own place goes round the mainland (DECISIONS MG7, <see cref="GuildRoute"/>). Every machine works out where
    /// it is from the campaign's date and the roads the map's own path finder gives, and moves the place itself: nothing is
    /// sent and nothing is saved. It is a place, not a party, so nobody can attack it, it belongs to no realm and it eats
    /// nothing. The two positions are written to their fields: the co-op mod takes a call of their setters for a change it
    /// has to send, and refuses it in a player's game.
    /// </summary>
    internal static class GuildTravel
    {
        private const float HomeX = 480f;
        private const float HomeY = 290f;

        // How far from a city's gate, and from its middle, the camp is.
        private const float FromGate = 3.5f;
        private const float FromCity = 7f;

        private static readonly AccessTools.FieldRef<Settlement, CampaignVec2> PositionOf = AccessTools.FieldRefAccess<Settlement, CampaignVec2>("_position");
        private static readonly AccessTools.FieldRef<Settlement, CampaignVec2> GateOf = AccessTools.FieldRefAccess<Settlement, CampaignVec2>("<GatePosition>k__BackingField");

        private sealed class Road
        {
            public readonly List<Vec2> Points = new List<Vec2>();
            public readonly List<float> Marks = new List<float>();

            public float Length => Marks.Count == 0 ? 0f : Marks[Marks.Count - 1];

            public void Add(Vec2 point)
            {
                if (Points.Count == 0)
                {
                    Points.Add(point);
                    Marks.Add(0f);
                    return;
                }

                var step = point.Distance(Points[Points.Count - 1]);
                if (step < 0.01f) return;
                Marks.Add(Length + step);
                Points.Add(point);
            }

            public Vec2 At(float along)
            {
                if (along <= 0f || Points.Count == 1) return Points[0];
                for (var i = 1; i < Points.Count; i++)
                {
                    if (along > Marks[i]) continue;
                    var share = (along - Marks[i - 1]) / (Marks[i] - Marks[i - 1]);
                    return Points[i - 1] + (Points[i] - Points[i - 1]) * share;
                }

                return Points[Points.Count - 1];
            }
        }

        private static Campaign _campaign;
        private static Settlement[] _towns;
        private static Road[] _roads;
        private static GuildRoute _route;
        private static double _rest, _speed;
        private static bool _failed;
        private static int _announced = -1;
        private static DateTime _nextChase;

        /// <summary>The campaign is loaded with its map; before that there are no roads to find, and frames pass during a co-op load.</summary>
        internal static bool Ready;

        /// <summary>Whether the Guild is on its round in this campaign.</summary>
        internal static bool Travels => _route != null && !_failed && Settings.On(K.Guild) && Settings.On(K.GuildTravels);

        internal static GuildRoute.Place Now { get; private set; }

        internal static int Stops => _towns?.Length ?? 0;

        internal static Settlement Stop(int index) => _towns[index % _towns.Length];

        /// <summary>For the development harness: days added to the date, to see another point of the round.</summary>
        internal static double DevShift;

        internal static double Today => CampaignTime.Now.ToDays + DevShift;

        internal static double Speed => _speed;

        internal static double RoundDays => _route?.RoundDays ?? 0;

        internal static double DaysUntil(int stop) => _route.DaysUntil(Today, stop);

        /// <summary>The spot this far along the road the Guild is on; for the caravan's animals and wagons.</summary>
        internal static Vec2 OnTheRoad(double along)
        {
            var road = _roads[Now.Stop];
            return road.At((float)Math.Max(0, Math.Min(road.Length, along)));
        }

        internal static void Reset()
        {
            Ready = false;
            _campaign = null;
            _towns = null;
            _roads = null;
            _route = null;
            _failed = false;
            _announced = -1;
        }

        /// <summary>Every frame of the campaign, on every machine.</summary>
        internal static void Tick()
        {
            var place = Settlement.Find(GuildPlace.OwnId);
            if (place == null || _failed) return;
            try
            {
                if (_campaign != Campaign.Current) Survey();
                if (_route == null) return;
                if (_rest != Settings.Double(K.GuildRestDays) || _speed != Settings.Double(K.GuildSpeed)) Plan();
                Vec2 at;
                if (Travels)
                {
                    Now = _route.At(Today);
                    at = Now.Resting ? _roads[Now.Stop].Points[0] : OnTheRoad(Now.Along);
                }
                else at = new Vec2(HomeX, HomeY);

                if (PositionOf(place).ToVec2().DistanceSquared(at) > 0.0004f)
                {
                    var there = new CampaignVec2(at, true);
                    PositionOf(place) = there;
                    GateOf(place) = there;
                }

                if (!NetworkRole.HasLocalPlayer) return;
                Follow(place);
                Announce();
            }
            catch (Exception ex)
            {
                _failed = true;
                Log.Error(GuildFeature.FeatureId, ex, "travelling; the Guild stays where it is until the campaign is loaded again");
            }
        }

        /// <summary>A player on the way to the Guild follows it when it moves on.</summary>
        private static void Follow(Settlement place)
        {
            var party = MobileParty.MainParty;
            if (party == null || party.TargetSettlement != place || party.CurrentSettlement != null || party.DefaultBehavior != AiBehavior.GoToSettlement) return;
            if (DateTime.UtcNow < _nextChase || party.TargetPosition.ToVec2().Distance(place.GatePosition.ToVec2()) < 0.4f) return;
            _nextChase = DateTime.UtcNow.AddSeconds(0.5);
            party.SetMoveGoToSettlement(place, party.DesiredAiNavigationType, false);
        }

        private static void Announce()
        {
            if (!Travels) return;
            var stop = Now.Resting ? Now.Stop : -1;
            if (stop == _announced) return;
            var first = _announced == -1 && _announcedNothing;
            _announced = stop;
            _announcedNothing = false;
            if (stop < 0 || first) return;
            InformationManager.DisplayMessage(new InformationMessage(new TextObject("{=sns_guild_arrived}The Merchant's Guild has set up its stalls outside {TOWN}.")
                .SetTextVariable("TOWN", Stop(stop).Name).ToString(), Colors.Yellow));
        }

        private static bool _announcedNothing = true;

        /// <summary>The roads, once per campaign.</summary>
        private static void Survey()
        {
            _campaign = Campaign.Current;
            _route = null;
            _announced = -1;
            _announcedNothing = true;
            var towns = GuildRoute.Towns.Select(Settlement.Find).ToArray();
            if (towns.Any(town => town == null))
            {
                Log.Warn("[" + GuildFeature.FeatureId + "] this map lacks some of the round's cities; the Guild stays where it is.");
                return;
            }

            _towns = towns;
            // The camp: a few steps down the road to the next city, clear of the gate and the walls.
            var camps = new Vec2[towns.Length];
            for (var i = 0; i < towns.Length; i++)
            {
                var road = Find(towns[i].GatePosition.ToVec2(), towns[(i + 1) % towns.Length].GatePosition.ToVec2());
                var gate = road.Points[0];
                var city = towns[i].Position.ToVec2();
                camps[i] = gate;
                for (var along = FromGate; along < Math.Min(road.Length, 25f); along += 0.25f)
                {
                    camps[i] = road.At(along);
                    if (camps[i].Distance(gate) >= FromGate && camps[i].Distance(city) >= FromCity) break;
                }
            }

            _roads = new Road[towns.Length];
            for (var i = 0; i < towns.Length; i++) _roads[i] = Find(camps[i], camps[(i + 1) % towns.Length]);
            Plan();
            Log.Info(string.Format(CultureInfo.InvariantCulture, "[{0}] the Guild's round: {1} cities, {2:0} of road, {3:0.0} days; now {4}.",
                GuildFeature.FeatureId, towns.Length, _roads.Sum(road => road.Length), RoundDays, Describe()));
        }

        private static void Plan()
        {
            _rest = Settings.Double(K.GuildRestDays);
            _speed = Settings.Double(K.GuildSpeed);
            _route = new GuildRoute(_roads.Select(road => (double)road.Length).ToArray(), _rest, _speed * CampaignTime.HoursInDay);
            Now = _route.At(Today);
        }

        private static Road Find(Vec2 from, Vec2 to)
        {
            var road = new Road();
            road.Add(from);
            var start = new CampaignVec2(from, true);
            var end = new CampaignVec2(to, true);
            var path = new NavigationPath();
            var closed = Campaign.Current.Models.PartyNavigationModel.GetInvalidTerrainTypesForNavigationType(MobileParty.NavigationType.Default);
            if (Campaign.Current.MapSceneWrapper.GetPathBetweenAIFaces(start.Face, end.Face, from, to, 0.3f, path, closed, 2f, 0, 0))
                for (var i = 0; i < path.Size; i++) road.Add(path[i]);
            else
                Log.Warn("[" + GuildFeature.FeatureId + "] no road from " + from + " to " + to + "; the Guild goes straight.");
            road.Add(to);
            return road;
        }

        /// <summary>For the log.</summary>
        internal static string Describe()
            => !Travels ? "standing at " + HomeX + ", " + HomeY
                : (Now.Resting ? "resting at " : "on the way from ") + Stop(Now.Stop).StringId + (Now.Resting ? "" : " to " + Stop(Now.Stop + 1).StringId) +
                  ", " + Now.DaysLeft.ToString("0.0", CultureInfo.InvariantCulture) + " days left";

        /// <summary>For players: where it is and where it goes next.</summary>
        internal static TextObject Whereabouts()
        {
            var text = Now.Resting
                ? new TextObject("{=sns_guild_rests}The Merchant's Guild has its stalls outside {TOWN} and leaves for {NEXT} in {DAYS}.")
                : new TextObject("{=sns_guild_moves}The Merchant's Guild is on the road from {TOWN} and reaches {NEXT} in {DAYS}.");
            return text.SetTextVariable("TOWN", Stop(Now.Stop).Name).SetTextVariable("NEXT", Stop(Now.Stop + 1).Name).SetTextVariable("DAYS", Days(Now.DaysLeft));
        }

        internal static TextObject Days(double days)
        {
            if (days < 0.75) return new TextObject("{=sns_guild_hours}a few hours");
            var whole = (int)Math.Round(days);
            return whole <= 1 ? new TextObject("{=sns_guild_day}a day") : new TextObject("{=sns_guild_days}{DAYS} days").SetTextVariable("DAYS", whole);
        }
    }
}
