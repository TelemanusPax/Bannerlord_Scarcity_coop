using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using ScarcityAndSteel.Setup.Core;

namespace ScarcityAndSteel.Setup
{
    /// <summary>
    /// Gets the launcher of TAOM's makers from their own server and starts it. The player installs TAOM with it: it needs
    /// administrator rights, which only the player can give, and TAOM may only be had from its makers.
    /// </summary>
    internal static class TaomLauncher
    {
        private const int CancelledByUser = 1223;

        public static void Start(SetupPaths paths)
        {
            string exe;
            try
            {
                Ui.Status("FIX", ConsoleColor.Cyan, "Getting " + TaomPins.Launcher.What + "...");
                exe = Downloads.Ensure(TaomPins.Launcher, paths);
            }
            catch (Exception ex)
            {
                Ui.Error("The TAOM Launcher couldn't be downloaded: " + Program.Describe(ex));
                Ui.Log(ex.ToString());
                if (Ui.Confirm("Open TAOM's download page in your browser instead?", true)) Platform.OpenLink(TaomPins.DownloadPage);
                return;
            }

            try
            {
                Process.Start(new ProcessStartInfo(exe) { WorkingDirectory = Path.GetDirectoryName(exe), UseShellExecute = true })?.Dispose();
                Ui.Detail("The TAOM Launcher is starting. It takes a few seconds to show its window.");
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == CancelledByUser)
            {
                Ui.Detail("Windows didn't start it, because the question whether it may make changes was answered with No.");
            }
            catch (Exception ex) when (ex is Win32Exception || ex is IOException || ex is InvalidOperationException)
            {
                Ui.Error("The TAOM Launcher didn't start: " + ex.Message);
                Ui.Detail("Start it yourself: " + exe);
            }
        }
    }
}
