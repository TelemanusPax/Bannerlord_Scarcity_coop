using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.CampaignAi;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.CampaignAi
{
    /// <summary>
    /// Strength, speed and heading of every lord group of an <see cref="AiSnapshot"/>, and who could be at a place within some
    /// hours. Built with the snapshot, on the main thread; nothing is saved.
    /// </summary>
    internal sealed class AiThreats
    {
        /// <summary>A group this close to a place (map units) is there.</summary>
        internal const float AtPlace = 4f;

        /// <summary>Friends who need no longer than this to a place count as being near it.</summary>
        internal const double FriendHours = 1.5;

        private AiSnapshot _snap;
        private float[] _strength = new float[256];
        private float[] _speed = new float[256];
        private float[] _bearingX = new float[256];
        private float[] _bearingY = new float[256];
        private bool[] _comes = new bool[256];
        private bool[] _fights = new bool[256];
        private Settlement[] _inside = new Settlement[256];
        private Settlement[] _besieges = new Settlement[256];

        /// <summary>Who is, or soon could be, at a place.</summary>
        internal struct Look
        {
            /// <summary>Strength of the enemies who count.</summary>
            public double Enemy;

            /// <summary>Strength of the friends near, without the one who asks.</summary>
            public double Friends;

            /// <summary>The strongest enemy group outside walls, or -1.</summary>
            public int Worst;

            /// <summary>An enemy group comes at the place.</summary>
            public bool Approaching;
        }

        internal float Strength(int i) => _strength[i];

        internal float Speed(int i) => _speed[i];

        internal static float StrengthOf(MobileParty party)
            => party.Army != null && party.Army.LeaderParty == party ? party.Army.EstimatedStrength : party.Party.EstimatedStrength;

        internal void Build(AiSnapshot snap)
        {
            _snap = snap;
            var n = snap.Anchors.Count;
            if (_strength.Length < n)
            {
                var size = Math.Max(n, _strength.Length * 2);
                _strength = new float[size];
                _speed = new float[size];
                _bearingX = new float[size];
                _bearingY = new float[size];
                _comes = new bool[size];
                _fights = new bool[size];
                _inside = new Settlement[size];
                _besieges = new Settlement[size];
            }

            for (var i = 0; i < n; i++)
            {
                var party = snap.AnchorParty(i);
                var bearing = party.Bearing;
                _strength[i] = StrengthOf(party);
                _speed[i] = party.LastCalculatedBaseSpeed;
                _bearingX[i] = bearing.x;
                _bearingY[i] = bearing.y;
                _fights[i] = party.MapEvent != null;
                _inside[i] = party.CurrentSettlement;
                _besieges[i] = party.BesiegedSettlement;
                _comes[i] = party.IsMoving && !_fights[i] && _inside[i] == null && _besieges[i] == null;
            }
        }

        internal void Clear()
        {
            _snap = null;
            Array.Clear(_inside, 0, _inside.Length);
            Array.Clear(_besieges, 0, _besieges.Length);
        }

        /// <summary>
        /// Enemies of <paramref name="group"/> who could be at (x, y) within the warning time and friends near it.
        /// <paramref name="place"/>, if any, is the settlement there: enemies inside it don't count (they are the target, not
        /// a danger to whoever goes there).
        /// </summary>
        internal Look At(int group, int self, float x, float y, double warningHours, Settlement place)
        {
            var look = new Look { Worst = -1 };
            var points = _snap.Anchors;
            var n = _snap.GroupCount;
            float worst = 0;
            for (var i = 0; i < points.Count; i++)
            {
                if (i == self) continue;
                var g = points.Group[i];
                var dx = x - points.X[i];
                var dy = y - points.Y[i];
                if (g == group)
                {
                    if (_fights[i]) continue;
                    if (CautionRules.HoursToReach(Math.Sqrt(dx * dx + dy * dy), _speed[i]) <= FriendHours) look.Friends += _strength[i];
                    continue;
                }

                if (!AiRules.IsAtWar(_snap.War, n, group, g) || place != null && _inside[i] == place) continue;
                var hours = CautionRules.HoursToReach(Math.Sqrt(dx * dx + dy * dy), _speed[i]);
                if (hours > warningHours) continue;
                var approaching = _comes[i] && (Proximity.DistanceSq(points.DestX[i], points.DestY[i], x, y) <= AtPlace * AtPlace ||
                                                CautionRules.ComesAt(_bearingX[i], _bearingY[i], dx, dy));
                if (!CautionRules.IsNear(hours, approaching, warningHours)) continue;
                look.Enemy += _strength[i];
                if (_inside[i] != null) continue;
                look.Approaching |= approaching;
                if (_strength[i] <= worst) continue;
                worst = _strength[i];
                look.Worst = i;
            }

            return look;
        }

        /// <summary>
        /// Friends who stand at the rally point or are already on their way from it to the place, without those near the place
        /// (whom <see cref="At"/> counts) and the one who asks. Their indices go into <paramref name="who"/>.
        /// </summary>
        internal double Gathered(int group, int self, Settlement rally, Settlement place, List<int> who)
        {
            var points = _snap.Anchors;
            var at = rally.Position;
            var to = place.Position;
            double sum = 0;
            for (var i = 0; i < points.Count; i++)
            {
                if (i == self || points.Group[i] != group || _fights[i] || _besieges[i] != null) continue;
                var fromPlace = CautionRules.HoursToReach(Math.Sqrt(Proximity.DistanceSq(points.X[i], points.Y[i], to.X, to.Y)), _speed[i]);
                if (fromPlace <= FriendHours) continue;
                var there = _inside[i] == rally || Proximity.DistanceSq(points.X[i], points.Y[i], at.X, at.Y) <= AtPlace * AtPlace;
                var onHisWay = fromPlace <= 8 && _inside[i] == null && _snap.AnchorParty(i).DefaultBehavior == AiBehavior.DefendSettlement &&
                               _snap.AnchorParty(i).TargetSettlement == place;
                if (!there && !onHisWay) continue;
                sum += _strength[i];
                if (there) who.Add(i);
            }

            return sum;
        }

        /// <summary>Strength of enemies who could be at the place within so many hours, coming or not.</summary>
        internal double EnemiesWithin(int group, float x, float y, double hours)
        {
            var points = _snap.Anchors;
            var n = _snap.GroupCount;
            double sum = 0;
            for (var i = 0; i < points.Count; i++)
            {
                if (!AiRules.IsAtWar(_snap.War, n, group, points.Group[i])) continue;
                if (CautionRules.HoursToReach(Math.Sqrt(Proximity.DistanceSq(points.X[i], points.Y[i], x, y)), _speed[i]) <= hours) sum += _strength[i];
            }

            return sum;
        }

        /// <summary>Strength of those near (within an hour) who don't fight, of one side or of its enemies.</summary>
        internal double Free(int group, float x, float y, bool enemies)
        {
            var points = _snap.Anchors;
            var n = _snap.GroupCount;
            double sum = 0;
            for (var i = 0; i < points.Count; i++)
            {
                if (_fights[i] || _inside[i] != null || (enemies ? !AiRules.IsAtWar(_snap.War, n, group, points.Group[i]) : points.Group[i] != group)) continue;
                if (CautionRules.HoursToReach(Math.Sqrt(Proximity.DistanceSq(points.X[i], points.Y[i], x, y)), _speed[i]) <= 1) sum += _strength[i];
            }

            return sum;
        }
    }
}
