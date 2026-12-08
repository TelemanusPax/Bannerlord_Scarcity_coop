using ScarcityAndSteel.Core.Armour;
using Xunit;

namespace ScarcityAndSteel.Tests.Armour
{
    public class ArmourAbsorptionTests
    {
        [Fact]
        public void Reproduces_the_vanilla_formula()
        {
            // cut 40 vs armour 50: share 0.5 -> m 20; blunt 0.1*20 = 2; penetrating max(0, 20 - 25) = 0 -> 2
            Assert.Equal(2.0, ArmourAbsorption.RawDamage(DamageKind.Cut, 40, 50), 6);
            // pierce 60 vs armour 0: m 60; 0.25*60 + 0.75*60 = 60
            Assert.Equal(60.0, ArmourAbsorption.RawDamage(DamageKind.Pierce, 60, 0), 6);
            // blunt 30 vs armour 25: share 2/3 -> m 20; 0.6*20 + 0.4*(20 - 5) = 12 + 6 = 18
            Assert.Equal(18.0, ArmourAbsorption.RawDamage(DamageKind.Blunt, 30, 25), 6);
            // absorbed damage ratio scales the result
            Assert.Equal(9.0, ArmourAbsorption.RawDamage(DamageKind.Blunt, 30, 25, 0.5), 6);
            Assert.Equal(0.0, ArmourAbsorption.RawDamage(DamageKind.Cut, 0, 10), 6);
        }

        // Typical blows of an unarmoured peasant or looter (hatchet/pitchfork swing or thrust, club): magnitude 25-35.
        [Theory]
        [InlineData(DamageKind.Cut, 35)]
        [InlineData(DamageKind.Pierce, 35)]
        [InlineData(DamageKind.Blunt, 30)]
        public void A_knight_in_full_plate_is_practically_invulnerable_to_peasants(DamageKind kind, double magnitude)
        {
            var plate = ArmourCurve.Default.ApplyRounded(57, 1); // heavy scale over mail: 87
            Assert.Equal(87, plate);

            var vsPlate = ArmourAbsorption.RawDamage(kind, magnitude, plate);
            var vsShirt = ArmourAbsorption.RawDamage(kind, magnitude, 3);

            Assert.True(vsPlate < 7, kind + " deals " + vsPlate + " per hit");
            // Blunt blows always transfer part of their force, so plate stops ~77 % of a club and 90 %+ of cuts.
            Assert.True(vsPlate * 4 < vsShirt, "plate should absorb at least 75 % of what a shirt lets through");
            // Two peasants need many unanswered body hits to bring down a 100 hit point knight.
            Assert.True(ArmourAbsorption.HitsToKill(kind, magnitude, plate, 100) >= 15);
        }

        [Fact]
        public void The_curve_makes_top_armour_markedly_better_than_vanilla()
        {
            // Vanilla 57 already stops most of a peasant's cut; at 87 almost all of it.
            var vanilla = ArmourAbsorption.RawDamage(DamageKind.Blunt, 30, 57);
            var buffed = ArmourAbsorption.RawDamage(DamageKind.Blunt, 30, 87);
            Assert.True(buffed < vanilla * 0.85);

            // Against a strong couched-lance-class blow the armour still matters but does not make anyone immortal.
            Assert.True(ArmourAbsorption.RawDamage(DamageKind.Pierce, 250, 87) > 60);
        }

        [Fact]
        public void Hits_to_kill_handles_harmless_hits()
        {
            Assert.Equal(int.MaxValue, ArmourAbsorption.HitsToKill(DamageKind.Cut, 0, 50, 100));
            Assert.Equal(1, ArmourAbsorption.HitsToKill(DamageKind.Pierce, 500, 0, 100));
        }
    }
}
