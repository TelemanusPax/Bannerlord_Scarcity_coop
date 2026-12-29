using System;
using HarmonyLib;
using SandBox.GauntletUI;
using ScarcityAndSteel.Core.Characters;
using ScarcityAndSteel.Core.Settings;
using ScarcityAndSteel.Features.Recruitment;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.ViewModelCollection.ClanManagement;
using TaleWorlds.Core;
using TaleWorlds.Engine.GauntletUI;
using TaleWorlds.GauntletUI.BaseTypes;
using TaleWorlds.InputSystem;
using TaleWorlds.Library;
using TaleWorlds.Localization;
using TaleWorlds.ScreenSystem;

namespace ScarcityAndSteel.Features.Characters
{
    /// <summary>
    /// "Rename", "Edit appearance" (and "Change age") right of the selected member on the Clan screen's Members page, and a
    /// click on the member's name in the game's own page. Its own small mouse-only layer (movie SnsClanMember), like
    /// <see cref="FiefRecruitingPanel"/>'s on the Fiefs page.
    /// </summary>
    internal static class ClanMemberPanel
    {
        public const string MovieName = "SnsClanMember";
        private const string LayerName = "ScarcityAndSteelClanMember";
        private const int LayerOrder = 50;

        private static readonly System.Reflection.FieldInfo ScreenLayer = AccessTools.Field(typeof(GauntletClanScreen), "_gauntletLayer");

        private static ScreenBase _screen;
        private static GauntletLayer _layer;
        private static GauntletMovieIdentifier _movie;
        private static ClanMemberVM _viewModel;
        private static bool _failed;
        private static Hero _hero;
        private static string _face;
        private static bool _pressedOnName;

        internal static ClanMemberVM ViewModel => _viewModel;

        public static void Tick()
        {
            if (_layer == null && _failed) return;
            try
            {
                var top = ScreenManager.TopScreen;
                var clanScreen = Wanted(top);
                if (_layer != null && (clanScreen == null || top != _screen || _screen.IsFinalized || !_screen.HasLayer(_layer))) Remove();
                if (clanScreen == null) return;
                if (_layer == null) Show(top);
                Update(clanScreen);
            }
            catch (Exception ex)
            {
                // A broken panel must not cost the Clan screen: drop it until the next campaign.
                _failed = true;
                Log.Error(CharacterRenameFeature.FeatureId, ex, "members page panel");
                Remove();
            }
        }

        public static void Reset()
        {
            Remove();
            _failed = false;
        }

        private static ClanManagementVM Wanted(ScreenBase top)
        {
            if (!(top is GauntletClanScreen) || top.IsFinalized || Campaign.Current == null || Hero.MainHero?.Clan == null) return null;
            if (!Settings.On(K.CharactersRename) && !Settings.On(K.CharactersAppearance) && !Settings.On(K.CharactersAge)) return null;
            var clanScreen = FiefRecruitingPanel.ClanScreenOf(top);
            return clanScreen != null && clanScreen.IsMembersSelected ? clanScreen : null;
        }

        private static void Update(ClanManagementVM clanScreen)
        {
            var member = clanScreen.ClanMembers?.CurrentSelectedMember;
            var hero = member?.GetHero();
            var free = (clanScreen.CardSelectionPopup == null || !clanScreen.CardSelectionPopup.IsVisible) && OverlayHost.Current == null &&
                       !InformationManager.IsAnyInquiryActive();
            _viewModel.Update(hero, free);
            if (hero == null) return;

            // The page keeps the name and figure it was opened with; the authority's answer comes a moment later in co-op.
            var name = hero.Name?.ToString();
            if (!string.IsNullOrEmpty(name) && member.Name != name) member.Name = name;
            var face = FaceWatch.Of(hero);
            if (hero == _hero && face != _face) member.UpdateProperties();
            _hero = hero;
            _face = face;

            if (free) TickNameClick(hero);
            else _pressedOnName = false;
        }

        /// <summary>A click (pressed and released) on the name in the game's own page.</summary>
        private static void TickNameClick(Hero hero)
        {
            var pressed = Input.IsKeyPressed(InputKey.LeftMouseButton);
            var released = Input.IsKeyReleased(InputKey.LeftMouseButton);
            if (!pressed && !released) return;
            var over = IsOverName();
            if (pressed) _pressedOnName = over;
            if (!released) return;
            var clicked = _pressedOnName && over;
            _pressedOnName = false;
            if (clicked && CanRename(hero)) AskName(hero);
        }

        internal static Widget NameWidget()
        {
            var root = (ScreenLayer?.GetValue(_screen) as GauntletLayer)?.UIContext?.Root;
            var parent = root?.FindChild("HeroNameParent", true);
            return parent == null || !parent.IsRecursivelyVisible() || parent.ChildCount == 0 ? null : parent.GetChild(0);
        }

        private static bool IsOverName()
        {
            var name = NameWidget();
            if (name == null) return false;
            var box = name.AreaRect.GetBoundingBox();
            var mouse = Input.MousePositionPixel;
            return mouse.X >= box.X && mouse.Y >= box.Y && mouse.X <= box.X2 && mouse.Y <= box.Y2;
        }

        internal static bool CanRename(Hero hero) => Settings.On(K.CharactersRename) && CharacterEdits.Refusal(Hero.MainHero, hero) == null;

