using System;
using ScarcityAndSteel.CrashReport.Core;
using Xunit;

namespace ScarcityAndSteel.Tests.CrashReport
{
    /// <summary>The crash report exe's rules (DECISIONS ST14): what it replaces in the logs and which files it takes.</summary>
    public class CrashReportCoreTests
    {
        private static Redactor Plain() => new Redactor(null, null, null);

        [Fact]
        public void Steam_ids_get_numbered_placeholders_that_stay_the_same()
        {
            var redactor = Plain();
            string text = redactor.Apply("authority=76561198000000001 peer=76561198000000002 again=76561198000000001");
            Assert.Equal("authority=<steam-id-1> peer=<steam-id-2> again=<steam-id-1>", text);
            Assert.Equal("x <steam-id-2>", redactor.Apply("x 76561198000000002"));
            Assert.Equal(2, redactor.SteamIds);
        }

        [Fact]
        public void Lobby_and_game_server_ids_are_told_apart()
        {
            var redactor = Plain();
            Assert.Equal("lobby <steam-lobby-1> server <steam-server-1>", redactor.Apply("lobby 109775240917155841 server 90071992547409921"));
        }

        [Fact]
        public void The_account_signed_in_on_the_pc_is_labelled()
        {
            var redactor = new Redactor(null, null, "76561198000000002");
            Assert.Equal("a=<steam-id-1> b=" + Redactor.ThisPcSteamId, redactor.Apply("a=76561198000000001 b=76561198000000002"));
        }

        [Theory]
        [InlineData("ticks 639327955112909741")] // DateTime ticks: 18 digits above the Steam range
        [InlineData("n 12345678901234567")] // 17 digits below it
        [InlineData("n 7656119800000000123")] // 19 digits
        [InlineData("n 200000000000000000")]
        public void Other_long_numbers_stay(string text)
        {
            Assert.Equal(text, Plain().Apply(text));
        }

        [Fact]
        public void Addresses_with_a_port_are_replaced_and_keep_the_port()
        {
            var redactor = Plain();
            Assert.Equal("peer=<ip-1>:61060 target=<ip-2>:61050", redactor.Apply("peer=203.0.113.7:61060 target=198.51.100.20:61050"));
            Assert.Equal("Retrying connection to <ip-2>:4200", redactor.Apply("Retrying connection to 198.51.100.20:4200"));
            Assert.Equal(2, redactor.Addresses);
        }

        [Fact]
        public void An_address_after_a_word_such_as_remote_is_replaced_without_a_port()
        {
            Assert.Equal("remote address <ip-1> refused", Plain().Apply("remote address 203.0.113.9 refused"));
        }

        [Theory]
        [InlineData("TaleWorlds.Core, Version=1.0.0.0, Culture=neutral")]
        [InlineData("Coop_Client wrapperVersion=1.2.3.4")]
        [InlineData("Bannerlord v1.5.7.12345")]
        [InlineData("localRelay=127.0.0.1:61060")]
        [InlineData("bind 0.0.0.0:4200")]
        [InlineData("odd 999.1.1.1:80")]
        [InlineData("host [::1]:4200")]
        public void Versions_loopback_and_non_addresses_stay(string text)
        {
            Assert.Equal(text, Plain().Apply(text));
        }

        [Fact]
        public void A_bracketed_ipv6_address_with_a_port_is_replaced()
        {
            Assert.Equal("peer=[<ip-1>]:4200", Plain().Apply("peer=[2001:db8::7]:4200"));
        }

        [Fact]
        public void The_user_name_is_replaced_only_where_it_is_a_folder_under_users()
        {
            var redactor = new Redactor(new[] { "Alice", "alice" }, null, null);
            Assert.Equal(@"C:\Users\<user>\Documents\x.txt", redactor.Apply(@"C:\Users\Alice\Documents\x.txt"));
            Assert.Equal(@"""C:\\Users\\<user>\\AppData""", redactor.Apply(@"""C:\\Users\\Alice\\AppData"""));
            Assert.Equal("c:/users/<user>/x", redactor.Apply("c:/users/alice/x"));
            Assert.Equal("Alice joined the game", redactor.Apply("Alice joined the game"));
            Assert.Equal(@"C:\Users\AliceSmith\x", redactor.Apply(@"C:\Users\AliceSmith\x"));
            Assert.Equal(3, redactor.UserNameReplacements);
        }

        [Fact]
        public void The_pc_name_is_replaced_when_it_is_long_enough()
        {
            Assert.Equal("Machine: <pc-name> (<pc-name>)", new Redactor(null, "DESKTOP-AB12CD", null).Apply("Machine: DESKTOP-AB12CD (desktop-ab12cd)"));
            Assert.Equal("PC started", new Redactor(null, "PC", null).Apply("PC started"));
            Assert.Equal("DESKTOP-AB12CDX", new Redactor(null, "DESKTOP-AB12CD", null).Apply("DESKTOP-AB12CDX"));
        }

