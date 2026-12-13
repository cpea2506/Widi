# Local UI test run for Widi using the winapp ui harness.
#   .\tests\ui-tests.ps1                 # builds + launches the app, runs every test
#   .\tests\ui-tests.ps1 -AppPid 1234    # reuse an already-running instance
#   .\tests\ui-tests.ps1 -Filter 'Typing*', 'Clearing*'   # run only the tests whose names match
# Needs network access (lookups hit Google Translate) and an unlocked desktop (real input for the popup test).
param(
    [int]$AppPid = 0,
    [string[]]$Filter = '*',
    [string]$ArtifactDirectory = (Join-Path $PSScriptRoot ('artifacts-' + [guid]::NewGuid().ToString('N').Substring(0, 8)))
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$projectDir = Split-Path $PSScriptRoot -Parent
$env:WINAPP_UI_WORKFLOW_ID = [guid]::NewGuid().ToString('N')
$results = [Collections.Generic.List[object]]::new()
$screenshots = [Collections.Generic.List[string]]::new()

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class Inp {
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int dx, int dy, uint d, UIntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte sc, uint fl, UIntPtr ex);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetWindowText(IntPtr h, System.Text.StringBuilder sb, int n);
  public static string ForegroundTitle() { var sb = new System.Text.StringBuilder(256); GetWindowText(GetForegroundWindow(), sb, 256); return sb.ToString(); }
  delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  public static IntPtr FindTitle(string prefix) {
    IntPtr found = IntPtr.Zero;
    EnumWindows((h, l) => { var sb = new System.Text.StringBuilder(256); GetWindowText(h, sb, 256);
      if (found == IntPtr.Zero && IsWindowVisible(h) && sb.ToString().StartsWith(prefix)) found = h; return true; }, IntPtr.Zero);
    return found;
  }
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
  [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT p);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
}
'@
[Inp]::SetProcessDPIAware() | Out-Null   # Pixel coordinates must match the ones of the app under test.

