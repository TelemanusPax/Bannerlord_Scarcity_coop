using System.Linq;
using ScarcityAndSteel.Core.Characters;
using Xunit;

namespace ScarcityAndSteel.Tests.Characters
{
    public class CharacterTests
    {
        [Fact]
        public void ALookSurvivesTheTrip()
        {
            var look = new CharacterLook { Weight = 0.25f, Build = 1f, IsFemale = true };
            for (var i = 0; i < CharacterLook.KeyCount; i++) look.Keys[i] = 0xFEDCBA9876543210UL >> i;
            var text = look.Write();
            Assert.True(text.Length <= 120, text.Length + " characters");
            Assert.DoesNotContain(text, c => "%|[]:".IndexOf(c) >= 0);
            var read = CharacterLook.Read(text);
            Assert.Equal(look.Keys, read.Keys);
            Assert.Equal(0.25f, read.Weight);
            Assert.Equal(1f, read.Build);
            Assert.True(read.IsFemale);
        }

        [Fact]
        public void WeightAndBuildStayInTheirRange()
        {
            var parts = new CharacterLook().Write().Split(';');
            var read = CharacterLook.Read(parts[0] + ";7;-3;m");
            Assert.Equal(1f, read.Weight);
            Assert.Equal(0f, read.Build);
            Assert.Null(CharacterLook.Read(parts[0] + ";NaN;0;m"));
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("abc;0.5;0.5;m")]
        [InlineData("AAAA;0.5;0.5;m")]
        [InlineData("a;b")]
        public void OtherTextIsNoFace(string text) => Assert.Null(CharacterLook.Read(text));

        [Theory]
        [InlineData("  Ira   the\tGrey ", "Ira the Grey")]
        [InlineData("{=abc}Ira{newline}", "=abcIranewline")]
        [InlineData("Éowyn", "Éowyn")]
        [InlineData(null, "")]
        public void NamesAreCleaned(string name, string clean) => Assert.Equal(clean, CharacterName.Clean(name));

        [Fact]
        public void ANameNeedsALetterAndALimit()
        {
            Assert.True(CharacterName.IsUsable("Ira"));
            Assert.False(CharacterName.IsUsable(""));
            Assert.False(CharacterName.IsUsable("123 -"));
            Assert.True(CharacterName.IsUsable(new string('a', CharacterName.MaxLength)));
            Assert.False(CharacterName.IsUsable(new string('a', CharacterName.MaxLength + 1)));
        }

        private static Veteran Soldier(string id, int kills, int tier = 5, bool wounded = false, bool dead = false)
            => new Veteran { TroopId = id, Kills = kills, Tier = tier, Wounded = wounded, Dead = dead };

        [Fact]
        public void OnlyLivingVeteransWithEnoughKillsQualifyTheBestFirst()
        {
            var soldiers = new[]
            {
                Soldier("ten", 10), Soldier("nine", 9), Soldier("low", 30, 4), Soldier("dead", 20, dead: true),
                Soldier("hurt", 12, wounded: true), Soldier("high", 12, 6), Soldier("best", 15), null,
            };
            Assert.Equal(new[] { "best", "high", "hurt", "ten" }, VeteranRules.Eligible(soldiers, 10, 5, true).Select(each => each.TroopId));
            Assert.Equal(new[] { "best", "high", "ten" }, VeteranRules.Eligible(soldiers, 10, 5, false).Select(each => each.TroopId));
            Assert.Empty(VeteranRules.Eligible(null, 10, 5, true));
            Assert.Empty(VeteranRules.Eligible(new[] { Soldier("none", 0) }, 0, 0, true)); // no kills, no promotion
        }

        [Fact]
        public void ACompanionIsALittleBetterThanTheTroop()
        {
            Assert.Equal(145, VeteranRules.Skill(130, true, 15));
            Assert.Equal(40, VeteranRules.Skill(40, false, 15));
            Assert.Equal(0, VeteranRules.Skill(0, true, 15)); // an archer's bow, not a new trade
            Assert.Equal(VeteranRules.MaxSkill, VeteranRules.Skill(325, true, 15));
            Assert.Equal(130, VeteranRules.Skill(130, true, -5));
            Assert.Equal(6, VeteranRules.Attribute(5, 1));
            Assert.Equal(10, VeteranRules.Attribute(10, 1));
            Assert.Equal(12, VeteranRules.Attribute(12, 1));
        }

        [Fact]
        public void ThePromotionRequestSurvivesTheTrip()
        {
            Assert.True(VeteranRules.Read(VeteranRules.Write(14, true), out var kills, out var wounded));
            Assert.Equal(14, kills);
            Assert.True(wounded);
            Assert.True(VeteranRules.Read("10;h", out _, out wounded));
            Assert.False(wounded);
            foreach (var bad in new[] { null, "", "10", "x;h", "10;y", "-4;h" }) Assert.False(VeteranRules.Read(bad, out _, out _));
        }
    }
}
