namespace ScarcityAndSteel.Core.Tactics
{
    /// <summary>What an archer of an AI-led line does.</summary>
    public enum ArcherStance
    {
        /// <summary>As the game has it: at their place in the line, facing where the line faces.</summary>
        InLine,

        /// <summary>On the spot, facing their own target.</summary>
        Turned,

        /// <summary>Out of the line, looking for a clear shot.</summary>
        Loose,
    }

    /// <summary>
    /// When an archer who stands idle in an AI-led line turns to their own target or leaves the line (DECISIONS AT41). The
    /// game turns a skirmishing line only when it starts or stops moving, and keeps it standing while one archer in ten
    /// shoots; the others, who can't shoot past the way the line faces, stand there whatever comes near them. Pure.
    /// </summary>
    public static class IdleArchers
    {
        /// <summary>Slower than this is standing (m/s).</summary>
        public const float StandingSpeed = 0.7f;

        /// <summary>An archer who has done nothing for this long turns to their target.</summary>
        public const float TurnSeconds = 1.5f;

        /// <summary>One whom turning didn't help for this long leaves the line.</summary>
        public const float LooseSeconds = 6f;

        /// <summary>One idle for this long takes the nearest enemy for their target if it is much closer than theirs.</summary>
        public const float SwitchSeconds = 4f;

        /// <summary>Enemies farther than this are the line's business.</summary>
        public const float ReachMetres = 90f;

        /// <summary>One who left the line goes back once no enemy is within this.</summary>
        public const float ReturnMetres = 110f;

        /// <summary>A turned archer whose place in the line is farther off than this walks with the line again.</summary>
        public const float TurnedLeash = 12f;

        /// <summary>One who left the line goes back when it has gone this far.</summary>
        public const float LooseLeash = 70f;

        /// <summary>Whether another enemy is so much closer that an idle archer should take that one instead.</summary>
        public static bool Closer(float nearest, float target) => nearest < 0.7f * target;

        /// <param name="now">What the archer does now.</param>
        /// <param name="idle">Seconds since they last shot, fought, or walked.</param>
        /// <param name="enemy">Metres to their target, or a negative number for none.</param>
        /// <param name="place">Metres to their place in the line.</param>
        public static ArcherStance Next(ArcherStance now, float idle, float enemy, float place)
        {
            var near = enemy >= 0f && enemy <= (now == ArcherStance.Loose ? ReturnMetres : ReachMetres);
            if (!near) return ArcherStance.InLine;
            switch (now)
            {
                case ArcherStance.Loose:
                    return place > LooseLeash ? ArcherStance.InLine : ArcherStance.Loose;
                case ArcherStance.Turned:
                    if (place > TurnedLeash) return ArcherStance.InLine;
                    return idle >= LooseSeconds ? ArcherStance.Loose : ArcherStance.Turned;
                default:
                    return idle >= TurnSeconds && place <= TurnedLeash ? ArcherStance.Turned : idle >= LooseSeconds ? ArcherStance.Loose : ArcherStance.InLine;
            }
        }
    }
}
