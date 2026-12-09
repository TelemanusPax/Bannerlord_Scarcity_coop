using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Core.Skills;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.Core;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>
    /// The Skill pool screen: unspent XP of one hero of the player's clan and one row per skill with what the next
    /// level costs. Single-player spends through <see cref="SkillPoolService"/>. A co-op client that can send requests
    /// (<see cref="SkillRequestClient.Active"/>) sends each click to the host instead, shows the host's answer and
    /// refreshes when the synced levels and XP change; otherwise the co-op screen is read-only (the host spends pools
    /// automatically, steered by focus points).
    /// </summary>
    internal sealed class SkillPoolVM : ViewModel
    {
        private const string LocalNote =
            "XP earned in any skill can buy levels in any skill (a level costs what it costs in vanilla). Shift: +5 levels.";

        private const string RequestNote =
            "XP earned in any skill can buy levels in any skill (a level costs what it costs in vanilla). Shift: +5 levels. "
            + "The host checks and spends each request; its answer shows here and in the chat.";

        private const string NoAnswerText =
            "No answer from the host yet; the window updates when the new levels arrive (the answer also shows in the chat).";

        private static readonly TimeSpan ChangeCheckInterval = TimeSpan.FromSeconds(0.5);

        private readonly List<Hero> _heroes;
        private int _index;
        private bool _requests;
        private long _signature;
        private DateTime _nextChangeCheck;
        private string _titleText;
        private string _heroText;
        private string _heroInfoText;
        private string _poolText;
        private string _noteText;
        private string _statusText;
        private bool _canSpend;
        private bool _canCycle;
        private MBBindingList<SkillPoolRowVM> _skills;

        public SkillPoolVM()
        {
            CoopSkillSpending.LogMode();
            _heroes = ClanHeroes();
            TitleText = "Skill pool";
            StatusText = string.Empty;
            Skills = new MBBindingList<SkillPoolRowVM>();
            CanCycle = _heroes.Count > 1;
            foreach (var skill in SkillPoolService.AllSkills()) Skills.Add(new SkillPoolRowVM(skill, this));
            Refresh();
        }

        public Hero CurrentHero => _index >= 0 && _index < _heroes.Count ? _heroes[_index] : null;

        /// <summary>The local player's hero first, then the rest of the player's clan (companions, family).</summary>
        private static List<Hero> ClanHeroes()
        {
            var list = new List<Hero>();
            var main = Hero.MainHero;
            if (main != null && main.IsAlive) list.Add(main);
            var clan = Clan.PlayerClan;
            if (clan == null) return list;
            var others = Hero.AllAliveHeroes
                .Where(h => h != null && h != main && h.Clan == clan && h.HeroDeveloper != null && PlayerHeroes.IsPlayerLike(h))
                .OrderBy(h => h.IsChild ? 1 : 0)
                .ThenBy(h => h.Name?.ToString() ?? h.StringId, StringComparer.CurrentCulture);
            list.AddRange(others);
            return list;
        }

        internal void Refresh()
        {
            var hero = CurrentHero;
            _requests = SkillRequestClient.Active;
            if (hero == null || hero.HeroDeveloper == null)
            {
                HeroText = "No hero";
                HeroInfoText = string.Empty;
                PoolText = string.Empty;
                NoteText = "There is no hero to show.";
                CanSpend = false;
                foreach (var row in Skills) row.Clear();
                _signature = 0;
                return;
            }

            string reason;
            bool allowed;
            if (_requests)
            {
                allowed = SkillRequestClient.CanRequest(hero, out reason);
            }
            else
            {
                allowed = SkillPoolService.CanSpend(hero, out reason);
                if (!allowed && NetworkRole.IsCoopClient && hero.IsAlive && Settings.On(K.SkillsPool))
                {
                    // Read-only co-op window: say why when it isn't the usual "the host spends automatically".
                    if (SkillRequestClient.HostRefused) reason = Sentence(SkillRequests.WithoutPrefix(SkillRequestClient.Refusal));
                    else if (CoopSkillSpending.ManualAllowed) reason = SkillRequestClient.CannotSendText;
                }
            }

            // While a request is on its way the buttons wait for the host's answer.
            CanSpend = allowed && !(_requests && SkillRequestClient.Waiting);
            HeroText = hero.Name?.ToString() ?? hero.StringId;
            HeroInfoText = hero == Hero.MainHero ? "You" : hero.IsPlayerCompanion ? "Companion" : "Family";
            if (Settings.On(K.SkillsPool))
            {
                HeroInfoText += SkillPoolBehavior.IsAutoInvested(hero) ? " - spent automatically every hour" : " - you spend it here";
            }

            var skills = SkillPoolService.AllSkills();
            var slots = SkillPoolService.ReadSlots(hero, skills);
            var curve = SkillPoolService.Curve();
            var max = SnsCharacterDevelopmentModel.CurrentMaxLevel();
            var pool = SkillPool.Total(slots, curve);
            PoolText = "Unspent XP: " + pool.ToString("N0", CultureInfo.InvariantCulture);
            NoteText = allowed ? (_requests ? RequestNote : LocalNote) : reason;
            for (var i = 0; i < Skills.Count && i < slots.Length; i++)
            {
                var slot = slots[i];
                var atMax = slot.Level >= max;
                Skills[i].Update(slot.Level, hero.HeroDeveloper.GetFocus(skills[i]), SkillPool.Excess(slot, curve),
                    atMax ? -1 : SkillPool.CostOfNextLevel(slot, curve), CanSpend && SkillPool.CanRaise(slots, i, curve, max));
            }

            _signature = Signature(hero);
        }

        // ---------------------------------------------------------------- co-op requests

        private static SkillPoolVM OpenWindow => OverlayHost.Current as SkillPoolVM;

        /// <summary>Co-op client: the host's answer (null: none within the timeout) goes to the open window's status line.</summary>
        internal static void ShowHostAnswer(string note)
        {
            var window = OpenWindow;
            if (window == null) return;
            window.StatusText = note == null ? NoAnswerText : Sentence(SkillRequests.WithoutPrefix(note));
            window.Refresh();
        }

        /// <summary>Co-op client: refreshes the open window when the shown hero's synced levels, XP or focus, or its mode, change.</summary>
        internal static void RefreshOpenIfChanged() => OpenWindow?.RefreshIfChanged();

        private void RefreshIfChanged()
        {
            var now = DateTime.UtcNow;
            if (now < _nextChangeCheck) return;
            _nextChangeCheck = now + ChangeCheckInterval;
            var hero = CurrentHero;
            if (SkillRequestClient.Active != _requests || (hero != null && Signature(hero) != _signature)) Refresh();
        }

        /// <summary>A cheap fingerprint of what the window shows for a hero (levels, XP, focus).</summary>
        private static long Signature(Hero hero)
        {
            var developer = hero?.HeroDeveloper;
            if (developer == null) return 0;
            unchecked
            {
                long hash = 17;
                foreach (var skill in SkillPoolService.AllSkills())
                {
                    hash = hash * 31 + hero.GetSkillValue(skill);
                    hash = hash * 31 + (long)Math.Floor(developer.GetSkillXp(skill));
                    hash = hash * 31 + developer.GetFocus(skill);
                }

                return hash;
            }
        }

        /// <summary>Co-op client: asks the host to spend; its answer and the new values arrive later.</summary>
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
                Log.Error("skills", ex, "sending a skill pool request");
                StatusText = "Failed: " + ex.Message;
            }

            Refresh();
        }

        private static string Sentence(string text)
            => string.IsNullOrEmpty(text) ? string.Empty : char.ToUpperInvariant(text[0]) + text.Substring(1);

        // ---------------------------------------------------------------- commands

        internal void Raise(SkillObject skill, int levels)
        {
            var hero = CurrentHero;
            if (hero == null || skill == null) return;
            if (SkillRequestClient.Active)
            {
                Request(SkillSpendRequest.Raise(hero.StringId, skill.StringId, levels),
                    skill.Name + " +" + levels.ToString(CultureInfo.InvariantCulture));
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

        public void ExecuteNextHero() => Cycle(+1);

        public void ExecutePreviousHero() => Cycle(-1);

        private void Cycle(int direction)
        {
            if (_heroes.Count == 0) return;
            _index = (_index + direction + _heroes.Count) % _heroes.Count;
            StatusText = string.Empty;
            Refresh();
        }

        public void ExecuteAutoSpend()
        {
            var hero = CurrentHero;
            if (hero == null) return;
            if (SkillRequestClient.Active)
            {
                Request(SkillSpendRequest.Auto(hero.StringId), "spend automatically");
                return;
            }

            try
            {
                var raised = SkillPoolService.AutoInvest(hero, true);
                StatusText = raised > 0
                    ? "Spent automatically: " + raised.ToString(CultureInfo.InvariantCulture) + " level(s)."
                    : SkillPoolService.CanSpend(hero, out var reason) ? "Nothing affordable to spend." : reason;
            }
            catch (Exception ex)
            {
                Log.Error("skills", ex, "auto-spending from the screen");
                StatusText = "Failed: " + ex.Message;
            }

            Refresh();
        }

        public void ExecuteClose() => OverlayHost.Close();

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
        public bool CanSpend
        {
            get => _canSpend;
            set
            {
                if (value == _canSpend) return;
                _canSpend = value;
                OnPropertyChangedWithValue(value, nameof(CanSpend));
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
        public MBBindingList<SkillPoolRowVM> Skills
        {
            get => _skills;
            set
            {
                if (value == _skills) return;
                _skills = value;
                OnPropertyChangedWithValue(value, nameof(Skills));
            }
        }
    }

    /// <summary>One skill in the Skill pool screen.</summary>
    internal sealed class SkillPoolRowVM : ViewModel
    {
        private readonly SkillObject _skill;
        private readonly SkillPoolVM _owner;
        private string _nameText;
        private string _levelText;
        private string _focusText;
        private string _bankedText;
        private string _costText;
        private bool _canRaise;

        public SkillPoolRowVM(SkillObject skill, SkillPoolVM owner)
        {
            _skill = skill;
            _owner = owner;
            NameText = skill.Name?.ToString() ?? skill.StringId;
        }

        public void Update(int level, int focus, double banked, double nextCost, bool canRaise)
        {
            LevelText = level.ToString(CultureInfo.InvariantCulture);
            FocusText = focus > 0 ? new string('*', Math.Min(focus, 5)) : "-";
            BankedText = banked >= 1 ? Math.Floor(banked).ToString("N0", CultureInfo.InvariantCulture) : "-";
            CostText = nextCost < 0 ? "max" : Math.Ceiling(nextCost).ToString("N0", CultureInfo.InvariantCulture);
            CanRaise = canRaise;
        }

        public void Clear()
        {
            LevelText = FocusText = BankedText = CostText = "-";
            CanRaise = false;
        }

        /// <summary>+1 level (Shift: +5).</summary>
        public void ExecuteRaise() => _owner.Raise(_skill, ShiftDown() ? 5 : 1);

        private static bool ShiftDown()
        {
            try
            {
                return TaleWorlds.InputSystem.Input.IsKeyDown(TaleWorlds.InputSystem.InputKey.LeftShift) ||
                       TaleWorlds.InputSystem.Input.IsKeyDown(TaleWorlds.InputSystem.InputKey.RightShift);
            }
            catch
            {
                return false;
            }
        }

        [DataSourceProperty]
        public string NameText
        {
            get => _nameText;
            set
            {
                if (value == _nameText) return;
                _nameText = value;
                OnPropertyChangedWithValue(value, nameof(NameText));
            }
        }

        [DataSourceProperty]
        public string LevelText
        {
            get => _levelText;
            set
            {
                if (value == _levelText) return;
                _levelText = value;
                OnPropertyChangedWithValue(value, nameof(LevelText));
            }
        }

        /// <summary>Focus points as stars (vanilla shows focus the same way).</summary>
        [DataSourceProperty]
        public string FocusText
        {
            get => _focusText;
            set
            {
                if (value == _focusText) return;
                _focusText = value;
                OnPropertyChangedWithValue(value, nameof(FocusText));
            }
        }

        /// <summary>XP this skill holds above its current level (its share of the pool).</summary>
        [DataSourceProperty]
        public string BankedText
        {
            get => _bankedText;
            set
            {
                if (value == _bankedText) return;
                _bankedText = value;
                OnPropertyChangedWithValue(value, nameof(BankedText));
            }
        }

        /// <summary>XP the pool must pay for this skill's next level.</summary>
        [DataSourceProperty]
        public string CostText
        {
            get => _costText;
            set
            {
                if (value == _costText) return;
                _costText = value;
                OnPropertyChangedWithValue(value, nameof(CostText));
            }
        }

        [DataSourceProperty]
        public bool CanRaise
        {
            get => _canRaise;
            set
            {
                if (value == _canRaise) return;
                _canRaise = value;
                OnPropertyChangedWithValue(value, nameof(CanRaise));
            }
        }
    }
}
