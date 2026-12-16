using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using Microsoft.Win32;

namespace ScarcityAndSteel.Setup
{
    /// <summary>Windows and Steam: the registry (read only), running processes, links, folders and download blocks.</summary>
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

        public static bool IsSteamRunning()
        {
            var running = Process.GetProcessesByName("steam");
            foreach (var process in running) process.Dispose();
            return running.Length > 0;
        }

        /// <summary>
        /// Whether somebody is signed in to the running Steam. Steam keeps the account's number in the registry, 0 while
        /// nobody is signed in. Without that value there is no telling, so this says yes. The number is never shown or logged.
        /// </summary>
        public static bool IsSteamSignedIn() =>
            ReadRegistryNumber(RegistryHive.CurrentUser, RegistryView.Default, @"Software\Valve\Steam\ActiveProcess", "ActiveUser") != 0;

        /// <summary>Waits up to the timeout until somebody is signed in to Steam.</summary>
        public static void WaitForSteamSignIn(TimeSpan timeout)
        {
            var until = DateTime.UtcNow + timeout;
            while (!IsSteamSignedIn() && DateTime.UtcNow < until) Thread.Sleep(1000);
        }

        /// <summary>Windows 11's Smart App Control is blocking unsigned programs and DLLs (1), not just watching (2) or off (0).</summary>
        public static bool SmartAppControlIsOn() =>
            ReadRegistryNumber(RegistryHive.LocalMachine, RegistryView.Registry64, @"SYSTEM\CurrentControlSet\Control\CI\Policy",
                "VerifiedAndReputablePolicyState") == 1;

        /// <summary>This PC's memory, or 0 when Windows doesn't say.</summary>
        public static double MemoryGigabytes()
        {
            var status = new MemoryStatus { Length = (uint)Marshal.SizeOf(typeof(MemoryStatus)) };
            return GlobalMemoryStatusEx(ref status) ? status.TotalPhysical / (1024.0 * 1024 * 1024) : 0;
        }

        /// <summary>
        /// For a long download with nobody at the PC, until the result is disposed, on the same thread: Windows doesn't go to
        /// sleep by itself (the screen may still go dark), and a click into the window doesn't hold setup up. Windows' old
        /// console window takes a click for the start of a selection and lets nothing be written until a key is pressed.
        /// </summary>
        public static IDisposable KeepGoing()
        {
            SetThreadExecutionState(ExecutionContinuous | ExecutionSystemRequired);
            return new Going();
        }

        private sealed class Going : IDisposable
        {
            private readonly IntPtr _input = GetStdHandle(StandardInput);
            private readonly uint _mode;
            private readonly bool _changed;

            public Going()
            {
                _changed = GetConsoleMode(_input, out _mode) && (_mode & QuickEdit) != 0 && SetConsoleMode(_input, _mode & ~QuickEdit | ExtendedFlags);
            }

            public void Dispose()
            {
                if (_changed) SetConsoleMode(_input, _mode | ExtendedFlags);
                SetThreadExecutionState(ExecutionContinuous);
            }
        }

        private const uint ExecutionContinuous = 0x80000000, ExecutionSystemRequired = 1;
        private const int StandardInput = -10;
        private const uint QuickEdit = 0x40, ExtendedFlags = 0x80;

        [DllImport("kernel32.dll")]
        private static extern uint SetThreadExecutionState(uint flags);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetStdHandle(int which);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetConsoleMode(IntPtr console, out uint mode);

