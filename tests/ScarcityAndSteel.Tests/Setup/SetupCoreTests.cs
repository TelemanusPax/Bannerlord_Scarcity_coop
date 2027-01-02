using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using ScarcityAndSteel.Setup.Core;
using Xunit;

namespace ScarcityAndSteel.Tests.Setup
{
    /// <summary>The co-op setup's logic that doesn't touch the PC: Steam's files, module files, checksums, launch arguments.</summary>
    public class SetupCoreTests
    {
        private const string LibraryFolders = @"
""libraryfolders""
{
	""0""
	{
		""path""		""C:\\Program Files (x86)\\Steam""
		""label""		""""
		""apps""
		{
			""228980""		""1234""
		}
	}
	""1""
	{
		""path""		""D:\\SteamLibrary""   // a comment
		""apps""
		{
			""261550""		""95651626576""
		}
	}
}";

        [Fact]
        public void Library_paths_come_from_libraryfolders_and_Steams_own_folder_once_each()
        {
            var paths = SteamLibrary.LibraryPaths(LibraryFolders, "c:/program files (x86)/steam");
            Assert.Equal(new[] { @"c:\program files (x86)\steam", @"D:\SteamLibrary" }, paths);
        }

        [Fact]
        public void The_old_libraryfolders_format_is_read_too()
        {
            const string old = "\"LibraryFolders\"\n{\n\t\"TimeNextStatsReport\"\t\"1600000000\"\n\t\"ContentStatsID\"\t\"-123\"\n" +
                               "\t\"1\"\t\"E:\\\\Games\\\\Steam\"\n}\n";
            var paths = SteamLibrary.LibraryPaths(old, @"C:\Steam");
            Assert.Equal(new[] { @"C:\Steam", @"E:\Games\Steam" }, paths);
        }

        [Fact]
        public void App_manifest_gives_the_folder_and_the_branch()
        {
            const string acf = "\"AppState\"\n{\n\t\"appid\"\t\t\"261550\"\n\t\"installdir\"\t\t\"Mount & Blade II Bannerlord\"\n" +
                               "\t\"buildid\"\t\t\"26566465\"\n\t\"UserConfig\"\n\t{\n\t\t\"BetaKey\"\t\t\"public\"\n\t}\n}\n";
            var manifest = SteamLibrary.ParseAppManifest(acf);
            Assert.Equal("Mount & Blade II Bannerlord", manifest.InstallDir);
            Assert.Equal("26566465", manifest.BuildId);
            Assert.True(manifest.IsPublicBranch);

            var beta = SteamLibrary.ParseAppManifest(acf.Replace("\"public\"", "\"e1.4.8\""));
            Assert.False(beta.IsPublicBranch);
            Assert.Equal("e1.4.8", beta.BetaKey);
        }

        [Theory]
        [InlineData("4", true)]
        [InlineData("1030", true)] // an installed game while Steam updates it
        [InlineData("1026", false)] // the first download runs
        [InlineData("1554", false)] // the first download was paused
        public void App_manifest_tells_an_installed_game_from_one_still_downloading(string flags, bool installed)
        {
            var manifest = SteamLibrary.ParseAppManifest("\"AppState\" { \"installdir\" \"Bannerlord\" \"StateFlags\" \"" + flags +
                                                         "\" \"BytesToDownload\" \"75767552288\" \"BytesDownloaded\" \"46009262592\" }");
            Assert.Equal(installed, manifest.IsInstalled);
            Assert.Equal(75767552288, manifest.BytesToDownload);
            Assert.Equal(46009262592, manifest.BytesDownloaded);
            Assert.True(SteamLibrary.ParseAppManifest("\"AppState\" { \"installdir\" \"Bannerlord\" }").IsInstalled);
        }

        [Fact]
        public void KeyValues_reads_escapes_and_skips_conditions()
        {
            var root = KeyValues.Parse("\"a\" { \"quote\" \"say \\\"hi\\\"\" \"win\" \"1\" [$WIN32] bare value }");
            var a = root.Child("a");
            Assert.Equal("say \"hi\"", a["quote"]);
            Assert.Equal("1", a["win"]);
            Assert.Equal("value", a["bare"]);
        }

        [Fact]
        public void SubModule_and_Version_files_are_read_as_the_game_writes_them()
        {
            // The official modules write "value = ..." with spaces and a BOM; mods write value="...".
            const string native = "\uFEFF<?xml version='1.0' encoding='utf-8'?>\n<Module>\n\t<Name value = \"Native\"/>\n" +
                                  "\t<Id value = \"Native\"/>\n\t<Version value = \"v1.5.7\"/>\n</Module>";
            var info = ModuleFiles.ParseSubModule(native);
            Assert.Equal("Native", info.Id);
            Assert.Equal("v1.5.7", info.Version);

            var coop = ModuleFiles.ParseSubModule("<Module><Name value=\"Bannerlord Co-op\"/><Id value=\"Coop\"/><Version value=\"v0.1.8\"/></Module>");
            Assert.Equal("Coop", coop.Id);
            Assert.Equal("Bannerlord Co-op", coop.Name);

            Assert.Equal("v1.5.7", ModuleFiles.ParseGameVersion("<Version>\n\t<Singleplayer Value=\"v1.5.7\"/>\n</Version>"));
            Assert.Null(ModuleFiles.ParseSubModule("not xml"));
        }

        [Theory]
        [InlineData("v1.5.6", "v1.5.7", -1)]
        [InlineData("v1.5.7", "v1.5.7", 0)]
        [InlineData("v1.5.10", "v1.5.7", 1)]
        [InlineData("v1.6.0", "v1.5.7", 1)]
        [InlineData("e1.9.0", "v1.5.7", 1)]
        public void Game_versions_compare_as_numbers(string a, string b, int expected)
        {
            Assert.Equal(expected, Math.Sign(ModuleFiles.CompareVersions(a, b).Value));
        }

        [Fact]
        public void A_module_says_which_game_it_is_for_and_what_it_needs()
        {
            var info = ModuleFiles.ParseSubModule(
                "<Module><Id value=\"A\"/><Version value=\"v2.0\"/><DependedModules><DependedModule Id=\"Native\"/><DependedModule Id=\"Sandbox\"/>" +
                "<DependedModule Id=\"Maybe\" Optional=\"true\"/></DependedModules><DependedModuleMetadatas>" +
                "<DependedModuleMetadata id=\"Native\" order=\"LoadBeforeThis\" version=\"v1.5.7.*\"/><DependedModuleMetadata id=\"Library\" order=\"LoadBeforeThis\"/>" +
                "<DependedModuleMetadata id=\"Other\" order=\"LoadBeforeThis\" optional=\"true\"/><DependedModuleMetadata id=\"Later\" order=\"LoadAfterThis\"/>" +
                "</DependedModuleMetadatas></Module>");
            Assert.Equal("v1.5.7.*", info.MadeFor);
            Assert.Equal(new[] { "Native", "Sandbox", "Library" }, info.Needs);

            info = ModuleFiles.ParseSubModule("<Module><Id value=\"B\"/><DependedModules><DependedModule Id=\"Native\" DependentVersion=\"v1.5.7\"/></DependedModules></Module>");
            Assert.Equal("v1.5.7", info.MadeFor);
            info = ModuleFiles.ParseSubModule("<Module><Id value=\"C\"/></Module>");
            Assert.Null(info.MadeFor);
            Assert.Empty(info.Needs);
        }

        [Theory]
        [InlineData("v1.5.7", true)]
        [InlineData("v1.5.7.*", true)]
        [InlineData("v1.5.7.12345", true)]
        [InlineData("v1.5.*", true)]
        [InlineData("v1", true)]
        [InlineData("*", true)]
        [InlineData("", true)]
        [InlineData(null, true)]
        [InlineData("v1.5.8.*", false)]
        [InlineData("v1.5.6", false)]
        [InlineData("v1.6.0.*", false)]
        [InlineData("v2.*", false)]
        [InlineData("e1.4.3.*", false)]
        public void A_module_is_for_the_game_whose_first_three_numbers_it_names(string madeFor, bool expected) =>
            Assert.Equal(expected, ModuleFiles.IsFor(madeFor, "v1.5.7"));

        [Fact]
        public void An_unreadable_version_compares_to_nothing()
        {
            Assert.Null(ModuleFiles.CompareVersions(null, "v1.5.7"));
            Assert.Null(ModuleFiles.CompareVersions("v1.5.7", "latest"));
        }

        [Theory]
        [InlineData("20261208-200643", true)]
        [InlineData("20261208-20064", false)]
        [InlineData("20261208-200643-2", false)]
        [InlineData("2026120x-200643", false)]
        [InlineData("20261308-200643", false)]  // no 13th month
        [InlineData("my own folder", false)]
        public void Only_folders_named_after_a_time_are_backups(string name, bool expected) =>
            Assert.Equal(expected, CleanupRules.IsBackup(name));

        [Theory]
        [InlineData("BannerlordCoop-v0.1.8.zip", true)]
        [InlineData("bannerlordcoop-v0.1.9.ZIP", true)]
        [InlineData("BannerlordCoop-v0.1.9.zip.part", true)]
        [InlineData("BannerlordCoop-notes.zip", false)]
        [InlineData("BannerlordCoop-v0.1.9.zip.txt", false)]
        [InlineData("ScarcityAndSteel-Campaign.zip", false)]
        [InlineData("TAOM-Tools-Source-v1.2.34.zip", true)]
        [InlineData("TAOM-Tools-Source-v1.2.35.zip.part", true)]
        [InlineData("LOTRAOM.Launcher.exe", true)]
        [InlineData("LOTRAOM.Launcher.exe.part", true)]
        [InlineData("LOTRAOM.Launcher.txt", false)]
        [InlineData("Another.exe", false)]
        public void Only_what_setup_downloads_counts_as_a_download(string name, bool expected) =>
            Assert.Equal(expected, CleanupRules.IsDownload(name));

        [Fact]
        public void Every_pinned_file_is_cleaned_up_as_a_download()
        {
            foreach (var file in new[] { Pins.Coop.Zip, TaomPins.Compat.Zip, TaomPins.Launcher })
            {
                Assert.True(CleanupRules.IsDownload(file.Name), file.Name);
                Assert.Matches("^[0-9a-f]{64}$", file.Sha256);
                Assert.StartsWith("https://", file.Url);
                Assert.EndsWith("/" + file.Name, file.Url);
                Assert.StartsWith("https://", file.Page);
                Assert.True(file.Size > 0);
            }
        }

        [Theory]
        [InlineData("2026-12-11_22-43-58_server_10564_a3e13242", false)]  // four days old
        [InlineData("2026-12-01_16-00-00_client_1_a3e13242", false)]      // 14 days to the second
        [InlineData("2026-12-01_15-59-59_client_1_a3e13242", true)]
        [InlineData("2025-01-01_00-00-00_server_10564_a3e13242", true)]
        [InlineData("2027-01-01_00-00-00_server_10564_a3e13242", false)]  // a clock that was set wrong
        [InlineData("2025-01-01_00-00-00_server_10564", false)]           // not a name of Coop's
        [InlineData("2025-01-01_00-00-00_server_x_a3e13242", false)]
        [InlineData("2025-01-01_00-00-00_server_10564_a3e13242_mine", false)]
        [InlineData("2025-13-01_00-00-00_server_10564_a3e13242", false)]
        [InlineData("the one to send", false)]
        public void Crash_reports_are_old_after_14_days(string name, bool expected) =>
            Assert.Equal(expected, CleanupRules.IsOldCrashReport(name, new DateTime(2026, 12, 15, 16, 0, 0)));

        [Theory]
        [InlineData("Scarcity & Steel co-op setup", "ScarcityAndSteel-Setup.exe", "1.7.6.0", true)]
        [InlineData("Scarcity & Steel co-op setup", "ScarcityAndSteel-Setup.exe", "1.8.0.0", true)]
        [InlineData("Scarcity & Steel co-op setup", "ScarcityAndSteel-Setup.exe", "1.8.0.1", false)]  // the same one twice
        [InlineData("Scarcity & Steel co-op setup", "ScarcityAndSteel-Setup.exe", "1.10.0.0", false)] // newer
        [InlineData("Scarcity & Steel crash report", "ScarcityAndSteel-CrashReport.exe", "1.0.1.0", false)]
        [InlineData("Another program", "ScarcityAndSteel-Setup.exe", "1.0.0.0", false)]
        [InlineData(null, null, "0.0.0.0", false)]
        public void Only_lower_versions_of_this_setup_are_older_setups(string product, string originalName, string version, bool expected)
        {
            var running = new SetupFile { Product = "Scarcity & Steel co-op setup", OriginalName = "ScarcityAndSteel-Setup.exe", Version = new Version(1, 8, 0, 1) };
            var file = new SetupFile { Product = product, OriginalName = originalName, Version = Version.Parse(version) };
            Assert.Equal(expected, CleanupRules.IsOlderSetup(file, running));
        }

        [Fact]
        public void Files_without_version_information_are_never_older_setups()
        {
            var nothing = new SetupFile { Version = new Version(0, 0, 0, 0) };
            var running = new SetupFile { Version = new Version(1, 8, 0, 1) };
            Assert.False(CleanupRules.IsOlderSetup(nothing, running));
        }

        [Fact]
        public void Manifest_compare_finds_missing_changed_and_extra_files_and_ignores_markers()
        {
            var expected = FileManifest.Parse(
                new string('a', 64) + "  SubModule.xml\n" +
                new string('b', 64) + "  bin/Win64_Shipping_Client/Coop.dll\n" +
                new string('c', 64) + "  GUI/Prefabs/x.xml\n");
            var actual = FileManifest.NewMap();
            actual["submodule.xml"] = new string('a', 64);                       // same file, other case
            actual["bin/Win64_Shipping_Client/Coop.dll"] = new string('d', 64);  // changed
            actual["notes.txt"] = new string('e', 64);                           // extra, harmless
            actual[".sns-setup"] = new string('f', 64);                          // marker

            var diff = FileManifest.Compare(expected, actual);
            Assert.Equal(new[] { "GUI/Prefabs/x.xml" }, diff.Missing);
            Assert.Equal(new[] { "bin/Win64_Shipping_Client/Coop.dll" }, diff.Changed);
            Assert.Equal(new[] { "notes.txt" }, diff.Extra);
            Assert.True(diff.NeedsReinstall);
        }

        [Fact]
        public void Only_an_extra_dll_makes_a_matching_folder_need_reinstalling()
        {
            var expected = FileManifest.NewMap();
            expected["SubModule.xml"] = new string('a', 64);
            var actual = new Dictionary<string, string>(expected, StringComparer.OrdinalIgnoreCase) { ["readme.txt"] = new string('b', 64) };
            Assert.False(FileManifest.Compare(expected, actual).NeedsReinstall);

            actual["bin/Win64_Shipping_Client/Old.dll"] = new string('c', 64);
            var diff = FileManifest.Compare(expected, actual);
            Assert.True(diff.NeedsReinstall);
            Assert.Equal("1 extra DLL", diff.Summary());
        }

        [Fact]
        public void Manifest_text_round_trips_and_hashes_folders()
        {
            string folder = Path.Combine(Path.GetTempPath(), "sns-setup-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path.Combine(folder, "bin"));
            try
            {
                File.WriteAllText(Path.Combine(folder, "SubModule.xml"), "abc");
                File.WriteAllText(Path.Combine(folder, "bin", "x.dll"), "");
                File.WriteAllText(Path.Combine(folder, ".sns-dev-deploy"), "marker");

                var map = FileManifest.Compute(folder);
                Assert.Equal(2, map.Count);
                Assert.Equal("ba7816bf8f01cfea414140de5dae2223b00361a396177a9cb410ff61f20015ad", map["SubModule.xml"]);
                Assert.Equal("e3b0c44298fc1c149afbf4c8996fb92427ae41e4649b934ca495991b7852b855", map["bin/x.dll"]);
                Assert.Equal(map, FileManifest.Parse(FileManifest.Format(map)));
            }
            finally
            {
                Directory.Delete(folder, true);
            }
        }

        [Fact]
        public void Folder_walks_skip_links_inside_and_a_linked_folder_gives_nothing()
        {
            if (!OperatingSystem.IsWindows()) return; // junctions
            string root = Path.Combine(Path.GetTempPath(), "sns-setup-test-" + Guid.NewGuid().ToString("N"));
            string module = Path.Combine(root, "module");
            string outside = Path.Combine(root, "outside");
            string linked = Path.Combine(module, "linked");
            string loop = Path.Combine(module, "bin", "loop");
            string linkedModule = Path.Combine(root, "linked-module");
            Directory.CreateDirectory(Path.Combine(module, "bin"));
            Directory.CreateDirectory(outside);
            try
            {
                File.WriteAllText(Path.Combine(module, "SubModule.xml"), "abc");
                File.WriteAllText(Path.Combine(module, "bin", "x.dll"), "");
                File.WriteAllText(Path.Combine(outside, "other.dll"), "");
                Junction(linked, outside);
                Junction(loop, module);
                Junction(linkedModule, module);

                var files = FileManifest.FilesOf(module).Select(f => f.Substring(module.Length + 1))
                    .OrderBy(f => f, StringComparer.Ordinal).ToArray();
                Assert.Equal(new[] { "SubModule.xml", @"bin\x.dll" }, files);
                Assert.Equal(new[] { "SubModule.xml", "bin/x.dll" },
                             FileManifest.Compute(module).Keys.OrderBy(k => k, StringComparer.Ordinal));
                Assert.Empty(FileManifest.FilesOf(linkedModule));
                Assert.Empty(FileManifest.FilesOf(Path.Combine(root, "missing")));
            }
            finally
            {
                foreach (var link in new[] { linked, loop, linkedModule })
                {
                    if (Directory.Exists(link)) Directory.Delete(link); // removes the link only
                }
                Directory.Delete(root, true);
            }
        }

        private static void Junction(string link, string target)
        {
            var start = new ProcessStartInfo("cmd.exe", "/c mklink /J \"" + link + "\" \"" + target + "\"")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
            };
            using (var process = Process.Start(start))
            {
                process.StandardOutput.ReadToEnd();
                process.WaitForExit();
                Assert.Equal(0, process.ExitCode);
            }
        }

        [Fact]
        public void The_pinned_Coop_file_list_matches_the_release()
        {
            string path = Path.Combine(RepoRoot(), "src", "ScarcityAndSteel.Setup", "Payload", "coop-v0.1.9.sha256");
            var map = FileManifest.Parse(File.ReadAllText(path));
            Assert.Equal(91, map.Count);
            Assert.Contains("SubModule.xml", map.Keys);
            Assert.Contains("bin/Win64_Shipping_Client/0Harmony.dll", map.Keys);
            Assert.Contains(Pins.Coop.Zip.Sha256, File.ReadAllText(path));
            Assert.EndsWith("/" + Pins.Coop.Version + "/" + Pins.Coop.Zip.Name, Pins.Coop.Zip.Url);
        }

        [Fact]
        public void The_pinned_file_list_of_TAOMs_co_op_module_matches_its_release()
        {
            string path = Path.Combine(RepoRoot(), "src", "ScarcityAndSteel.Setup", "Payload", "taom-coopcompat-" + TaomPins.Version + ".sha256");
            string text = File.ReadAllText(path);
            var map = FileManifest.Parse(text);
            Assert.Equal(6, map.Count);
            Assert.Contains("SubModule.xml", map.Keys);
            Assert.Contains("LICENSE.txt", map.Keys); // the MIT licence goes where the module goes
            Assert.Contains("bin/Win64_Shipping_Client/TAOM.CoopCompat.dll", map.Keys);
            Assert.Contains(TaomPins.Compat.Zip.Sha256, text);
            Assert.Contains(TaomPins.Compat.ZipFolder, text);
            Assert.Equal(TaomPins.Version, TaomPins.Compat.Version);
        }

        [Fact]
        public void The_game_starts_with_the_official_modules_then_Coop_then_the_mod()
        {
            Assert.Equal("/singleplayer _MODULES_*Native*SandBoxCore*Sandbox*StoryMode*CustomBattle*Coop*ScarcityAndSteel*_MODULES_",
                LaunchPlan.Arguments(SetupEdition.Calradia.LoadOrder));
            Assert.Equal("/singleplayer /sns_autotest _MODULES_*Native*_MODULES_", LaunchPlan.Arguments(new[] { "Native" }, " /sns_autotest "));
            Assert.Equal(Pins.OfficialModules, SetupEdition.Calradia.LoadOrder.Take(Pins.OfficialModules.Length));
        }

        [Fact]
        public void War_Sails_comes_after_the_games_own_modules_and_never_in_Middle_earth()
        {
            Assert.Equal(new[] { "Native", "SandBoxCore", "Sandbox", "StoryMode", "CustomBattle", "NavalDLC", "Coop", "ScarcityAndSteel" }, SetupEdition.Calradia.Modules(true));
            Assert.Equal(SetupEdition.Calradia.LoadOrder, SetupEdition.Calradia.Modules(false));
            Assert.Equal(SetupEdition.MiddleEarth.LoadOrder, SetupEdition.MiddleEarth.Modules(true));
            Assert.Equal(LaunchPlan.Notes(SetupEdition.Calradia).Count() + 1, LaunchPlan.Notes(SetupEdition.Calradia, true).Count());
        }

        [Fact]
        public void Steam_says_whether_War_Sails_is_installed()
        {
            const string with = "\"AppState\" { \"installdir\" \"x\" \"InstalledDepots\" { \"261551\" { \"size\" \"1\" } \"2927200\" { \"dlcappid\" \"2927200\" } } }";
            Assert.True(SteamLibrary.ParseAppManifest(with).HasWarSails);
            Assert.False(SteamLibrary.ParseAppManifest(with.Replace("2927200", "2240111")).HasWarSails);
            Assert.False(SteamLibrary.ParseAppManifest("\"AppState\" { \"installdir\" \"x\" }").HasWarSails);
        }

        [Fact]
        public void In_Middle_earth_Coop_and_the_mod_load_after_TAOM()
        {
            var order = SetupEdition.MiddleEarth.LoadOrder.ToList();
            Assert.Equal(order.Count, order.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            foreach (var id in Pins.OfficialModules.Concat(TaomPins.Modules)) Assert.Contains(id, order);
            foreach (var id in TaomPins.Modules) Assert.True(order.IndexOf(id) < order.IndexOf(Pins.CoopId), id);
            Assert.True(order.IndexOf(Pins.CoopId) < order.IndexOf(TaomPins.CompatId));
            Assert.Equal(Pins.ModId, order.Last());
            // Coop refuses the first and the last; War Sails (NavalDLC) has no place on TAOM's map.
            foreach (var id in new[] { "BirthAndDeath", "NavalDLC", "FastMode" }) Assert.DoesNotContain(id, order);
        }

        [Fact]
        public void The_two_setups_never_share_a_name_a_settings_file_or_a_campaign_package()
        {
            var a = SetupEdition.Calradia;
            var b = SetupEdition.MiddleEarth;
            Assert.Same(a, SetupEdition.Find(null));
            Assert.Same(a, SetupEdition.Find("calradia"));
            Assert.Same(b, SetupEdition.Find("Middle-Earth"));
            Assert.Throws<ArgumentException>(() => SetupEdition.Find("westeros"));
            Assert.NotEqual(a.ExeName, b.ExeName);
            Assert.NotEqual(a.SettingsFile, b.SettingsFile);
            // Each looks for "<name>*": the one must not find the other's.
            Assert.False(b.ExeName.StartsWith(Path.GetFileNameWithoutExtension(a.ExeName), StringComparison.OrdinalIgnoreCase));
            Assert.False(a.ExeName.StartsWith(Path.GetFileNameWithoutExtension(b.ExeName), StringComparison.OrdinalIgnoreCase));
            Assert.False(b.CampaignZip.StartsWith(a.CampaignZip, StringComparison.OrdinalIgnoreCase));
            Assert.False(a.CampaignZip.StartsWith(b.CampaignZip, StringComparison.OrdinalIgnoreCase));
            foreach (var edition in new[] { a, b }) Assert.All(edition.Installs, id => Assert.Contains(id, edition.LoadOrder));
        }

        [Fact]
        public void The_setups_settings_files_are_the_mods_own()
        {
            Assert.Equal(ScarcityAndSteel.Core.Settings.Edition.Calradia.SettingsFile, SetupEdition.Calradia.SettingsFile);
            Assert.Equal(ScarcityAndSteel.Core.Settings.Edition.MiddleEarth.SettingsFile, SetupEdition.MiddleEarth.SettingsFile);
        }

        [Fact]
        public void Each_setup_project_builds_the_exe_its_edition_names()
        {
            foreach (var (folder, edition) in new[] { ("ScarcityAndSteel.Setup", SetupEdition.Calradia), ("ScarcityAndSteel.Setup.MiddleEarth", SetupEdition.MiddleEarth) })
            {
                var project = System.Xml.Linq.XDocument.Load(Path.Combine(RepoRoot(), "src", folder, folder + ".csproj"));
                Assert.Equal(edition.Id, project.Descendants("SetupEdition").Single().Value);
                Assert.Equal(edition.ExeName, project.Descendants("AssemblyName").Single().Value + ".exe");
            }
        }

        [Fact]
        public void One_graphics_setting_changes_and_the_rest_of_the_file_stays()
        {
            const string text = "display_mode = 2\r\nterrain_quality = 0\r\nterrain_quality_x = 7\r\nshadow_terrain_quality = 1\r\n";
            Assert.Equal(0, EngineConfig.Read(text, TaomPins.TerrainQualityKey));
            string changed = EngineConfig.With(text, TaomPins.TerrainQualityKey, 2);
            Assert.Equal("display_mode = 2\r\nterrain_quality = 2\r\nterrain_quality_x = 7\r\nshadow_terrain_quality = 1\r\n", changed);
            Assert.Null(EngineConfig.Read("display_mode = 2\n", TaomPins.TerrainQualityKey));
            Assert.Null(EngineConfig.Read(null, TaomPins.TerrainQualityKey));
            Assert.Equal("display_mode = 2\n", EngineConfig.With("display_mode = 2\n", TaomPins.TerrainQualityKey, 2));
            Assert.Equal("terrain_quality = 2\nkeep_shader_cache_on_module_change = 1\n",
                EngineConfig.With("terrain_quality = 2\nkeep_shader_cache_on_module_change = 0\n", TaomPins.KeepShadersKey, 1));
        }

        [Theory]
        [InlineData("{\"List\":{\"Modules\":\"Native;TAOM;Coop\",\"Module_Native\":\"v1.5.7.1\"}}", false, true)]
        [InlineData("{\"List\":{\"Modules\":\"Native;Coop;ScarcityAndSteel\"}}", true, false)]
        [InlineData("{\"List\":{\"Modules\":\"Native;TAOM_Map\"}}", true, false)] // TAOM's map alone isn't TAOM
        [InlineData("{\"List\":{}}", true, true)] // a save that doesn't say is shown by both
        public void A_campaign_belongs_to_the_setup_whose_modules_it_was_saved_with(string header, bool calradia, bool middleEarth)
        {
            string file = Path.Combine(Path.GetTempPath(), "sns-save-test-" + Guid.NewGuid().ToString("N") + ".sav");
            byte[] text = System.Text.Encoding.UTF8.GetBytes(header);
            try
            {
                File.WriteAllBytes(file, BitConverter.GetBytes(text.Length).Concat(text).Concat(new byte[] { 1, 2, 3 }).ToArray());
                Assert.Equal(calradia, SaveHeader.BelongsTo(file, SetupEdition.Calradia));
                Assert.Equal(middleEarth, SaveHeader.BelongsTo(file, SetupEdition.MiddleEarth));
            }
            finally
            {
                File.Delete(file);
            }
        }

        [Fact]
        public void A_file_that_is_no_save_names_no_modules()
        {
            Assert.Null(SaveHeader.Modules(new MemoryStream(new byte[0])));
            Assert.Null(SaveHeader.Modules(new MemoryStream(new byte[] { 1, 2 })));
            Assert.Null(SaveHeader.Modules(new MemoryStream(new byte[] { 255, 255, 255, 255, 1 })));
            Assert.Null(SaveHeader.Modules(new MemoryStream(new byte[] { 100, 0, 0, 0, 65, 66 })));
        }

        [Fact]
        public void The_load_order_matches_the_mods_own_dependencies()
        {
            string xml = File.ReadAllText(Path.Combine(RepoRoot(), "module", "ScarcityAndSteel", "SubModule.xml"));
            var info = ModuleFiles.ParseSubModule(xml);
            Assert.Equal(Pins.ModId, info.Id);
            foreach (var id in Pins.OfficialModules) Assert.Contains("DependedModule Id=\"" + id + "\"", xml);
            Assert.Contains("DependentVersion=\"" + Pins.GameVersion + "\"", xml);
        }

        /// <summary>
        /// Every mod change bumps the version (DECISIONS ST13), so Coop refuses a player whose setup is older. The game
        /// and Coop read it from SubModule.xml; the DLLs and setup take ModuleVersion from Directory.Build.props.
        /// </summary>
        [Fact]
        public void The_module_version_is_the_same_in_SubModule_xml_and_the_build()
        {
            var info = ModuleFiles.ParseSubModule(
                File.ReadAllText(Path.Combine(RepoRoot(), "module", "ScarcityAndSteel", "SubModule.xml")));
            var props = System.Xml.Linq.XDocument.Load(Path.Combine(RepoRoot(), "Directory.Build.props"));
            string moduleVersion = props.Descendants("ModuleVersion").Single().Value.Trim();
            Assert.Equal("v" + moduleVersion, info.Version);
        }

        private static string RepoRoot()
        {
            for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir != null; dir = dir.Parent)
            {
                if (File.Exists(Path.Combine(dir.FullName, "ScarcityAndSteel.sln"))) return dir.FullName;
            }
            throw new InvalidOperationException("ScarcityAndSteel.sln wasn't found above " + AppContext.BaseDirectory);
        }
    }
}
