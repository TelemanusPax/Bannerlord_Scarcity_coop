namespace ScarcityAndSteel.Core.Recruitment
{
    /// <summary>
    /// The first days of a new campaign in a world that is still being filled after it began (DECISIONS ME6). The game
    /// makes every lord's starting army while it creates a campaign. Tales from the Age of Men does so only for the realms
    /// that carry the game's own ids; the lords of its added realms raise their first armies, and its castles gather their
    /// first recruits, on the campaign's first day. That is part of the starting position, so the shortage begins after it.
    /// </summary>
    public static class CampaignOpening
    {
        /// <summary>Every clan and every settlement has had its daily update at least once by then.</summary>
        public const double Days = 2;

        /// <param name="filledLate">The world's mod fills it after the start (Middle-earth).</param>
        /// <param name="daysSinceStart">Campaign days since the campaign's start date.</param>
        public static bool Covers(bool filledLate, double daysSinceStart) => filledLate && daysSinceStart >= 0 && daysSinceStart < Days;
    }
}
