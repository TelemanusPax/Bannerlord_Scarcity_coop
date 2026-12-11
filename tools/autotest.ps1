<#
.SYNOPSIS
  Automated soak test: deploys the staged module, starts Bannerlord directly with /sns_autotest, waits until the mod's
  harness has run the requested number of in-game days at fast-forward and quit, then prints the verdict, any errors
  from the Scarcity & Steel log and any exceptions in the game's rgl log that mention the mod.

.DESCRIPTION
  The harness starts a fresh sandbox campaign, never saves (all save paths are blocked) and quits by itself.
  With -Battles N it first fights N real field battles (battle smoke test, /sns_autotest_battles:N): a large mixed army
  against a hostile party next to the player, started through the encounter menu's "attack", Charge ordered, run at
  fast-forward until one side is beaten (5 real minutes at most), then the post-battle screens are closed and the day
  soak follows. Battles never run in a Coop process.
  With -Squad (and -Battles N) each battle is the squad test instead (/sns_autotest_squad): four tavern sellswords
  against ten looters, held in shield wall and charged when the looters come close; it checks that they attack.
  Three variants take turns: Charge straight from the shield wall, line first (the comparison), and the men left
  unalerted after deployment (the state of soldiers the game's start-of-battle wake-up missed), which tactics.troop_wake
  must wake (the check fails if nothing does); the player attacks in battles 1-3, the looters attack in 4-6, and so
  on.
  With -UiShots it first opens the mod's windows on the campaign map and saves a screenshot of each next to the
  log (sns_ui_*.png; /sns_autotest_ui).
  With -WithCoop, Coop is loaded but no Coop session runs, as in each player's game before hosting or joining; the
  mod's log is then ScarcityAndSteel_client.log. Coop v0.1.8 applies its game patches only when a session starts
  (hosting or joining) and keeps them until the game closes, so this run plays like single-player with Coop's
  assemblies and start-up patches loaded.
  When the list of loaded modules differs from the game's last start (with and without -WithCoop, say), the game
  shows an OK-only "Mod change detected" notice (it clears its runtime shader cache) and waits; the script presses
  OK on that exact notice and on nothing else.
  Requires Steam to be running. Refuses to start if Bannerlord is already running.

.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 30
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 1 -Battles 2   # battle smoke test
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 1 -Battles 6 -Squad   # squad test, every variant from both sides
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 30 -CoopServer   # Coop server process
  powershell -NoProfile -ExecutionPolicy Bypass -File tools\autotest.ps1 -Days 3 -Battles 1 -WithCoop   # Coop loaded, no session
#>
param(
    [int]$Days = 30,
    [int]$Battles = 0,
    [switch]$UiShots,
    [switch]$Squad,
    [switch]$CoopServer,
    [switch]$WithCoop,
    [int]$TimeoutMinutes = 75,
    [string]$GameFolder = 'C:\Program Files (x86)\Steam\steamapps\common\Mount & Blade II Bannerlord'
)
$ErrorActionPreference = 'Stop'
$bin = Join-Path $GameFolder 'bin\Win64_Shipping_Client'
$exe = Join-Path $bin 'Bannerlord.exe'
$logDir = Join-Path $env:ProgramData 'Mount and Blade II Bannerlord\logs'

if ($CoopServer -and $WithCoop) { throw 'Use -CoopServer or -WithCoop, not both.' }
if (Get-Process -Name 'Bannerlord*' -ErrorAction SilentlyContinue) { throw 'Bannerlord is already running; close it first.' }
if (-not (Get-Process -Name 'steam' -ErrorAction SilentlyContinue)) { throw 'Steam is not running; start Steam and sign in first.' }

& (Join-Path $PSScriptRoot 'deploy.ps1') -GameFolder $GameFolder

$modules = @('Native', 'SandBoxCore', 'Sandbox', 'StoryMode', 'CustomBattle')
if ($CoopServer -or $WithCoop) { $modules += 'Coop' }
$modules += 'ScarcityAndSteel'
$gameArgs = @('/singleplayer')
if ($CoopServer) { $gameArgs += '/server' }
$gameArgs += @('/sns_autotest', "/sns_autotest_days:$Days")
if ($Battles -gt 0) { $gameArgs += "/sns_autotest_battles:$Battles" }
if ($UiShots) { $gameArgs += '/sns_autotest_ui' }
if ($Squad) { $gameArgs += '/sns_autotest_squad' }
$gameArgs += ('_MODULES_*' + ($modules -join '*') + '*_MODULES_')

# The harness allows itself 12 more real minutes per battle; wait a little longer than that.
$waitMinutes = $TimeoutMinutes + 13 * [Math]::Max(0, $Battles)

# The game's "Mod change detected" notice: a message box with one OK button that blocks start-up until pressed.
Add-Type @'
using System; using System.Text; using System.Runtime.InteropServices;
public static class SnsGameNotice {
    delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc f, IntPtr l);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr p, EnumProc f, IntPtr l);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32.dll")] static extern int GetDlgCtrlID(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, uint m, IntPtr w, IntPtr l);
    static string Text(IntPtr h) { var s = new StringBuilder(2048); GetWindowText(h, s, 2048); return s.ToString(); }
    static string Class(IntPtr h) { var s = new StringBuilder(256); GetClassName(h, s, 256); return s.ToString(); }
    // Presses OK on the process's "Mod change detected" box if it has exactly one button, OK, and the game's text.
    public static string PressOk(uint pid) {
        string result = null;
        EnumWindows((h, l) => {
            uint owner; GetWindowThreadProcessId(h, out owner);
            if (owner != pid || Class(h) != "#32770" || Text(h) != "Mod change detected") return true;
            IntPtr ok = IntPtr.Zero; int buttons = 0; bool known = false;
            EnumChildWindows(h, (c, l2) => {
                string cls = Class(c), t = Text(c);
                if (cls == "Button") { buttons++; if (t == "OK") ok = c; }
                if (cls == "Static" && t.StartsWith("A change in your active mods was detected.")) known = true;
                return true;
            }, IntPtr.Zero);
            if (ok == IntPtr.Zero || buttons != 1 || !known) { result = "a \"Mod change detected\" box with unexpected text or buttons; left alone"; return false; }
            PostMessage(h, 0x0111 /* WM_COMMAND */, (IntPtr)GetDlgCtrlID(ok), ok);
            result = "pressed OK on \"Mod change detected\" (the game clears its runtime shader cache)";
            return false;
        }, IntPtr.Zero);
        return result;
    }
}
'@

