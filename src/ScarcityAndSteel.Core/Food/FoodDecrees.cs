namespace ScarcityAndSteel.Core.Food
{
    /// <summary>Why a decree can't be issued now (None = it can).</summary>
    public enum DecreeRefusal
    {
        None,

        /// <summary>The feature is switched off in the campaign's settings.</summary>
        Off,

        /// <summary>Requisition: castles have no townsfolk to hoard.</summary>
        NotTown,

        /// <summary>The player isn't allowed (not the owner clan's leader; for slaughter not the governor either).</summary>
        NotAllowed,

        NothingHoarded,
        Cooldown,

        /// <summary>The stores are full: nothing would fit.</summary>
        NoRoom,

        NoLivestock,

        /// <summary>Slaughter: neither besieged nor short of food.</summary>
        NoEmergency,

        BadAmount,
    }

    /// <summary>What deciding on a requisition or a slaughter needs to know.</summary>
    public sealed class DecreeInputs
    {
        public bool IsTown;
        public bool Allowed;
        public bool Besieged;
        public bool Starving;
        public double Stocks;
        public double Limit;
        public double Change;
        public double Approval;
        public double Hoard;
        public double Herd;
        public long Today;
        public long LastRequisitionDay = -1;

        /// <summary>A copy with <see cref="Allowed"/> set (an AI owner may always decide for its own town).</summary>
        public DecreeInputs AsOwner()
        {
            var copy = (DecreeInputs)MemberwiseClone();
            copy.Allowed = true;
            return copy;
        }
    }

    /// <summary>The rules of the requisition decree and of slaughtering livestock, for players and AI owners.</summary>
    public static class FoodDecrees
    {
        /// <summary>The slaughter buttons' shares of the herd, in percent.</summary>
        public static readonly int[] SlaughterPercents = { 25, 50, 100 };

        public static DecreeRefusal CheckRequisition(DecreeInputs d, FoodRules r)
        {
            if (!r.Hoarding || !r.Requisition) return DecreeRefusal.Off;
            if (!d.IsTown) return DecreeRefusal.NotTown;
            if (!d.Allowed) return DecreeRefusal.NotAllowed;
            if (FoodMath.CooldownLeft(d.LastRequisitionDay, d.Today, r) > 0) return DecreeRefusal.Cooldown;
            if (d.Hoard * FoodMath.Clamp01(r.RequisitionShare) < 1) return DecreeRefusal.NothingHoarded;
            if (FoodMath.RequisitionAmount(d.Hoard, d.Stocks, d.Limit, r) < 1) return DecreeRefusal.NoRoom;
            return DecreeRefusal.None;
        }

        public static DecreeRefusal CheckSlaughter(DecreeInputs d, int percent, FoodRules r)
        {
            if (!r.Livestock || !r.Slaughter) return DecreeRefusal.Off;
            if (percent < 1 || percent > 100) return DecreeRefusal.BadAmount;
            if (!d.Allowed) return DecreeRefusal.NotAllowed;
            if (d.Herd * percent / 100.0 < 0.5) return DecreeRefusal.NoLivestock;
            if (!d.Besieged && !FoodMath.Shortage(d.Stocks, d.Change, d.Starving, r)) return DecreeRefusal.NoEmergency;
            if (FoodMath.SlaughterHeads(d.Herd, percent / 100.0, d.Stocks, d.Limit, r) < 0.5) return DecreeRefusal.NoRoom;
            return DecreeRefusal.None;
        }

        /// <summary>
        /// An AI owner requisitions when the town is besieged or short of food, the hoard is large, the decree is
        /// ready and approval stays above the AI's floor after paying for it.
        /// </summary>
        public static bool AiRequisitions(DecreeInputs d, FoodRules r)
        {
            if (!r.AiDecisions) return false;
            if (!d.Besieged && !FoodMath.Shortage(d.Stocks, d.Change, d.Starving, r)) return false;
            if (d.Hoard < r.AiRequisitionMinHoard) return false;
            if (d.Approval - r.RequisitionCost < r.AiRequisitionMinApproval) return false;
            return CheckRequisition(d.AsOwner(), r) == DecreeRefusal.None;
        }

        /// <summary>
        /// Percent of the herd an AI owner slaughters today: <see cref="FoodRules.AiSlaughterShare"/> while besieged
        /// with stocks lasting fewer than <see cref="FoodRules.AiSlaughterDays"/> days, else 0.
        /// </summary>
        public static int AiSlaughterPercent(DecreeInputs d, FoodRules r)
        {
            if (!r.AiDecisions || !d.Besieged) return 0;
            if (!(FoodMath.DaysLeft(d.Stocks, d.Change) < r.AiSlaughterDays)) return 0;
            var percent = (int)System.Math.Round(FoodMath.Clamp01(r.AiSlaughterShare) * 100);
            if (percent < 1) return 0;
            return CheckSlaughter(d.AsOwner(), percent, r) == DecreeRefusal.None ? percent : 0;
        }
    }
}