        [DllImport("kernel32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool SetConsoleMode(IntPtr console, uint mode);

        /// <summary>Free space on the drive of this folder, or 0 when Windows doesn't say.</summary>
        public static double FreeGigabytes(string folder)
        {
            try
            {
                return new DriveInfo(Path.GetPathRoot(Path.GetFullPath(folder))).AvailableFreeSpace / (1024.0 * 1024 * 1024);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                return 0;
            }
        }

        /// <summary>Starts Steam and waits up to the timeout for its process.</summary>
        public static bool StartSteam(string steamExe, TimeSpan timeout)
        {
            try
            {
                if (steamExe != null) Process.Start(new ProcessStartInfo(steamExe) { UseShellExecute = true })?.Dispose();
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
                Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
            }
            catch (Exception ex)
            {
                Ui.Log("Opening " + url + " failed: " + ex.Message);
                Ui.Detail("Open this yourself: " + url);
            }
        }

        /// <summary>Opens the file's folder in Explorer with the file selected.</summary>
        public static void ShowInExplorer(string file)
        {
            try
            {
                string explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
                Process.Start(new ProcessStartInfo(explorer, "/select,\"" + file + "\"") { UseShellExecute = true })?.Dispose();
            }
            catch (Exception ex)
            {
                Ui.Log("Showing " + file + " failed: " + ex.Message);
            }
        }

        /// <summary>
        /// Moves a file or folder to the Recycle Bin, without any window. Only on this PC's own drives: a USB stick or a
        /// network drive has no Recycle Bin, and Windows would delete for good there.
        /// </summary>
        public static bool Recycle(string path)
        {
            string full = Path.GetFullPath(path);
            string root = Path.GetPathRoot(full);
            if (!Environment.Is64BitProcess || root.StartsWith(@"\\", StringComparison.Ordinal) || new DriveInfo(root).DriveType != DriveType.Fixed) return false;
            var operation = new ShellFileOperation
            {
                Function = ShellDelete,
                From = full + "\0", // a list of paths, which ends with an empty one
                Flags = ShellAllowUndo | ShellNoConfirmation | ShellSilent | ShellNoErrorWindow,
            };
            int error = SHFileOperationW(ref operation);
            if (error != 0) Ui.Log("Moving " + full + " to the Recycle Bin failed: error " + error);
            return error == 0 && !operation.Aborted && !File.Exists(full) && !Directory.Exists(full);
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

        /// <summary>Windows' MEMORYSTATUSEX.</summary>
        [StructLayout(LayoutKind.Sequential)]
        private struct MemoryStatus
        {
            public uint Length;
            public uint MemoryLoad;
            public ulong TotalPhysical;
            public ulong AvailablePhysical;
            public ulong TotalPageFile;
            public ulong AvailablePageFile;
            public ulong TotalVirtual;
            public ulong AvailableVirtual;
            public ulong AvailableExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MemoryStatus status);

        private const uint ShellDelete = 3;
        private const ushort ShellSilent = 0x4, ShellNoConfirmation = 0x10, ShellAllowUndo = 0x40, ShellNoErrorWindow = 0x400;

        /// <summary>Windows' SHFILEOPSTRUCT, as 64-bit programs lay it out.</summary>
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ShellFileOperation
        {
            public IntPtr Window;
            public uint Function;
            public string From;
            public string To;
            public ushort Flags;
            [MarshalAs(UnmanagedType.Bool)] public bool Aborted;
            public IntPtr NameMappings;
            public string ProgressTitle;
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        private static extern int SHFileOperationW(ref ShellFileOperation operation);

        private const uint InvalidFileAttributes = 0xFFFFFFFF;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern uint GetFileAttributesW(string path);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool DeleteFileW(string path);

        private static string ReadRegistry(RegistryHive hive, RegistryView view, string key, string name) =>
            ReadRegistryValue(hive, view, key, name) as string;

        private static int? ReadRegistryNumber(RegistryHive hive, RegistryView view, string key, string name) =>
            ReadRegistryValue(hive, view, key, name) as int?;

        private static object ReadRegistryValue(RegistryHive hive, RegistryView view, string key, string name)
        {
            try
            {
                using (var baseKey = RegistryKey.OpenBaseKey(hive, view))
                using (var subKey = baseKey.OpenSubKey(key))
                {
                    return subKey?.GetValue(name);
                }
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
