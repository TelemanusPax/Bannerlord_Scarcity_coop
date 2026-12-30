using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Legends
{
    /// <summary>
    /// Fireworks: rockets that climb, burst in one of several shapes and fall as sparks, on a stage whose width and height
    /// are given in points (1080 high). Only arithmetic; the widget draws <see cref="Sparks"/>.
    /// </summary>
    public sealed class FireworkShow
    {
        /// <summary>The most sparks alive at once: a cap on what a frame can cost.</summary>
        public const int MostSparks = 1000;

        private const float Gravity = 95f;

        public struct Spark
        {
            public float X, Y, Vx, Vy;
            public float Age, Life, Size;
            public float R, G, B;

            /// <summary>Slows it down, per second.</summary>
            public float Drag;

            /// <summary>Glitters on its way down.</summary>
            public bool Crackles;

            /// <summary>1 at the start, 0 when it goes out.</summary>
            public float Light
            {
                get
                {
                    var left = 1f - Age / Life;
                    if (left <= 0f) return 0f;
                    var light = left * (2f - left);
                    return Crackles && ((int)(Age * 24f) & 1) == 0 ? light * 0.35f : light;
                }
            }
        }

        private struct Rocket
        {
            public float X, Y, Vx, Vy, Fuse, Trail;
            public int Shape, Colour, Second;
        }

        private static readonly float[][] Colours =
        {
            new[] { 1.00f, 0.78f, 0.32f }, new[] { 1.00f, 0.32f, 0.26f }, new[] { 0.38f, 0.72f, 1.00f }, new[] { 0.48f, 1.00f, 0.52f },
            new[] { 0.86f, 0.48f, 1.00f }, new[] { 1.00f, 0.95f, 0.86f }, new[] { 1.00f, 0.55f, 0.78f },
        };

        private readonly Random _random;
        private readonly List<Rocket> _rockets = new List<Rocket>();
        private float _next;

        public FireworkShow(int seed, float width, float height)
        {
            _random = new Random(seed);
            Width = width;
            Height = height;
        }

        public float Width { get; set; }

        public float Height { get; set; }

        public List<Spark> Sparks { get; } = new List<Spark>();

        /// <summary>Bursts since the last time it was read: for the sound.</summary>
        public int Bursts { get; private set; }

        public int TakeBursts()
        {
            var bursts = Bursts;
            Bursts = 0;
            return bursts;
        }

        /// <summary>True once nothing is left in the air.</summary>
        public bool IsOver => _rockets.Count == 0 && Sparks.Count == 0;

        /// <param name="dt">Seconds since the last step.</param>
        /// <param name="rocketsPerSecond">How busy the sky is; 0 lets it burn out.</param>
        public void Step(float dt, float rocketsPerSecond)
        {
            if (dt <= 0f || float.IsNaN(dt)) return;
            dt = Math.Min(dt, 0.1f);
            if (rocketsPerSecond > 0f)
            {
                _next -= dt;
                if (_next <= 0f)
                {
                    Launch();
                    _next = (0.5f + (float)_random.NextDouble()) / rocketsPerSecond;
                }
            }

            for (var i = _rockets.Count - 1; i >= 0; i--)
            {
                var rocket = _rockets[i];
                rocket.X += rocket.Vx * dt;
                rocket.Y += rocket.Vy * dt;
                rocket.Vy += Gravity * dt;
                rocket.Fuse -= dt;
                rocket.Trail -= dt;
                if (rocket.Trail <= 0f)
                {
                    rocket.Trail = 0.025f;
                    Add(new Spark { X = rocket.X, Y = rocket.Y, Vx = Between(-8, 8), Vy = Between(10, 40), Life = 0.5f, Size = 7f, R = 1f, G = 0.75f, B = 0.42f, Drag = 1f });
                }

                if (rocket.Fuse <= 0f)
                {
                    Burst(rocket);
                    _rockets.RemoveAt(i);
                }
                else _rockets[i] = rocket;
            }

            for (var i = Sparks.Count - 1; i >= 0; i--)
            {
                var spark = Sparks[i];
                spark.Age += dt;
                if (spark.Age >= spark.Life)
                {
                    Sparks[i] = Sparks[Sparks.Count - 1];
                    Sparks.RemoveAt(Sparks.Count - 1);
                    continue;
                }

                var keep = (float)Math.Exp(-spark.Drag * dt);
                spark.Vx *= keep;
                spark.Vy = spark.Vy * keep + Gravity * dt;
                spark.X += spark.Vx * dt;
                spark.Y += spark.Vy * dt;
                Sparks[i] = spark;
            }
        }

        private void Launch()
        {
            var fuse = Between(1.0f, 1.5f);
            var target = Between(0.12f, 0.42f) * Height;
            // The speed that carries it from the ground to that height within its fuse.
            var speed = (Height + 10 - target + 0.5f * Gravity * fuse * fuse) / fuse;
            _rockets.Add(new Rocket
            {
                X = Between(0.08f, 0.92f) * Width, Y = Height + 10, Vx = Between(-70, 70), Vy = -speed, Fuse = fuse,
                Shape = _random.Next(5), Colour = _random.Next(Colours.Length), Second = _random.Next(Colours.Length),
            });
        }

        private void Burst(Rocket rocket)
        {
            Bursts++;
            Add(new Spark { X = rocket.X, Y = rocket.Y, Life = 0.35f, Size = 260f, R = 1f, G = 0.95f, B = 0.85f }); // the flash
            var count = rocket.Shape == 3 ? 85 : 110;
            var power = Between(340, 520);
            for (var i = 0; i < count; i++)
            {
                var angle = (float)(i * 2 * Math.PI / count) + Between(-0.04f, 0.04f);
                var speed = power;
                var colour = Colours[rocket.Colour];
                var spark = new Spark { X = rocket.X, Y = rocket.Y, Life = Between(1.3f, 1.9f), Size = Between(10, 15), Drag = 1.7f };
                switch (rocket.Shape)
                {
                    case 0: // a ball
                        speed *= (float)Math.Sqrt(_random.NextDouble());
                        break;
                    case 1: // a ring around a ball of another colour
                        if (i % 3 == 0) speed *= 0.45f * (float)_random.NextDouble();
                        if (i % 3 == 0) colour = Colours[rocket.Second];
                        break;
                    case 2: // a golden willow
                        speed *= 0.35f + 0.65f * (float)_random.NextDouble();
                        colour = Colours[0];
                        spark.Life = Between(2.0f, 2.9f);
                        spark.Drag = 1.2f;
                        spark.Size = Between(7, 11);
                        break;
                    case 3: // a star with five points
                        speed *= 0.55f + 0.45f * (float)Math.Abs(Math.Cos(2.5 * angle));
                        break;
                    default: // a crackling ball of two colours
                        speed *= (float)Math.Sqrt(_random.NextDouble());
                        if ((i & 1) == 0) colour = Colours[rocket.Second];
                        spark.Crackles = true;
                        break;
                }

                spark.Vx = (float)Math.Cos(angle) * speed;
                spark.Vy = (float)Math.Sin(angle) * speed;
                spark.R = colour[0];
                spark.G = colour[1];
                spark.B = colour[2];
                Add(spark);
            }
        }

        private void Add(Spark spark)
        {
            if (Sparks.Count < MostSparks) Sparks.Add(spark);
        }

        private float Between(float from, float to) => from + (to - from) * (float)_random.NextDouble();
    }
}
