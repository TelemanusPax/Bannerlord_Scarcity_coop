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
        internal const float ProgressBarWidth = 300f;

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
    /// A node of the tree at one perk tier: the required value on the trunk and the tier's perks on either side
    /// (vanilla pairs alternatives; a single perk sits on the left, a third or later perk of a modded tier is left out).
    /// </summary>
    internal sealed class SkillTreeTierVM : ViewModel
    {
        private float _offset;
        private string _requiredText;
        private bool _isReached;
        private bool _isNext;
        private bool _hasRight;
        private bool _leftLinked;
        private bool _rightLinked;
        private SkillTreePerkVM _left;
        private SkillTreePerkVM _right;

        public SkillTreeTierVM(Action<PerkObject> pick)
        {
            Left = new SkillTreePerkVM(pick);
            Right = new SkillTreePerkVM(pick);
        }

        /// <summary>Places the row: <paramref name="centre"/> in pixels from the bottom of the tree area.</summary>
        public void Update(double centre, int required, bool reached, bool isNext)
        {
            Offset = (float)-(centre - SkillTreeVM.RowHeight / 2);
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

        /// <summary>PositionYOffset of the row (negative: up from the bottom of the tree area).</summary>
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
    /// A perk card: icon (the game's own perk sprite, category ui_characterdeveloper), name, state, the game's own
    /// effect text on hover (CampaignUIHelper.GetPerkEffectText, as the character screen shows it) and a Take button.
    /// </summary>
    internal sealed class SkillTreePerkVM : ViewModel
    {
        private readonly Action<PerkObject> _pick;
        private PerkObject _perk;
        private PerkState _state;
        private bool _isShown;
        private string _nameText;
        private string _stateText;
        private string _iconSprite;
        private bool _isPicked;
        private bool _isAvailable;
        private bool _isLocked;
        private bool _isOtherChosen;
        private bool _showTake;
        private bool _canTake;
        private float _alpha = 1f;
        private BasicTooltipViewModel _hint;

        public SkillTreePerkVM(Action<PerkObject> pick)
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
            ShowTake = false;
            CanTake = false;
        }

        public void Update(PerkObject perk, PerkState state, int required, bool canTake)
        {
            _perk = perk;
            _state = state;
            IsShown = perk != null;
            if (perk == null)
            {
                ShowTake = false;
                CanTake = false;
                return;
            }

            NameText = perk.Name?.ToString() ?? perk.StringId;
            IconSprite = "SPPerks\\" + perk.StringId;
            IsPicked = state == PerkState.Picked;
            IsAvailable = state == PerkState.Available;
            IsOtherChosen = state == PerkState.OtherChosen;
            IsLocked = state == PerkState.Locked || state == PerkState.NeedsEarlierPick;
            ShowTake = state == PerkState.Available;
            CanTake = canTake && state == PerkState.Available;
            switch (state)
            {
                case PerkState.Picked:
                    StateText = "Taken";
                    Alpha = 1f;
                    break;
                case PerkState.Available:
                    StateText = "Ready to take";
                    Alpha = 1f;
                    break;
                case PerkState.NeedsEarlierPick:
                    StateText = "Take a perk of the tier below first";
                    Alpha = 0.85f;
                    break;
                case PerkState.OtherChosen:
                    StateText = "The other perk was chosen";
                    Alpha = 0.45f;
                    break;
                default:
                    StateText = "Needs " + required.ToString(System.Globalization.CultureInfo.InvariantCulture);
                    Alpha = 0.7f;
                    break;
            }
        }

        public void ExecuteTake()
        {
            if (_perk != null && CanTake) _pick?.Invoke(_perk);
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

    /// <summary>A milestone of the mastery stretch (or the cap) on the trunk.</summary>
    internal sealed class SkillTreeMarkVM : ViewModel
    {
        private float _offset;
        private string _valueText;
        private bool _showLabel;
        private bool _showTick;
        private bool _isReached;
        private bool _isCap;

        public void Update(double centre, int value, bool isCap, bool showLabel, bool showTick, bool reached)
        {
            Offset = (float)-(centre - SkillTreeVM.MarkHeight / 2);
            ValueText = value.ToString("N0", System.Globalization.CultureInfo.InvariantCulture) + (isCap ? "  max" : string.Empty);
            IsCap = isCap;
            ShowLabel = showLabel;
            ShowTick = showTick;
            IsReached = reached;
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

        [DataSourceProperty]
        public bool ShowLabel
        {
            get => _showLabel;
            set
            {
                if (value == _showLabel) return;
                _showLabel = value;
                OnPropertyChangedWithValue(value, nameof(ShowLabel));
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

        [DataSourceProperty]
        public bool IsCap
        {
            get => _isCap;
            set
            {
                if (value == _isCap) return;
                _isCap = value;
                OnPropertyChangedWithValue(value, nameof(IsCap));
            }
        }
    }
}
