# Commands to test SmileModManager's window without touching the real copy of the game or the preferences.
# Usage: . .\interface.ps1 -Data <folder> -Game <copy of the game>; then Start-App, Press, Shot, Read-Names, Stop-App
param([Parameter(Mandatory)][string]$Data, [string]$Game)
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing
Add-Type -ReferencedAssemblies System.Drawing @'
using System; using System.Drawing; using System.Runtime.InteropServices;
public static class Win {
  [StructLayout(LayoutKind.Sequential)] public struct R { public int L, T, Rr, B; }
  [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h, out R r);
  [DllImport("user32.dll")] static extern bool PrintWindow(IntPtr h, IntPtr dc, uint f);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] static extern bool GetCursorPos(out Point p);
  [DllImport("user32.dll")] static extern void mouse_event(uint f, int x, int y, uint d, UIntPtr e);
  [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(Point p);
  [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
  [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
  /// Drags with the real mouse, only if the window under the pointer is the program being tested. Then puts the pointer back.
  public static bool Drag(IntPtr h, uint pid, int x, int y, int toY) {
    Point old; GetCursorPos(out old); SetForegroundWindow(h); System.Threading.Thread.Sleep(400);
    uint over; GetWindowThreadProcessId(WindowFromPoint(new Point(x, y)), out over); if (over != pid) return false;
    SetCursorPos(x, y); mouse_event(2, 0, 0, 0, UIntPtr.Zero);
    for (int i = 1; i <= 20; i++) { SetCursorPos(x, y + (toY - y) * i / 20); mouse_event(1, 0, 0, 0, UIntPtr.Zero); System.Threading.Thread.Sleep(20); }
    mouse_event(4, 0, 0, 0, UIntPtr.Zero); SetCursorPos(old.X, old.Y); return true;
  }
  public static void Shot(IntPtr h, string path) {
    R r; GetWindowRect(h, out r);
    using (var b = new Bitmap(r.Rr - r.L, r.B - r.T)) using (var g = Graphics.FromImage(b)) {
      var dc = g.GetHdc(); PrintWindow(h, dc, 2); g.ReleaseHdc(dc); b.Save(path); } }
}
'@
[void][Win]::SetProcessDPIAware()
$exe = Join-Path $PSScriptRoot '..\SmileModManager\bin\Release\SmileModManager.exe'
New-Item -ItemType Directory -Force $Data | Out-Null
if ($Game) { [IO.File]::WriteAllText("$Data\settings.json", (@{ game = $Game } | ConvertTo-Json)) }
$env:SMILE_DATA = $Data
$script:app = $null
$A = [System.Windows.Automation.AutomationElement]; $P = [System.Windows.Automation.PropertyCondition]; $T = [System.Windows.Automation.TreeScope]

function Start-App([string[]]$Files) {
    $arg = @($Files | Where-Object { $_ } | ForEach-Object { '"' + $_ + '"' })
    $p = if ($arg) { Start-Process $exe -ArgumentList $arg -PassThru } else { Start-Process $exe -PassThru }
    if (-not $script:app -or $script:app.HasExited) { $script:app = $p; [void]$p.Handle }
    Start-Sleep -Milliseconds 2500
}
function Windows {
    $A::RootElement.FindAll($T::Children, $P::new($A::ProcessIdProperty, $script:app.Id))
    foreach ($w in $A::RootElement.FindAll($T::Children, $P::new($A::ProcessIdProperty, $script:app.Id))) {
        $w.FindAll($T::Children, $P::new($A::ControlTypeProperty, [System.Windows.Automation.ControlType]::Window)) }
}
function Find([string]$Name) {
    $w = @(Windows); [array]::Reverse($w)
    foreach ($x in $w) { $hits = $x.FindAll($T::Descendants, $P::new($A::NameProperty, $Name))
        foreach ($h in $hits) { if ($h.Current.ControlType -ne [System.Windows.Automation.ControlType]::Text) { return $h } }; if ($hits.Count) { return $hits[0] } }
    throw "Can't find '$Name'"
}
function Press([string]$Name, [int]$Wait = 900) {
    $e = Find $Name; $x = $null
    foreach ($kind in 'InvokePattern', 'TogglePattern', 'SelectionItemPattern') {
        $pattern = ([type]"System.Windows.Automation.$kind")::Pattern
        if ($e.TryGetCurrentPattern($pattern, [ref]$x)) {
            if ($kind -eq 'InvokePattern') { $x.Invoke() } elseif ($kind -eq 'TogglePattern') { $x.Toggle() } else { $x.Select() }
            Start-Sleep -Milliseconds $Wait; return
        }
    }
    throw "'$Name' can't be pressed"
}
function Read-Names { @(Windows)[-1].FindAll($T::Descendants, $P::new($A::IsOffscreenProperty, $false)) | ForEach-Object { $_.Current.Name } | Where-Object { $_ } | Select-Object -Unique }
function Shot([string]$Path) { $w = @(Windows)[-1]; [Win]::Shot([IntPtr]$w.Current.NativeWindowHandle, $Path) }
function Drag([string]$From, [string]$To) {
    $start = (Find $From).Current.BoundingRectangle; $end = (Find $To).Current.BoundingRectangle
    if (-not [Win]::Drag([IntPtr]@(Windows)[0].Current.NativeWindowHandle, $script:app.Id, $start.X + 160, $start.Y + $start.Height / 2, $end.Y + $end.Height * 0.7)) { throw 'The window is not in the foreground' }
    Start-Sleep -Milliseconds 700
}
function Order { (Get-Content "$Game\Mods\mods.json" -Raw | ConvertFrom-Json).mods | ForEach-Object { $_.id + ':' + $_.enabled } }
function Stop-App { if ($script:app -and -not $script:app.HasExited) { [void]$script:app.CloseMainWindow(); if (-not $script:app.WaitForExit(4000)) { $script:app.Kill() } } }