$started = Get-Date
"Launching: Bannerlord.exe $($gameArgs -join ' ')"
$p = Start-Process -FilePath $exe -ArgumentList $gameArgs -WorkingDirectory $bin -PassThru
$deadline = $started.AddMinutes($waitMinutes)
$noticeSeen = $false
while (-not $p.WaitForExit(2000)) {
    if (-not $noticeSeen -and ((Get-Date) - $started).TotalMinutes -lt 15) {
        $notice = [SnsGameNotice]::PressOk([uint32]$p.Id)
        if ($notice) { "Game start-up: $notice."; $noticeSeen = $true }
    }
    if ((Get-Date) -ge $deadline) {
        "TIMEOUT after $waitMinutes minutes; stopping the game."
        Stop-Process -Id $p.Id -Force
        $p.WaitForExit(30000) | Out-Null
        break
    }
}
"Game exited after $([int]((Get-Date) - $started).TotalMinutes) minutes with code $($p.ExitCode)."

$role = if ($CoopServer) { 'server' } elseif ($WithCoop) { 'client' } else { 'local' }
$ourLog = Join-Path $logDir "ScarcityAndSteel_$role.log"
$ourLogFresh = (Test-Path $ourLog) -and (Get-Item $ourLog).LastWriteTime -ge $started
if ($ourLogFresh) {
    "--- $ourLog (autotest lines, warnings, errors)"
    Select-String -Path $ourLog -Pattern '\[autotest\]|\[ERROR\]|\[WARN \]|Harmony |Features:' | ForEach-Object { $_.Line }
} elseif (Test-Path $ourLog) {
    "$ourLog was not written by this run (last written $((Get-Item $ourLog).LastWriteTime)); the module may not have loaded."
} else {
    "No Scarcity & Steel log at $ourLog (the module may not have loaded)."
}

$rgl = Get-ChildItem $logDir -Filter 'rgl_log_*.txt' -ErrorAction SilentlyContinue |
    Where-Object { $_.LastWriteTime -ge $started -and $_.Name -notmatch 'errors' } | Sort-Object LastWriteTime -Descending | Select-Object -First 1
if ($rgl) {
    "--- $($rgl.FullName) (lines mentioning the mod or exceptions)"
    Select-String -Path $rgl.FullName -Pattern 'ScarcityAndSteel|Exception' | Select-Object -First 60 | ForEach-Object { $_.Line }
}

if ($Battles -gt 0 -and $ourLogFresh) {
    "--- battle smoke test ($Battles requested): battle lines and the verdict"
    Select-String -Path $ourLog -Pattern '\[autotest\] (battle|battles |RESULT)' | ForEach-Object { $_.Line }
}
