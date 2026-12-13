# Real-input tests for the hotkeys and the notification-area icon of an already running Widi.
#   .\tests\tray-hotkey-tests.ps1 -AppPid 1234
# Needs an unlocked desktop: it drives Notepad with real input and clicks the tray icon (in the overflow flyout).
param([Parameter(Mandatory)][int]$AppPid)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class Tin {
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int dx, int dy, uint d, UIntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte sc, uint fl, UIntPtr ex);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
}
'@
$results = [Collections.Generic.List[object]]::new()
function Test-Step {
    param([string]$Name, [scriptblock]$Script)
    try { & $Script | Out-Null; $results.Add(@{ name = $Name; status = 'PASS' }) } catch { $results.Add(@{ name = $Name; status = 'FAIL'; detail = "$_" }) }
}
# Presses the keys together for a human-like 250 ms, then releases them in reverse order.
function Send-Chord([int[]]$Keys) {
    foreach ($k in $Keys) { [Tin]::keybd_event($k, 0, 0, [UIntPtr]::Zero) }
    Start-Sleep -Milliseconds 250
    foreach ($k in $Keys[($Keys.Count - 1)..0]) { [Tin]::keybd_event($k, 0, 2, [UIntPtr]::Zero) }
}
function Send-Click([int]$X, [int]$Y, [switch]$Right, [int]$Times = 1) {
    [Tin]::SetCursorPos($X, $Y) | Out-Null; Start-Sleep -Milliseconds 250
    $down, $up = if ($Right) { 8, 16 } else { 2, 4 }
    1..$Times | ForEach-Object { [Tin]::mouse_event($down, 0, 0, 0, [UIntPtr]::Zero); [Tin]::mouse_event($up, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 60 }
}
function Get-AppWindows { @(& winapp ui list-windows -a $AppPid --json | ConvertFrom-Json) }
function Wait-AppWindow([string]$Title, [int]$Seconds = 8) {
    $end = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $end) { $w = Get-AppWindows | Where-Object { $_.title -eq $Title } | Select-Object -First 1; if ($w) { return $w }; Start-Sleep -Milliseconds 300 }
    throw "Window '$Title' did not appear."
}
function Wait-NoAppWindow([string]$Title, [int]$Seconds = 5) {
    $end = (Get-Date).AddSeconds($Seconds)
    while ((Get-Date) -lt $end) { if (-not (Get-AppWindows | Where-Object { $_.title -eq $Title })) { return }; Start-Sleep -Milliseconds 300 }
    throw "Window '$Title' is still open."
}
function Get-TrayIconRect {
    $root = [Windows.Automation.AutomationElement]::RootElement
    $name = [Windows.Automation.AutomationElement]::NameProperty
    $tb = $root.FindFirst('Children', (New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ClassNameProperty, 'Shell_TrayWnd')))
    $icon = $tb.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition($name, 'Dictionary')))
    if (-not $icon) {   # hidden in the overflow flyout (it may already be open)
        $ovCond = New-Object Windows.Automation.PropertyCondition([Windows.Automation.AutomationElement]::ClassNameProperty, 'TopLevelWindowForOverflowXamlIsland')
        $ov = $root.FindFirst('Children', $ovCond)
        if (-not $ov) {
            $tb.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition($name, 'Show Hidden Icons'))).GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
            Start-Sleep -Seconds 1
            $ov = $root.FindFirst('Children', $ovCond)
        }
        $icon = $ov.FindFirst('Descendants', (New-Object Windows.Automation.PropertyCondition($name, 'Dictionary')))
    }
    if (-not $icon) { throw 'Tray icon not found.' }
    $icon.Current.BoundingRectangle
}
function Click-Tray([switch]$Right) { $b = Get-TrayIconRect; Send-Click ([int]($b.X + $b.Width / 2)) ([int]($b.Y + $b.Height / 2)) -Right:$Right }
function Open-TrayMenu {
    for ($i = 0; $i -lt 3; $i++) { Click-Tray -Right; try { return Wait-AppWindow 'PopupHost' 3 } catch { } }
    throw 'Tray menu did not open.'
}
function Hide-Popup {
    # Focus the popup and press Esc (its own dismissal); fall back to clicking elsewhere (focus loss hides it).
    $p = Get-AppWindows | Where-Object { $_.title -eq 'Dictionary lookup' } | Select-Object -First 1
    if ($p) { [Tin]::SetForegroundWindow([IntPtr][int64]$p.hwnd) | Out-Null; Start-Sleep -Milliseconds 400; Send-Chord @(0x1B) }
    Start-Sleep -Milliseconds 500
    if (Get-AppWindows | Where-Object { $_.title -eq 'Dictionary lookup' }) {
        $rc = New-Object Tin+RECT; [Tin]::GetWindowRect($script:win.MainWindowHandle, [ref]$rc) | Out-Null
        Send-Click ($rc.R - 150) ($rc.B - 150)
    }
    Wait-NoAppWindow 'Dictionary lookup'
}
function Select-Word {
    [Tin]::SetForegroundWindow($script:win.MainWindowHandle) | Out-Null; Start-Sleep -Milliseconds 800
    $rc = New-Object Tin+RECT; [Tin]::GetWindowRect($script:win.MainWindowHandle, [ref]$rc) | Out-Null
    Send-Click ($rc.L + 60) ($rc.T + 150) -Times 2; Start-Sleep -Milliseconds 400
}
function Assert-PopupShows([string]$Text) {
    $p = Wait-AppWindow 'Dictionary lookup'
    & winapp ui wait-for $Text --contains -t 10000 -w ([string]$p.hwnd) | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Popup does not show '$Text'." }
}

