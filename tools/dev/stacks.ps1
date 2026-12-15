<#
.SYNOPSIS
  Shows what a running or hung Bannerlord is doing: the .NET call stack of its busiest thread, or of all of them.
.DESCRIPTION
  Needs nothing installed: it uses the debugger engine that comes with Windows (dbgeng.dll) and .NET Framework's own
  stack reader (SOS.dll). The game is not taken over: it stands still for a second or two while the stacks are read and
  then goes on. Run it as the same user as the game.
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/stacks.ps1
  The busiest thread of the only Bannerlord that runs. A thread that shows the same method at 100% again and again is
  in an endless loop there.
.EXAMPLE
  powershell -NoProfile -ExecutionPolicy Bypass -File tools/dev/stacks.ps1 -Id 1234 -All
#>
param([int]$Id = 0, [switch]$All)
$ErrorActionPreference = 'Stop'

if ($Id -eq 0) {
    $games = @(Get-Process -Name 'Bannerlord*' -ErrorAction SilentlyContinue)
    if ($games.Count -ne 1) { throw "$($games.Count) Bannerlord processes are running ($($games.Id -join ', ')); choose one with -Id." }
    $Id = $games[0].Id
}

# The two COM interfaces, as far as they are needed. COM finds a method by its place, so the ones before it must be there.
$clientMethods = 'AttachKernel GetKernelConnectionOptions SetKernelConnectionOptions StartProcessServer ConnectProcessServer ' +
    'DisconnectProcessServer GetRunningProcessSystemIds GetRunningProcessSystemIdByExecutableName GetRunningProcessDescription ' +
    '!AttachProcess CreateProcess CreateProcessAndAttach GetProcessOptions AddProcessOptions RemoveProcessOptions SetProcessOptions ' +
    'OpenDumpFile WriteDumpFile ConnectSession StartServer OutputServers TerminateProcesses !DetachProcesses EndSession GetExitCode ' +
    'DispatchCallbacks ExitDispatch CreateClient GetInputCallbacks SetInputCallbacks GetOutputCallbacks !SetOutputCallbacks'
$controlMethods = 'GetInterrupt SetInterrupt GetInterruptTimeout SetInterruptTimeout GetLogFile OpenLogFile CloseLogFile GetLogMask ' +
    'SetLogMask Input ReturnInput Output OutputVaList ControlledOutput ControlledOutputVaList OutputPrompt OutputPromptVaList ' +
    'GetPromptText OutputCurrentState OutputVersionInformation GetNotifyEventHandle SetNotifyEventHandle Assemble Disassemble ' +
    'GetDisassembleEffectiveOffset OutputDisassembly OutputDisassemblyLines GetNearInstruction GetStackTrace GetReturnOffset ' +
    'OutputStackTrace GetDebuggeeType GetActualProcessorType GetExecutingProcessorType GetNumberPossibleExecutingProcessorTypes ' +
    'GetPossibleExecutingProcessorTypes GetNumberProcessors GetSystemVersion GetPageSize IsPointer64Bit ReadBugCheckData ' +
    'GetNumberSupportedProcessorTypes GetSupportedProcessorTypes GetProcessorTypeNames GetEffectiveProcessorType ' +
    'SetEffectiveProcessorType GetExecutionStatus SetExecutionStatus GetCodeLevel SetCodeLevel GetEngineOptions AddEngineOptions ' +
    'RemoveEngineOptions SetEngineOptions GetSystemErrorControl SetSystemErrorControl GetTextMacro SetTextMacro GetRadix SetRadix ' +
    'Evaluate CoerceValue CoerceValues !Execute ExecuteCommandFile GetNumberBreakpoints GetBreakpointByIndex GetBreakpointById ' +
    'GetBreakpointParameters AddBreakpoint RemoveBreakpoint AddExtension RemoveExtension GetExtensionByPath CallExtension ' +
    'GetExtensionFunction GetWindbgExtensionApis32 GetWindbgExtensionApis64 GetNumberEventFilters GetEventFilterText ' +
    'GetEventFilterCommand SetEventFilterCommand GetSpecificFilterParameters SetSpecificFilterParameters GetSpecificFilterArgument ' +
    'SetSpecificFilterArgument GetExceptionFilterParameters SetExceptionFilterParameters GetExceptionFilterSecondCommand ' +
    'SetExceptionFilterSecondCommand !WaitForEvent'
