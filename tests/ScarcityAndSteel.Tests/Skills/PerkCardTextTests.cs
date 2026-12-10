using System;
using System.Collections.Generic;
using System.Linq;
using ScarcityAndSteel.Core.Skills;
using Xunit;

namespace ScarcityAndSteel.Tests.Skills
{
    /// <summary>Sizing and wording of the perk cards on the skill tree.</summary>
    public class PerkCardTextTests
    {
        /// <summary>The description column of a card in the window (card 560 wide, 12 padding each side).</summary>
        private const double Column = 536;

        [Fact]
        public void Card_text_puts_each_effect_on_its_own_line_with_role_and_environment()
        {
            var text = PerkCardText.Compose("(Captain)", "+10% damage with axes.", "Land only", "(Governor)", "+1 daily security.", "");
            Assert.Equal("(Captain) +10% damage with axes. (Land only)\n(Governor) +1 daily security.", text);
        }

        [Fact]
        public void Card_text_leaves_out_missing_parts()
        {
            Assert.Equal("+10% damage.", PerkCardText.Compose(null, " +10% damage. ", null, "(Governor)", "  ", null));
            Assert.Equal("(Governor) +1 security.", PerkCardText.Compose("(Captain)", "", "Land only", "(Governor)", "+1 security.", null));
            Assert.Equal(string.Empty, PerkCardText.Compose(null, null, null, null, null, null));
            Assert.Equal("A (Sea only)", PerkCardText.Compose(null, "A", "(Sea only)", null, null, null));
        }

        [Fact]
        public void Line_breaks_inside_one_effect_become_spaces()
        {
            Assert.Equal("(Captain) First part. Second part.", PerkCardText.Compose("(Captain)", "First part.\nSecond  part.", null, null, null, null));
        }

        [Fact]
        public void Short_texts_take_one_line_and_empty_texts_none()
        {
            Assert.Equal(1, PerkCardText.WrappedLines("+10% damage with one handed axes and maces.", Column));
            Assert.Equal(0, PerkCardText.WrappedLines(string.Empty, Column));
            Assert.Equal(0, PerkCardText.WrappedLines(null, Column));
            Assert.Throws<ArgumentOutOfRangeException>(() => PerkCardText.WrappedLines("text", 0));
        }

        [Fact]
        public void Each_paragraph_starts_a_new_line()
        {
            Assert.Equal(2, PerkCardText.WrappedLines("one\ntwo", Column));
            Assert.Equal(4, PerkCardText.WrappedLines("one\r\ntwo\n\nfour", Column)); // the empty line counts
        }

        [Fact]
        public void Long_texts_wrap_at_spaces()
        {
            var word = "damage ";
            var text = string.Concat(Enumerable.Repeat(word, 40)).Trim(); // 40 words, about 2,100 px at size 16: ten a line
            var width = PerkCardText.TextWidth(text);
            var lines = PerkCardText.WrappedLines(text, Column);
            Assert.InRange(lines, (int)Math.Ceiling(width / Column), (int)Math.Ceiling(width / Column) + 1);
            Assert.True(lines >= 3);
        }

        [Fact]
        public void A_word_wider_than_the_column_is_broken()
        {
            var word = new string('m', 100); // 'm' is the widest lower-case letter
            Assert.Equal((int)Math.Ceiling(PerkCardText.TextWidth(word) / Column), PerkCardText.WrappedLines(word, Column));
            Assert.True(PerkCardText.WrappedLines(word, Column) >= 2);
        }

        [Fact]
        public void Wide_characters_wrap_one_by_one()
        {
            var text = new string('战', 40); // CJK "battle", one em each and no spaces: about 31 a line
            Assert.Equal(2, PerkCardText.WrappedLines(text, Column));
            Assert.Equal(1, PerkCardText.WrappedLines(new string('战', 30), Column));
            Assert.Equal(2, PerkCardText.WrappedLines("Text " + new string('战', 31), Column));
            Assert.True(PerkCardText.CharWidth('战') > 2 * PerkCardText.CharWidth('e'));
        }

