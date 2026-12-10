using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace ScarcityAndSteel.Tests.Infrastructure
{
    /// <summary>
    /// Mission.AfterStart calls every behaviour's OnBehaviorInitialize first and only then the modules'
    /// OnMissionBehaviorInitialize, where this mod adds its mission logics; Mission.AddMissionBehavior doesn't call it
    /// either. A logic of ours that set itself up in OnBehaviorInitialize was never set up (this once left the cavalry's
    /// full-gallop flags, the control-group presets in battle and the horse-crash test off). EarlyStart runs for every
    /// behaviour after the modules have added theirs. These tests read the mod's source, because the game-facing
    /// assembly can't be loaded without the game.
    /// </summary>
    public class MissionLogicStartTests
    {
        private static readonly Regex Override = new Regex(@"\boverride\s+void\s+OnBehaviorInitialize\s*\(");

        [Fact]
        public void No_mission_logic_of_ours_sets_itself_up_in_OnBehaviorInitialize()
        {
            var files = Directory.GetFiles(ModSource(), "*.cs", SearchOption.AllDirectories);
            Assert.True(files.Length > 50, "Expected the mod's source files; found " + files.Length + ".");
            var offenders = files.Where(f => Override.IsMatch(WithoutComments(File.ReadAllText(f))))
                .Select(Path.GetFileName).ToList();
            Assert.True(offenders.Count == 0,
                "OnBehaviorInitialize never runs for a logic added in OnMissionBehaviorInitialize; use EarlyStart: " +
                string.Join(", ", offenders));
        }

        [Fact]
        public void The_logics_that_need_a_setup_have_it_in_EarlyStart()
        {
            var source = ModSource();
            foreach (var file in new[]
                     {
                         Path.Combine("Features", "Cavalry", "CavalryMissionLogic.cs"),
                         Path.Combine("Features", "Cavalry", "HorseCrashLogic.cs"),
                         Path.Combine("Features", "ControlGroups", "ControlGroupMissionLogic.cs"),
                         Path.Combine("Features", "Siege", "SiegeDefenceMissionLogic.cs"),
                     })
            {
                var code = WithoutComments(File.ReadAllText(Path.Combine(source, file)));
                Assert.True(Regex.IsMatch(code, @"\boverride\s+void\s+EarlyStart\s*\(\s*\)"), file + " has no EarlyStart.");
            }
        }

        private static string WithoutComments(string code)
            => Regex.Replace(Regex.Replace(code, @"/\*.*?\*/", string.Empty, RegexOptions.Singleline), @"//[^\r\n]*", string.Empty);

        private static string ModSource()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "ScarcityAndSteel.sln")))
                    return Path.Combine(dir.FullName, "src", "ScarcityAndSteel");
            }

            throw new InvalidOperationException("ScarcityAndSteel.sln wasn't found above " + AppContext.BaseDirectory
                                                + "; these tests read the mod's source.");
        }
    }
}
