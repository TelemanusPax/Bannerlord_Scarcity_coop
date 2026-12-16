using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using ScarcityAndSteel.Setup.Core;
using Xunit;

namespace ScarcityAndSteel.Tests.Setup
{
    /// <summary>Moving a campaign to another host's PC: what goes into the package, what is accepted out of it, and that no file is lost.</summary>
    public sealed class CampaignPackTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "sns-campaign-test-" + Guid.NewGuid().ToString("N"));
        private readonly string _old;
        private readonly string _new;
        private readonly string _backup;

        public CampaignPackTests()
        {
            _old = Path.Combine(_root, "old pc");
            _new = Path.Combine(_root, "new pc");
            _backup = Path.Combine(_root, "backup");
            Put(_old, "Game Saves/My campaign.sav", "the save", new DateTime(2026, 12, 14, 23, 58, 34));
            Put(_old, "Game Saves/My campaign.json", "{ players }", new DateTime(2026, 12, 14, 23, 58, 36));
            Put(_old, "Game Saves/other.sav", "another campaign", new DateTime(2026, 12, 10, 12, 0, 0));
            Put(_old, "Game Saves/other.json", "{}", new DateTime(2026, 12, 10, 12, 0, 0));
            Put(_old, "Game Saves/alone.sav", "single-player", new DateTime(2026, 12, 15, 1, 0, 0));
            Put(_old, "Configs/ScarcityAndSteel/settings.ini", "a=1", new DateTime(2026, 12, 1, 8, 0, 0));
            Put(_old, "Configs/ScarcityAndSteel/ControlGroups/abc__Player.txt", "groups", new DateTime(2026, 12, 2, 8, 0, 0));
            Put(_old, "Configs/ScarcityAndSteel/ControlGroups/notes.exe", "no", new DateTime(2026, 12, 2, 8, 0, 0));
            Put(_old, "CoopData/mod-config.json", "{ coop }", new DateTime(2026, 12, 3, 8, 0, 0));
            Put(_old, "Configs/engine_config.txt", "graphics of the old PC", new DateTime(2026, 12, 3, 8, 0, 0));
        }

        public void Dispose() => Directory.Delete(_root, true);

        [Fact]
        public void Only_saves_with_Coops_file_are_offered_newest_first()
        {
            Assert.Equal(new[] { "My campaign", "other" }, CampaignPack.CoopSaves(_old, SetupEdition.Calradia).Select(s => s.Name));
            Assert.Empty(CampaignPack.CoopSaves(_new, SetupEdition.Calradia));
        }

        [Fact]
        public void A_package_holds_the_campaign_and_its_settings_and_nothing_else()
        {
            using var zip = Pack("My campaign");
            var package = CampaignPack.Read(zip);

            Assert.Equal("My campaign", package.SaveName);
            Assert.Equal(new[]
            {
                "Configs/ScarcityAndSteel/ControlGroups/abc__Player.txt", "Configs/ScarcityAndSteel/settings.ini", "CoopData/mod-config.json",
                "Game Saves/My campaign.json", "Game Saves/My campaign.sav",
            }, package.Files.Select(f => f.Path).OrderBy(p => p, StringComparer.Ordinal));
            Assert.Equal(new DateTime(2026, 12, 14, 23, 58, 34), package.Save.Written);
        }

        [Fact]
        public void On_a_fresh_PC_every_file_arrives_unchanged()
        {
            using var zip = Pack("My campaign");
            var plan = CampaignPack.Plan(CampaignPack.Read(zip), _new);
            Assert.All(plan, p => Assert.Equal(PlannedChange.New, p.Change));

            CampaignPack.Apply(zip, plan, _backup);

            Assert.Equal("the save", File.ReadAllText(At(_new, "Game Saves/My campaign.sav")));
            Assert.Equal(new DateTime(2026, 12, 14, 23, 58, 34), File.GetLastWriteTime(At(_new, "Game Saves/My campaign.sav")));
            Assert.Equal(5, Directory.GetFiles(_new, "*", SearchOption.AllDirectories).Length);
            Assert.False(Directory.Exists(_backup));
            Assert.All(CampaignPack.Plan(CampaignPack.Read(zip), _new), p => Assert.Equal(PlannedChange.Same, p.Change));
        }

        [Fact]
        public void Replaced_files_are_kept_and_the_same_ones_left_alone()
        {
            Put(_new, "Game Saves/My campaign.sav", "played on since", new DateTime(2026, 12, 16, 20, 0, 0));
            Put(_new, "Configs/ScarcityAndSteel/settings.ini", "a=2", new DateTime(2026, 11, 1, 8, 0, 0));
            Put(_new, "CoopData/mod-config.json", "{ coop }", new DateTime(2026, 11, 5, 8, 0, 0));
            Put(_new, "Game Saves/mine.sav", "mine", new DateTime(2026, 11, 5, 8, 0, 0));
            File.SetAttributes(At(_new, "Configs/ScarcityAndSteel/settings.ini"), FileAttributes.ReadOnly);

            using var zip = Pack("My campaign");
            var plan = CampaignPack.Plan(CampaignPack.Read(zip), _new);
            Assert.True(plan.Single(p => p.File.Path.EndsWith(".sav")).IsNewerHere);
            Assert.False(plan.Single(p => p.File.Path.EndsWith("settings.ini")).IsNewerHere);
            CampaignPack.Apply(zip, plan, _backup);

            Assert.Equal("the save", File.ReadAllText(At(_new, "Game Saves/My campaign.sav")));
            Assert.Equal("a=1", File.ReadAllText(At(_new, "Configs/ScarcityAndSteel/settings.ini")));
            Assert.Equal("played on since", File.ReadAllText(At(_backup, "Game Saves/My campaign.sav")));
            Assert.Equal("a=2", File.ReadAllText(At(_backup, "Configs/ScarcityAndSteel/settings.ini")));
            Assert.Equal(2, Directory.GetFiles(_backup, "*", SearchOption.AllDirectories).Length);
            Assert.Equal(new DateTime(2026, 11, 5, 8, 0, 0), File.GetLastWriteTime(At(_new, "CoopData/mod-config.json")));
            Assert.Equal("mine", File.ReadAllText(At(_new, "Game Saves/mine.sav")));
            Assert.Empty(Directory.GetFiles(_new, "*.sns-new", SearchOption.AllDirectories));
            File.SetAttributes(At(_backup, "Configs/ScarcityAndSteel/settings.ini"), FileAttributes.Normal);
        }

        [Theory]
        [InlineData("Modules/Coop/bin/evil.dll")]
        [InlineData("Game Saves/run.exe")]
        [InlineData("Game Saves/../../../Desktop/x.sav")]
        [InlineData("Game Saves/..\\x.sav")]
        [InlineData("Game Saves/sub/x.sav")]
        [InlineData("../x.sav")]
        [InlineData("C:/x.sav")]
        [InlineData("/Game Saves/x.sav")]
        [InlineData("Game Saves/C:x.sav")]
        [InlineData("Game Saves/x.sav:stream.sav")]
        [InlineData("Game Saves/NUL.sav")]
        [InlineData("Game Saves/com1.json")]
        [InlineData("Game Saves/.sav")]
        [InlineData("Game Saves/x.sav ")]
        [InlineData("Game Saves/x.sav.")]
        [InlineData("Configs/engine_config.txt")]
        [InlineData("Configs/ScarcityAndSteel/ControlGroups/a.ps1")]
        [InlineData("Configs/ScarcityAndSteel/")]
        public void A_package_with_any_other_file_is_refused(string path)
        {
            Assert.False(CampaignPack.IsAllowed(path));
            using var zip = Pack("My campaign");
            Add(zip, path, "x");
            var refusal = Assert.Throws<InvalidDataException>(() => CampaignPack.Read(zip));
            Assert.Contains("doesn't belong", refusal.Message);
        }

        [Fact]
        public void Changed_missing_and_extra_files_are_refused()
        {
            using (var changed = Pack("My campaign"))
            {
                Remove(changed, "Game Saves/My campaign.sav");
                Add(changed, "Game Saves/My campaign.sav", "the s4ve");
                Assert.Contains("damaged", Assert.Throws<InvalidDataException>(() => CampaignPack.Read(changed)).Message);
            }

            using (var missing = Pack("My campaign"))
            {
                Remove(missing, "Game Saves/My campaign.json");
                Assert.Contains("incomplete", Assert.Throws<InvalidDataException>(() => CampaignPack.Read(missing)).Message);
            }

            using (var twice = Pack("My campaign"))
            {
                Add(twice, "Game Saves/my CAMPAIGN.sav", "the save");
                Assert.Contains("twice", Assert.Throws<InvalidDataException>(() => CampaignPack.Read(twice)).Message);
            }

            using (var unlisted = Pack("My campaign"))
            {
                Remove(unlisted, "files.sha256");
                Assert.Contains("wasn't made by this setup", Assert.Throws<InvalidDataException>(() => CampaignPack.Read(unlisted)).Message);
            }
        }

        [Fact]
        public void Two_campaigns_in_one_package_are_refused()
        {
            using var zip = Pack("My campaign");
            Add(zip, "Game Saves/other.sav", "x");
            Remove(zip, "files.sha256");
            var sums = FileManifest.NewMap();
            foreach (var name in Names(zip).Where(n => n != "campaign.txt")) sums[name] = FileManifest.Sha256(Encoding.UTF8.GetBytes(Text(zip, name)));
            Add(zip, "files.sha256", FileManifest.Format(sums));
            Assert.Contains("one save", Assert.Throws<InvalidDataException>(() => CampaignPack.Read(zip)).Message);
        }

        [Fact]
        public void Half_a_package_is_refused()
        {
            using var zip = Pack("My campaign");
            using var half = new MemoryStream(zip.ToArray().Take((int)zip.Length / 2).ToArray());
            Assert.Throws<InvalidDataException>(() => CampaignPack.Read(half));
            using var empty = new MemoryStream();
            Assert.Throws<InvalidDataException>(() => CampaignPack.Read(empty));
        }

        [Fact]
        public void A_package_that_changes_after_the_check_changes_nothing()
        {
            Put(_new, "Game Saves/My campaign.sav", "mine", new DateTime(2026, 11, 5, 8, 0, 0));
            using var zip = Pack("My campaign");
            var plan = CampaignPack.Plan(CampaignPack.Read(zip), _new);
            Remove(zip, "CoopData/mod-config.json");
            Add(zip, "CoopData/mod-config.json", "something else");

            Assert.Throws<InvalidDataException>(() => CampaignPack.Apply(zip, plan, _backup));

            Assert.Equal("mine", File.ReadAllText(At(_new, "Game Saves/My campaign.sav")));
            Assert.Single(Directory.GetFiles(_new, "*", SearchOption.AllDirectories));
        }

        [Fact]
        public void A_save_that_is_missing_or_has_no_Coop_file_is_not_packed()
        {
            Assert.Throws<FileNotFoundException>(() => Pack("alone"));
            Assert.Throws<FileNotFoundException>(() => Pack("no such save"));
            Assert.Throws<InvalidDataException>(() => Pack("../../secret"));
        }

        [Fact]
        public void The_text_in_the_package_says_what_to_do_and_to_keep_it_private()
        {
            using var zip = Pack("My campaign");
            string text = Text(zip, "campaign.txt");
            Assert.Contains("ScarcityAndSteel-Setup.exe", text);
            Assert.Contains("keep this zip to yourself", text);
            Assert.Contains("Game Saves/My campaign.sav", text);
        }

        [Fact]
        public void A_campaign_of_Middle_earth_takes_its_own_settings_and_names_its_own_setup()
        {
            Put(_old, "Configs/ScarcityAndSteel/settings-middle-earth.ini", "b=2", new DateTime(2026, 12, 1, 8, 0, 0));
            using var zip = Pack("My campaign", SetupEdition.MiddleEarth);
            var package = CampaignPack.Read(zip);

            Assert.Contains("Configs/ScarcityAndSteel/settings-middle-earth.ini", package.Files.Select(f => f.Path));
            Assert.DoesNotContain("Configs/ScarcityAndSteel/settings.ini", package.Files.Select(f => f.Path));
            Assert.True(package.Fits(SetupEdition.MiddleEarth));
            Assert.False(package.Fits(SetupEdition.Calradia));
            Assert.Contains("ScarcityAndSteel-MiddleEarth-Setup.exe", Text(zip, "campaign.txt"));
        }

        [Fact]
        public void A_package_without_settings_fits_every_setup()
        {
            using var zip = Pack("My campaign", SetupEdition.MiddleEarth); // this PC has no settings for Middle-earth
            var package = CampaignPack.Read(zip);
            Assert.True(package.Fits(SetupEdition.MiddleEarth));
            Assert.True(package.Fits(SetupEdition.Calradia));
            using var other = Pack("My campaign");
            Assert.False(CampaignPack.Read(other).Fits(SetupEdition.MiddleEarth));
        }

        private MemoryStream Pack(string save, SetupEdition edition = null)
        {
            var zip = new MemoryStream();
            CampaignPack.Write(zip, _old, save, "a test", edition ?? SetupEdition.Calradia);
            return zip;
        }

        private static string At(string root, string path) => Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));

        private static void Put(string root, string path, string text, DateTime written)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(At(root, path)));
            File.WriteAllText(At(root, path), text);
            File.SetLastWriteTime(At(root, path), written);
        }

        private static void Add(Stream zip, string name, string text)
        {
            using var archive = new ZipArchive(zip, ZipArchiveMode.Update, true);
            using var writer = new StreamWriter(archive.CreateEntry(name).Open(), new UTF8Encoding(false));
            writer.Write(text);
        }

        private static void Remove(Stream zip, string name)
        {
            using var archive = new ZipArchive(zip, ZipArchiveMode.Update, true);
            archive.GetEntry(name).Delete();
        }

        private static List<string> Names(Stream zip)
        {
            using var archive = new ZipArchive(zip, ZipArchiveMode.Read, true);
            return archive.Entries.Select(e => e.FullName).ToList();
        }

        private static string Text(Stream zip, string name)
        {
            using var archive = new ZipArchive(zip, ZipArchiveMode.Read, true);
            using var reader = new StreamReader(archive.GetEntry(name).Open(), Encoding.UTF8);
            return reader.ReadToEnd();
        }
    }
}
