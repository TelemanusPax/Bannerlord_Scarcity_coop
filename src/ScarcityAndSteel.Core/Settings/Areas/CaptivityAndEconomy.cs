namespace ScarcityAndSteel.Core.Settings
{
    // Owner: recruitment & economy work package. Spec sections 2 (ransom, escape) and 8 (party size, economy).
    public static partial class K
    {
        public const string CaptivityRansom = "captivity.ransom.enabled";
        public const string CaptivityRansomMult = "captivity.ransom.mult";
        public const string CaptivityEscape = "captivity.escape.enabled";
        public const string CaptivityEscapePartyMult = "captivity.escape.party_mult";
        public const string CaptivityEscapeDungeonMult = "captivity.escape.dungeon_mult";
        public const string CaptivityCapture = "captivity.capture.enabled";
        public const string CaptivityCaptureSoldiers = "captivity.capture.soldiers";
        public const string CaptivityCaptureShare = "captivity.capture.players_share";

        public const string EconomyWages = "economy.wages.enabled";
        public const string EconomyWageMult = "economy.wages.mult";
        public const string EconomyUpgrade = "economy.upgrade.enabled";
        public const string EconomyUpgradeMult = "economy.upgrade.mult";
        public const string EconomyWorkshop = "economy.workshop.enabled";
        public const string EconomyWorkshopMult = "economy.workshop.mult";
        public const string PartySize = "party.size.enabled";
        public const string PartySizeTopTier = "party.size.top_tier_limit";
        public const string PartySizeMemberShare = "party.size.member_share";
        public const string PartySizeAiVanillaJudgement = "party.size.ai_vanilla_judgement";
        public const string PartyCompanions = "party.companions.enabled";
        public const string PartyCompanionsMult = "party.companions.limit_mult";
        public const string EconomyStartsUnlock = "economy.starts.unlock_all";
    }

    public static partial class SettingsCatalog
    {
        static partial void RegisterCaptivity()
        {
            const string a = AreaNames.Captivity;
            Bool(a, K.CaptivityRansom, true, "Higher lord ransoms",
                "Ransom for captured lords is multiplied (companions and regular troops are unchanged).");
            Float(a, K.CaptivityRansomMult, 5, 0, 50, "Ransom multiplier", "Multiplier on vanilla lord ransom.");
            Bool(a, K.CaptivityEscape, true, "Slower lord escapes", "Captured lords take longer to escape.");
            Float(a, K.CaptivityEscapePartyMult, 3, 1, 50, "Escape time held in a party",
                "Multiplier on the time a lord needs to escape while held in a party.");
            Float(a, K.CaptivityEscapeDungeonMult, 10, 1, 100, "Escape time in a dungeon",
                "Multiplier on the time a lord needs to escape a castle or town dungeon.");
            Bool(a, K.CaptivityCapture, true, "Capture the whole beaten army",
                "Whoever wins a battle, player or AI, captures every noble of the beaten army. Without it three of four who weren't " +
                "wounded slip away and raise a new party days later. Companions of a beaten player keep the game's chances.");
            Float(a, K.CaptivityCaptureSoldiers, 100, 0, 100, "Unwounded soldiers captured (%)",
                "How many of the beaten army's unwounded soldiers the winners capture. 100 = all of them, 25 = the game's own share. Wounded ones are always captured.");
            Bool(a, K.CaptivityCaptureShare, true, "Players share captured nobles evenly",
                "Co-op: players who win a battle together take the nobles in turn, whoever did more of the fighting. Off = by what each did in the battle. Allied lords get their part by what they did either way.");
        }

        static partial void RegisterEconomy()
        {
            const string a = AreaNames.Economy;
            Bool(a, K.PartyCompanions, true, "More companions",
                "Your clan's companion limit is multiplied by the value below at every clan tier (vanilla: clan tier + 3, plus perks). Players' clans only; AI clans keep vanilla.");
            Float(a, K.PartyCompanionsMult, 5, 1, 20, "Companion limit multiplier",
                "Multiplier on your clan's companion limit: at 5, 15 companions at clan tier 0 and 5 more at every tier (45 at tier 6), perks included.");
            Bool(a, K.EconomyStartsUnlock, true, "All sandbox starts",
                "Every start on the new-campaign screen can be picked (king, vassal, mercenary and the naval fleet admiral) without first reaching that stage in another campaign. The game's own record of finished playthroughs is not changed. Single-player: Coop players create their characters without this screen.");
            Bool(a, K.PartySize, true, "Party size grows with clan tier",
                "Party size limits grow at every clan tier, reaching the top-tier limit at the highest tier.");
            Int(a, K.PartySizeTopTier, 3250, 100, 10000, "Party size at top clan tier",
                "Base party size of a clan leader at the highest clan tier (before steward skill and perks). Battles still use the game's battle size and reinforcements.");
            Float(a, K.PartySizeMemberShare, 0.6, 0, 1, "Clan member share of the tier bonus",
                "Parties led by clan members other than the leader get this share of the leader's clan-tier bonus (vanilla 15/25 = 0.6).");
            Bool(a, K.PartySizeAiVanillaJudgement, true, "AI lords judge strength by vanilla size",
                "AI lords decide whether they are strong enough to form or join armies, engage, or take troops from their garrisons by comparing their party with the size the game would normally allow them, not with the much larger limit. They can still recruit up to the larger limit. Off: AI lords read as nearly empty and rarely form armies.");
            Bool(a, K.EconomyWages, true, "Cheaper troop wages", "Troop wages are multiplied, for players and AI.");
            Float(a, K.EconomyWageMult, 0.2, 0, 5, "Wage multiplier", "Multiplier on daily troop wages.");
            Bool(a, K.EconomyUpgrade, true, "Expensive troop upgrades", "Troop upgrade costs are multiplied.");
            Float(a, K.EconomyUpgradeMult, 7, 0, 50, "Upgrade cost multiplier", "Multiplier on troop upgrade gold cost.");
            Bool(a, K.EconomyWorkshop, true, "Richer workshops", "Workshop revenue is multiplied.");
            Float(a, K.EconomyWorkshopMult, 10, 0, 100, "Workshop revenue multiplier", "Multiplier on the daily income a workshop pays its owner. The workshop's own capital is unaffected.");
        }
    }
}
