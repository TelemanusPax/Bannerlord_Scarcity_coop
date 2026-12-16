using System;
using System.Linq;
using System.Text;
using ScarcityAndSteel.Setup.Core;
using Xunit;

namespace ScarcityAndSteel.Tests.Setup
{
    /// <summary>The file list of TAOM's makers: what setup reads from it and what it refuses.</summary>
    public class TaomBuildTests
    {
        private const string A = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
        private const string B = "BBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBBB";

        private static byte[] List(params string[] files) => Encoding.UTF8.GetBytes(
            "{\"version\":\"2026-12-15-232246\",\"channel\":\"public\",\"releaseDate\":\"2026-12-15T23:23:38.7475852+00:00\",\"files\":[" +
            string.Join(",", files) + "],\"releaseNotes\":\"\",\"totalSize\":1}");

        private static string File(string path, string sha = A, string size = "5") =>
            "{\"path\":\"" + path.Replace("\\", "\\\\") + "\",\"size\":" + size + ",\"sha256\":\"" + sha + "\",\"delta\":null}";

        [Fact]
        public void The_list_gives_every_file_with_its_size_and_checksum()
        {
            var build = TaomBuild.Parse(List(File("Modules/TAOM/SubModule.xml"), File("Modules/TAOM_Map/AssetPackages/big one.tpac", B, "4221225472")));
            Assert.Equal("2026-12-15-232246", build.Id);
            Assert.Equal("15 December 2026", build.Published);
            Assert.Equal(new[] { "TAOM", "TAOM_Map" }, build.Files.Select(f => f.Module));
            Assert.Equal(4221225477, build.Bytes);
            Assert.True(build.Files[0].IsModuleFile);
            Assert.False(build.Files[1].IsModuleFile);
            Assert.False(build.Files[1].IsShaderSource);
            Assert.True(new TaomFile("Modules/TAOM/Shaders/Sources/taom_deformer_bow.rs", 1, "x").IsShaderSource);
            Assert.False(new TaomFile("Modules/TAOM/ModuleData/orders.xml", 1, "x").IsShaderSource);
            Assert.Equal(B.ToLowerInvariant(), build.Files[1].Sha256);
        }

        [Fact]
        public void Two_lists_of_the_same_files_have_the_same_fingerprint_whatever_their_order()
        {
            string one = File("Modules/TAOM/SubModule.xml"), two = File("Modules/TAOM/bin/TAOM.dll", B);
            string fingerprint = TaomBuild.Parse(List(one, two)).Fingerprint;
            Assert.Equal(fingerprint, TaomBuild.Parse(List(two, one)).Fingerprint);
            Assert.NotEqual(fingerprint, TaomBuild.Parse(List(one, File("Modules/TAOM/bin/TAOM.dll"))).Fingerprint);
            Assert.NotEqual(fingerprint, TaomBuild.Parse(List(one)).Fingerprint);
            Assert.Equal(64, TaomPins.BuildFingerprint.Length);
        }

        [Theory]
        [InlineData("Modules/TAOM/SubModule.xml", true)]
        [InlineData("Modules/TAOM/ModuleData/Languages/BR/a b.xml", true)]
        [InlineData("Modules/TAOM/../Native/SubModule.xml", false)]
        [InlineData("Modules/TAOM/./x.xml", false)]
        [InlineData("Modules/TAOM//x.xml", false)]
        [InlineData("/Modules/TAOM/x.xml", false)]
        [InlineData("Modules/TAOM", false)]
        [InlineData("Modules/x.xml", false)]
        [InlineData("bin/Win64_Shipping_Client/x.dll", false)]
        [InlineData("C:/Windows/x.dll", false)]
        [InlineData("Modules\\TAOM\\x.xml", false)]
        [InlineData("Modules/TAOM/x.xml:stream", false)]
        [InlineData("Modules/TAOM/nul.txt", false)]
        [InlineData("Modules/TAOM/com1", false)]
        [InlineData("Modules/TAOM/x.xml ", false)]
        [InlineData("Modules/TAOM./x.xml", false)]
        [InlineData("", false)]
        public void A_list_with_a_path_that_leaves_its_module_is_refused(string path, bool taken)
        {
            Assert.Equal(taken, TaomBuild.IsModulePath(path));
            if (taken) Assert.Single(TaomBuild.Parse(List(File(path))).Files);
            else Assert.Throws<FormatException>(() => TaomBuild.Parse(List(File("Modules/TAOM/SubModule.xml"), File(path))));
        }

