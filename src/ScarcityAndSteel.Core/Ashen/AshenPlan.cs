using System;

namespace ScarcityAndSteel.Core.Ashen
{
    /// <summary>What the campaign should do next in the story.</summary>
    public enum AshenStep
    {
        Nothing,
        Omen,
        Land,
        Wave,
        Break,
        Rise,
    }

    /// <summary>The numbers of the story, from the settings.</summary>
    public struct AshenRules
    {
        public int FirstOmenDays;
        public int OmenDays;
        public int Waves;
        public int WaveDays;

        /// <summary>Years until the next Host after one is broken; 0: never.</summary>
        public int ReturnYears;
    }

    /// <summary>What the map says about the Host today.</summary>
    public struct AshenSight
    {
        public int Towns;
        public int Men;
        public bool WarlordAlive;
    }

    /// <summary>The story's clock: a pure function of the state, the day and what the map says.</summary>
    public static class AshenPlan
    {
        public const int Omens = 3;
        public const int DaysPerYear = 84;

        /// <summary>A Host without a town and with fewer men than this part of those who landed is broken.</summary>
        public const double BrokenShare = 0.08;

        /// <summary>The first time the mod sees a campaign.</summary>
        public static void Begin(AshenState state, int today, AshenRules rules)
        {
            state.Phase = AshenPhase.Quiet;
            state.Since = today;
            state.Next = today + Math.Max(0, rules.FirstOmenDays);
        }

        public static AshenStep Next(AshenState state, int today, AshenRules rules, AshenSight sight)
        {
            switch (state.Phase)
            {
                case AshenPhase.Quiet:
                    return today >= state.Next ? AshenStep.Omen : AshenStep.Nothing;
                case AshenPhase.Omens:
                    if (today < state.Next) return AshenStep.Nothing;
                    return state.OmensTold < Omens ? AshenStep.Omen : AshenStep.Land;
                case AshenPhase.War:
                    if (!sight.WarlordAlive) return AshenStep.Break;
                    if (sight.Towns == 0 && sight.Men < state.Landed * BrokenShare) return AshenStep.Break;
                    return sight.Towns > 0 && state.WavesLanded < rules.Waves && today >= state.Next ? AshenStep.Wave : AshenStep.Nothing;
                case AshenPhase.Broken:
                    return rules.ReturnYears > 0 && today >= state.Since + rules.ReturnYears * DaysPerYear ? AshenStep.Rise : AshenStep.Nothing;
                default:
                    return AshenStep.Nothing;
            }
        }

        /// <summary>Moves the clock past an omen; returns which one it was (0, 1, 2).</summary>
        public static int OmenTold(AshenState state, int today, AshenRules rules)
        {
            if (state.Phase != AshenPhase.Omens)
            {
                state.Phase = AshenPhase.Omens;
                state.Since = today;
                state.OmensTold = 0;
                state.Coming++;
            }

            state.OmensTold++;
            state.Next = today + Math.Max(1, rules.OmenDays);
            return state.OmensTold - 1;
        }

        public static void Landed(AshenState state, int today, int men, AshenRules rules)
        {
            state.Phase = AshenPhase.War;
            state.Since = today;
            state.WavesLanded = 1;
            state.Landed = men;
            state.Men = men;
            state.VillagesBurnt = 0;
            state.BrokenBy = "";
            state.Next = today + Math.Max(1, rules.WaveDays);
        }

        public static void WaveLanded(AshenState state, int today, int men, AshenRules rules)
        {
            state.WavesLanded++;
            state.Landed += men;
            state.Next = today + Math.Max(1, rules.WaveDays);
        }

        /// <summary>The Host is no more: who is left scatters, the relics stay with who has them.</summary>
        public static void Broken(AshenState state, int today, string by)
        {
            state.Phase = AshenPhase.Broken;
            state.Since = today;
            state.Next = 0;
            state.BrokenBy = by ?? "";
            state.Men = 0;
            state.WarlordMen = 0;
            state.WarlordNear = "";
            state.Fiefs.Clear();
            state.Calls.Clear();
        }

        /// <summary>A new Host gathers: the signs begin again at once.</summary>
        public static void Rise(AshenState state, int today)
        {
            state.Phase = AshenPhase.Quiet;
            state.Since = today;
            state.Next = today;
            state.Lords.Clear();
            state.RealmId = state.RealmName = state.SeatId = state.SeatName = "";
        }

        /// <summary>
        /// How many soldiers land: a little more than one realm keeps in the field on average, so that one realm alone is
        /// outmatched and two together are not.
        /// </summary>
        public static int LandingMen(int fieldMenOfAllRealms, int realms, int percent)
        {
            var one = realms <= 0 ? 0 : fieldMenOfAllRealms / (double)realms;
            var men = Math.Max(1200, Math.Min(6000, one * 1.15));
            return (int)(men * Math.Max(10, percent) / 100.0);
        }

        /// <summary>A later wave brings this part of the first landing.</summary>
        public static int WaveMen(int landed, int waves) => (int)(landed / (double)Math.Max(1, waves) * 0.4);

        /// <summary>
        /// The part of the men each lord leads: the warlord two shares, captains one and a half, seconds one.
        /// </summary>
        public static double Share(int rank, int captains, int seconds)
        {
            var all = 2.0 + 1.5 * captains + seconds;
            return (rank == 0 ? 2.0 : rank < 100 ? 1.5 : 1.0) / all;
        }

        /// <summary>Lords of the AI beat a warlord this often before he stays down; a player needs to beat him once.</summary>
        public const int WarlordLives = 3;
    }
}