        [Fact]
        public void Widths_scale_with_the_font_size_and_err_wide()
        {
            Assert.Equal(PerkCardText.CharWidth('a', 32), 2 * PerkCardText.CharWidth('a', 16), 6);
            // 'a' is 14 + 0.5 at size 32 in the game's font; at 16 that is 7.25 px, the estimate a little more.
            Assert.InRange(PerkCardText.CharWidth('a', 16), 7.25, 7.6);
            Assert.True(PerkCardText.CharWidth('é') >= PerkCardText.CharWidth('e'));
        }

        [Fact]
        public void The_longest_vanilla_like_text_fits_the_most_lines()
        {
            // About the longest perk text of v1.5.7 (136 characters per effect, two effects with role prefixes).
            var effect = "(Quartermaster) " + new string('x', 20) + " " + string.Join(" ", Enumerable.Repeat("words", 20));
            var text = effect + "\n" + effect;
            var lines = PerkCardText.WrappedLines(text, Column);
            Assert.InRange(lines, 2, PerkCardText.MaxLines);
        }

        [Fact]
        public void Most_lines_is_the_maximum_over_the_texts()
        {
            var texts = new List<string> { "short", "one\ntwo\nthree", null, "" };
            Assert.Equal(3, PerkCardText.MostLines(texts, Column));
            Assert.Equal(0, PerkCardText.MostLines(null, Column));
        }

        [Fact]
        public void Card_heights_grow_with_the_lines_within_bounds()
        {
            Assert.Equal(PerkCardText.CardHeight(PerkCardText.MinLines), PerkCardText.CardHeight(0));
            Assert.Equal(PerkCardText.CardHeight(PerkCardText.MaxLines), PerkCardText.CardHeight(50));
            Assert.Equal(PerkCardText.LineHeight, PerkCardText.CardHeight(4) - PerkCardText.CardHeight(3));
            Assert.Equal(PerkCardText.CardHeight(3) + PerkCardText.Gap, PerkCardText.Pitch(3));
            Assert.True(PerkCardText.CardHeight(2) >= PerkCardText.TopRowHeight + 2 * 17);
        }
    }

    public class SkillTreeMarkerTests
    {
        private static readonly IReadOnlyList<KeyValuePair<double, double>> Nodes = new[]
        {
            new KeyValuePair<double, double>(22, 17), // root
            new KeyValuePair<double, double>(130, 15),
            new KeyValuePair<double, double>(240, 15)
        };

        [Fact]
        public void A_marker_clear_of_every_node_stays_put()
        {
            Assert.Equal(185, SkillTreeLayout.Clear(185, 12, Nodes, 0));
            Assert.Equal(185, SkillTreeLayout.Clear(185, 12, null, 0));
        }

        [Fact]
        public void A_marker_on_a_node_moves_past_it_on_its_side()
        {
            Assert.Equal(157, SkillTreeLayout.Clear(132, 12, Nodes, 0)); // above the centre: moves up
            Assert.Equal(103, SkillTreeLayout.Clear(125, 12, Nodes, 0)); // below the centre: moves down
        }

        [Fact]
        public void A_marker_never_goes_below_the_floor()
        {
            Assert.Equal(51, SkillTreeLayout.Clear(22, 12, Nodes, 0)); // on the root: above it
            Assert.Equal(51, SkillTreeLayout.Clear(10, 12, Nodes, 0)); // below the root's centre, but down would leave the tree
            Assert.Equal(300, SkillTreeLayout.Clear(250, 12, Nodes, 300));
        }

        [Fact]
        public void A_marker_pushed_into_the_next_node_keeps_going()
        {
            var crowded = new[] { new KeyValuePair<double, double>(100, 15), new KeyValuePair<double, double>(130, 15) };
            Assert.Equal(157, SkillTreeLayout.Clear(101, 12, crowded, 0));
        }
    }
}
