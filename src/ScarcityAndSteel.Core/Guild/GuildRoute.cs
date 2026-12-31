using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Guild
{
    /// <summary>
    /// The Merchant's Guild's round of the mainland (DECISIONS MG7): from town to town and back to the first, with a rest at
    /// each. Where it is follows from the campaign's date alone, so every machine in co-op has it at the same spot without a
    /// message, and a save needs nothing. Pure.
    /// </summary>
    public sealed class GuildRoute
    {
        /// <summary>The towns in the order of the round, by the game's ids.</summary>
        public static readonly IReadOnlyList<string> Towns = new[]
        {
            "town_A2",  // Husn Fulq
            "town_ES1", // Danustica
            "town_ES2", // Vostrum
            "town_ES3", // Poros
            "town_EW2", // Zeonica
            "town_EW3", // Jalmarys
            "town_EW4", // Ortysia
            "town_V7",  // Charas
            "town_V1",  // Sargot
            "town_B1",  // Marunath
            "town_B4",  // Seonon
            "town_EN1", // Epicrotea
            "town_EN2", // Diathma
            "town_EN3", // Saneopa
            "town_ES6", // Phycaon
            "town_ES5", // Onira
        };

        /// <summary>Where the Guild is on its round.</summary>
        public readonly struct Place
        {
            public Place(int stop, bool resting, double along, double daysLeft)
            {
                Stop = stop;
                Resting = resting;
                Along = along;
                DaysLeft = daysLeft;
            }

            /// <summary>The town it rests at, or the one it left last.</summary>
            public int Stop { get; }

            public bool Resting { get; }

            /// <summary>On the way: how far along the road from <see cref="Stop"/> to the next town.</summary>
            public double Along { get; }

            /// <summary>Days until it leaves (resting) or arrives (on the way).</summary>
            public double DaysLeft { get; }
        }

        private readonly double[] _roads;
        private readonly double _rest;
        private readonly double _perDay;

        /// <param name="roads">The length of the road from each stop to the next, the last one back to the first.</param>
        /// <param name="restDays">How long it stays at each stop.</param>
        /// <param name="perDay">How far it travels in a day.</param>
        public GuildRoute(IReadOnlyList<double> roads, double restDays, double perDay)
        {
            if (roads == null || roads.Count == 0) throw new ArgumentException("no roads", nameof(roads));
            _roads = new double[roads.Count];
            for (var i = 0; i < roads.Count; i++) _roads[i] = double.IsNaN(roads[i]) || double.IsInfinity(roads[i]) ? 0 : Math.Max(0, roads[i]);
            _rest = double.IsNaN(restDays) ? 3 : Math.Max(0.1, restDays);
            _perDay = double.IsNaN(perDay) ? 100 : Math.Max(1, perDay);
            foreach (var road in _roads) RoundDays += _rest + road / _perDay;
        }

        /// <summary>How long the whole round takes.</summary>
        public double RoundDays { get; }

        /// <param name="days">Days since the campaign's calendar began; the round started then at the first town.</param>
        public Place At(double days)
        {
            if (double.IsNaN(days) || double.IsInfinity(days)) days = 0;
            var left = days % RoundDays;
            if (left < 0) left += RoundDays;
            for (var stop = 0; stop < _roads.Length; stop++)
            {
                if (left < _rest) return new Place(stop, true, 0, _rest - left);
                left -= _rest;
                var travel = _roads[stop] / _perDay;
                if (left < travel) return new Place(stop, false, left * _perDay, travel - left);
                left -= travel;
            }

            return new Place(0, true, 0, _rest);
        }

        /// <summary>Days until the Guild is next at a stop (0 while it rests there).</summary>
        public double DaysUntil(double days, int stop)
        {
            var place = At(days);
            if (place.Stop == stop && place.Resting) return 0;
            var wait = place.DaysLeft + (place.Resting ? _roads[place.Stop] / _perDay : 0);
            var at = (place.Stop + 1) % _roads.Length;
            for (var i = 0; i < _roads.Length && at != stop; i++)
            {
                wait += _rest + _roads[at] / _perDay;
                at = (at + 1) % _roads.Length;
            }

            return wait;
        }
    }
}