        [Theory]
        [InlineData("Bannerlord.Harmony")]
        [InlineData("DualWield")]
        [InlineData("Native")]
        [InlineData("SANDBO~1")]
        [InlineData("Coop")]
        [InlineData("ScarcityAndSteel")]
        [InlineData("TAOM.CoopCompat")]
        public void Files_of_other_modules_are_none_of_setups_business(string module)
        {
            string own = File("Modules/TAOM/SubModule.xml"), other = File("Modules/" + module + "/SubModule.xml", B);
            var build = TaomBuild.Parse(List(own, other));
            Assert.Equal("TAOM", build.Files.Single().Module);
            Assert.NotEqual(TaomBuild.Parse(List(own)).Fingerprint, build.Fingerprint); // it is another build all the same
            Assert.Throws<FormatException>(() => TaomBuild.Parse(List(other)));
        }

        [Fact]
        public void A_build_fits_this_setup_when_it_is_for_its_game_and_needs_nothing_else()
        {
            string[] own = TaomPins.Modules.Select(id => File("Modules/" + id + "/SubModule.xml")).ToArray();
            var build = TaomBuild.Parse(List(own));
            Assert.Null(build.WhyNot(new ModuleInfo { MadeFor = Pins.GameVersion + ".*", Needs = new[] { "native", "Sandbox", "TAOM.Dependencies" } }));
            Assert.Null(build.WhyNot(new ModuleInfo()));
            Assert.Equal("which is made for Bannerlord v9.0.1", build.WhyNot(new ModuleInfo { MadeFor = "v9.0.1.*" }));
            Assert.Equal("which needs BirthAndDeath too", build.WhyNot(new ModuleInfo { Needs = new[] { "Native", "BirthAndDeath" } }));
            Assert.Equal("which has no TAOM_Map any more", TaomBuild.Parse(List(own.Where(f => !f.Contains("TAOM_Map")).ToArray())).WhyNot(new ModuleInfo()));
        }

        [Fact]
        public void Anything_else_is_not_a_list()
        {
            foreach (var text in new[]
                     {
                         "", "<html></html>", "{}", "[]", "null", "{\"version\":\"1\",\"files\":[]}", "{\"files\":[" + File("Modules/TAOM/x") + "]}",
                     })
            {
                Assert.Throws<FormatException>(() => TaomBuild.Parse(Encoding.UTF8.GetBytes(text)));
            }
            Assert.Throws<FormatException>(() => TaomBuild.Parse(List(File("Modules/TAOM/x", "abc"))));
            Assert.Throws<FormatException>(() => TaomBuild.Parse(List(File("Modules/TAOM/x", A, "-1"))));
            Assert.Throws<FormatException>(() => TaomBuild.Parse(List(File("Modules/TAOM/x"), File("Modules/taom/X"))));
        }

        [Fact]
        public void Addresses_are_asked_for_by_path_and_read_from_the_answer()
        {
            var files = TaomBuild.Parse(List(File("Modules/TAOM/SubModule.xml"), File("Modules/TAOM/a \u00e2.xml"))).Files;
            string question = Encoding.UTF8.GetString(TaomBuild.AskForAddresses(files));
            Assert.StartsWith("{\"filePaths\":[", question);
            Assert.Contains("SubModule.xml", question);
            var answer = TaomBuild.ParseAddresses(Encoding.UTF8.GetBytes(
                "{\"urls\":[{\"filePath\":\"Modules/TAOM/SubModule.xml\",\"url\":\"https://x/y?a=b\\u0026c=d\",\"expiresAt\":\"2026-12-16T17:03:12.7Z\"}]}"));
            Assert.Equal("https://x/y?a=b&c=d", answer.Single().Value);
            Assert.Empty(TaomBuild.ParseAddresses(Encoding.UTF8.GetBytes("{}")));
        }
    }
}
