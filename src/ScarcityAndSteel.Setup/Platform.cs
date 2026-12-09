using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using Microsoft.Win32;

namespace ScarcityAndSteel.Setup
{
    /// <summary>Windows and Steam: the registry, running processes, links, administrator rights and download blocks.</summary>
    internal static class Platform
    {
        /// <summary>Steam's folder from the registry (HKCU first, as Steam writes it for the user), or null.</summary>
        public static string SteamRoot()
        {
            string path = ReadRegistry(RegistryHive.CurrentUser, RegistryView.Default, @"Software\Valve\Steam", "SteamPath")
                          ?? ReadRegistry(RegistryHive.LocalMachine, RegistryView.Registry32, @"SOFTWARE\Valve\Steam", "InstallPath")
                          ?? ReadRegistry(RegistryHive.LocalMachine, RegistryView.Registry64, @"SOFTWARE\Valve\Steam", "InstallPath");
            return string.IsNullOrWhiteSpace(path) ? null : ActualCase(Core.SteamLibrary.Normalize(path));
        }

        /// <summary>The path as the disk spells it (Steam stores its own folder in lower case).</summary>
        public static string ActualCase(string path)
        {
            try
            {
                var dir = new DirectoryInfo(path);
                if (!dir.Exists) return path;
                if (dir.Parent == null) return dir.FullName.ToUpperInvariant();
                string parent = ActualCase(dir.Parent.FullName);
                var match = new DirectoryInfo(parent).GetDirectories(dir.Name).FirstOrDefault();
                return Path.Combine(parent, match != null ? match.Name : dir.Name);
            }
            catch (Exception)
            {
                return path;
            }
        }

        public static string SteamExe(string steamRoot)
        {
            string exe = ReadRegistry(RegistryHive.CurrentUser, RegistryView.Default, @"Software\Valve\Steam", "SteamExe");
            if (!string.IsNullOrWhiteSpace(exe) && File.Exists(Core.SteamLibrary.Normalize(exe))) return Core.SteamLibrary.Normalize(exe);
            if (steamRoot != null && File.Exists(Path.Combine(steamRoot, "steam.exe"))) return Path.Combine(steamRoot, "steam.exe");
            return null;
        }

        public static bool IsSteamRunning() => Process.GetProcessesByName("steam").Length > 0;

        /// <summary>Starts Steam and waits up to the timeout for its process.</summary>
        public static bool StartSteam(string steamExe, TimeSpan timeout)
        {
            try
            {
                if (steamExe != null) Process.Start(new ProcessStartInfo(steamExe) { UseShellExecute = true });
                else OpenLink("steam://open/main");
            }
            catch (Exception ex)
            {
                Ui.Log("Starting Steam failed: " + ex.Message);
                return false;
            }
            var until = DateTime.UtcNow + timeout;
            while (DateTime.UtcNow < until)
            {
                if (IsSteamRunning()) return true;
                Thread.Sleep(1000);
            }
            return IsSteamRunning();
        }

        /// <summary>
        /// Running game processes: the game (Coop's server is a second Bannerlord.exe), Coop's crash reporter, the official
        /// launcher or BLSE.
        /// </summary>
        public static List<string> RunningGameProcesses()
        {
            var names = new List<string>();
            foreach (var p in Process.GetProcesses())
            {
                try
                {
                    string name = p.ProcessName;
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
                    p.Dispose();
                }
            }
            return names.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static void OpenLink(string url)
        {
            try
            {
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                Ui.Log("Opening " + url + " failed: " + ex.Message);
                Ui.Detail("Open this yourself: " + url);
            }
        }

        public static bool IsElevated()
        {
            using (var identity = WindowsIdentity.GetCurrent())
            {
                return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            }
        }

        /// <summary>True when the setup may create and delete files in this folder.</summary>
        public static bool CanWrite(string folder)
        {
            string probe = Path.Combine(folder, ".sns-setup-write-test-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                File.WriteAllText(probe, "test");
                File.Delete(probe);
                return true;
            }
            catch (UnauthorizedAccessException)
            {
                return false;
            }
            catch (IOException)
            {
                return false;
            }
        }

        /// <summary>
        /// Runs this setup again as administrator with the arguments and waits for it. Returns its exit code, or null when
        /// Windows' prompt was declined or failed.
        /// </summary>
        public static int? RunElevated(IEnumerable<string> arguments)
        {
            var info = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, JoinArguments(arguments))
            {
                UseShellExecute = true,
                Verb = "runas",
            };
            try
            {
                using (var process = Process.Start(info))
                {
                    process.WaitForExit();
                    return process.ExitCode;
                }
            }
            catch (Win32Exception ex)
            {
                Ui.Log("Running as administrator failed: " + ex.Message + " (" + ex.NativeErrorCode + ")");
                return null;
            }
        }

        /// <summary>Quotes arguments the way CommandLineToArgvW reads them back.</summary>
        public static string JoinArguments(IEnumerable<string> arguments)
        {
            var sb = new StringBuilder();
            foreach (var argument in arguments)
            {
                if (sb.Length > 0) sb.Append(' ');
                if (argument.Length > 0 && argument.IndexOfAny(new[] { ' ', '\t', '"' }) < 0)
                {
                    sb.Append(argument);
                    continue;
                }
                sb.Append('"');
                int backslashes = 0;
                foreach (char c in argument)
                {
                    if (c == '\\')
                    {
                        backslashes++;
                        continue;
                    }
                    if (c == '"')
                    {
                        sb.Append('\\', backslashes * 2 + 1);
                    }
                    else
                    {
                        sb.Append('\\', backslashes);
                    }
                    backslashes = 0;
                    sb.Append(c);
                }
                sb.Append('\\', backslashes * 2);
                sb.Append('"');
            }
            return sb.ToString();
        }

        /// <summary>
        /// True when Windows marked the file as downloaded from the internet (its Zone.Identifier stream), which makes
        /// the game refuse to load a DLL.
        /// </summary>
        public static bool IsBlocked(string file) =>
            GetFileAttributesW(ZoneStream(file)) != InvalidFileAttributes;

        public static void Unblock(string file)
        {
            if (!DeleteFileW(ZoneStream(file)))
            {
                int error = Marshal.GetLastWin32Error();
                if (error != 2 && error != 3) throw new Win32Exception(error, "Could not unblock " + file);
            }
        }

        /// <summary>The file's Zone.Identifier stream; the \\?\ form keeps long paths working.</summary>
        private static string ZoneStream(string file)
        {
            string full = Path.GetFullPath(file);
            bool drivePath = full.Length > 2 && full[1] == ':' && full[2] == '\\';
            return (drivePath ? @"\\?\" + full : full) + ":Zone.Identifier";
        }

        private const uint InvalidFileAttributes = 0xFFFFFFFF;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFileAttributesW(string path);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteFileW(string path);

        private static string ReadRegistry(RegistryHive hive, RegistryView view, string key, string name)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (var subKey = baseKey.OpenSubKey(key))
                {
                    return subKey?.GetValue(name) as string;
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
