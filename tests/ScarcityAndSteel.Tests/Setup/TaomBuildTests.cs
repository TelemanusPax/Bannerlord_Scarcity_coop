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
            Assert.Equal(new[] { "TAOM", "TAOM_Map" }, build.Modules);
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
        [InlineData("Modules/Bannerlord.Harmony/SubModule.xml", true)]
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
        [InlineData("Modules/Native/x.xml", false)]
        [InlineData("Modules/sandbox/x.xml", false)]
        [InlineData("Modules/Coop/bin/x.dll", false)]
        [InlineData("Modules/ScarcityAndSteel/bin/x.dll", false)]
        [InlineData("Modules/TAOM.CoopCompat/bin/x.dll", false)]
        [InlineData("", false)]
        public void Only_paths_inside_TAOMs_own_modules_are_taken(string path, bool taken)
        {
            Assert.Equal(taken, TaomBuild.IsTaoms(path));
            if (taken) Assert.Single(TaomBuild.Parse(List(File(path))).Files);
            else Assert.Throws<FormatException>(() => TaomBuild.Parse(List(File("Modules/TAOM/SubModule.xml"), File(path))));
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