$name = 'wd-tray-test-' + [guid]::NewGuid().ToString('N').Substring(0, 8) + '.txt'
$file = Join-Path $env:TEMP $name
Set-Content $file 'serendipity is lovely'
explorer.exe $file   # medium integrity like the installed app (UIPI hides input of elevated windows from it)
$script:win = $null
try {
    for ($i = 0; $i -lt 30 -and -not $script:win; $i++) { Start-Sleep -Milliseconds 500; $script:win = Get-Process notepad -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowTitle -like "$name*" } | Select-Object -First 1 }
    if (-not $script:win) { throw 'Notepad window not found.' }

    Test-Step 'Ctrl+Alt+D looks up the selection in Notepad' { Select-Word; Send-Chord @(0x11, 0x12, 0x44); Assert-PopupShows 'serendipity'; Hide-Popup }
    Test-Step 'Ctrl+Alt+T translates the selection in Notepad' { Select-Word; Send-Chord @(0x11, 0x12, 0x54); Assert-PopupShows 'serendipity'; Hide-Popup }
    Test-Step 'Tray icon left-click opens the main window' {
        $h = [string](Get-AppWindows | Where-Object { $_.title -eq 'Dictionary' } | Select-Object -First 1).hwnd
        if ($h) { & winapp ui invoke MenuFile -w $h | Out-Null; & winapp ui invoke MenuClose -w $h | Out-Null; Start-Sleep -Seconds 1 }   # hide it to the tray first
        Click-Tray; Wait-AppWindow 'Dictionary' | Out-Null
    }
    foreach ($item in @(@('TrayLookUp', 'Look Up Selection'), @('TrayTranslate', 'Translate Selection'))) {
        Test-Step "Tray menu: $($item[1]) on a Notepad selection" {
            Select-Word
            $menu = Open-TrayMenu
            & winapp ui invoke $item[0] -w ([string]$menu.hwnd) | Out-Null
            Assert-PopupShows 'serendipity'; Hide-Popup
        }
    }
    Test-Step 'Tray menu: Open Dictionary' {
        $menu = Open-TrayMenu
        & winapp ui invoke TrayOpen -w ([string]$menu.hwnd) | Out-Null
        Wait-AppWindow 'Dictionary' | Out-Null
    }
} catch { $results.Add(@{ name = 'Setup / execution'; status = 'FAIL'; detail = "$_" }) }
finally {
    if ($script:win) {
        [Tin]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero); [Tin]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)   # lets this process take the foreground
        [Tin]::SetForegroundWindow($script:win.MainWindowHandle) | Out-Null; Start-Sleep -Milliseconds 700
        $sb = New-Object Text.StringBuilder 256
        [Tin]::GetWindowText([Tin]::GetForegroundWindow(), $sb, 256) | Out-Null
        if ($sb.ToString() -like "$name*") { Send-Chord @(0x11, 0x57) }   # Ctrl+W: close only our tab
    }
    Start-Sleep -Seconds 1; Remove-Item $file -ErrorAction SilentlyContinue
}
$results | ForEach-Object { '{0,-4} {1} {2}' -f $_.status, $_.name, $_.detail }
if (@($results | Where-Object { $_.status -eq 'FAIL' }).Count) { exit 1 }
