using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ScarcityAndSteel.Features.Governance;
using ScarcityAndSteel.Features.SettingsUi;
using ScarcityAndSteel.Infrastructure;
using TaleWorlds.CampaignSystem;
using TaleWorlds.CampaignSystem.Settlements;

namespace ScarcityAndSteel.Features.DevAutotest
{
    /// <summary>
    /// /sns_autotest_ui: before the day soak, opens the mod's windows one after another on the campaign map (the
    /// Governance window's settlement and realm pages, the skill tree) and saves a screenshot of each next to the log
    /// (sns_ui_*.png), so a run shows the layouts without anyone clicking. A window
    /// that fails to open logs an error, which fails the run like any other.
    /// </summary>
    internal sealed class AutotestUiShots
    {
        private const double ShotSettleSeconds = 1.5;

        private readonly List<Step> _steps = new List<Step>();
        private readonly List<string> _saved = new List<string>();
        private readonly string _folder;
        private int _index;
        private int _stage;
        private DateTime _nextUtc;

        public AutotestUiShots(string folder)
        {
            _folder = folder;
            var settlement = PickTown();
            Add("governance_settlement", () => GovernancePanels.Open(settlement), 4, true);
            Add("governance_realm", () => (OverlayHost.Current as GovernanceVM)?.ExecuteShowRealm(), 2.5, true);
            Add("governance_close", OverlayHost.Close, 1, false);
            Add("skill_tree", () => Skills.SkillTreeScreen.Open(null, false), 4, true);
            Add("skill_tree_close", OverlayHost.Close, 1, false);
            Log.Info("[autotest] UI shots: " + _steps.Count + " step(s) in " + (settlement?.Name?.ToString() ?? "no town") + ", saving to " + folder);
        }

        public bool IsDone => _index >= _steps.Count;

        public string Summary => _saved.Count == 0 ? "no screenshots saved" : _saved.Count + " screenshot(s): " + string.Join(", ", _saved);

        /// <summary>Act, wait for the window to draw, take the shot, wait for the file, next step.</summary>
        public void Tick()
        {
            if (IsDone) return;
            var step = _steps[_index];
            var now = DateTime.UtcNow;
            switch (_stage)
            {
                case 0:
                    try
                    {
                        step.Act?.Invoke();
                    }
                    catch (Exception ex)
                    {
                        Log.Error("dev.autotest", ex, "UI step " + step.Name);
                    }

                    _nextUtc = now.AddSeconds(step.WaitSeconds);
                    _stage = 1;
                    return;
                case 1:
                    if (now < _nextUtc) return;
                    if (step.Shot) Shoot(step.Name);
                    _nextUtc = now.AddSeconds(step.Shot ? ShotSettleSeconds : 0);
                    _stage = 2;
                    return;
                default:
                    if (now < _nextUtc) return;
                    _index++;
                    _stage = 0;
                    return;
            }
        }

        private void Add(string name, Action act, double waitSeconds, bool shot)
            => _steps.Add(new Step { Name = name, Act = act, WaitSeconds = waitSeconds, Shot = shot });

        private void Shoot(string name)
        {
            try
            {
                var path = Path.Combine(_folder, "sns_ui_" + name + ".png");
                if (File.Exists(path)) File.Delete(path);
                TaleWorlds.Engine.Utilities.TakeScreenshot(path);
                _saved.Add(path);
                Log.Info("[autotest] UI shot " + name + ": " + path + " (window open: " + (OverlayHost.MovieName ?? "none") + ")");
            }
            catch (Exception ex)
            {
                Log.Error("dev.autotest", ex, "screenshot " + name);
            }
        }

        /// <summary>A well-known town held by a realm, so every section has something to show.</summary>
        private static Settlement PickTown()
        {
            var towns = Town.AllTowns.Where(t => t?.Settlement != null && t.OwnerClan?.Kingdom != null).ToList();
            return (towns.FirstOrDefault(t => string.Equals(t.Name?.ToString(), "Pravend", StringComparison.Ordinal)) ??
                    towns.OrderBy(t => t.Settlement.StringId, StringComparer.Ordinal).FirstOrDefault())?.Settlement;
        }

        private sealed class Step
        {
            public string Name;
            public Action Act;
            public double WaitSeconds;
            public bool Shot;
        }
    }
}
