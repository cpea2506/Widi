# Checks where the lookup popup opens for a selected word in several apps, using the log of the installed app.
#   .\tests\placement-tests.ps1
# Every app that is installed gets a private profile, so the windows of the user are never touched. Apps that are
# missing are skipped. When an app exposes no selection rectangle the popup falls back to the pointer, which is
# logged as "fallback used, not asserted".
param([string]$ArtifactDirectory = (Join-Path $PSScriptRoot ('artifacts-' + [guid]::NewGuid().ToString('N').Substring(0, 8))))

$ErrorActionPreference = 'Stop'
Add-Type -TypeDefinition @'
using System; using System.Runtime.InteropServices;
public static class Pt {
  [DllImport("user32.dll")] public static extern bool SetCursorPos(int x, int y);
  [DllImport("user32.dll")] public static extern void mouse_event(uint f, int dx, int dy, uint d, UIntPtr e);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte sc, uint fl, UIntPtr ex);
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [StructLayout(LayoutKind.Sequential)] public struct RECT { public int L, T, R, B; }
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out RECT r);
  delegate bool EnumProc(IntPtr h, IntPtr l);
  [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
  [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
  [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int GetWindowText(IntPtr h, System.Text.StringBuilder s, int n);
  public static string TitleOf(IntPtr h) { var sb = new System.Text.StringBuilder(256); GetWindowText(h, sb, 256); return sb.ToString(); }
  public static string ForegroundTitle() { return TitleOf(GetForegroundWindow()); }
  public static IntPtr FindTitle(string prefix) {
    IntPtr found = IntPtr.Zero;
    EnumWindows((h, l) => { if (found == IntPtr.Zero && IsWindowVisible(h) && TitleOf(h).StartsWith(prefix)) found = h; return true; }, IntPtr.Zero);
    return found;
  }
}
'@
[Pt]::SetProcessDPIAware() | Out-Null

$package = Get-AppxPackage | Where-Object { $_.Name -match 'CPea2506\.Widi' } | Select-Object -First 1
if (-not $package -or -not (Get-Process Widi -ErrorAction SilentlyContinue)) { throw 'The installed app is not running.' }
$logPath = Join-Path $env:LOCALAPPDATA "Packages\$($package.PackageFamilyName)\LocalState\app.log"
$work = Join-Path $env:TEMP ('widi-placement-' + [guid]::NewGuid().ToString('N').Substring(0, 8))
New-Item -ItemType Directory $work | Out-Null
New-Item -ItemType Directory $ArtifactDirectory -Force | Out-Null
$rows = [Collections.Generic.List[object]]::new()
$words = (1..400 | ForEach-Object { 'serendipity' }) -join ' '

function New-MediumLink([string]$Exe, [string]$Arguments) {
    # Explorer starts shortcuts at medium integrity, like the installed app. A child of this shell would be elevated.
    $link = Join-Path $work ([guid]::NewGuid().ToString('N') + '.lnk')
    $shortcut = (New-Object -ComObject WScript.Shell).CreateShortcut($link)
    $shortcut.TargetPath = $Exe; $shortcut.Arguments = $Arguments; $shortcut.Save()
    return $link
}

$edge = 'C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe'
$chrome = @('C:\Program Files\Google\Chrome\Application\chrome.exe', 'C:\Program Files (x86)\Google\Chrome\Application\chrome.exe') | Where-Object { Test-Path $_ } | Select-Object -First 1
$firefox = 'C:\Program Files\Mozilla Firefox\firefox.exe'
$code = Join-Path $env:LOCALAPPDATA 'Programs\Microsoft VS Code\Code.exe'
$word = 'C:\Program Files\Microsoft Office\root\Office16\WINWORD.EXE'

$apps = @(
    @{ Name = 'Notepad'; Exe = 'notepad.exe'; Kind = 'text'; X = 60 },
    @{ Name = 'Edge'; Exe = $edge; Kind = 'html'; X = 140; Args = { param($p, $u) "--user-data-dir=`"$work\edge`" --no-first-run --no-default-browser-check --new-window $u" } },
    @{ Name = 'Chrome'; Exe = $chrome; Kind = 'html'; X = 140; Args = { param($p, $u) "--user-data-dir=`"$work\chrome`" --no-first-run --no-default-browser-check --new-window $u" } },
    @{ Name = 'Firefox'; Exe = $firefox; Kind = 'html'; X = 140; Args = { param($p, $u) "-no-remote -new-instance -profile `"$work\firefox`" $u" } },
    @{ Name = 'VS Code'; Exe = $code; Kind = 'text'; X = 130; Args = { param($p, $u) "--user-data-dir `"$work\code`" --extensions-dir `"$work\codeext`" --new-window `"$p`"" } },
    @{ Name = 'Word'; Exe = $word; Kind = 'text'; X = 130; Args = { param($p, $u) "/w `"$p`"" } }
)

function Get-LogTail { if (Test-Path $logPath) { @(Get-Content $logPath) } else { @() } }

function Invoke-Trigger([string]$Mode, $Point, $Far) {
    # Returns the popup rectangle ($null when it did not appear) after triggering through the hotkey or a Ctrl+Alt+click.
    $before = (Get-LogTail).Count
    if ($Mode -eq 'hotkey') {
        [Pt]::SetCursorPos($Far.X, $Far.Y) | Out-Null; Start-Sleep -Milliseconds 300
        [Pt]::keybd_event(0x11, 0, 0, [UIntPtr]::Zero); [Pt]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero); [Pt]::keybd_event(0x44, 0, 0, [UIntPtr]::Zero)
        Start-Sleep -Milliseconds 150
        [Pt]::keybd_event(0x44, 0, 2, [UIntPtr]::Zero); [Pt]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero); [Pt]::keybd_event(0x11, 0, 2, [UIntPtr]::Zero)
    } else {
        [Pt]::SetCursorPos($Point.X, $Point.Y) | Out-Null; Start-Sleep -Milliseconds 300
        [Pt]::keybd_event(0x11, 0, 0, [UIntPtr]::Zero); [Pt]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 200
        [Pt]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 100; [Pt]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero)
        Start-Sleep -Milliseconds 300
        [Pt]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero); [Pt]::keybd_event(0x11, 0, 2, [UIntPtr]::Zero)
    }
    $end = (Get-Date).AddSeconds(10); $popup = [IntPtr]::Zero
    while ((Get-Date) -lt $end -and $popup -eq [IntPtr]::Zero) { Start-Sleep -Milliseconds 150; $popup = [Pt]::FindTitle('Dictionary lookup') }
    Start-Sleep -Milliseconds 400
    $step = ((Get-LogTail | Select-Object -Skip $before) | Where-Object { $_ -match "Selection rectangle from step '(.+)'" } | Select-Object -Last 1)
    $step = if ($step -match "step '(.+)'") { $Matches[1] } else { 'none' }
    $rect = $null
    if ($popup -ne [IntPtr]::Zero) { $rect = New-Object Pt+RECT; [Pt]::GetWindowRect($popup, [ref]$rect) | Out-Null }
    # Dismiss with Esc and wait for the popup to go.
    if ($popup -ne [IntPtr]::Zero) {
        [Pt]::keybd_event(0x1B, 0, 0, [UIntPtr]::Zero); [Pt]::keybd_event(0x1B, 0, 2, [UIntPtr]::Zero)
        $end = (Get-Date).AddSeconds(3); while ((Get-Date) -lt $end -and [Pt]::FindTitle('Dictionary lookup') -ne [IntPtr]::Zero) { Start-Sleep -Milliseconds 100 }
    }
    return @{ Rect = $rect; Step = $step }
}

foreach ($app in $apps) {
    $name = $app.Name
    if (-not $app.Exe -or ($app.Exe -ne 'notepad.exe' -and -not (Test-Path $app.Exe))) {
        Write-Host "SKIP $name : not installed."; $rows.Add([pscustomobject]@{ App = $name; Mode = '-'; Step = '-'; Result = 'skipped (not installed)' }); continue
    }
    $marker = 'widiplace' + [guid]::NewGuid().ToString('N').Substring(0, 6)
    $ext = if ($app.Kind -eq 'html') { 'html' } else { 'txt' }
    $file = Join-Path $work "$marker.$ext"
    if ($app.Kind -eq 'html') { Set-Content $file "<html><head><title>$marker</title></head><body style='font:48px sans-serif;margin:0'>$words</body></html>" }
    else { Set-Content $file (1..60 | ForEach-Object { $words.Substring(0, 220) }) }
    try {
        if ($name -eq 'Notepad') { explorer.exe $file }
        else {
            $url = ([Uri]$file).AbsoluteUri
            explorer.exe (New-MediumLink $app.Exe (& $app.Args $file $url))
        }
        $window = [IntPtr]::Zero; $end = (Get-Date).AddSeconds(30)
        while ((Get-Date) -lt $end -and $window -eq [IntPtr]::Zero) { Start-Sleep -Milliseconds 500; $window = [Pt]::FindTitle($marker) }
        if ($window -eq [IntPtr]::Zero) { Write-Host "SKIP $name : window did not open."; $rows.Add([pscustomobject]@{ App = $name; Mode = '-'; Step = '-'; Result = 'skipped (window did not open)' }); continue }
        Start-Sleep -Seconds 3
        $attempt = 0
        # The hotkey runs twice because browsers build their accessibility tree on the first request.
        foreach ($mode in 'hotkey', 'hotkey', 'click') {
            $attempt++
            [Pt]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero); [Pt]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
            [Pt]::SetForegroundWindow($window) | Out-Null; Start-Sleep -Milliseconds 800
            if (-not [Pt]::ForegroundTitle().StartsWith($marker)) { $rows.Add([pscustomobject]@{ App = $name; Mode = $mode; Step = '-'; Result = 'skipped (could not focus)' }); continue }
            $r = New-Object Pt+RECT; [Pt]::GetWindowRect($window, [ref]$r) | Out-Null
            # The first word of a text line sits near the left edge of every app, so click there.
            $point = [pscustomobject]@{ X = $r.L + $app.X; Y = [int](($r.T + $r.B) / 2) + $(if ($mode -eq 'click') { 60 } else { 0 }) }
            $far = [pscustomobject]@{ X = $r.R - 60; Y = $r.B - 60 }
            # Select a word with a double-click, then trigger from a pointer that is far away.
            [Pt]::SetCursorPos($point.X, $point.Y) | Out-Null; Start-Sleep -Milliseconds 300
            # A first click gives the document the focus, because the first click into an app may be used only to activate it.
            [Pt]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); [Pt]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 600
            if ($mode -eq 'hotkey') { 1..2 | ForEach-Object { [Pt]::mouse_event(2, 0, 0, 0, [UIntPtr]::Zero); [Pt]::mouse_event(4, 0, 0, 0, [UIntPtr]::Zero); Start-Sleep -Milliseconds 60 }; Start-Sleep -Milliseconds 400 }
            $result = Invoke-Trigger $mode $point $far
            $popup = $result.Rect; $step = $result.Step
            if ($null -eq $popup) { $verdict = 'FAIL popup did not appear' }
            else {
                $nearWord = ($popup.L -ge $point.X - 400 -and $popup.L -le $point.X + 500 -and $popup.T -ge $point.Y - 60 -and $popup.T -le $point.Y + 220)
                $nearPointer = ($mode -eq 'hotkey' -and [math]::Abs($popup.L - $far.X) -lt 120 -and [math]::Abs($popup.T - $far.Y) -lt 120)
                if ($step -eq 'none') { $verdict = 'fallback used, not asserted' }
                elseif ($nearWord) { $verdict = 'PASS near the selection' }
                else { $verdict = "FAIL popup at $($popup.L),$($popup.T), word at $($point.X),$($point.Y)" }
            }
            Write-Host ("{0,-8} {1,-9} step={2,-40} {3}" -f $name, $mode, $step, $verdict)
            $rows.Add([pscustomobject]@{ App = $name; Mode = $(if ($mode -eq 'hotkey') { if ($attempt -eq 1) { 'hotkey 1st' } else { 'hotkey 2nd' } } else { $mode }); Step = $step; Result = $verdict })
            Start-Sleep -Milliseconds 800
        }
    } finally {
        # Only processes started with the private profile or the private file are closed.
        Get-CimInstance Win32_Process | Where-Object { $_.CommandLine -and $_.CommandLine -like "*$work*" -and $_.ProcessId -ne $PID } | ForEach-Object { Stop-Process -Id $_.ProcessId -Force -ErrorAction SilentlyContinue }
        if ($name -eq 'Notepad' -or $name -eq 'Word') {
            $w = [Pt]::FindTitle($marker)
            if ($w -ne [IntPtr]::Zero) {
                [Pt]::keybd_event(0x12, 0, 0, [UIntPtr]::Zero); [Pt]::keybd_event(0x12, 0, 2, [UIntPtr]::Zero)
                [Pt]::SetForegroundWindow($w) | Out-Null; Start-Sleep -Milliseconds 600
                if ([Pt]::ForegroundTitle().StartsWith($marker)) {
                    [Pt]::keybd_event(0x11, 0, 0, [UIntPtr]::Zero); [Pt]::keybd_event(0x57, 0, 0, [UIntPtr]::Zero); [Pt]::keybd_event(0x57, 0, 2, [UIntPtr]::Zero); [Pt]::keybd_event(0x11, 0, 2, [UIntPtr]::Zero)
                    Start-Sleep -Milliseconds 800
                    # Notepad asks to save the unsaved selection? It does not: the file is unchanged.
                }
            }
        }
        Start-Sleep -Seconds 1
        Remove-Item $file -ErrorAction SilentlyContinue
    }
}
Remove-Item $work -Recurse -Force -ErrorAction SilentlyContinue
$rows | Format-Table -AutoSize | Out-String -Width 200 | Write-Host
$rows | ConvertTo-Json | Set-Content (Join-Path $ArtifactDirectory 'placement-results.json')
$failed = @($rows | Where-Object { $_.Result -like 'FAIL*' })
if ($failed.Count -gt 0) { Write-Host "Failed: $($failed.Count)"; exit 1 }
Write-Host 'Placement checks done.'
