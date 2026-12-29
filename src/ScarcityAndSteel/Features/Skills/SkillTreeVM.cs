using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// The skill tree window (SnsSkillTree.xml). One hero of the player's clan at a time; on the left every skill
    /// grouped into the vanilla attribute families (names only), on the right the selected skill as a scrollable tree:
    /// a trunk from level 0 up to the level cap, a node at every perk tier with its two perk cards side by side (each
    /// with the game's effect texts written on it), a mastery stretch with milestones above the last tier, and buttons
    /// that buy levels from the skill XP pool. Once a perk of a tier is taken, the other one can be bought as well with
    /// pool XP (skills.tree.both_perks). Single-player (and the
    /// co-op server) spends and picks through <see cref="SkillPoolService"/> / <see cref="SkillPerks"/>. A co-op client
    /// that can send requests (<see cref="SkillRequestClient.Active"/>) sends every click to the host instead, shows the
    /// host's answer and refreshes when the synchronised levels, XP and perks change; otherwise the window is read-only
    /// there (the host spends pools automatically; perks go through the Classic view, which Coop forwards).
    /// </summary>
    internal sealed class SkillTreeVM : ViewModel
    {
        // Tree geometry in the prefab's pixels (SnsSkillTree.xml). The tree scrolls inside the tree area (1344 x 704,
        // 1328 wide inside the scrollbar's margin); positions are measured up from the bottom of the scrolled content.
        // Heights must match the prefab's node, mark, pill, notch and caption heights; the card width and its text
        // margins must match the perk cards (560 wide, 12 on either side of the effect text).
        internal const double RootY = 22;
        internal const double NodeHeight = 30;
        internal const double MarkHeight = 20;
        internal const double PillHeight = 24;
        private const double NotchHeight = 4;
        private const double CaptionHeight = 40;
        private const double LabelGap = 20;
        private const double TickGap = 6;
        private const double RootHalf = 17;
        private const double NodeHalf = 18; // the next-node ring is 36 high
        private const double MasteryRoom = 200; // free stretch between the last tier's cards and the cap
        private const double TopRoom = 24; // above the cap (its label)
        private const double CardTopRoom = 10; // above the last tier's cards when the cap is the last tier
        private const double VisibleHeight = 704; // the tree area: the scrolled content is never shorter
        internal const double CardWidth = 560;
        internal const double DescriptionWidth = CardWidth - 24;

        private const string NoAnswerText =
            "No answer from the host yet; the window updates when the change arrives (the answer also shows in the chat).";

        private static readonly TimeSpan ChangeCheckInterval = TimeSpan.FromSeconds(0.5);

        /// <summary>The skill shown last (the window reopens on it).</summary>
        private static string _lastSkillId;

        private readonly List<Hero> _heroes;
        private readonly IReadOnlyList<SkillObject> _skills;
        private readonly Dictionary<SkillObject, IReadOnlyList<PerkTier>> _tiers = new Dictionary<SkillObject, IReadOnlyList<PerkTier>>();
        private readonly Dictionary<SkillObject, string> _familyOf = new Dictionary<SkillObject, string>();
        private readonly Dictionary<SkillObject, int> _cardLines = new Dictionary<SkillObject, int>();
        private readonly Dictionary<string, string> _cardTexts = new Dictionary<string, string>(StringComparer.Ordinal);
        private readonly List<SkillTreeEntryVM> _entries = new List<SkillTreeEntryVM>();
        private SkillTreeCanvasVM _canvas;
        private int _heroIndex;
        private SkillObject _skill;
        private bool _requests;
        private long _signature;
        private DateTime _nextChangeCheck;
        private int _buyOneTarget = -1;
        private int _buyFiveTarget = -1;
        private int _buyToTarget = -1;

        private string _titleText;
        private string _heroText;
        private string _heroInfoText;
        private string _poolLabelText;
        private string _poolText;
        private string _noteText;
        private string _statusText;
        private bool _canCycle;
        private bool _canAutoSpend;
        private bool _canClassic;
        private bool _showCareer;
        private string _skillId;
        private string _skillNameText;
        private string _skillInfoText;
        private string _skillHeldText;
        private string _skillPicksText;
        private bool _showBuy;
        private string _buyOneText;
        private string _buyFiveText;
        private string _buyToText;
        private bool _canBuyOne;
        private bool _canBuyFive;
        private bool _canBuyTo;
        private bool _showBuyTo;
        private MBBindingList<SkillTreeFamilyVM> _families;
        private MBBindingList<SkillTreeCanvasVM> _canvasList;

        public SkillTreeVM(Hero initialHero)
        {
            CoopSkillSpending.LogMode();
            _heroes = ClanHeroes();
            _heroIndex = Math.Max(0, IndexOfHero(initialHero));
            _skills = SkillPoolService.AllSkills();
            TitleText = "Skill tree";
            PoolLabelText = "Skill XP to spend";
            StatusText = string.Empty;
            CanCycle = _heroes.Count > 1;
            Families = new MBBindingList<SkillTreeFamilyVM>();
            Canvas = new MBBindingList<SkillTreeCanvasVM>();
            BuildOverview();
            _skill = _skills.FirstOrDefault(s => s != null && s.StringId == _lastSkillId) ?? _skills.FirstOrDefault(s => s != null);
            Refresh();
        }

        public Hero CurrentHero => _heroIndex >= 0 && _heroIndex < _heroes.Count ? _heroes[_heroIndex] : null;

        /// <summary>
        /// The local player's hero first, then the rest of the hero's current clan (companions, family), never another
        /// player's character. The current clan, not Clan.PlayerClan, which stays the old clan after Coop's "join clan"
        /// until the player rejoins; with two players in one clan each develops its companions and family (CO23).
        /// </summary>
        private static List<Hero> ClanHeroes()
        {
            var list = new List<Hero>();
            var main = Hero.MainHero;
            if (main != null && main.IsAlive && main.HeroDeveloper != null) list.Add(main);
            var clan = main?.Clan ?? Clan.PlayerClan;
            if (clan == null) return list;
            var others = Hero.AllAliveHeroes
                .Where(h => h != null && h != main && h.Clan == clan && h.HeroDeveloper != null && PlayerHeroes.IsPlayerLike(h)
                            && !PlayerHeroes.IsPlayerCharacter(h))
                .OrderBy(h => h.IsChild ? 1 : 0)
                .ThenBy(h => h.Name?.ToString() ?? h.StringId, StringComparer.CurrentCulture);
            list.AddRange(others);
            return list;
        }

        private int IndexOfHero(Hero hero) => hero == null ? -1 : _heroes.IndexOf(hero);

        /// <summary>Families in the order of the game's attributes (the skills in the game's order); "Other" last.</summary>
        private void BuildOverview()
        {
            var families = new List<KeyValuePair<object, SkillTreeFamilyVM>>();
            foreach (var attribute in TaleWorlds.CampaignSystem.Extensions.Attributes.All)
            {
                if (attribute != null) families.Add(new KeyValuePair<object, SkillTreeFamilyVM>(attribute, new SkillTreeFamilyVM(attribute.Name?.ToString() ?? attribute.StringId)));
            }

            SkillTreeFamilyVM other = null;
            foreach (var skill in _skills)
            {
                if (skill == null) continue;
                _tiers[skill] = SkillPerks.TiersOf(skill);
                var first = skill.Attributes != null && skill.Attributes.Length > 0 ? skill.Attributes[0] : null;
                var family = families.FirstOrDefault(f => f.Key == first).Value;
                if (family == null)
                {
                    other = other ?? new SkillTreeFamilyVM("Other");
                    family = other;
                }

                _familyOf[skill] = family.NameText;
                var entry = new SkillTreeEntryVM(skill, Select);
                _entries.Add(entry);
                family.Skills.Add(entry);
            }

            foreach (var family in families)
            {
                if (family.Value.Skills.Count > 0) Families.Add(family.Value);
            }

            if (other != null) Families.Add(other);
        }

        // ---------------------------------------------------------------- refresh

        internal void Refresh()
        {
            var hero = CurrentHero;
            _requests = SkillRequestClient.Active;
            if (hero?.HeroDeveloper == null || _skill == null)
            {
                HeroText = "No hero";
                HeroInfoText = string.Empty;
                PoolText = "-";
                NoteText = "There is no hero to show.";
                CanAutoSpend = CanClassic = ShowCareer = ShowBuy = false;
                ReplaceCanvas(null);
                _signature = 0;
                return;
            }

            _lastSkillId = _skill.StringId;
            var poolOn = Settings.On(K.SkillsPool);
            var curve = SkillPoolService.Curve();
            var max = SnsCharacterDevelopmentModel.CurrentMaxLevel();
            var step = Settings.Int(K.SkillsTreeMilestoneStep);
            var slots = SkillPoolService.ReadSlots(hero, _skills);
            var isPicked = SkillPerks.PickedBy(hero);
            var waiting = _requests && SkillRequestClient.Waiting;

            var canBuy = BuyAllowed(hero, out var buyReason) && !waiting;
            var canPick = PickAllowed(hero, out var pickReason) && !waiting;

            HeroText = hero.Name?.ToString() ?? hero.StringId;
            HeroInfoText = Role(hero) + (AutoPerks.AppliesTo(hero) ? " - takes both perks of every tier by itself, free" : string.Empty) + (poolOn && SkillPoolBehavior.IsAutoInvested(hero) ? " - the pool is spent automatically every hour" : string.Empty);
            PoolText = poolOn ? Number(SkillPool.Total(slots, curve)) : "pool off";
            NoteText = Note(hero, poolOn, canBuy || waiting, buyReason, canPick || waiting, pickReason);
            CanAutoSpend = canBuy && poolOn;
            CanClassic = SkillTreeScreen.CanOpenClassic;
            ShowCareer = SkillTreeScreen.CanOpenCareer;

            for (var i = 0; i < _entries.Count; i++)
            {
                var entry = _entries[i];
                var index = IndexOfSkill(entry.Skill);
                if (index < 0) continue;
                var level = slots[index].Level;
                var tiers = _tiers[entry.Skill];
                var milestones = SkillTree.Milestones(LastTier(tiers), max, step);
                var next = SkillTree.NextNode(level, tiers, milestones, max);
                var previous = SkillTree.PreviousNode(level, tiers, milestones);
                entry.Update(level, next < 0 ? "max" : "next " + next.ToString(CultureInfo.InvariantCulture),
                    SkillTree.PicksWaiting(tiers, level, isPicked), next < 0 ? 1 : SkillTree.Fill(level, previous, next));
                entry.IsSelected = entry.Skill == _skill;
            }

            RefreshSkill(hero, slots, curve, max, step, poolOn, canBuy, canPick, isPicked);
            _signature = Signature(hero);
        }

        private void RefreshSkill(Hero hero, SkillSlot[] slots, Func<int, double> curve, int max, int step, bool poolOn, bool canBuy,
            bool canPick, Func<string, bool> isPicked)
        {
            var index = IndexOfSkill(_skill);
            var slot = slots[index];
            var level = slot.Level;
            var tiers = _tiers[_skill];
            var milestones = SkillTree.Milestones(LastTier(tiers), max, step);
            var next = SkillTree.NextNode(level, tiers, milestones, max);
            var picks = SkillTree.PicksWaiting(tiers, level, isPicked);

            SkillId = _skill.StringId;
            SkillNameText = _skill.Name?.ToString() ?? _skill.StringId;
            SkillInfoText = _familyOf[_skill] + " skill  -  level " + level.ToString(CultureInfo.InvariantCulture) + " of " + Number(max);
            var held = SkillPool.Excess(slot, curve);
            SkillHeldText = !poolOn
                ? "The pool is off: skills level up by themselves."
                : (held >= 1 ? "XP earned in this skill and not spent yet: " + Number(held) + " (part of the pool)." : "No unspent XP earned in this skill.")
                  + (next > 0 ? "  Next node: " + next.ToString(CultureInfo.InvariantCulture) + "." : "  At the level cap.");
            SkillPicksText = picks == 0 ? string.Empty : picks == 1 ? "1 perk ready to take in this skill." : picks.ToString(CultureInfo.InvariantCulture) + " perks ready to take in this skill.";

            // Buy buttons: each buys exactly what it says, when the pool pays for all of it. None at the cap.
            var atMax = level >= max;
            ShowBuy = poolOn && !atMax;
            _buyOneTarget = atMax ? -1 : level + 1;
            _buyFiveTarget = atMax ? -1 : Math.Min(level + 5, max);
            _buyToTarget = next;
            BuyOneText = BuyText("+1 level", level, _buyOneTarget, curve);
            BuyFiveText = BuyText("+" + Math.Max(0, _buyFiveTarget - level).ToString(CultureInfo.InvariantCulture) + " levels", level, _buyFiveTarget, curve);
            BuyToText = BuyText("Up to " + Math.Max(0, next).ToString(CultureInfo.InvariantCulture), level, _buyToTarget, curve);
            ShowBuyTo = next > 0 && next != _buyOneTarget && next != _buyFiveTarget;
            CanBuyOne = canBuy && _buyOneTarget > 0 && SkillPool.CanReach(slots, index, _buyOneTarget, curve, max);
            CanBuyFive = canBuy && _buyFiveTarget > level + 1 && SkillPool.CanReach(slots, index, _buyFiveTarget, curve, max);
            CanBuyTo = canBuy && _buyToTarget > 0 && SkillPool.CanReach(slots, index, _buyToTarget, curve, max);

            // The tree: one drawing per hero and skill (a new one starts the scrollable panel at level 0).
            var key = hero.StringId + "|" + _skill.StringId;
            var canvas = _canvas != null && _canvas.Key == key ? _canvas : new SkillTreeCanvasVM(key);
            var second = new SecondPerkContext
            {
                On = SkillPerks.SecondPerksOn && !AutoPerks.AppliesTo(hero), // theirs are free
                Allowed = canPick && canBuy,
                Pool = poolOn ? SkillPool.Total(slots, curve) : 0,
                Percent = Settings.Int(K.SkillsTreeSecondPerkPercent),
                Curve = curve
            };
            FillCanvas(canvas, tiers, milestones, level, max, next, isPicked, canPick, second);
            if (canvas != _canvas) ReplaceCanvas(canvas);
        }

        /// <summary>What the cards need to offer a tier's second perk.</summary>
        private struct SecondPerkContext
        {
            public bool On;
            public bool Allowed;
            public double Pool;
            public int Percent;
            public Func<int, double> Curve;
        }

        private void FillCanvas(SkillTreeCanvasVM canvas, IReadOnlyList<PerkTier> tiers, IReadOnlyList<int> milestones, int level, int max, int next,
            Func<string, bool> isPicked, bool canPick, SecondPerkContext second)
        {
            // Every card of the skill is as tall as its longest effect text needs; the tiers are that far apart. Above the
            // last tier's cards the mastery stretch runs to the cap; a short tree stretches it to fill the visible area.
            var lines = CardLines(_skill, tiers);
            double cardHeight = PerkCardText.CardHeight(lines);
            double pitch = PerkCardText.Pitch(lines);
            var hasMastery = max > LastTier(tiers);
            var mastery = hasMastery ? (tiers.Count == 0 ? MasteryRoom : cardHeight / 2 + MasteryRoom) : 0;
            var top = RootY + tiers.Count * pitch + mastery;
            if (hasMastery) top = Math.Max(top, VisibleHeight - TopRoom);
            var layout = new SkillTreeLayout(tiers.Select(t => t.Required).ToList(), max, RootY, top, mastery, pitch);
            var lastCardTop = layout.TierCount > 0 ? layout.LastTierPosition + cardHeight / 2 : RootY;

            canvas.TreeHeight = (float)Math.Max(VisibleHeight, Math.Max(layout.Top + TopRoom, lastCardTop + CardTopRoom));
            canvas.TrunkHeight = (float)(layout.Top - RootY);
            var levelY = layout.PositionOf(level);
            canvas.FillHeight = (float)Math.Max(0, levelY - RootY);

            // The "Level N" marker sits on the trunk at the level, or just past a node it would cover; the notch then
            // still shows the exact level (unless it would cross a node itself).
            var nodes = new List<KeyValuePair<double, double>> { new KeyValuePair<double, double>(RootY, RootHalf) };
            for (var t = 0; t < layout.TierCount; t++) nodes.Add(new KeyValuePair<double, double>(layout.TierPosition(t), NodeHalf));
            var pillY = SkillTreeLayout.Clear(levelY, PillHeight / 2, nodes, RootY);
            canvas.LevelOffset = (float)-(pillY - PillHeight / 2);
            canvas.LevelText = "Level " + level.ToString("N0", CultureInfo.InvariantCulture);
            canvas.NotchOffset = (float)-(levelY - NotchHeight / 2);
            canvas.ShowNotch = !nodes.Any(n => Math.Abs(levelY - n.Key) < n.Value + NotchHeight / 2);

            canvas.ShowMastery = layout.TierCount > 0 && hasMastery;
            canvas.MasteryOffset = (float)-((lastCardTop + layout.Top) / 2 - CaptionHeight / 2);

            Resize(canvas.TierRows, tiers.Count, () => new SkillTreeTierVM(Pick));
            for (var t = 0; t < tiers.Count; t++)
            {
                var tier = tiers[t];
                var row = canvas.TierRows[t];
                FillPerk(row.Left, tier, 0, tiers, t, level, isPicked, canPick, second);
                FillPerk(row.Right, tier, 1, tiers, t, level, isPicked, canPick, second);
                row.Update(layout.PositionOf(tier.Required), cardHeight, tier.Required, level >= tier.Required, tier.Required == next);
            }

            var positions = milestones.Select(m => layout.PositionOf(m)).ToList();
            // Labels sit beside the trunk above the last tier's cards, ticks across the trunk above its node.
            var labels = SkillTreeLayout.Thin(positions, LabelGap, lastCardTop + MarkHeight / 2 + 2);
            var ticks = SkillTreeLayout.Thin(positions, TickGap, layout.LastTierPosition + NodeHeight / 2 + 2);
            Resize(canvas.Marks, milestones.Count, () => new SkillTreeMarkVM());
            for (var m = 0; m < milestones.Count; m++)
                canvas.Marks[m].Update(positions[m], milestones[m], milestones[m] == max, labels[m], ticks[m], level >= milestones[m]);
        }

        /// <summary>Shows <paramref name="canvas"/> as the window's one tree drawing (null: none) and finalizes the old one.</summary>
        private void ReplaceCanvas(SkillTreeCanvasVM canvas)
        {
            var old = _canvas;
            _canvas = canvas;
            Canvas.Clear();
            if (canvas != null) Canvas.Add(canvas);
            if (old != null && old != canvas) old.OnFinalize();
        }

        private void FillPerk(SkillTreePerkVM card, PerkTier tier, int position, IReadOnlyList<PerkTier> tiers, int tierIndex, int level,
            Func<string, bool> isPicked, bool canPick, SecondPerkContext second)
        {
            var info = position < tier.Perks.Count ? tier.Perks[position] : null;
            var perk = info == null ? null : SkillPerks.Find(info.Id);
            if (perk == null)
            {
                card.Hide();
                return;
            }

            var state = SkillTree.StateOf(tiers, tierIndex, info, level, isPicked, second.On);
            long cost = 0;
            if (state == PerkState.SecondAvailable) cost = SkillTree.SecondPerkCost(tier.Required, second.Percent, second.Curve);
            card.Update(perk, state, tier.Required, canPick, cost, second.Allowed && cost > 0 && second.Pool + 1e-6 >= cost, CardText(info.Id));
        }

        /// <summary>The card text of a perk (the game's effect texts), read once per window.</summary>
        private string CardText(string perkId)
        {
            if (_cardTexts.TryGetValue(perkId, out var text)) return text;
            text = SkillPerks.CardText(SkillPerks.Find(perkId));
            _cardTexts[perkId] = text;
            return text;
        }

        /// <summary>Lines the longest card text of the skill wraps into (the two perks shown per tier).</summary>
        private int CardLines(SkillObject skill, IReadOnlyList<PerkTier> tiers)
        {
            if (_cardLines.TryGetValue(skill, out var lines)) return lines;
            var texts = new List<string>();
            foreach (var tier in tiers)
            {
                for (var i = 0; i < tier.Perks.Count && i < 2; i++) texts.Add(CardText(tier.Perks[i].Id));
            }

            lines = PerkCardText.MostLines(texts, DescriptionWidth);
            _cardLines[skill] = lines;
            return lines;
        }

        private static void Resize<T>(MBBindingList<T> list, int count, Func<T> create) where T : ViewModel
        {
            while (list.Count > count)
            {
                var last = list[list.Count - 1];
                list.RemoveAt(list.Count - 1);
                last.OnFinalize();
            }

            while (list.Count < count) list.Add(create());
        }

        private static int LastTier(IReadOnlyList<PerkTier> tiers) => tiers.Count > 0 ? tiers[tiers.Count - 1].Required : 0;

        private int IndexOfSkill(SkillObject skill)
        {
            for (var i = 0; i < _skills.Count; i++)
            {
                if (_skills[i] == skill) return i;
            }

            return -1;
        }

        private static string BuyText(string what, int level, int target, Func<int, double> curve)
        {
            if (target <= level) return what;
            var cost = Math.Max(0, curve(target) - curve(level));
            return what + "  (" + Number(cost) + " XP)";
        }

        private static string Role(Hero hero)
        {
            if (hero == Hero.MainHero) return "You";
            if (PlayerHeroes.IsPlayerCharacter(hero)) return "Another player";
            if (hero.IsPlayerCompanion || hero.CompanionOf != null) return "Companion";
            return "Family";
        }

        private string Note(Hero hero, bool poolOn, bool canBuy, string buyReason, bool canPick, string pickReason)
        {
            var text = !poolOn
                ? "The skill XP pool is off: skills level up by themselves as in the game."
                : canBuy
                    ? "XP earned in any skill buys levels in any skill (a level costs what it costs in the game)"
                      + (Settings.On(K.SkillsAwards) ? "; victories, tournaments and quests add XP to the pool." : ".")
                    : buyReason ?? string.Empty;
            if (!canPick && !string.IsNullOrEmpty(pickReason) && pickReason != buyReason) text += " " + pickReason;
            if (AutoPerks.AppliesTo(hero)) text += " Perks need no click here: a companion or family member has both of a pair as soon as the skill reaches them.";
            else if (canBuy && canPick && SkillPerks.SecondPerksOn) text += " Once a perk of a tier is taken, the other can be bought with pool XP too (\"Also take\").";
            if (_requests && (canBuy || canPick)) text += " The host checks and applies every click; its answer shows below and in the chat.";
            return text.Trim();
        }

        private bool BuyAllowed(Hero hero, out string reason)
        {
            if (_requests) return SkillRequestClient.CanRequest(hero, out reason);
            if (SkillPoolService.CanSpend(hero, out reason)) return true;
            if (NetworkRole.IsCoopClient && hero.IsAlive && Settings.On(K.SkillsPool))
            {
                // Read-only co-op window: say why when it isn't the usual "the host spends automatically".
                if (SkillRequestClient.HostRefused) reason = Sentence(SkillRequests.WithoutPrefix(SkillRequestClient.Refusal));
                else if (CoopSkillSpending.ManualAllowed) reason = SkillRequestClient.CannotSendText;
                else reason = "In this co-op campaign the host spends every pool automatically.";
            }

            return false;
        }

        private bool PickAllowed(Hero hero, out string reason)
        {
            if (_requests) return SkillRequestClient.CanRequestPerk(hero, out reason);
            if (SkillPerks.CanPick(hero, out reason)) return true;
            if (NetworkRole.IsCoopClient) reason = "Perks: take them in the Classic view (the game's character screen), which Coop sends to the host.";
            return false;
        }

        // ---------------------------------------------------------------- co-op requests

        private static SkillTreeVM OpenWindow => OverlayHost.Current as SkillTreeVM;

        /// <summary>Co-op client: the host's answer (null: none within the timeout) goes to the open window's status line.</summary>
        internal static void ShowHostAnswer(string note)
        {
            var window = OpenWindow;
            if (window == null) return;
            window.StatusText = note == null ? NoAnswerText : Sentence(SkillRequests.WithoutPrefix(note));
            window.Refresh();
        }

        /// <summary>Co-op client: refreshes the open window when the shown hero's synchronised levels, XP or perks change.</summary>
        internal static void RefreshOpenIfChanged() => OpenWindow?.RefreshIfChanged();

        private void RefreshIfChanged()
        {
            var now = DateTime.UtcNow;
            if (now < _nextChangeCheck) return;
            _nextChangeCheck = now + ChangeCheckInterval;
            var hero = CurrentHero;
            if (SkillRequestClient.Active != _requests || (hero != null && Signature(hero) != _signature)) Refresh();
        }

        /// <summary>A cheap fingerprint of what the window shows for a hero (levels, XP, perks).</summary>
        private long Signature(Hero hero)
        {
            var developer = hero?.HeroDeveloper;
            if (developer == null) return 0;
            unchecked
            {
                long hash = 17;
                foreach (var skill in _skills)
                {
                    hash = hash * 31 + hero.GetSkillValue(skill);
                    hash = hash * 31 + (long)Math.Floor(developer.GetSkillXp(skill));
                    foreach (var tier in _tiers[skill])
                    {
                        foreach (var perk in tier.Perks)
                        {
                            if (SkillPerks.IsPicked(hero, perk.Id)) hash = hash * 31 + perk.Id.GetHashCode();
                        }
                    }
                }

                return hash;
            }
        }

        private void Request(SkillSpendRequest request, string what)
        {
            try
            {
                StatusText = SkillRequestClient.Send(request, out var problem)
                    ? "Request sent to the host: " + what + ". Waiting for its answer..."
                    : problem;
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "sending a skill tree request");
                StatusText = "Failed: " + ex.Message;
            }

            Refresh();
        }

        private static string Sentence(string text)
            => string.IsNullOrEmpty(text) ? string.Empty : char.ToUpperInvariant(text[0]) + text.Substring(1);

        private static string Number(double value) => Math.Floor(value).ToString("N0", CultureInfo.InvariantCulture);

        // ---------------------------------------------------------------- commands

        private void Select(SkillObject skill)
        {
            if (skill == null || skill == _skill) return;
            _skill = skill;
            StatusText = string.Empty;
            Refresh();
        }

        /// <summary>Takes a perk: a free pick (<paramref name="cost"/> 0) or the second perk of a tier for that much pool XP.</summary>
        private void Pick(PerkObject perk, long cost)
        {
            var hero = CurrentHero;
            if (hero == null || perk == null) return;
            var name = perk.Name?.ToString() ?? perk.StringId;
            var who = hero == Hero.MainHero ? "You" : hero.Name?.ToString();
            if (_requests)
            {
                Request(cost > 0 ? SkillSpendRequest.SecondPerk(hero.StringId, perk.StringId, cost) : SkillSpendRequest.Perk(hero.StringId, perk.StringId),
                    cost > 0 ? name + " as well (" + SkillRequests.Xp(cost) + ")" : name);
                return;
            }

            try
            {
                if (cost > 0)
                {
                    StatusText = SkillPerks.TryPickSecond(hero, perk, cost, out var paid, out var why)
                        ? who + " also took " + name + " (" + SkillRequests.Xp(paid) + " from the pool)."
                        : why ?? string.Empty;
                }
                else
                {
                    StatusText = SkillPerks.TryPick(hero, perk, out var reason)
                        ? who + " took " + name + "."
                        : reason ?? string.Empty;
                }
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "picking a perk");
                StatusText = "Failed: " + ex.Message;
            }

            Refresh();
        }

        private void Buy(int target)
        {
            var hero = CurrentHero;
            var skill = _skill;
            if (hero == null || skill == null || target <= 0) return;
            var levels = target - hero.GetSkillValue(skill);
            if (levels <= 0) return;
            if (_requests)
            {
                Request(SkillSpendRequest.Raise(hero.StringId, skill.StringId, levels), skill.Name + " +" + levels.ToString(CultureInfo.InvariantCulture));
                return;
            }

            try
            {
                var raised = SkillPoolService.TryRaise(hero, skill, levels, out var reason);
                StatusText = raised > 0
                    ? skill.Name + " +" + raised.ToString(CultureInfo.InvariantCulture) + " (now " + hero.GetSkillValue(skill).ToString(CultureInfo.InvariantCulture) + ")."
                    : reason ?? string.Empty;
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "raising a skill from the pool");
                StatusText = "Failed: " + ex.Message;
            }

            Refresh();
        }

        public void ExecuteBuyOne() => Buy(_buyOneTarget);

        public void ExecuteBuyFive() => Buy(_buyFiveTarget);

        public void ExecuteBuyTo() => Buy(_buyToTarget);

        public void ExecuteNextHero() => Cycle(+1);

        public void ExecutePreviousHero() => Cycle(-1);

        private void Cycle(int direction)
        {
            if (_heroes.Count == 0) return;
            _heroIndex = (_heroIndex + direction + _heroes.Count) % _heroes.Count;
            StatusText = string.Empty;
            Refresh();
        }

        public void ExecuteAutoSpend()
        {
            var hero = CurrentHero;
            if (hero == null) return;
            if (_requests)
            {
                Request(SkillSpendRequest.Auto(hero.StringId), "spend automatically");
                return;
            }

            try
            {
                var raised = SkillPoolService.AutoInvest(hero, true);
                StatusText = raised > 0
                    ? "Spent automatically: " + raised.ToString(CultureInfo.InvariantCulture) + (raised == 1 ? " level." : " levels.")
                    : SkillPoolService.CanSpend(hero, out var reason) ? "Nothing affordable to spend." : reason;
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "auto-spending from the skill tree");
                StatusText = "Failed: " + ex.Message;
            }

            Refresh();
        }

        public void ExecuteClassic() => SkillTreeScreen.OpenClassic(CurrentHero);

        public void ExecuteCareer() => SkillTreeScreen.OpenCareer();

        public void ExecuteClose() => OverlayHost.Close();

        public override void OnFinalize()
        {
            base.OnFinalize();
            _canvas?.OnFinalize();
            _canvas = null;
        }

        // ---------------------------------------------------------------- bindings

        [DataSourceProperty]
        public string TitleText
        {
            get => _titleText;
            set
            {
                if (value == _titleText) return;
                _titleText = value;
                OnPropertyChangedWithValue(value, nameof(TitleText));
            }
        }

        [DataSourceProperty]
        public string HeroText
        {
            get => _heroText;
            set
            {
                if (value == _heroText) return;
                _heroText = value;
                OnPropertyChangedWithValue(value, nameof(HeroText));
            }
        }

        [DataSourceProperty]
        public string HeroInfoText
        {
            get => _heroInfoText;
            set
            {
                if (value == _heroInfoText) return;
                _heroInfoText = value;
                OnPropertyChangedWithValue(value, nameof(HeroInfoText));
            }
        }

        [DataSourceProperty]
        public string PoolLabelText
        {
            get => _poolLabelText;
            set
            {
                if (value == _poolLabelText) return;
                _poolLabelText = value;
                OnPropertyChangedWithValue(value, nameof(PoolLabelText));
            }
        }

        [DataSourceProperty]
        public string PoolText
        {
            get => _poolText;
            set
            {
                if (value == _poolText) return;
                _poolText = value;
                OnPropertyChangedWithValue(value, nameof(PoolText));
            }
        }

        [DataSourceProperty]
        public string NoteText
        {
            get => _noteText;
            set
            {
                if (value == _noteText) return;
                _noteText = value;
                OnPropertyChangedWithValue(value, nameof(NoteText));
            }
        }

        [DataSourceProperty]
        public string StatusText
        {
            get => _statusText;
            set
            {
                if (value == _statusText) return;
                _statusText = value;
                OnPropertyChangedWithValue(value, nameof(StatusText));
            }
        }

        [DataSourceProperty]
        public bool CanCycle
        {
            get => _canCycle;
            set
            {
                if (value == _canCycle) return;
                _canCycle = value;
                OnPropertyChangedWithValue(value, nameof(CanCycle));
            }
        }

        [DataSourceProperty]
        public bool CanAutoSpend
        {
            get => _canAutoSpend;
            set
            {
                if (value == _canAutoSpend) return;
                _canAutoSpend = value;
                OnPropertyChangedWithValue(value, nameof(CanAutoSpend));
            }
        }

        [DataSourceProperty]
        public bool CanClassic
        {
            get => _canClassic;
            set
            {
                if (value == _canClassic) return;
                _canClassic = value;
                OnPropertyChangedWithValue(value, nameof(CanClassic));
            }
        }

        /// <summary>The Career button: only with Tales from the Age of Men.</summary>
        [DataSourceProperty]
        public bool ShowCareer
        {
            get => _showCareer;
            set
            {
                if (value == _showCareer) return;
                _showCareer = value;
                OnPropertyChangedWithValue(value, nameof(ShowCareer));
            }
        }

        [DataSourceProperty]
        public string SkillId
        {
            get => _skillId;
            set
            {
                if (value == _skillId) return;
                _skillId = value;
                OnPropertyChangedWithValue(value, nameof(SkillId));
            }
        }

        [DataSourceProperty]
        public string SkillNameText
        {
            get => _skillNameText;
            set
            {
                if (value == _skillNameText) return;
                _skillNameText = value;
                OnPropertyChangedWithValue(value, nameof(SkillNameText));
            }
        }

        [DataSourceProperty]
        public string SkillInfoText
        {
            get => _skillInfoText;
            set
            {
                if (value == _skillInfoText) return;
                _skillInfoText = value;
                OnPropertyChangedWithValue(value, nameof(SkillInfoText));
            }
        }

        [DataSourceProperty]
        public string SkillHeldText
        {
            get => _skillHeldText;
            set
            {
                if (value == _skillHeldText) return;
                _skillHeldText = value;
                OnPropertyChangedWithValue(value, nameof(SkillHeldText));
            }
        }

        [DataSourceProperty]
        public string SkillPicksText
        {
            get => _skillPicksText;
            set
            {
                if (value == _skillPicksText) return;
                _skillPicksText = value;
                OnPropertyChangedWithValue(value, nameof(SkillPicksText));
            }
        }

        [DataSourceProperty]
        public bool ShowBuy
        {
            get => _showBuy;
            set
            {
                if (value == _showBuy) return;
                _showBuy = value;
                OnPropertyChangedWithValue(value, nameof(ShowBuy));
            }
        }

        [DataSourceProperty]
        public string BuyOneText
        {
            get => _buyOneText;
            set
            {
                if (value == _buyOneText) return;
                _buyOneText = value;
                OnPropertyChangedWithValue(value, nameof(BuyOneText));
            }
        }

        [DataSourceProperty]
        public string BuyFiveText
        {
            get => _buyFiveText;
            set
            {
                if (value == _buyFiveText) return;
                _buyFiveText = value;
                OnPropertyChangedWithValue(value, nameof(BuyFiveText));
            }
        }

        [DataSourceProperty]
        public string BuyToText
        {
            get => _buyToText;
            set
            {
                if (value == _buyToText) return;
                _buyToText = value;
                OnPropertyChangedWithValue(value, nameof(BuyToText));
            }
        }

        [DataSourceProperty]
        public bool CanBuyOne
        {
            get => _canBuyOne;
            set
            {
                if (value == _canBuyOne) return;
                _canBuyOne = value;
                OnPropertyChangedWithValue(value, nameof(CanBuyOne));
            }
        }

        [DataSourceProperty]
        public bool CanBuyFive
        {
            get => _canBuyFive;
            set
            {
                if (value == _canBuyFive) return;
                _canBuyFive = value;
                OnPropertyChangedWithValue(value, nameof(CanBuyFive));
            }
        }

        [DataSourceProperty]
        public bool CanBuyTo
        {
            get => _canBuyTo;
            set
            {
                if (value == _canBuyTo) return;
                _canBuyTo = value;
                OnPropertyChangedWithValue(value, nameof(CanBuyTo));
            }
        }

        [DataSourceProperty]
        public bool ShowBuyTo
        {
            get => _showBuyTo;
            set
            {
                if (value == _showBuyTo) return;
                _showBuyTo = value;
                OnPropertyChangedWithValue(value, nameof(ShowBuyTo));
            }
        }

        [DataSourceProperty]
        public MBBindingList<SkillTreeFamilyVM> Families
        {
            get => _families;
            set
            {
                if (value == _families) return;
                _families = value;
                OnPropertyChangedWithValue(value, nameof(Families));
            }
        }

        /// <summary>The tree drawing of the shown hero and skill: always one item (none without a hero).</summary>
        [DataSourceProperty]
        public MBBindingList<SkillTreeCanvasVM> Canvas
        {
            get => _canvasList;
            set
            {
                if (value == _canvasList) return;
                _canvasList = value;
                OnPropertyChangedWithValue(value, nameof(Canvas));
            }
        }
    }
}
