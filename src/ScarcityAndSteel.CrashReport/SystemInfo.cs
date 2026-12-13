using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using ScarcityAndSteel.Setup.Core;

namespace ScarcityAndSteel.CrashReport
{
    /// <summary>Windows, memory, Steam and the running game, for the report's about.txt and for finding the game.</summary>
    internal static class SystemInfo
    {
        public static string Windows()
        {
            try
            {
                using (var key = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion"))
                {
                    if (key == null) return Environment.OSVersion.VersionString;
                    string product = key.GetValue("ProductName") as string ?? "Windows";
                    string release = key.GetValue("DisplayVersion") as string ?? key.GetValue("ReleaseId") as string;
                    string build = key.GetValue("CurrentBuildNumber") as string;
                    object revision = key.GetValue("UBR");
                    // Windows 11 still calls itself Windows 10 in ProductName.
                    if (int.TryParse(build, out int number) && number >= 22000) product = product.Replace("Windows 10", "Windows 11");
                    return product + (release != null ? " " + release : string.Empty) +
                           (build != null ? ", build " + build + (revision != null ? "." + revision : string.Empty) : string.Empty) +
                           (Environment.Is64BitOperatingSystem ? ", 64-bit" : ", 32-bit");
                }
            }
            catch (Exception)
            {
                return Environment.OSVersion.VersionString;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private sealed class MemoryStatus
        {
            public uint Length = (uint)Marshal.SizeOf(typeof(MemoryStatus));
            public uint MemoryLoad;
            public ulong TotalPhysical;
            public ulong AvailablePhysical;
            public ulong CommitLimit;
            public ulong AvailableCommit;
            public ulong TotalVirtual;
            public ulong AvailableVirtual;
            public ulong AvailableExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx([In, Out] MemoryStatus status);

        /// <summary>RAM and the commit limit (RAM plus page file), which decides when a big battle runs out of memory.</summary>
        public static string Memory()
        {
            try
            {
                var status = new MemoryStatus();
                if (!GlobalMemoryStatusEx(status)) return "unknown";
                return Gb(status.TotalPhysical) + " GB RAM (" + Gb(status.AvailablePhysical) + " GB free when the report was made); RAM and page file together " +
                       Gb(status.CommitLimit) + " GB";
            }
            catch (Exception)
            {
                return "unknown";
            }
        }

        private static string Gb(ulong bytes) => (bytes / (1024.0 * 1024 * 1024)).ToString("0.0", CultureInfo.InvariantCulture);

        /// <summary>Steam's folder from the registry, as the setup reads it, or null.</summary>
        public static string SteamRoot()
        {
            string path = ReadRegistry(RegistryHive.CurrentUser, RegistryView.Default, @"Software\Valve\Steam", "SteamPath")
                          ?? ReadRegistry(RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Valve\Steam", "InstallPath")
                          ?? ReadRegistry(RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Valve\Steam", "InstallPath");
            return string.IsNullOrWhiteSpace(path) ? null : SteamLibrary.Normalize(path);
        }

        private static string ReadRegistry(RegistryHive hive, RegistryView view, string subKey, string name)
        {
            try
            {
                using (var root = RegistryKey.OpenBaseKey(hive, view))
                using (var key = root.OpenSubKey(subKey))
                {
                    return key?.GetValue(name) as string;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>
        /// The SteamID64 of the account signed in on this PC, from Steam's config\loginusers.vdf: the one marked MostRecent,
        /// else the latest login. Only used to label that id in the report; the id itself is never written.
        /// </summary>
        public static string ThisPcSteamId(string steamRoot)
        {
            try
            {
                string path = steamRoot == null ? null : Path.Combine(steamRoot, "config", "loginusers.vdf");
                if (path == null || !File.Exists(path)) return null;
                var users = KeyValues.Parse(File.ReadAllText(path)).Child("users");
                if (users?.Children == null) return null;
                KvNode latest = null;
                long latestTime = -1;
                foreach (var user in users.Children)
                {
                    if (user.Children == null) continue;
                    if (user["MostRecent"] == "1") return user.Key;
                    long.TryParse(user["Timestamp"], NumberStyles.None, CultureInfo.InvariantCulture, out long time);
                    if (time > latestTime)
                    {
                        latestTime = time;
                        latest = user;
                    }
                }

                return latest?.Key;
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>Game processes running now: the game (Coop's server is a second Bannerlord.exe), Coop's crash reporter, the launcher.</summary>
        public static List<string> RunningGameProcesses()
        {
            var names = new List<string>();
            foreach (var process in Process.GetProcesses())
            {
                try
                {
                    string name = process.ProcessName;
                    if (name.StartsWith("Bannerlord", StringComparison.OrdinalIgnoreCase) ||
                        name.StartsWith("TaleWorlds.MountAndBlade.Launcher", StringComparison.OrdinalIgnoreCase) ||
                        name.Equals("Coop.CrashReporter", StringComparison.OrdinalIgnoreCase))
                    {
                        names.Add(name);
                    }
                }
                catch (Exception)
                {
                    // a process that exited meanwhile
                }
                finally
                {
                    process.Dispose();
                }
            }

            return names.GroupBy(n => n, StringComparer.OrdinalIgnoreCase)
                .Select(g => g.Count() > 1 ? g.Key + " (" + g.Count() + ")" : g.Key)
                .ToList();
        }

        /// <summary>The game folder of a running Bannerlord.exe, or null.</summary>
        public static string GameFolderFromRunningGame()
        {
            foreach (var process in Process.GetProcessesByName("Bannerlord"))
            {
                try
                {
                    string exe = process.MainModule?.FileName;
                    // <game>\bin\Win64_Shipping_Client\Bannerlord.exe
                    string folder = exe == null ? null : Path.GetDirectoryName(Path.GetDirectoryName(Path.GetDirectoryName(exe)));
                    if (folder != null) return folder;
                }
                catch (Exception)
                {
                    // no access to that process
                }
                finally
                {
                    process.Dispose();
                }
            }

            return null;
        }
    }
}