        [Fact]
        public void Both_names_on_the_game_log_header_are_replaced()
        {
            // The game writes the account's display name there (here with a space), not the user name, and a PC name
            // too short for the general rule.
            var redactor = new Redactor(new[] { "jdoe" }, "DESK", null);
            string text = "Starting new log file...\r\n[20:37:16.024] Computer: DESK User: Jane Doe \r\n[20:37:16.024] Build Version: 125802\r\n";
            Assert.Equal("Starting new log file...\r\n[20:37:16.024] Computer: <pc-name> User: <user> \r\n[20:37:16.024] Build Version: 125802\r\n",
                redactor.Apply(text));
            Assert.Equal(1, redactor.UserNameReplacements);
            Assert.Equal(1, redactor.PcNameReplacements);

            var longPc = new Redactor(null, "DESKTOP-AB12CD", null);
            Assert.Equal("[14:39:07.104] Computer: <pc-name> User: <user>", longPc.Apply("[14:39:07.104] Computer: DESKTOP-AB12CD User: Jane Doe"));
            Assert.Equal(1, longPc.PcNameReplacements);
        }

        [Theory]
        [InlineData("[(9420) 14:44:42 INF Coop] User: settings saved")]
        [InlineData("Computer: ready")]
        public void A_user_field_outside_the_game_log_header_stays(string text)
        {
            Assert.Equal(text, Plain().Apply(text));
        }

        [Fact]
        public void The_game_machine_id_is_replaced()
        {
            var redactor = Plain();
            Assert.Equal("[System Information 0][Machine ID][<machine-id>]", redactor.Apply("[System Information 0][Machine ID][7f51c49736372af9e31acee70346c148]"));
            Assert.Equal(1, redactor.MachineIdReplacements);
        }

        [Theory]
        [InlineData("ScarcityAndSteel_client.log", LogKind.Mod)]
        [InlineData("ScarcityAndSteel_client.prev.log", LogKind.Mod)]
        [InlineData("rgl_log_12345.txt", LogKind.Engine)]
        [InlineData("rgl_log_errors_12345.txt", LogKind.EngineErrors)]
        [InlineData("watchdog_log_12345.txt", LogKind.Watchdog)]
        [InlineData("launcher_log_12345.txt", LogKind.Launcher)]
        [InlineData("CrashUploader.3.txt", LogKind.CrashUploader)]
        [InlineData("crashlist.txt", LogKind.CrashUploader)]
        [InlineData("sns_ui_settings.png", LogKind.None)]
        [InlineData("BannerlordPlayerSettlement.debug.log", LogKind.None)]
        public void Logs_folder_files_are_sorted_by_kind(string name, LogKind kind)
        {
            Assert.Equal(kind, FileRules.KindOf(name));
        }

        [Fact]
        public void The_game_folder_gives_coop_logs_and_other_logs_but_not_the_steam_app_id()
        {
            Assert.True(FileRules.IsCoopLog("Coop_client.log"));
            Assert.True(FileRules.IsCoopLog("Coop_server.log"));
            Assert.False(FileRules.IsOtherBinLog("Coop_client.log"));
            Assert.True(FileRules.IsOtherBinLog("BootPatches.log"));
            Assert.True(FileRules.IsOtherBinLog("NoHarmony.txt"));
            Assert.False(FileRules.IsOtherBinLog("steam_appid.txt"));
            Assert.False(FileRules.IsOtherBinLog("Bannerlord.exe"));
        }

        [Theory]
        [InlineData("report.txt", CrashFileVerdict.Include)]
        [InlineData("Coop_client.log", CrashFileVerdict.Include)]
        [InlineData("game-binaries.json", CrashFileVerdict.Include)]
        [InlineData("Report.wer", CrashFileVerdict.Include)]
        [InlineData("dump.dmp", CrashFileVerdict.Dump)]
        [InlineData("memory.hdmp", CrashFileVerdict.Dump)]
        [InlineData("minidump.mdmp", CrashFileVerdict.Dump)]
        [InlineData("shareable.zip", CrashFileVerdict.Duplicate)]
        [InlineData("screenshot.png", CrashFileVerdict.Picture)]
        [InlineData("something.bin", CrashFileVerdict.NotText)]
        public void Crash_folder_files_are_taken_or_listed(string name, CrashFileVerdict verdict)
        {
            Assert.Equal(verdict, FileRules.ClassifyCrashFile(name));
        }

        [Fact]
        public void Windows_records_are_taken_only_when_they_are_about_the_game()
        {
            Assert.True(FileRules.IsGameErrorReportFolder("AppCrash_Bannerlord.exe_1a2b3c_cab_4d5e"));
            Assert.True(FileRules.IsGameErrorReportFolder("AppCrash_Coop.CrashReporter.exe_1a2b"));
            Assert.False(FileRules.IsGameErrorReportFolder("AppCrash_chrome.exe_1a2b"));
            Assert.True(FileRules.IsCrashEventSource("Application Error"));
            Assert.True(FileRules.IsCrashEventSource(".NET Runtime"));
            Assert.False(FileRules.IsCrashEventSource("Microsoft-Windows-Security-SPP"));
            Assert.True(FileRules.MentionsGame("Faulting application name: Bannerlord.exe, version: 1.0.0.0"));
            Assert.False(FileRules.MentionsGame("Faulting application name: chrome.exe"));
        }

        [Fact]
        public void The_zip_is_named_after_the_minute_it_was_made()
        {
            Assert.Equal("ScarcityAndSteel-CrashReport-2026-12-13_17-05.zip", FileRules.ReportFileName(new DateTime(2026, 12, 13, 17, 5, 30)));
            Assert.Equal("coop-crash-reports/2026-12-11_server/logs/Coop_server.log",
                FileRules.ZipPath("coop-crash-reports", "2026-12-11_server", @"logs\Coop_server.log"));
        }
    }
}
