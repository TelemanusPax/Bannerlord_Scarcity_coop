using System;
using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Diplomacy
{
    public enum ClaimKind
    {
        /// <summary>Made by a side that started the war (the declarer; both sides for a war whose start was not seen).</summary>
        War = 0,

        /// <summary>The defender's claim in return.</summary>
        Counter = 1,
    }

    /// <summary>Where a claimed settlement stands, seen from the claim.</summary>
    public enum ClaimState
    {
        /// <summary>The side that held it when it was claimed still holds it.</summary>
        Held = 0,

        /// <summary>The claimant holds it.</summary>
        Taken = 1,

        /// <summary>A third realm holds it now.</summary>
        Elsewhere = 2,
    }

    /// <summary>One town claimed in one war. Ids are the game's StringIds.</summary>
    public sealed class WarClaim
    {
        public WarClaim(string claimant, string settlement, ClaimKind kind, string holder, string finalOwner = null)
        {
            Claimant = claimant;
            Settlement = settlement;
            Kind = kind;
            Holder = holder;
            FinalOwner = finalOwner;
        }

        /// <summary>The kingdom that claims it.</summary>
        public string Claimant { get; }

        public string Settlement { get; }

        public ClaimKind Kind { get; }

        /// <summary>The kingdom that held it when it was claimed (the other side of the war).</summary>
        public string Holder { get; }

        /// <summary>The faction that held it when the war ended; null while the war goes on.</summary>
        public string FinalOwner { get; set; }

        public ClaimState StateFor(string currentOwner) => StateOf(Claimant, Holder, currentOwner);

        public static ClaimState StateOf(string claimant, string holder, string owner)
        {
            if (owner == null) return ClaimState.Held;
            if (string.Equals(owner, claimant, StringComparison.Ordinal)) return ClaimState.Taken;
            if (string.Equals(owner, holder, StringComparison.Ordinal)) return ClaimState.Held;
            return ClaimState.Elsewhere;
        }
    }

    /// <summary>One war between two kingdoms, with its claims. Kept on the authority and saved.</summary>
    public sealed class WarRecord
    {
        public WarRecord(string declarer, string defender, double startHour, string origin)
        {
            Declarer = declarer;
            Defender = defender;
            StartHour = startHour;
            Origin = string.IsNullOrEmpty(origin) ? UnknownOrigin : origin;
        }

        /// <summary>Origin of a war that was already going on when the ledger first saw it.</summary>
        public const string UnknownOrigin = "unknown";

        /// <summary>The kingdom that declared the war (either side, when the origin is unknown).</summary>
        public string Declarer { get; }

        public string Defender { get; }

        /// <summary>CampaignTime hours when the war started (or when the ledger first saw it).</summary>
        public double StartHour { get; }

        /// <summary>CampaignTime hours when it ended; negative while it goes on.</summary>
        public double EndHour { get; set; } = -1;

        /// <summary>How it started: the game's declare-war detail, or <see cref="UnknownOrigin"/>.</summary>
        public string Origin { get; }

        /// <summary>Whether claims were chosen (so a war started with claims switched off gets them once they are on).</summary>
        public bool ClaimsChosen { get; set; }

        /// <summary>The declarer's exhaustion: last seen while the war goes on, final once it ended.</summary>
        public float ExhaustionDeclarer { get; set; }

        public float ExhaustionDefender { get; set; }

        /// <summary>
        /// The war can't end in peace: Tales from the Age of Men's War of the Ring. Only the authority knows its rules, so
        /// the ledger carries the answer to the players' games. Never set in the game's own world.
        /// </summary>
        public bool Endless { get; set; }

        public List<WarClaim> Claims { get; } = new List<WarClaim>();

        public bool IsActive => EndHour < 0;

        public bool KnownDeclarer => !string.Equals(Origin, UnknownOrigin, StringComparison.Ordinal);

        public bool Involves(string kingdom) =>
            string.Equals(kingdom, Declarer, StringComparison.Ordinal) || string.Equals(kingdom, Defender, StringComparison.Ordinal);

        public bool IsBetween(string a, string b) =>
            (string.Equals(a, Declarer, StringComparison.Ordinal) && string.Equals(b, Defender, StringComparison.Ordinal)) ||
            (string.Equals(a, Defender, StringComparison.Ordinal) && string.Equals(b, Declarer, StringComparison.Ordinal));

        public string OtherSide(string kingdom)
        {
            if (string.Equals(kingdom, Declarer, StringComparison.Ordinal)) return Defender;
            if (string.Equals(kingdom, Defender, StringComparison.Ordinal)) return Declarer;
            return null;
        }

        public float ExhaustionOf(string kingdom)
        {
            if (string.Equals(kingdom, Declarer, StringComparison.Ordinal)) return ExhaustionDeclarer;
            if (string.Equals(kingdom, Defender, StringComparison.Ordinal)) return ExhaustionDefender;
            return 0f;
        }

        public void SetExhaustion(string kingdom, float value)
        {
            if (string.Equals(kingdom, Declarer, StringComparison.Ordinal)) ExhaustionDeclarer = value;
            else if (string.Equals(kingdom, Defender, StringComparison.Ordinal)) ExhaustionDefender = value;
        }

        public bool HasClaim(string claimant, string settlement)
        {
            foreach (var c in Claims)
            {
                if (string.Equals(c.Claimant, claimant, StringComparison.Ordinal) &&
                    string.Equals(c.Settlement, settlement, StringComparison.Ordinal)) return true;
            }

            return false;
        }
    }

    /// <summary>
    /// Every war the mod tracks: the ongoing ones, and the most recent ended war of each pair of kingdoms (for
    /// end-of-war reports and the exhaustion a war leaves behind). The authority's copy is the real one; a co-op
    /// player's game sees the copy from the save it joined with, replaced by each "war.state" answer.
    /// </summary>
    public sealed class WarLedger
    {
        public List<WarRecord> Wars { get; } = new List<WarRecord>();

        public int ActiveCount
        {
            get
            {
                var n = 0;
                foreach (var w in Wars) if (w.IsActive) n++;
                return n;
            }
        }

        /// <summary>The ongoing war between two kingdoms, or null.</summary>
        public WarRecord Active(string a, string b)
        {
            foreach (var w in Wars)
            {
                if (w.IsActive && w.IsBetween(a, b)) return w;
            }

            return null;
        }

        /// <summary>The most recent ended war between two kingdoms, or null.</summary>
        public WarRecord LastEnded(string a, string b)
        {
            WarRecord best = null;
            foreach (var w in Wars)
            {
                if (!w.IsActive && w.IsBetween(a, b) && (best == null || w.EndHour > best.EndHour)) best = w;
            }

            return best;
        }

        /// <summary>Adds an ongoing war (or returns the one already recorded between the two kingdoms).</summary>
        public WarRecord Start(string declarer, string defender, double hour, string origin)
        {
            var existing = Active(declarer, defender);
            if (existing != null) return existing;
            var record = new WarRecord(declarer, defender, hour, origin);
            Wars.Add(record);
            return record;
        }

        /// <summary>Ends a war and forgets older ended wars of the same pair.</summary>
        public void End(WarRecord record, double hour)
        {
            if (record == null || !record.IsActive) return;
            record.EndHour = Math.Max(hour, record.StartHour);
            record.Endless = false;
            Wars.RemoveAll(w => !ReferenceEquals(w, record) && !w.IsActive && w.IsBetween(record.Declarer, record.Defender));
        }

        /// <summary>Claims of ongoing wars on one settlement.</summary>
        public List<WarClaim> ActiveClaimsOn(string settlement)
        {
            var list = new List<WarClaim>();
            foreach (var w in Wars)
            {
                if (!w.IsActive) continue;
                foreach (var c in w.Claims)
                {
                    if (string.Equals(c.Settlement, settlement, StringComparison.Ordinal)) list.Add(c);
                }
            }

            return list;
        }

        /// <summary>The ongoing war a claim belongs to.</summary>
        public WarRecord WarOf(WarClaim claim)
        {
            foreach (var w in Wars)
            {
                if (w.Claims.Contains(claim)) return w;
            }

            return null;
        }

        /// <summary>Stable summary for logs and the console.</summary>
        public string Fingerprint()
        {
            unchecked
            {
                var h = 17;
                foreach (var w in Wars)
                {
                    h = h * 31 + Hash(w.Declarer);
                    h = h * 31 + Hash(w.Defender);
                    h = h * 31 + (w.IsActive ? 1 : 2);
                    foreach (var c in w.Claims) h = h * 31 + Hash(c.Settlement);
                }

                return ((uint)h).ToString("x8");
            }
        }

        private static int Hash(string s)
        {
            unchecked
            {
                var h = 23;
                if (s != null)
                {
                    foreach (var ch in s) h = h * 31 + ch;
                }

                return h;
            }
        }
    }
}
