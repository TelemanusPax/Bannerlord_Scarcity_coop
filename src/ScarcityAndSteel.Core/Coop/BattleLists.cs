using System.Collections.Generic;

namespace ScarcityAndSteel.Core.Coop
{
    /// <summary>
    /// Who of a party Bannerlord Coop puts on the list that the party takes into a co-op battle (DECISIONS CO46). When a
    /// player starts a battle, Coop 0.1.9's server makes that list for every party from the game's roster of the party for
    /// that battle, and a player's game fields its men from its own party's list alone: without the player's hero on it, the
    /// game ends the battle at once ("your party's troop reserve was not received"). Coop leaves out a man the battle counts
    /// as killed or routed, an entry without a troop, and a wounded man, unless he is a player's own hero and Coop's option
    /// to let wounded players fight is on. The same rule here lets the server's log say why a player's list came out empty.
    /// </summary>
    public static class BattleLists
    {
        public enum Entry
        {
            Takes,
            Killed,
            Routed,
            NoTroop,
            Wounded,
            WoundedOptionOff,
        }

        /// <summary>Whether one man of the battle roster would be on the list, or why not.</summary>
        public static Entry Decide(bool hasTroop, bool killed, bool routed, bool wounded, bool playersHero, bool woundedPlayersFight)
        {
            if (killed) return Entry.Killed;
            if (routed) return Entry.Routed;
            if (!hasTroop) return Entry.NoTroop;
            if (!wounded) return Entry.Takes;
            if (!playersHero) return Entry.Wounded;
            return woundedPlayersFight ? Entry.Takes : Entry.WoundedOptionOff;
        }

        public static string Describe(Entry entry)
        {
            switch (entry)
            {
                case Entry.Takes: return "takes the field";
                case Entry.Killed: return "killed";
                case Entry.Routed: return "routed";
                case Entry.NoTroop: return "without a troop";
                case Entry.Wounded: return "wounded, not a player's";
                default: return "wounded, Coop's option for wounded players off";
            }
        }
    }

    /// <summary>A whole battle roster: how many would be on the list, and why the others would not.</summary>
    public sealed class BattleListTally
    {
        private readonly int[] _counts = new int[6];

        public int Total { get; private set; }

        public int Taking => _counts[(int)BattleLists.Entry.Takes];

        public void Add(BattleLists.Entry entry)
        {
            _counts[(int)entry]++;
            Total++;
        }

        /// <summary>"1 of 4 would take the field (1 killed; 2 wounded, not a player's)", or that the roster is empty.</summary>
        public override string ToString()
        {
            if (Total == 0) return "the battle roster is empty";
            var others = new List<string>();
            for (var i = 1; i < _counts.Length; i++)
                if (_counts[i] > 0) others.Add(_counts[i] + " " + BattleLists.Describe((BattleLists.Entry)i));
            return Taking + " of " + Total + " would take the field" + (others.Count == 0 ? string.Empty : " (" + string.Join("; ", others) + ")");
        }
    }
}
