using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.MountAndBlade;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// What became of the ladders in a test siege (DECISIONS SG12): how often one reached the wall, how often the defenders
    /// began to push one and threw it down, and how long it had stood until then. It only looks.
    /// </summary>
    internal sealed class AutotestLadders : MissionLogic
    {
        private sealed class Watch
        {
            public SiegeLadder Ladder;
            public SiegeLadder.LadderState Last;
            public float StoodSince;
        }

        private List<Watch> _ladders;
        private int _reached, _begun, _thrown;
        private readonly List<double> _stood = new List<double>();
        private readonly HashSet<Watch> _untried = new HashSet<Watch>();
        private int _soon;

        public override void OnMissionTick(float dt)
        {
            if (_ladders == null)
                _ladders = Mission.ActiveMissionObjects.OfType<SiegeLadder>().Select(l => new Watch { Ladder = l, Last = l.State }).ToList();
            foreach (var watch in _ladders)
            {
                var state = watch.Ladder.State;
                if (state == watch.Last) continue;
                if (Up(state) && !Up(watch.Last) && !Pushed(watch.Last))
                {
                    _reached++;
                    watch.StoodSince = Mission.CurrentTime;
                    _untried.Add(watch);
                }

                if (Pushed(state) && Up(watch.Last))
                {
                    _begun++;
                    if (_untried.Remove(watch))
                    {
                        var stood = Mission.CurrentTime - watch.StoodSince;
                        _stood.Add(stood);
                        if (stood < 3) _soon++;
                    }
                }

                if (!Up(state) && !Pushed(state) && Pushed(watch.Last)) _thrown++;
                watch.Last = state;
            }
        }

        protected override void OnEndMission()
        {
            if (_ladders == null || _ladders.Count == 0) return;
            _stood.Sort();
            Log.Info(string.Format(CultureInfo.InvariantCulture,
                "[autotest] ladders: {0} in the scene; reached the wall {1} time(s), a push began {2} time(s), thrown down {3} time(s); stood before the first push {4:0.0} s in the middle, {5:0.0} s at least, under 3 s {6} time(s).",
                _ladders.Count, _reached, _begun, _thrown, _stood.Count > 0 ? _stood[_stood.Count / 2] : 0, _stood.Count > 0 ? _stood[0] : 0, _soon));
        }

        private static bool Up(SiegeLadder.LadderState state) => state == SiegeLadder.LadderState.OnWall || state == SiegeLadder.LadderState.FallToWall;

        private static bool Pushed(SiegeLadder.LadderState state)
            => state == SiegeLadder.LadderState.BeingPushedBack || state == SiegeLadder.LadderState.BeingPushedBackStartFromWall || state == SiegeLadder.LadderState.BeingPushedBackStopped;
    }
}