$signatures = @{
    '!AttachProcess'      = 'int AttachProcess(ulong server, uint processId, uint flags);'
    '!DetachProcesses'    = 'int DetachProcesses();'
    '!SetOutputCallbacks' = 'int SetOutputCallbacks(IDebugOutputCallbacks callbacks);'
    '!Execute'            = 'int Execute(uint outputControl, [MarshalAs(UnmanagedType.LPStr)] string command, uint flags);'
    '!WaitForEvent'       = 'int WaitForEvent(uint flags, uint timeout);'
}
function Get-Members([string]$names) {
    ($names.Split(' ') | ForEach-Object { if ($signatures.ContainsKey($_)) { '[PreserveSig] ' + $signatures[$_] } else { "void ${_}_();" } }) -join "`n"
}

Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;
using System.Text;
[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("4bf58045-d654-4c40-b0af-683090f356dc")]
public interface IDebugOutputCallbacks { [PreserveSig] int Output(uint mask, [MarshalAs(UnmanagedType.LPStr)] string text); }
[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("27fe5639-8407-4f47-8364-ee118fb08ac8")]
public interface IDebugClient { $(Get-Members $clientMethods) }
[ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("5182e668-105e-416e-ad92-24ef800424ba")]
public interface IDebugControl { $(Get-Members $controlMethods) }
public class Stacks : IDebugOutputCallbacks
{
    const uint NonInvasive = 1;
    [DllImport("dbgeng.dll")] static extern int DebugCreate(ref Guid iid, [MarshalAs(UnmanagedType.IUnknown)] out object client);
    readonly StringBuilder _text = new StringBuilder();
    public int Output(uint mask, string text) { _text.Append(text); return 0; }
    static void Check(int result, string what) { if (result != 0) throw new InvalidOperationException(what + " failed: 0x" + result.ToString("x8")); }
    public static string Read(int processId, string sos, string command)
    {
        var iid = typeof(IDebugClient).GUID;
        object engine;
        Check(DebugCreate(ref iid, out engine), "Starting Windows' debugger engine");
        var client = (IDebugClient)engine;
        var control = (IDebugControl)engine;
        var output = new Stacks();
        client.SetOutputCallbacks(output);
        Check(client.AttachProcess(0, (uint)processId, NonInvasive), "Looking into process " + processId);
        try
        {
            Check(control.WaitForEvent(0, 20000), "Waiting for process " + processId);
            control.Execute(0, ".load " + sos, 0);
            output._text.Length = 0;
            control.Execute(0, command, 0);
            return output._text.ToString();
        }
        finally { client.DetachProcesses(); }
    }
}
"@

$process = Get-Process -Id $Id
$before = @{}
foreach ($thread in $process.Threads) { $before[$thread.Id] = $thread.TotalProcessorTime.TotalSeconds }
Start-Sleep -Seconds 2
$process.Refresh()
$busiest = $process.Threads | Where-Object { $before.ContainsKey($_.Id) } |
    Select-Object Id, @{ n = 'Share'; e = { ($_.TotalProcessorTime.TotalSeconds - $before[$_.Id]) / 2 } } | Sort-Object Share -Descending | Select-Object -First 1
$sos = Join-Path ([Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()) 'SOS.dll'
$command = if ($All) { '~*e !clrstack' } else { "~~[0n$($busiest.Id)]s;!clrstack" }
"$($process.ProcessName) $Id, window answers: $($process.Responding), busiest thread $($busiest.Id) at $([math]::Round(100 * $busiest.Share))% of a core"
[Stacks]::Read($Id, $sos, $command)