        internal static bool CanEdit(Hero hero)
            => Settings.On(K.CharactersAppearance) && CharacterEdits.IsGrown(hero) && CharacterEdits.Refusal(Hero.MainHero, hero) == null;

        internal static bool CanAge(Hero hero)
            => Settings.On(K.CharactersAge) && CharacterEdits.IsGrown(hero) && CharacterEdits.Refusal(Hero.MainHero, hero) == null;

        internal static void AskName(Hero hero)
        {
            InformationManager.ShowTextInquiry(new TextInquiryData(CharacterEdits.Text("sns_char_rename_title", "Change name"),
                string.Empty, true, true, GameTexts.FindText("str_done").ToString(), GameTexts.FindText("str_cancel").ToString(),
                name => Send(CharacterEdits.TopicName, hero, CharacterName.Clean(name)), null, false,
                name => Tuple.Create(CharacterName.IsUsable(CharacterName.Clean(name)),
                    new TextObject("{=sns_char_name_rule}A name needs a letter and at most {MAX} characters.").SetTextVariable("MAX", CharacterName.MaxLength).ToString()),
                "", hero.Name?.ToString() ?? string.Empty));
        }

        internal static void AskAge(Hero hero)
        {
            InformationManager.ShowTextInquiry(new TextInquiryData(CharacterEdits.Text("sns_char_age_title", "Change age"),
                CharacterEdits.AgeRange, true, true, GameTexts.FindText("str_done").ToString(), GameTexts.FindText("str_cancel").ToString(),
                age => Send(CharacterEdits.TopicAge, hero, age.Trim()), null, false,
                age => Tuple.Create(CharacterEdits.TryAge(age, out _), CharacterEdits.AgeRange), "", ((int)hero.Age).ToString()));
        }

        private static void Send(string topic, Hero hero, string body)
        {
            var problem = SnsNet.Send(topic, hero.StringId, body);
            if (problem != null) InformationManager.DisplayMessage(new InformationMessage(problem, Colors.Red));
        }

        private static void Show(ScreenBase screen)
        {
            var layer = new GauntletLayer(LayerName, LayerOrder);
            var viewModel = new ClanMemberVM();
            var movie = layer.LoadMovie(MovieName, viewModel);
            layer.InputRestrictions.SetInputRestrictions(true, InputUsageMask.Mouse);
            screen.AddLayer(layer);
            _screen = screen;
            _layer = layer;
            _movie = movie;
            _viewModel = viewModel;
        }

        private static void Remove()
        {
            var layer = _layer;
            var screen = _screen;
            var movie = _movie;
            var viewModel = _viewModel;
            _layer = null;
            _screen = null;
            _movie = null;
            _viewModel = null;
            _hero = null;
            _face = null;
            _pressedOnName = false;
            if (layer == null) return;
            try
            {
                layer.InputRestrictions.ResetInputRestrictions();
                if (movie != null) layer.ReleaseMovie(movie);
                if (screen != null && !screen.IsFinalized && screen.HasLayer(layer)) screen.RemoveLayer(layer);
                viewModel?.OnFinalize();
            }
            catch (Exception ex)
            {
                Log.Debug("Members page panel: removing it: " + ex.Message);
            }
        }
    }

    /// <summary>Data source of SnsClanMember.xml.</summary>
    internal sealed class ClanMemberVM : ViewModel
    {
        private Hero _hero;
        private string _nameText = string.Empty;
        private bool _isShown;
        private bool _canRename;
        private bool _canEdit;
        private bool _canAge;

        internal void Update(Hero hero, bool free)
        {
            _hero = hero;
            CanRename = ClanMemberPanel.CanRename(hero);
            CanEdit = ClanMemberPanel.CanEdit(hero);
            CanAge = ClanMemberPanel.CanAge(hero);
            NameText = hero?.Name?.ToString() ?? string.Empty;
            IsShown = free && (CanRename || CanEdit || CanAge);
        }

        public void ExecuteRename()
        {
            var hero = _hero;
            if (hero != null && CanRename) ClanMemberPanel.AskName(hero);
        }

        public void ExecuteEdit()
        {
            var hero = _hero;
            if (hero != null && CanEdit) ModScreens.Defer(() => SnsAppearanceState.Open(hero)); // next frame, outside this layer's click
        }

        public void ExecuteAge()
        {
            var hero = _hero;
            if (hero != null && CanAge) ClanMemberPanel.AskAge(hero);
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
        public bool CanRename
        {
            get => _canRename;
            set
            {
                if (value == _canRename) return;
                _canRename = value;
                OnPropertyChangedWithValue(value, nameof(CanRename));
            }
        }

        [DataSourceProperty]
        public bool CanEdit
        {
            get => _canEdit;
            set
            {
                if (value == _canEdit) return;
                _canEdit = value;
                OnPropertyChangedWithValue(value, nameof(CanEdit));
            }
        }

        [DataSourceProperty]
        public bool CanAge
        {
            get => _canAge;
            set
            {
                if (value == _canAge) return;
                _canAge = value;
                OnPropertyChangedWithValue(value, nameof(CanAge));
            }
        }

        [DataSourceProperty]
        public string RenameText => CharacterEdits.Text("sns_char_rename", "Rename");

        [DataSourceProperty]
        public string EditText => CharacterEdits.Text("sns_char_edit", "Edit appearance");

        [DataSourceProperty]
        public string AgeText => CharacterEdits.Text("sns_char_age", "Change age");
    }
}
