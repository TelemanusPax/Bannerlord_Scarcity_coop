using System;
using System.Collections.Generic;
using ScarcityAndSteel.Core.CampaignAi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Party;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.CampaignAi
{
    /// <summary>
    /// What the campaign AI rules need to know about the whole map, captured once per in-game hour on the authority
    /// (main thread) and read by every party's AI think during that hour:
    ///  * factions (index = "group") and which are at war with which;
    ///  * anchors: every active lord party outside an army plus every army leader (weighing the whole army), with
    ///    position, destination and healthy troops;
    ///  * towns, castles and villages with their owner faction, and each one's distance to the nearest settlement
    ///    of a faction at war with its owner (front line);
    ///  * war goals: which kingdoms claim each settlement (a bit per kingdom group; villages carry their town's
    ///    claims), from the war ledger, and on demand how deep an enemy settlement lies from a kingdom's own land.
    /// The receiver keeps two instances and swaps them after a rebuild, so readers always see a complete snapshot.
    /// Nothing here is saved.
    /// </summary>
    internal sealed class AiSnapshot
    {
        private readonly List<IFaction> _factions = new List<IFaction>(32);
        private readonly Dictionary<MobileParty, int> _anchorIndex = new Dictionary<MobileParty, int>(256);
        private readonly Dictionary<Settlement, int> _settlementIndex = new Dictionary<Settlement, int>(512);
        private readonly List<KeyValuePair<Kingdom, Settlement>> _claims = new List<KeyValuePair<Kingdom, Settlement>>(64);
        private MobileParty[] _anchorParties = new MobileParty[256];
        private readonly List<Settlement> _settlements = new List<Settlement>(512);
        private readonly Dictionary<int, float> _between = new Dictionary<int, float>();
        private float[] _frontDistance = new float[512];
        private bool[] _war = new bool[0];
        private bool[] _atWarWithKingdom = new bool[0];
        private ulong[] _claimMask = new ulong[512];
        private float[] _depth = new float[0];
        private int _depthStride;
        private int _kingdomCount;

        public readonly PointSet Anchors = new PointSet(256);
        public readonly PointSet Settlements = new PointSet(512);

        /// <summary>CampaignTime.Now.ToHours when built.</summary>
        public double Hour { get; private set; }

        /// <summary>Map distance an average lord party covers in a day.</summary>
        public float DayDistance { get; private set; }

        public bool Valid { get; private set; }

        public int GroupCount => _factions.Count;

        public bool[] War => _war;

        public int KingdomsAtWar { get; private set; }

        /// <summary>Settlements some kingdom claims (villages counted with their town).</summary>
        public int ClaimedSettlements { get; private set; }

        public int GroupOf(IFaction faction)
        {
            if (faction == null) return -1;
            for (var i = 0; i < _factions.Count; i++)
            {
                if (ReferenceEquals(_factions[i], faction)) return i;
            }

            return -1;
        }

        public bool AtWarWithKingdom(int group) => group >= 0 && group < _atWarWithKingdom.Length && _atWarWithKingdom[group];

        public int AnchorIndexOf(MobileParty party)
        {
            if (party != null && _anchorIndex.TryGetValue(party, out var i)) return i;
            return -1;
        }

        public MobileParty AnchorParty(int index) => index >= 0 && index < Anchors.Count ? _anchorParties[index] : null;

        public int SettlementIndexOf(Settlement settlement)
        {
            if (settlement != null && _settlementIndex.TryGetValue(settlement, out var i)) return i;
            return -1;
        }

        public Settlement SettlementAt(int index) => index >= 0 && index < _settlements.Count ? _settlements[index] : null;

        /// <summary>The shortest distance between a settlement of one group and one of the other, worked out on first use.</summary>
        public float DistanceBetween(int a, int b)
        {
            if (a < 0 || b < 0) return float.PositiveInfinity;
            var key = Math.Min(a, b) * 1000 + Math.Max(a, b);
            if (_between.TryGetValue(key, out var known)) return known;
            var least = float.PositiveInfinity;
            for (var i = 0; i < Settlements.Count; i++)
                if (Settlements.Group[i] == a) least = Math.Min(least, Proximity.NearestInGroupDistance(Settlements, b, Settlements.X[i], Settlements.Y[i]));
            _between[key] = least;
            return least;
        }

        public float FrontDistance(int settlementIndex) =>
            settlementIndex >= 0 && settlementIndex < Settlements.Count ? _frontDistance[settlementIndex] : float.PositiveInfinity;

        /// <summary>Kingdom groups claiming the settlement (bit g = group g), or 0.</summary>
        public ulong ClaimMask(int settlementIndex) =>
            settlementIndex >= 0 && settlementIndex < Settlements.Count ? _claimMask[settlementIndex] : 0UL;

        /// <summary>
        /// Distance from the settlement to the nearest settlement of <paramref name="group"/> (how deep it lies from
        /// that faction's land), computed on first use in this snapshot.
        /// </summary>
        public float DepthFrom(int group, int settlementIndex)
        {
            if (group < 0 || group >= _factions.Count || settlementIndex < 0 || settlementIndex >= Settlements.Count)
                return float.PositiveInfinity;
            if (group >= _kingdomCount)
                return Proximity.NearestInGroupDistance(Settlements, group, Settlements.X[settlementIndex], Settlements.Y[settlementIndex]);
            var k = group * _depthStride + settlementIndex;
            var d = _depth[k];
            if (float.IsNaN(d))
            {
                d = Proximity.NearestInGroupDistance(Settlements, group, Settlements.X[settlementIndex], Settlements.Y[settlementIndex]);
                _depth[k] = d;
            }

            return d;
        }

        /// <summary>Drops every reference to game objects (campaign ended).</summary>
        public void Clear()
        {
            Valid = false;
            _factions.Clear();
            _anchorIndex.Clear();
            _settlementIndex.Clear();
            _settlements.Clear();
            _between.Clear();
            _claims.Clear();
            _kingdomCount = 0;
            ClaimedSettlements = 0;
            Anchors.Clear();
            Settlements.Clear();
            System.Array.Clear(_anchorParties, 0, _anchorParties.Length);
        }

        /// <param name="campaign">The running campaign.</param>
        /// <param name="isAiDriven">Whether a party's own AI think runs (only such parties may be followed).</param>
        /// <param name="goals">Whether to collect war-goal claims (the war-goal rule is on).</param>
        public void Build(Campaign campaign, Func<MobileParty, bool> isAiDriven, bool goals)
        {
            Clear();
            Hour = CampaignTime.Now.ToHours;
            DayDistance = campaign.EstimatedAverageLordPartySpeed * CampaignTime.HoursInDay;

            CollectFactions();
            BuildWarMatrix();
            CollectAnchors(isAiDriven);
            CollectSettlements();
            CollectClaims(goals);

            Valid = DayDistance > 0f && Settlements.Count > 0;
        }

        private void CollectFactions()
        {
            // Kingdoms first so their indices are small and stable within a build.
            foreach (var kingdom in Kingdom.All)
            {
                if (kingdom != null && !kingdom.IsEliminated) AddFaction(kingdom);
            }

            _kingdomCount = _factions.Count;

            foreach (var party in MobileParty.AllLordParties)
            {
                if (party != null && party.IsActive) AddFaction(party.MapFaction);
            }

            foreach (var settlement in Settlement.All)
            {
                if (IsMapSettlement(settlement)) AddFaction(settlement.MapFaction);
            }
        }

        private void AddFaction(IFaction faction)
        {
            if (faction != null && GroupOf(faction) < 0) _factions.Add(faction);
        }

        private void BuildWarMatrix()
        {
            var n = _factions.Count;
            if (_war.Length < n * n) _war = new bool[n * n];
            if (_atWarWithKingdom.Length < n) _atWarWithKingdom = new bool[n];
            System.Array.Clear(_war, 0, _war.Length);
            System.Array.Clear(_atWarWithKingdom, 0, _atWarWithKingdom.Length);

            KingdomsAtWar = 0;
            for (var a = 0; a < n; a++)
            {
                var fa = _factions[a];
                for (var b = 0; b < n; b++)
                {
                    if (a == b) continue;
                    var fb = _factions[b];
                    if (!fa.IsAtWarWith(fb)) continue;
                    _war[a * n + b] = true;
                    if (fb.IsKingdomFaction && !fb.IsEliminated) _atWarWithKingdom[a] = true;
                }

                if (fa.IsKingdomFaction && _atWarWithKingdom[a]) KingdomsAtWar++;
            }
        }

        /// <summary>How many men a party counts for: its healthy men, in Middle-earth its strength (DECISIONS ME8).</summary>
        internal static int Soldiers(MobileParty party) => GameWorld.MiddleEarth
            ? AiRules.OrdinarySoldiers(party.Party.EstimatedStrength)
            : party.Party.NumberOfHealthyMembers;

        private void CollectAnchors(Func<MobileParty, bool> isAiDriven)
        {
            foreach (var party in MobileParty.AllLordParties)
            {
                if (party == null || !party.IsActive || party.IsDisbanding) continue;

                var army = party.Army;
                var isArmyLeader = army != null && army.LeaderParty == party;
                // Attached army members travel inside their leader's anchor (which carries the whole army's weight).
                if (army != null && !isArmyLeader && party.AttachedTo != null) continue;

                var group = GroupOf(party.MapFaction);
                if (group < 0) continue;

                var weight = Soldiers(party);
                if (isArmyLeader)
                {
                    var attached = party.AttachedParties;
                    for (var i = 0; i < attached.Count; i++)
                    {
                        var member = attached[i];
                        if (member != null && member != party) weight += Soldiers(member);
                    }
                }

                var pos = party.Position;
                var dest = Destination(party);
                var flags = 0;
                if (isArmyLeader) flags |= PointSet.FlagArmy;
                if (IsFollowable(party) && (isAiDriven == null || isAiDriven(party))) flags |= PointSet.FlagFollowable;

                var index = Anchors.Add(pos.X, pos.Y, dest.X, dest.Y, weight, group, flags);
                if (index >= _anchorParties.Length) System.Array.Resize(ref _anchorParties, _anchorParties.Length * 2);
                _anchorParties[index] = party;
                _anchorIndex[party] = index;
            }
        }

        private void CollectSettlements()
        {
            foreach (var settlement in Settlement.All)
            {
                if (!IsMapSettlement(settlement)) continue;
                var group = GroupOf(settlement.MapFaction);
                var pos = settlement.Position;
                var index = Settlements.Add(pos.X, pos.Y, 0, group, settlement.IsFortification ? 1 : 0);
                _settlementIndex[settlement] = index;
                _settlements.Add(settlement);
            }

            if (_frontDistance.Length < Settlements.Count) _frontDistance = new float[Settlements.Count * 2];
            var n = _factions.Count;
            for (var i = 0; i < Settlements.Count; i++)
            {
                _frontDistance[i] = Proximity.NearestRelatedDistance(Settlements, _war, n, i);
            }
        }

        /// <summary>
        /// Claim masks from the war ledger (claims of ongoing wars, and reunify claims on towns held by an enemy at
        /// war), villages inheriting their town's; and an empty depth cache for the kingdoms.
        /// </summary>
        private void CollectClaims(bool goals)
        {
            var count = Settlements.Count;
            if (_claimMask.Length < count) _claimMask = new ulong[count * 2];
            System.Array.Clear(_claimMask, 0, _claimMask.Length);

            _depthStride = count;
            var need = _kingdomCount * count;
            if (_depth.Length < need) _depth = new float[need];
            for (var i = 0; i < need; i++) _depth[i] = float.NaN;

            if (!goals) return;
            Diplomacy.WarState.CollectPursuedClaims(_claims);
            foreach (var pair in _claims)
            {
                var si = SettlementIndexOf(pair.Value);
                var g = GroupOf(pair.Key);
                if (si >= 0 && g >= 0) _claimMask[si] |= AiGoalRules.Bit(g);
            }

            _claims.Clear();
            foreach (var pair in _settlementIndex)
            {
                var settlement = pair.Key;
                if (!settlement.IsVillage) continue;
                var bound = SettlementIndexOf(settlement.Village?.Bound);
                if (bound >= 0) _claimMask[pair.Value] |= _claimMask[bound];
            }

            for (var i = 0; i < count; i++)
            {
                if (_claimMask[i] != 0) ClaimedSettlements++;
            }
        }

        private static bool IsMapSettlement(Settlement settlement) =>
            settlement != null && settlement.IsActive && (settlement.IsTown || settlement.IsCastle || settlement.IsVillage);

        /// <summary>Where the party is heading, so a party on its way somewhere counts as company there too.</summary>
        private static CampaignVec2 Destination(MobileParty party)
        {
            switch (party.DefaultBehavior)
            {
                case AiBehavior.GoToSettlement:
                case AiBehavior.PatrolAroundPoint:
                case AiBehavior.DefendSettlement:
                case AiBehavior.RaidSettlement:
                case AiBehavior.BesiegeSettlement:
                case AiBehavior.AssaultSettlement:
                    var settlement = party.TargetSettlement;
                    if (settlement != null) return settlement.Position;
                    break;
                case AiBehavior.EscortParty:
                    var target = party.TargetParty;
                    if (target != null && target.IsActive) return target.Position;
                    break;
            }

            return party.Position;
        }

        /// <summary>
        /// Whether another AI party may be sent to follow this one: an independent AI lord or the leader of an army
        /// that is not breaking up, not fighting, not at sea and not shut in a besieged settlement. The local player's
        /// party is never followed; Coop players' parties are excluded by the receiver's "AI think seen" check.
        /// </summary>
        internal static bool IsFollowable(MobileParty party)
        {
            if (party == null || !party.IsActive || party.IsDisbanding || party.IsMainParty) return false;
            var hero = party.LeaderHero;
            if (hero == null || hero.IsHumanPlayerCharacter) return false;
            if (party.MapEvent != null || party.IsCurrentlyAtSea) return false;
            var settlement = party.CurrentSettlement;
            if (settlement != null && settlement.SiegeEvent != null) return false;
            var army = party.Army;
            if (army != null && (army.LeaderParty != party || army.IsDispersing)) return false;
            return true;
        }
    }
}