function Invoke-WinAppChecked {
    param([string[]]$Arguments)
    $global:LASTEXITCODE = $null
    $output = @(& winapp @Arguments 2>&1)
    if ($global:LASTEXITCODE -ne 0) { throw "winapp $($Arguments -join ' ') failed (exit $global:LASTEXITCODE). $($output -join "`n")" }
    $output
}
function Invoke-Ui {
    param([string[]]$Arguments, [string]$Window)
    $sel = if ($Window) { @('-w', $Window) } else { @('-a', "$script:AppPid") }
    Invoke-WinAppChecked (@('ui') + $Arguments + $sel)
}
function Get-Windows { @(Invoke-WinAppChecked @('ui', 'list-windows', '-a', "$script:AppPid", '--json') | ConvertFrom-Json) }
function Get-MainHwnd { [string](Get-Windows | Where-Object { $_.title -eq 'Dictionary' } | Select-Object -First 1).hwnd }
function Test-UI {
    param([string]$Name, [scriptblock]$Script)
    if (-not ($Filter | Where-Object { $Name -like $_ })) { return }
    try { & $Script | Out-Null; $results.Add(@{ name = $Name; status = 'PASS' }) }
    catch { $results.Add(@{ name = $Name; status = 'FAIL'; detail = "$_" }) }
}
function Save-Screenshot {
    param([string]$Name, [string]$Hwnd)
    $path = Join-Path $ArtifactDirectory $Name
    Invoke-Ui @('screenshot', '--output', $path) -Window $Hwnd | Out-Null
    if (-not (Test-Path $path)) { throw "Screenshot missing: $path" }
    $screenshots.Add($path)
}
function Get-Text($id, $hwnd) { (Invoke-Ui @('get-value', $id, '--json') -Window $hwnd | ConvertFrom-Json).text }

try {
    New-Item -ItemType Directory -Force $ArtifactDirectory | Out-Null
    if ($AppPid -le 0) {
        Get-Process Widi -ErrorAction SilentlyContinue | Stop-Process -Force
        Push-Location $projectDir
        try {
            $raw = Invoke-WinAppChecked @('run', '.', '--detach', '--json') | Out-String
            if ($raw -notmatch '(?s)(\{\s*"AUMID".*\})') { throw "No launch JSON: $raw" }
            $launch = $Matches[1] | ConvertFrom-Json
        } finally { Pop-Location }
        $AppPid = [int]$launch.ProcessId
        Start-Sleep -Seconds 4
    }
    $hwnd = Get-MainHwnd
    if (-not $hwnd) { throw 'Main window not found.' }
    Invoke-Ui @('invoke', 'NavDictionary') -Window $hwnd | Out-Null

    Test-UI 'Empty state before any lookup' { Invoke-Ui @('wait-for', 'Type a word', '--contains', '-t', '3000') -Window $hwnd; Save-Screenshot '01-empty.png' $hwnd }

    # The result follows the search box after a short pause, so no button is pressed in these tests.
    # The idle sleeps let the history record the lookup, which happens after the text stays unchanged.
    Test-UI 'Typing looks up a word without a button' {
        Invoke-Ui @('set-value', 'QueryTextBox', 'hello') -Window $hwnd
        Invoke-Ui @('wait-for', 'English', '--contains', '-t', '15000') -Window $hwnd
        Invoke-Ui @('wait-for', 'LookupProgress', '--gone', '-t', '15000') -Window $hwnd
        Save-Screenshot '02-lookup.png' $hwnd
        Start-Sleep -Seconds 2
    }
    Test-UI 'Typing a phrase translates it' {
        Invoke-Ui @('set-value', 'QueryTextBox', 'good morning') -Window $hwnd
        Invoke-Ui @('wait-for', 'LookupProgress', '--gone', '-t', '15000') -Window $hwnd
        Invoke-Ui @('wait-for', 'good morning', '--contains', '-t', '5000') -Window $hwnd
        Start-Sleep -Seconds 2
    }
    Test-UI 'Back and forward history' {
        Invoke-Ui @('invoke', 'BackButton') -Window $hwnd
        Invoke-Ui @('wait-for', 'QueryTextBox', '--value', 'hello', '-t', '5000') -Window $hwnd
        Invoke-Ui @('invoke', 'ForwardButton') -Window $hwnd
        Invoke-Ui @('wait-for', 'QueryTextBox', '--value', 'good morning', '-t', '5000') -Window $hwnd
    }
    Test-UI 'Typing quickly shows only the final result' {
        Invoke-Ui @('set-value', 'QueryTextBox', 'apple') -Window $hwnd
        Invoke-Ui @('set-value', 'QueryTextBox', 'pear') -Window $hwnd
        Invoke-Ui @('wait-for', 'noun', '--contains', '-t', '15000') -Window $hwnd
        Invoke-Ui @('wait-for', 'LookupProgress', '--gone', '-t', '15000') -Window $hwnd
        if ((Get-Text 'QueryTextBox' $hwnd) -ne 'pear') { throw 'The search box does not show the final text.' }
        Invoke-Ui @('wait-for', 'apple', '--contains', '--gone', '-t', '3000') -Window $hwnd
    }
    Test-UI 'Clearing the search box shows the empty state' {
        Invoke-Ui @('set-value', 'QueryTextBox', '') -Window $hwnd
        Invoke-Ui @('wait-for', 'Type a word', '--contains', '-t', '5000') -Window $hwnd
    }
    Test-UI 'Menu bar: Go > Settings and View' {
        Invoke-Ui @('invoke', 'MenuGo') -Window $hwnd
        Invoke-Ui @('wait-for', 'MenuSettings', '-t', '3000') -Window $hwnd
        Invoke-Ui @('invoke', 'MenuSettings') -Window $hwnd
        Invoke-Ui @('wait-for', 'MouseLookupToggle', '-t', '3000') -Window $hwnd
        Save-Screenshot '03-settings.png' $hwnd
        Invoke-Ui @('invoke', 'MenuView') -Window $hwnd
        Invoke-Ui @('wait-for', 'MenuFullEntry', '-t', '3000') -Window $hwnd
        Invoke-Ui @('send-keys', 'escape', '--via', 'send-input') -Window $hwnd
    }
    Test-UI 'Settings: mouse lookup toggle' {
        Invoke-Ui @('wait-for', 'MouseLookupToggle', '--value', 'On', '-t', '3000') -Window $hwnd
        Invoke-Ui @('invoke', 'MouseLookupToggle') -Window $hwnd
        Invoke-Ui @('wait-for', 'MouseLookupToggle', '--value', 'Off', '-t', '3000') -Window $hwnd
        Invoke-Ui @('invoke', 'MouseLookupToggle') -Window $hwnd
        Invoke-Ui @('wait-for', 'MouseLookupToggle', '--value', 'On', '-t', '3000') -Window $hwnd
    }
    Test-UI 'Settings: start with Windows round-trips through the StartupTask API' {
        $before = Get-Text 'StartWithWindowsToggle' $hwnd
        Invoke-Ui @('invoke', 'StartWithWindowsToggle') -Window $hwnd
        Start-Sleep -Seconds 2
        $after = Get-Text 'StartWithWindowsToggle' $hwnd
        if ($before -eq $after) { throw "Toggle did not change ($before)." }
        Invoke-Ui @('invoke', 'StartWithWindowsToggle') -Window $hwnd   # restore
        Start-Sleep -Seconds 2
        if ((Get-Text 'StartWithWindowsToggle' $hwnd) -ne $before) { throw 'Toggle did not restore.' }
    }
    Test-UI 'Popup: Ctrl+Alt+click on a word in Notepad' {
        $name = 'wd-ui-test-' + [guid]::NewGuid().ToString('N').Substring(0, 8) + '.txt'
        $file = Join-Path $env:TEMP $name
        Set-Content $file 'serendipity is lovely'
        $win = $null
        explorer.exe $file   # medium integrity like the installed app (UIPI hides input of elevated windows from it)
        try {
            for ($i = 0; $i -lt 30 -and -not $win; $i++) {
                Start-Sleep -Milliseconds 500
                # Notepad may open the file as a tab of an existing window, so search all windows, not just process main windows.
                $found = [Inp]::FindTitle($name)
                if ($found -ne [IntPtr]::Zero) { $win = [pscustomobject]@{ MainWindowHandle = $found } }
            }
            if (-not $win) { throw 'Notepad window not found.' }
            # A lone Alt tap lets this process take the foreground from the window Explorer just opened.
            [Inp]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero); [Inp]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
            [Inp]::SetForegroundWindow($win.MainWindowHandle) | Out-Null; Start-Sleep -Seconds 1
            if ([Inp]::ForegroundTitle() -notlike "$name*") { throw "Notepad is not in front (foreground: $([Inp]::ForegroundTitle()))." }
            $r =New-Object Inp+RECT; [Inp]::GetWindowRect($win.MainWindowHandle, [ref]$r) | Out-Null
            [Inp]::SetCursorPos($r.L + 60, $r.T + 150) | Out-Null; Start-Sleep -Milliseconds 300
            function Wait-Popup([bool]$Visible, [int]$Seconds = 6) {
                $end = (Get-Date).AddSeconds($Seconds)
                while ((Get-Date) -lt $end) { if (([Inp]::FindTitle('Dictionary lookup') -ne [IntPtr]::Zero) -eq $Visible) { return $true }; Start-Sleep -Milliseconds 100 }
                return $false
            }
            # Presses Ctrl+Alt, clicks the word and returns with the modifiers STILL HELD (bug B: popup must not wait for the release).
            function Start-HeldClick {
                [Inp]::SetCursorPos($r.L + 60, $r.T + 150) | Out-Null; Start-Sleep -Milliseconds 300
                [Inp]::keybd_event(0x11, 0, 0, [UIntPtr]::Zero); [Inp]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero)
                Start-Sleep -Milliseconds 200   # a human holds the modifiers before clicking
                [Inp]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 120; [Inp]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
            }
            function Stop-HeldKeys { [Inp]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero); [Inp]::keybd_event(0x11, 0, 2, [UIntPtr]::Zero) }

            # Returns the screen rectangle of the selection in the focused element, or $null when the app does not expose one.
            function Get-SelectionRect {
                try {
                    $focused = [Windows.Automation.AutomationElement]::FocusedElement
                    $pattern = $focused.GetCurrentPattern([Windows.Automation.TextPattern]::Pattern)
                    $rects = @($pattern.GetSelection()[0].GetBoundingRectangles())
                    if ($rects.Count -eq 0) { return $null }
                    return $rects[$rects.Count - 1]
                } catch { return $null }
            }
            # Asserts that the popup opens at the bottom right of the selection and not at the pointer.
            function Assert-PopupAtSelection([string]$Label, $Selection) {
                $popupHandle = [Inp]::FindTitle('Dictionary lookup')
                $pr = New-Object Inp+RECT; [Inp]::GetWindowRect($popupHandle, [ref]$pr) | Out-Null
                if ($null -eq $Selection) { Write-Host "  [$Label] selection rectangle not exposed by the app: fallback placement, not asserted"; return }
                $dx = [math]::Abs($pr.L - ($Selection.X + $Selection.Width)); $dy = [math]::Abs($pr.T - ($Selection.Y + $Selection.Height))
                Write-Host "  [$Label] popup at $($pr.L),$($pr.T); selection bottom right $([int]($Selection.X + $Selection.Width)),$([int]($Selection.Y + $Selection.Height))"
                if ($dx -gt 40 -or $dy -gt 40) { throw "[$Label] popup is not at the bottom right of the selection (off by $dx, $dy)." }
                $cp = New-Object Inp+POINT; [Inp]::GetCursorPos([ref]$cp) | Out-Null
                if ([math]::Abs($pr.L - $cp.X) -lt 100 -and [math]::Abs($pr.T - $cp.Y) -lt 100) { throw "[$Label] popup opened at the pointer." }
            }
            Start-HeldClick
            $shown = Wait-Popup $true
            Stop-HeldKeys
            if (-not $shown) { throw 'Popup did not appear while Ctrl+Alt were still held.' }
            $popup = Get-Windows | Where-Object { $_.title -eq 'Dictionary lookup' } | Select-Object -First 1
            if (-not $popup) { throw 'Popup did not appear.' }
            $ph = [string]$popup.hwnd
            Invoke-Ui @('wait-for', 'serendipity', '--contains', '-t', '10000') -Window $ph
            Save-Screenshot '04-popup.png' $ph
            $clickPopup = New-Object Inp+RECT; [Inp]::GetWindowRect([Inp]::FindTitle('Dictionary lookup'), [ref]$clickPopup) | Out-Null   # Checked below, once Notepad has the focus again.

            # Bug A: a click outside dismisses at once, without the popup ever having been focused by the user.
            [Inp]::SetCursorPos($r.L + 60, $r.T + 80) | Out-Null; Start-Sleep -Milliseconds 200
            [Inp]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); [Inp]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
            if (-not (Wait-Popup $false 2)) { throw 'Popup stayed open after a click outside it.' }

            # Esc dismisses too.
            Start-Sleep -Milliseconds 700   # past the double-trigger guard
            Start-HeldClick; $shown = Wait-Popup $true; Stop-HeldKeys
            if (-not $shown) { throw 'Popup did not appear for the Esc check.' }
            Start-Sleep -Milliseconds 500
            [Inp]::keybd_event(0x1B, 0, 0, [UIntPtr]::Zero); [Inp]::keybd_event(0x1B, 0, 2, [UIntPtr]::Zero)
            if (-not (Wait-Popup $false 2)) { throw 'Popup stayed open after Esc.' }

            # Hotkey with the pointer far from the word: the popup must still open at the selection.
            Start-Sleep -Milliseconds 700
            [Inp]::SetCursorPos($r.R - 80, $r.B - 80) | Out-Null; Start-Sleep -Milliseconds 300
            $selection = Get-SelectionRect
            [Inp]::keybd_event(0x11, 0, 0, [UIntPtr]::Zero); [Inp]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero); [Inp]::keybd_event(0x44, 0, 0, [UIntPtr]::Zero)
            Start-Sleep -Milliseconds 150
            [Inp]::keybd_event(0x44, 0, 2, [UIntPtr]::Zero); Stop-HeldKeys
            if (-not (Wait-Popup $true 8)) { throw 'Popup did not appear for Ctrl+Alt+D.' }
            Start-Sleep -Milliseconds 500
            Assert-PopupAtSelection 'Ctrl+Alt+D' $selection
            if ($null -ne $selection) {
                if ([math]::Abs($clickPopup.L - ($selection.X + $selection.Width)) -gt 40 -or [math]::Abs($clickPopup.T - ($selection.Y + $selection.Height)) -gt 40) { throw 'Ctrl+Alt+click popup is not at the bottom right of the selection.' }
                Write-Host "  [click] popup at $($clickPopup.L),$($clickPopup.T)"
            } else { Write-Host '  [click] selection rectangle not exposed: fallback placement, not asserted' }
            [Inp]::keybd_event(0x1B, 0, 0, [UIntPtr]::Zero); [Inp]::keybd_event(0x1B, 0, 2, [UIntPtr]::Zero)
            if (-not (Wait-Popup $false 2)) { throw 'Popup stayed open after Esc (hotkey).' }
            # Open in Dictionary.
            Start-Sleep -Milliseconds 700
            Start-HeldClick; $shown = Wait-Popup $true; Stop-HeldKeys
            if (-not $shown) { throw 'Popup did not appear for the Open check.' }
            $popup = Get-Windows | Where-Object { $_.title -eq 'Dictionary lookup' } | Select-Object -First 1
            $ph = [string]$popup.hwnd
            Invoke-Ui @('wait-for', 'serendipity', '--contains', '-t', '10000') -Window $ph
            Invoke-Ui @('invoke', 'OpenInDictionaryButton') -Window $ph
            Invoke-Ui @('wait-for', 'QueryTextBox', '--value', 'serendipity', '-t', '5000') -Window $hwnd
        } finally {
            # Close only our tab (Notepad may hold other tabs of the user's); Ctrl+W on the active tab.
            if ($win) {
                # A lone Alt tap lets this process take the foreground (the Dictionary window is in front after "Open in Dictionary").
                [Inp]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero); [Inp]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
                [Inp]::SetForegroundWindow($win.MainWindowHandle) | Out-Null; Start-Sleep -Milliseconds 700
                if ([Inp]::ForegroundTitle() -like "$name*") {   # never send Ctrl+W unless our Notepad tab is in front
                    [Inp]::keybd_event(0x11, 0, 0, [UIntPtr]::Zero); [Inp]::keybd_event(0x57, 0, 0, [UIntPtr]::Zero)
                    [Inp]::keybd_event(0x57, 0, 2, [UIntPtr]::Zero); [Inp]::keybd_event(0x11, 0, 2, [UIntPtr]::Zero)
                }
            }
            Start-Sleep -Seconds 1; Remove-Item $file -ErrorAction SilentlyContinue }
    }
    Test-UI 'Interactive controls have AutomationIds' {
        Invoke-Ui @('invoke', 'NavDictionary') -Window $hwnd | Out-Null
        $inspection = Invoke-Ui @('inspect', '--interactive', '--json') -Window $hwnd | ConvertFrom-Json
        function Get-Elements($nodes) { foreach ($n in $nodes) { if ($null -ne $n) { $n; Get-Elements $n.children } } }
        $els = @(Get-Elements @($inspection.windows | ForEach-Object { $_.elements }))
        if (-not $els.Count) { throw 'No elements inspected.' }
        $missing = @($els | Where-Object { $_.type -match 'Button|TextBox|ComboBox|CheckBox|ToggleSwitch|Edit' -and
            $_.name -notmatch 'Minimize|Maximize|Close|System|Restore' -and -not $_.automationId })
        if ($missing.Count) { throw "Missing AutomationIds: $(($missing | ForEach-Object { "$($_.type) '$($_.name)'" }) -join ', ')" }
    }
} catch {
    $results.Add(@{ name = 'Setup / execution'; status = 'FAIL'; detail = "$_" })
} finally {
    try { & winapp ui yield 2>&1 | Out-Null } catch { }
}

$failed = @($results | Where-Object { $_.status -eq 'FAIL' }).Count
$report = [ordered]@{ appPid = $AppPid; passed = $results.Count - $failed; failed = $failed; results = @($results.ToArray()); screenshots = @($screenshots.ToArray()) }
$report | ConvertTo-Json -Depth 6 | Set-Content (Join-Path $ArtifactDirectory 'test-results.json') -Encoding utf8
$results | ForEach-Object { '{0,-4} {1} {2}' -f $_.status, $_.name, $_.detail }
Write-Host "Passed: $($report.passed) | Failed: $failed | Artifacts: $ArtifactDirectory"
if ($failed) { exit 1 }







