using System;
using ScarcityAndSteel.Core.Skills;
using TaleWorlds.CampaignSystem.CharacterDevelopment;
using TaleWorlds.CampaignSystem.ViewModelCollection;
using TaleWorlds.Core;
using TaleWorlds.Core.ViewModelCollection.Information;
using TaleWorlds.Library;

namespace ScarcityAndSteel.Features.Skills
{
    /// <summary>A skill family in the overview: the skills of one vanilla attribute group (a name only, no points).</summary>
    internal sealed class SkillTreeFamilyVM : ViewModel
    {
        private string _nameText;
        private MBBindingList<SkillTreeEntryVM> _skills;

        public SkillTreeFamilyVM(string name)
        {
            NameText = name;
            Skills = new MBBindingList<SkillTreeEntryVM>();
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
        public MBBindingList<SkillTreeEntryVM> Skills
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

    /// <summary>One skill in the overview: level, next node, perks waiting, progress towards the next node.</summary>
    internal sealed class SkillTreeEntryVM : ViewModel
    {
        /// <summary>Width of the progress bar in the prefab (SnsSkillTree.xml, overview entry).</summary>
        internal const float ProgressBarWidth = 220f;

        private readonly Action<SkillObject> _select;
        private string _skillId;
        private string _nameText;
        private string _levelText;
        private string _nextText;
        private string _picksText;
        private bool _hasPicks;
        private bool _isSelected;
        private float _progressWidth;

        public SkillTreeEntryVM(SkillObject skill, Action<SkillObject> select)
        {
            Skill = skill;
            _select = select;
            SkillId = skill.StringId;
            NameText = skill.Name?.ToString() ?? skill.StringId;
        }

        public SkillObject Skill { get; }

        public void Update(int level, string nextText, int picks, double progress)
        {
            LevelText = level.ToString(System.Globalization.CultureInfo.InvariantCulture);
            NextText = nextText;
            HasPicks = picks > 0;
            PicksText = picks > 0 ? picks.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty;
            if (double.IsNaN(progress) || progress < 0) progress = 0;
            if (progress > 1) progress = 1;
            ProgressWidth = (float)(progress * ProgressBarWidth);
        }

        public void ExecuteSelect() => _select?.Invoke(Skill);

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

        [DataSourceProperty]
        public string NextText
        {
            get => _nextText;
            set
            {
                if (value == _nextText) return;
                _nextText = value;
                OnPropertyChangedWithValue(value, nameof(NextText));
            }
        }

        [DataSourceProperty]
        public string PicksText
        {
            get => _picksText;
            set
            {
                if (value == _picksText) return;
                _picksText = value;
                OnPropertyChangedWithValue(value, nameof(PicksText));
            }
        }

        [DataSourceProperty]
        public bool HasPicks
        {
            get => _hasPicks;
            set
            {
                if (value == _hasPicks) return;
                _hasPicks = value;
                OnPropertyChangedWithValue(value, nameof(HasPicks));
            }
        }

        [DataSourceProperty]
        public bool IsSelected
        {
            get => _isSelected;
            set
            {
                if (value == _isSelected) return;
                _isSelected = value;
                OnPropertyChangedWithValue(value, nameof(IsSelected));
            }
        }

        [DataSourceProperty]
        public float ProgressWidth
        {
            get => _progressWidth;
            set
            {
                if (Math.Abs(value - _progressWidth) < 0.01f) return;
                _progressWidth = value;
                OnPropertyChangedWithValue(value, nameof(ProgressWidth));
            }
        }
    }

    /// <summary>
    /// The drawing of one skill's tree for one hero, inside the window's scrollable tree panel: trunk, fill, current
    /// level, tier rows, milestones. The window replaces it (a new list item, so Gauntlet builds a new scrollable
    /// panel that starts at the bottom, level 0) when another skill or hero is shown, and updates it in place
    /// otherwise, so taking a perk or buying levels keeps the scroll position.
    /// </summary>
    internal sealed class SkillTreeCanvasVM : ViewModel
    {
        private float _treeHeight;
        private float _trunkHeight;
        private float _fillHeight;
        private float _notchOffset;
        private bool _showNotch;
        private float _levelOffset;
        private string _levelText;
        private float _masteryOffset;
        private bool _showMastery;
        private MBBindingList<SkillTreeTierVM> _tierRows;
        private MBBindingList<SkillTreeMarkVM> _marks;

        public SkillTreeCanvasVM(string key)
        {
            Key = key;
            TierRows = new MBBindingList<SkillTreeTierVM>();
            Marks = new MBBindingList<SkillTreeMarkVM>();
        }

        /// <summary>Hero and skill this drawing is for.</summary>
        public string Key { get; }

        public override void OnFinalize()
        {
            base.OnFinalize();
            foreach (var row in TierRows) row.OnFinalize();
        }

        /// <summary>Height of the scrolled content (the whole tree, root to cap).</summary>
        [DataSourceProperty]
        public float TreeHeight
        {
            get => _treeHeight;
            set
            {
                if (Math.Abs(value - _treeHeight) < 0.01f) return;
                _treeHeight = value;
                OnPropertyChangedWithValue(value, nameof(TreeHeight));
            }
        }

        /// <summary>Length of the trunk from level 0 to its top (pixels).</summary>
        [DataSourceProperty]
        public float TrunkHeight
        {
            get => _trunkHeight;
            set
            {
                if (Math.Abs(value - _trunkHeight) < 0.01f) return;
                _trunkHeight = value;
                OnPropertyChangedWithValue(value, nameof(TrunkHeight));
            }
        }

        /// <summary>Length of the trunk's fill: from level 0 up to the current level.</summary>
        [DataSourceProperty]
        public float FillHeight
        {
            get => _fillHeight;
            set
            {
                if (Math.Abs(value - _fillHeight) < 0.01f) return;
                _fillHeight = value;
                OnPropertyChangedWithValue(value, nameof(FillHeight));
            }
        }

        /// <summary>PositionYOffset of the notch across the trunk at the exact current level.</summary>
        [DataSourceProperty]
        public float NotchOffset
        {
            get => _notchOffset;
            set
            {
                if (Math.Abs(value - _notchOffset) < 0.01f) return;
                _notchOffset = value;
                OnPropertyChangedWithValue(value, nameof(NotchOffset));
            }
        }

        /// <summary>The notch shows (not across a node).</summary>
        [DataSourceProperty]
        public bool ShowNotch
        {
            get => _showNotch;
            set
            {
                if (value == _showNotch) return;
                _showNotch = value;
                OnPropertyChangedWithValue(value, nameof(ShowNotch));
            }
        }

        /// <summary>PositionYOffset of the "Level N" marker on the trunk (moved off the nodes when it would cover one).</summary>
        [DataSourceProperty]
        public float LevelOffset
        {
            get => _levelOffset;
            set
            {
                if (Math.Abs(value - _levelOffset) < 0.01f) return;
                _levelOffset = value;
                OnPropertyChangedWithValue(value, nameof(LevelOffset));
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

        /// <summary>PositionYOffset of the mastery caption (left of the trunk, halfway up the free stretch above the last tier).</summary>
        [DataSourceProperty]
        public float MasteryOffset
        {
            get => _masteryOffset;
            set
            {
                if (Math.Abs(value - _masteryOffset) < 0.01f) return;
                _masteryOffset = value;
                OnPropertyChangedWithValue(value, nameof(MasteryOffset));
            }
        }

        [DataSourceProperty]
        public bool ShowMastery
        {
            get => _showMastery;
            set
            {
                if (value == _showMastery) return;
                _showMastery = value;
                OnPropertyChangedWithValue(value, nameof(ShowMastery));
            }
        }

        [DataSourceProperty]
        public MBBindingList<SkillTreeTierVM> TierRows
        {
            get => _tierRows;
            set
            {
                if (value == _tierRows) return;
                _tierRows = value;
                OnPropertyChangedWithValue(value, nameof(TierRows));
            }
        }

        [DataSourceProperty]
        public MBBindingList<SkillTreeMarkVM> Marks
        {
            get => _marks;
            set
            {
                if (value == _marks) return;
                _marks = value;
                OnPropertyChangedWithValue(value, nameof(Marks));
            }
        }
    }

    /// <summary>
    /// A node of the tree at one perk tier: the required value on the trunk and the tier's perks on either side
    /// (vanilla pairs alternatives; a single perk sits on the left, a third or later perk of a modded tier is left out).
    /// </summary>
    internal sealed class SkillTreeTierVM : ViewModel
    {
        private float _offset;
        private float _rowHeight;
        private string _requiredText;
        private bool _isReached;
        private bool _isNext;
        private bool _hasRight;
        private bool _leftLinked;
        private bool _rightLinked;
        private SkillTreePerkVM _left;
        private SkillTreePerkVM _right;

        public SkillTreeTierVM(Action<PerkObject, long> pick)
        {
            Left = new SkillTreePerkVM(pick);
            Right = new SkillTreePerkVM(pick);
        }

        /// <summary>
        /// Places the row: <paramref name="centre"/> in pixels from the bottom of the tree, <paramref name="rowHeight"/>
        /// the height of its perk cards.
        /// </summary>
        public void Update(double centre, double rowHeight, int required, bool reached, bool isNext)
        {
            RowHeight = (float)rowHeight;
            Offset = (float)-(centre - rowHeight / 2);
            RequiredText = required.ToString(System.Globalization.CultureInfo.InvariantCulture);
            IsReached = reached;
            IsNext = isNext;
            HasRight = Right.IsShown;
            LeftLinked = Left.IsShown && Left.IsPicked;
            RightLinked = Right.IsShown && Right.IsPicked;
        }

        public override void OnFinalize()
        {
            base.OnFinalize();
            Left?.OnFinalize();
            Right?.OnFinalize();
        }

        /// <summary>PositionYOffset of the row (negative: up from the bottom of the tree).</summary>
        [DataSourceProperty]
        public float Offset
        {
            get => _offset;
            set
            {
                if (Math.Abs(value - _offset) < 0.01f) return;
                _offset = value;
                OnPropertyChangedWithValue(value, nameof(Offset));
            }
        }

        /// <summary>Height of the row: the height of its perk cards.</summary>
        [DataSourceProperty]
        public float RowHeight
        {
            get => _rowHeight;
            set
            {
                if (Math.Abs(value - _rowHeight) < 0.01f) return;
                _rowHeight = value;
                OnPropertyChangedWithValue(value, nameof(RowHeight));
            }
        }

        [DataSourceProperty]
        public string RequiredText
        {
            get => _requiredText;
            set
            {
                if (value == _requiredText) return;
                _requiredText = value;
                OnPropertyChangedWithValue(value, nameof(RequiredText));
            }
        }

        [DataSourceProperty]
        public bool IsReached
        {
            get => _isReached;
            set
            {
                if (value == _isReached) return;
                _isReached = value;
                OnPropertyChangedWithValue(value, nameof(IsReached));
                OnPropertyChangedWithValue(!value, nameof(IsNotReached));
            }
        }

        [DataSourceProperty]
        public bool IsNotReached => !_isReached;

        /// <summary>The next node the skill is heading for.</summary>
        [DataSourceProperty]
        public bool IsNext
        {
            get => _isNext;
            set
            {
                if (value == _isNext) return;
                _isNext = value;
                OnPropertyChangedWithValue(value, nameof(IsNext));
            }
        }

        [DataSourceProperty]
        public bool HasRight
        {
            get => _hasRight;
            set
            {
                if (value == _hasRight) return;
                _hasRight = value;
                OnPropertyChangedWithValue(value, nameof(HasRight));
            }
        }

        [DataSourceProperty]
        public bool LeftLinked
        {
            get => _leftLinked;
            set
            {
                if (value == _leftLinked) return;
                _leftLinked = value;
                OnPropertyChangedWithValue(value, nameof(LeftLinked));
            }
        }

        [DataSourceProperty]
        public bool RightLinked
        {
            get => _rightLinked;
            set
            {
                if (value == _rightLinked) return;
                _rightLinked = value;
                OnPropertyChangedWithValue(value, nameof(RightLinked));
            }
        }

        [DataSourceProperty]
        public SkillTreePerkVM Left
        {
            get => _left;
            set
            {
                if (value == _left) return;
                _left = value;
                OnPropertyChangedWithValue(value, nameof(Left));
            }
        }

        [DataSourceProperty]
        public SkillTreePerkVM Right
        {
            get => _right;
            set
            {
                if (value == _right) return;
                _right = value;
                OnPropertyChangedWithValue(value, nameof(Right));
            }
        }
    }

    /// <summary>
    /// A perk card: icon (the game's own perk sprite, category ui_characterdeveloper), name, state or button, and the
    /// game's own effect text written on the card (<see cref="SkillPerks.CardText"/>); hovering shows the game's full
    /// tooltip as well (CampaignUIHelper.GetPerkEffectText, as the character screen shows it). The button is "Take" for
    /// a free pick and "Also take (N XP)" for the second perk of a tier whose other perk is taken.
    /// </summary>
    internal sealed class SkillTreePerkVM : ViewModel
    {
        private readonly Action<PerkObject, long> _pick;
        private PerkObject _perk;
        private PerkState _state;
        private long _secondCost;
        private bool _isShown;
        private string _nameText;
        private string _stateText;
        private string _descriptionText;
        private string _iconSprite;
        private string _secondText;
        private bool _isPicked;
        private bool _isAvailable;
        private bool _isSecond;
        private bool _isLocked;
        private bool _isOtherChosen;
        private bool _showTake;
        private bool _canTake;
        private bool _showSecond;
        private bool _canTakeSecond;
        private bool _showState;
        private float _alpha = 1f;
        private float _descAlpha = 1f;
        private BasicTooltipViewModel _hint;

        public SkillTreePerkVM(Action<PerkObject, long> pick)
        {
            _pick = pick;
            Hint = new BasicTooltipViewModel(() => _perk == null
                ? new System.Collections.Generic.List<TooltipProperty>()
                : CampaignUIHelper.GetPerkEffectText(_perk, _state == PerkState.Picked));
        }

        public void Hide()
        {
            _perk = null;
            IsShown = false;
            ShowTake = CanTake = false;
            ShowSecond = CanTakeSecond = false;
        }

        /// <param name="perk">The perk (null hides the card).</param>
        /// <param name="state">Its state for the hero (with second perks: <see cref="PerkState.SecondAvailable"/>).</param>
        /// <param name="required">The tier's skill value.</param>
        /// <param name="canTake">This window may take perks for the hero now.</param>
        /// <param name="secondCost">Pool XP the perk costs as a second perk.</param>
        /// <param name="canPaySecond">This window may spend the pool and the pool holds <paramref name="secondCost"/>.</param>
        /// <param name="description">The effect text to write on the card.</param>
        public void Update(PerkObject perk, PerkState state, int required, bool canTake, long secondCost, bool canPaySecond, string description)
        {
            _perk = perk;
            _state = state;
            IsShown = perk != null;
            if (perk == null)
            {
                Hide();
                return;
            }

            _secondCost = state == PerkState.SecondAvailable ? secondCost : 0;
            NameText = perk.Name?.ToString() ?? perk.StringId;
            IconSprite = "SPPerks\\" + perk.StringId;
            DescriptionText = description ?? string.Empty;
            IsPicked = state == PerkState.Picked;
            IsAvailable = state == PerkState.Available;
            IsOtherChosen = state == PerkState.OtherChosen;
            IsLocked = state == PerkState.Locked || state == PerkState.NeedsEarlierPick;
            ShowTake = state == PerkState.Available;
            CanTake = canTake && state == PerkState.Available;
            ShowSecond = state == PerkState.SecondAvailable;
            CanTakeSecond = canTake && canPaySecond && state == PerkState.SecondAvailable && secondCost > 0;
            IsSecond = CanTakeSecond;
            SecondText = "Also take (" + SkillRequests.Xp(secondCost) + ")";
            ShowState = !ShowTake && !ShowSecond;
            switch (state)
            {
                case PerkState.Picked:
                    StateText = "Taken";
                    Alpha = DescAlpha = 1f;
                    break;
                case PerkState.Available:
                case PerkState.SecondAvailable:
                    StateText = string.Empty;
                    Alpha = DescAlpha = 1f;
                    break;
                case PerkState.NeedsEarlierPick:
                    StateText = "Take the tier below first";
                    Alpha = 0.85f;
                    DescAlpha = 0.9f;
                    break;
                case PerkState.OtherChosen:
                    StateText = "Other perk chosen";
                    Alpha = 0.5f;
                    DescAlpha = 0.7f;
                    break;
                default:
                    StateText = "Needs " + required.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    Alpha = 0.7f;
                    DescAlpha = 0.8f;
                    break;
            }
        }

        public void ExecuteTake()
        {
            if (_perk != null && CanTake) _pick?.Invoke(_perk, 0);
        }

        public void ExecuteTakeSecond()
        {
            if (_perk != null && CanTakeSecond && _secondCost > 0) _pick?.Invoke(_perk, _secondCost);
        }

        public override void OnFinalize()
        {
            base.OnFinalize();
            _hint?.OnFinalize();
        }

        [DataSourceProperty]
        public bool IsShown
        {
            get => _isShown;
            set
            {
                if (value == _isShown) return;
                _isShown = value;
                OnPropertyChangedWithValue(value, nameof(IsShown));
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
        public string StateText
        {
            get => _stateText;
            set
            {
                if (value == _stateText) return;
                _stateText = value;
                OnPropertyChangedWithValue(value, nameof(StateText));
            }
        }

        /// <summary>The state text shows (no button in the card's top row).</summary>
        [DataSourceProperty]
        public bool ShowState
        {
            get => _showState;
            set
            {
                if (value == _showState) return;
                _showState = value;
                OnPropertyChangedWithValue(value, nameof(ShowState));
            }
        }

        /// <summary>The game's effect texts of the perk, written on the card.</summary>
        [DataSourceProperty]
        public string DescriptionText
        {
            get => _descriptionText;
            set
            {
                if (value == _descriptionText) return;
                _descriptionText = value;
                OnPropertyChangedWithValue(value, nameof(DescriptionText));
            }
        }

        /// <summary>Label of the second-perk button: "Also take (635 XP)".</summary>
        [DataSourceProperty]
        public string SecondText
        {
            get => _secondText;
            set
            {
                if (value == _secondText) return;
                _secondText = value;
                OnPropertyChangedWithValue(value, nameof(SecondText));
            }
        }

        /// <summary>The other perk of the tier is taken and this one can be bought as well (button shows).</summary>
        [DataSourceProperty]
        public bool ShowSecond
        {
            get => _showSecond;
            set
            {
                if (value == _showSecond) return;
                _showSecond = value;
                OnPropertyChangedWithValue(value, nameof(ShowSecond));
            }
        }

        /// <summary>The second-perk button is active: allowed here and the pool pays.</summary>
        [DataSourceProperty]
        public bool CanTakeSecond
        {
            get => _canTakeSecond;
            set
            {
                if (value == _canTakeSecond) return;
                _canTakeSecond = value;
                OnPropertyChangedWithValue(value, nameof(CanTakeSecond));
            }
        }

        /// <summary>Highlights the card of a perk the pool can buy as a second perk.</summary>
        [DataSourceProperty]
        public bool IsSecond
        {
            get => _isSecond;
            set
            {
                if (value == _isSecond) return;
                _isSecond = value;
                OnPropertyChangedWithValue(value, nameof(IsSecond));
            }
        }

        /// <summary>Opacity of the effect text (kept readable on locked and closed perks).</summary>
        [DataSourceProperty]
        public float DescAlpha
        {
            get => _descAlpha;
            set
            {
                if (Math.Abs(value - _descAlpha) < 0.001f) return;
                _descAlpha = value;
                OnPropertyChangedWithValue(value, nameof(DescAlpha));
            }
        }

        /// <summary>The perk's sprite name ("SPPerks\" + id), as the game's character screen binds it.</summary>
        [DataSourceProperty]
        public string IconSprite
        {
            get => _iconSprite;
            set
            {
                if (value == _iconSprite) return;
                _iconSprite = value;
                OnPropertyChangedWithValue(value, nameof(IconSprite));
            }
        }

        [DataSourceProperty]
        public bool IsPicked
        {
            get => _isPicked;
            set
            {
                if (value == _isPicked) return;
                _isPicked = value;
                OnPropertyChangedWithValue(value, nameof(IsPicked));
            }
        }

        [DataSourceProperty]
        public bool IsAvailable
        {
            get => _isAvailable;
            set
            {
                if (value == _isAvailable) return;
                _isAvailable = value;
                OnPropertyChangedWithValue(value, nameof(IsAvailable));
            }
        }

        [DataSourceProperty]
        public bool IsLocked
        {
            get => _isLocked;
            set
            {
                if (value == _isLocked) return;
                _isLocked = value;
                OnPropertyChangedWithValue(value, nameof(IsLocked));
            }
        }

        [DataSourceProperty]
        public bool IsOtherChosen
        {
            get => _isOtherChosen;
            set
            {
                if (value == _isOtherChosen) return;
                _isOtherChosen = value;
                OnPropertyChangedWithValue(value, nameof(IsOtherChosen));
            }
        }

        [DataSourceProperty]
        public bool ShowTake
        {
            get => _showTake;
            set
            {
                if (value == _showTake) return;
                _showTake = value;
                OnPropertyChangedWithValue(value, nameof(ShowTake));
            }
        }

        [DataSourceProperty]
        public bool CanTake
        {
            get => _canTake;
            set
            {
                if (value == _canTake) return;
                _canTake = value;
                OnPropertyChangedWithValue(value, nameof(CanTake));
            }
        }

        [DataSourceProperty]
        public float Alpha
        {
            get => _alpha;
            set
            {
                if (Math.Abs(value - _alpha) < 0.001f) return;
                _alpha = value;
                OnPropertyChangedWithValue(value, nameof(Alpha));
            }
        }

        [DataSourceProperty]
        public BasicTooltipViewModel Hint
        {
            get => _hint;
            set
            {
                if (value == _hint) return;
                _hint = value;
                OnPropertyChangedWithValue(value, nameof(Hint));
            }
        }
    }

    /// <summary>A milestone of the mastery stretch (or the cap) on the trunk: a tick across it and a label beside it.</summary>
    internal sealed class SkillTreeMarkVM : ViewModel
    {
        private float _offset;
        private string _valueText;
        private bool _showReachedLabel;
        private bool _showPendingLabel;
        private bool _showTick;

        public void Update(double centre, int value, bool isCap, bool showLabel, bool showTick, bool reached)
        {
            Offset = (float)-(centre - SkillTreeVM.MarkHeight / 2);
            ValueText = value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + (isCap ? "  (level cap)" : string.Empty);
            ShowReachedLabel = showLabel && reached;
            ShowPendingLabel = showLabel && !reached;
            ShowTick = showTick;
        }

        [DataSourceProperty]
        public float Offset
        {
            get => _offset;
            set
            {
                if (Math.Abs(value - _offset) < 0.01f) return;
                _offset = value;
                OnPropertyChangedWithValue(value, nameof(Offset));
            }
        }

        [DataSourceProperty]
        public string ValueText
        {
            get => _valueText;
            set
            {
                if (value == _valueText) return;
                _valueText = value;
                OnPropertyChangedWithValue(value, nameof(ValueText));
            }
        }

        /// <summary>The label shows, in the reached colour.</summary>
        [DataSourceProperty]
        public bool ShowReachedLabel
        {
            get => _showReachedLabel;
            set
            {
                if (value == _showReachedLabel) return;
                _showReachedLabel = value;
                OnPropertyChangedWithValue(value, nameof(ShowReachedLabel));
            }
        }

        /// <summary>The label shows, in the not-reached colour.</summary>
        [DataSourceProperty]
        public bool ShowPendingLabel
        {
            get => _showPendingLabel;
            set
            {
                if (value == _showPendingLabel) return;
                _showPendingLabel = value;
                OnPropertyChangedWithValue(value, nameof(ShowPendingLabel));
            }
        }

        [DataSourceProperty]
        public bool ShowTick
        {
            get => _showTick;
            set
            {
                if (value == _showTick) return;
                _showTick = value;
                OnPropertyChangedWithValue(value, nameof(ShowTick));
            }
        }

    }
}
