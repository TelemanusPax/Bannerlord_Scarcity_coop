using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Xunit;

namespace ScarcityAndSteel.Tests.Coop
{
    /// <summary>
    /// Harmony applies the mod's patch classes once, at module load (FeatureHost.Load in OnSubModuleLoad), before anyone
    /// can host or join a Coop session. A Prepare gate that reads the session role is false then in every player's game,
    /// so its patch would stay off for the whole run (this once switched off the Coop chat hooks). These tests read the
    /// mod's source, because the game-facing assembly can't be loaded without the game.
    /// </summary>
    public class PatchGateTests
    {
        private static readonly string[] RoleMembers =
        {
            "NetworkRole.CoopActive", "NetworkRole.IsCoopServer", "NetworkRole.IsCoopClient", "NetworkRole.IsAuthority",
            "NetworkRole.HasLocalPlayer", "NetworkRole.Name", "NetworkRole.CoopState",
        };

        private static readonly Regex Declaration = new Regex(@"\bbool\s+(Prepare\w*)\s*\(");

        [Fact]
        public void No_Prepare_gate_reads_the_Coop_session_role()
        {
            var gates = PrepareMethods();
            Assert.True(gates.Count >= 5, "Expected the mod's Prepare methods in its source; found " + gates.Count + ".");
            var readers = gates.Where(g => RoleMembers.Any(m => g.Body.Contains(m))).Select(g => g.Name).ToList();
            Assert.True(readers.Count == 0, "Prepare methods that read the session role: " + string.Join(", ", readers));
        }

        [Fact]
        public void The_Coop_hook_gates_ask_whether_Coop_is_loaded()
        {
            var gates = PrepareMethods()
                .Where(g => g.Name.StartsWith("CoopChat.", StringComparison.Ordinal)
                            || g.Name.StartsWith("CoopRecruitFeePatch.", StringComparison.Ordinal))
                .ToList();
            Assert.Equal(5, gates.Count);
            Assert.All(gates, g => Assert.Contains("NetworkRole.CoopEnabled", g.Body));
        }

        private sealed class Gate
        {
            public string Name = string.Empty;
            public string Body = string.Empty;
        }

        private static List<Gate> PrepareMethods()
        {
            var gates = new List<Gate>();
            var sep = Path.DirectorySeparatorChar.ToString();
            foreach (var file in Directory.EnumerateFiles(ModSource(), "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains(sep + "obj" + sep) || file.Contains(sep + "bin" + sep)) continue;
                var text = File.ReadAllText(file);
                foreach (Match match in Declaration.Matches(text))
                {
                    var body = BodyAfter(text, match.Index + match.Length - 1);
                    if (body == null) continue;
                    gates.Add(new Gate
                    {
                        Name = Path.GetFileNameWithoutExtension(file) + "." + match.Groups[1].Value,
                        Body = WithoutComments(body),
                    });
                }
            }

            return gates;
        }

        /// <summary>The body after the parameter list that opens at <paramref name="open"/>: an expression or a block.</summary>
        private static string BodyAfter(string text, int open)
        {
            var i = Closing(text, open, '(', ')');
            if (i < 0) return null;
            i++;
            while (i < text.Length && char.IsWhiteSpace(text[i])) i++;
            if (i + 1 < text.Length && text[i] == '=' && text[i + 1] == '>')
            {
                var end = text.IndexOf(';', i);
                return end < 0 ? null : text.Substring(i, end - i);
            }

            if (i < text.Length && text[i] == '{')
            {
                var end = Closing(text, i, '{', '}');
                return end < 0 ? null : text.Substring(i, end - i + 1);
            }

            return null;
        }

        private static int Closing(string text, int open, char opening, char closing)
        {
            var depth = 0;
            for (var i = open; i < text.Length; i++)
            {
                if (text[i] == opening) depth++;
                else if (text[i] == closing && --depth == 0) return i;
            }

            return -1;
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
