# End-to-end tests: drive the real Batuta.exe and check what reaches a stand-in game window.
#
#   powershell -ExecutionPolicy Bypass -File tests\e2e\Run.ps1 [-Left 40] [-Top 40] [-Keep]
#
# Build the app first (build.cmd). The windows open at -Left/-Top. For a few seconds at a time
# the stand-in window takes the keyboard, and one scenario clicks with the real mouse: leave
# both alone while this runs. A game that happens to be open is never played into, because
# every scenario makes the stand-in window its target before it sends a key.
# -Keep leaves the data folders and the key logs in the temporary folder, to look at afterwards.
param(
    [string]$Exe = '',
    [int]$Left = 40,
    [int]$Top = 40,
    [switch]$Keep
)

$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'Driver.ps1')

$repo = Split-Path (Split-Path $PSScriptRoot)
if (-not $Exe) { $Exe = Join-Path $repo 'artifacts\bin\Batuta.exe' }
if (-not (Test-Path $Exe)) { throw "Batuta.exe not found at $Exe. Run build.cmd first." }

$work = Join-Path ([IO.Path]::GetTempPath()) ('batuta-e2e-' + $PID)
New-Item -ItemType Directory -Force $work | Out-Null

$TargetTitle = 'Batuta e2e target'
$OtherTitle = 'Batuta e2e other'
$TargetLog = Join-Path $work 'target.log'
$OtherLog = Join-Path $work 'other.log'
$Scale = 'ASDFGHJKL' * 3        # level 1 of the test song, as key codes read back from the log
$WsExTopmost = 0x8
$WsExLayered = 0x80000
$WsExNoActivate = 0x8000000

# ----- setup -----

function Build-Target {
    $compiler = Join-Path ([Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()) 'csc.exe'
    $out = Join-Path $work 'Target.exe'
    & $compiler /nologo /target:winexe "/out:$out" /r:System.Windows.Forms.dll /r:System.Drawing.dll (Join-Path $PSScriptRoot 'Target.cs') | Out-Null
    if (-not (Test-Path $out)) { throw 'Could not compile Target.cs.' }
    return $out
}

# A data folder with the shortcuts on keys no keyboard has, so nothing else can trigger them.
function New-DataFolder([string]$name, [string[]]$more = @()) {
    $data = Join-Path $work $name
    New-Item -ItemType Directory -Force (Join-Path $data 'songs') | Out-Null
    $lines = @(
        'playkey=F21', 'stopkey=F22', 'leadin=300', 'alwaysontop=False', 'miniopacity=85',
        "left=$Left", "top=$Top", 'width=460', 'height=700',
        "minileft=$($Left + 500)", "minitop=$($Top + 440)"
    ) + $more
    [IO.File]::WriteAllLines((Join-Path $data 'settings.ini'), [string[]]$lines)
    return $data
}

# One beat lasts 200 ms at 300 BPM.
function Add-TestSong([string]$data) {
    $lines = @(
        '# Batuta song', '# title: E2E Scale', '# artist: Batuta', '',
        '# level: 1', '# bpm: 300', 'a|s|d|f|g|h|j|k|l|a|s|d|f|g|h|j|k|l|a|s|d|f|g|h|j|k|l', '',
        '# level: 2', '# bpm: 300', 'a|s|d|f|[gh]|J|[kL]', '',
        '# level: 3', '# bpm: 300', 'a|s|d|{bpm 600}f|g|h'
    )
    [IO.File]::WriteAllLines((Join-Path $data 'songs\E2E Scale.txt'), [string[]]$lines)
}

# ----- what the scenarios share -----

function Open-TestSong([int]$level) {
    Invoke-Name 'E2E Scale'
    Select-Id "Level$level"
}

function Assert-Target {
    if ((Get-Name 'TargetText') -ne $TargetTitle) { throw 'The stand-in window is not the target. Stopping before any key is sent.' }
}

function Select-Target {
    Invoke-Id 'TargetButton'
    Invoke-Name $TargetTitle
    Assert-Target
}

function Get-Status { return Get-Name 'StatusText' }

function Wait-Status([string]$start, [int]$timeoutMs = 5000) {
    return Wait-Until { (Get-Status).StartsWith($start) } $timeoutMs
}

function Wait-Finished { return Wait-Status 'Fim da m' 20000 }

# The keys that went down, as letters.
function Get-Keys([string]$log) {
    return -join (Get-Downs $log | ForEach-Object { [char][int]$_.Value })
}

# The gaps, in milliseconds, between the first key of each note.
function Get-Gaps([string]$log, [string]$firstKeys) {
    $times = @()
    foreach ($down in (Get-Downs $log)) {
        if ($firstKeys.IndexOf([char][int]$down.Value) -ge 0) { $times += $down.Ms }
    }
    $gaps = @()
    for ($i = 1; $i -lt $times.Count; $i++) { $gaps += $times[$i] - $times[$i - 1] }
    return $gaps
}

function Test-Gaps($gaps, [int[]]$expected, [int]$tolerance) {
    if ($gaps.Count -ne $expected.Count) { return $false }
    for ($i = 0; $i -lt $expected.Count; $i++) {
        if ([Math]::Abs($gaps[$i] - $expected[$i]) -gt $tolerance) { return $false }
    }
    return $true
}

# Letters as the stand-in window receives them from real key presses.
function Get-Expected([string]$text) {
    if (-not [Console]::CapsLock) { return $text }
    return -join ($text.ToCharArray() | ForEach-Object { if ([char]::IsUpper($_)) { [char]::ToLower($_) } else { [char]::ToUpper($_) } })
}

function Start-ByHotkey {
    Assert-Target
    if (-not (Set-Foreground $target.MainWindowHandle)) { throw 'Could not bring the stand-in window to the front.' }
    [Desk]::Tap($VkF21)
}

function Get-ExStyle { return [Desk]::GetWindowLongPtr($script:Hwnd, -20).ToInt64() }

# ----- scenarios -----

function Test-FirstRun {
    Write-Output 'First run and the editor'
    $data = New-DataFolder 'first'
    $songs = Join-Path $data 'songs'
    Start-Batuta $Exe $data
    try {
        Check (@(Get-ChildItem $songs -Filter *.txt).Count -eq 4) 'the four example songs are created'
        Check ($null -ne (Find-Name 'Jingle Bells' $Invokable)) 'and listed'
        Check (Test-Id 'GuideDismiss') 'the how-to card shows'
        Invoke-Id 'GuideDismiss'
        Check (-not (Test-Id 'GuideDismiss')) 'and goes away when dismissed'

        Invoke-Id 'NewButton'
        Invoke-Id 'SaveButton'
        Check (Test-Id 'TitleError') 'a song with no title is refused, with a message'
        Set-Value 'TitleBox' 'Escala de teste'
        Invoke-Id 'SaveButton'
        Check (Test-Id 'SheetError') 'a song with no sheet is refused, with a message'

        Set-Value 'ArtistBox' 'Batuta'
        Select-Id 'Tab1'
        Set-Value 'SheetBox' "a s d [fg]`r`nT"
        Set-Value 'BpmBox' '90'
        Set-Value 'TransposeBox' '2'
        Select-Id 'SustainOn'
        Check ((Get-Name 'StatsText').StartsWith('6 notas')) 'the editor counts the notes as they are typed'
        Invoke-Id 'SaveButton'

        $file = Join-Path $songs 'Escala de teste.txt'
        Check (Wait-Until { Test-Path $file }) 'the new song is saved as a text file'
        $text = [IO.File]::ReadAllText($file)
        $complete = $text.Contains('# title: Escala de teste') -and $text.Contains('# artist: Batuta') -and $text.Contains('# level: 1') `
            -and $text.Contains('# bpm: 90') -and $text.Contains('# transpose: 2') -and $text.Contains('# sustain: on') -and $text.Contains('a s d [fg]')
        Check $complete 'with its level, tempo, transposition, sustain and sheet'
        Check ((Get-Name 'TitleText') -eq 'Escala de teste') 'and opens in the player'
    }
    finally { Stop-Batuta }

    $settings = [IO.File]::ReadAllText((Join-Path $data 'settings.ini'))
    Check ($settings.Contains('guideseen=True') -and $settings.Contains('demosseeded=True')) 'the first run is remembered'
}

function Test-Background {
    Write-Output 'Background mode'
    Open-TestSong 2
    Select-Target
    Check ((Get-Status).StartsWith('Pronto')) 'the song is ready'

    Clear-Log $TargetLog
    Invoke-Id 'PlayButton'
    Check (Wait-Finished) 'the song plays to the end with the window in the background'
    $codes = (Read-Log $TargetLog | Where-Object { $_.Kind -eq 'down' } | ForEach-Object { $_.Value }) -join ' '
    Check ($codes -eq '65 83 68 70 71 72 16 74 75 16 76') "keys in order, Shift before each black key: $codes"
    $gaps = Get-Gaps $TargetLog 'ASDFGJK'
    Check (Test-Gaps $gaps @(200, 200, 200, 200, 200, 200) 70) "one note every 200 ms: $($gaps -join ' ')"

    Select-Id 'Level3'
    Clear-Log $TargetLog
    Assert-Target
    Invoke-Id 'PlayButton'
    Check (Wait-Finished) 'a sheet with a tempo change plays to the end'
    $gaps = Get-Gaps $TargetLog 'ASDFGH'
    Check (Test-Gaps $gaps @(200, 200, 200, 100, 100) 60) "and doubles its speed at the mark: $($gaps -join ' ')"
}

function Test-StartPoint {
    Write-Output 'Start point'
    Select-Id 'Level1'
    $from = Get-Rect 'TimeNow'
    $to = Get-Rect 'TimeTotal'
    Set-Foreground $script:Hwnd | Out-Null
    Click-At (($from.Right + $to.Left) / 2) ($from.Top + $from.Height / 2)
    Check (Wait-Until { Test-Id 'StartChip' } 2000) 'a click on the timeline sets where the song starts'

    Clear-Log $TargetLog
    Assert-Target
    Invoke-Id 'PlayButton'
    Check (Wait-Finished) 'the song plays from there'
    $keys = Get-Keys $TargetLog
    Check ($keys.Length -ge 12 -and $keys.Length -le 15 -and $Scale.EndsWith($keys)) "only the second half is played: $($keys.Length) of 27 notes"

    Invoke-Id 'StartChip'
    Check (-not (Test-Id 'StartChip')) 'the chip puts the start back at the beginning'

    # A dozen characters into the first line of the sheet: the sixth note or one next to it,
    # depending on the font.
    $sheet = Get-Rect 'SheetScroll'
    $window = Get-WindowRect
    $dip = ($window.Right - $window.Left) / 460.0
    Click-At ($sheet.Left + 117 * $dip) ($sheet.Top + 24 * $dip)
    Check (Wait-Until { Test-Id 'StartChip' } 2000) 'a click on a note sets where the song starts'

    Clear-Log $TargetLog
    Assert-Target
    Invoke-Id 'PlayButton'
    Check (Wait-Finished) 'the song plays from that note'
    $keys = Get-Keys $TargetLog
    Check ($keys.Length -ge 19 -and $keys.Length -le 23 -and $Scale.EndsWith($keys)) "the first notes are skipped: $($keys.Length) of 27 notes"
    Invoke-Id 'StartChip'
}

function Test-SpeedSave {
    Write-Output 'Speed'
    Select-Id 'Level3'
    Invoke-Id 'FasterButton'
    Invoke-Id 'FasterButton'
    Check ((Get-Name 'SpeedLabel') -eq '110%') 'the speed buttons move in steps of 5%'
    Invoke-Id 'SpeedSaveButton'
    $text = [IO.File]::ReadAllText((Join-Path $data 'songs\E2E Scale.txt'))
    Check ($text.Contains('# bpm: 330') -and $text.Contains('{bpm 660}')) 'saving the speed rewrites the tempo and the tempo marks'
    Check ($text.Contains("# level: 1`r`n# bpm: 300")) 'and leaves the other levels alone'
    Check ((Get-Name 'SpeedLabel') -eq '100%') 'the speed goes back to 100%'
}

function Test-Foreground {
    Write-Output 'Foreground mode'
    Invoke-Id 'BackButton'
    Invoke-Id 'SettingsButton'
    Select-Id 'SendForeground'
    Invoke-Id 'BackButton'
    Open-TestSong 2

    Clear-Log $TargetLog
    Start-ByHotkey
    Check (Wait-Finished) 'the shortcut plays the song while the game is in front'
    $typed = Get-Typed $TargetLog
    Check ($typed -eq (Get-Expected 'asdfghJkL')) "the game receives the notes, black keys with Shift: $typed"

    Select-Id 'Level1'
    Clear-Log $TargetLog
    Clear-Log $OtherLog
    Start-ByHotkey
    Check (Wait-Until { @(Get-Downs $TargetLog).Count -ge 6 } 6000) 'playback starts'
    Set-Foreground $other.MainWindowHandle | Out-Null
    Check (Wait-Status 'Esperando' 3000) 'leaving the game makes the song wait'
    $count = @(Get-Downs $TargetLog).Count
    Start-Sleep -Milliseconds 900
    $stray = @(Read-Log $OtherLog | Where-Object { $_.Kind -ne 'up' }).Count
    Check ($count -eq @(Get-Downs $TargetLog).Count -and $stray -eq 0) 'no note lands in the other window'
    Check ($count -lt 27) 'and the song is not over yet'
    Set-Foreground $target.MainWindowHandle | Out-Null
    Check (Wait-Finished) 'coming back resumes it by itself'
    $keys = Get-Keys $TargetLog
    Check ($keys -eq $Scale) "every note exactly once: $($keys.Length) of 27"

    Clear-Log $TargetLog
    Start-ByHotkey
    Check (Wait-Until { @(Get-Downs $TargetLog).Count -ge 5 } 6000) 'playback starts again'
    [Desk]::Tap($VkF21)
    Check (Wait-Status 'Pausado') 'the play shortcut pauses'
    $count = @(Get-Downs $TargetLog).Count
    Start-Sleep -Milliseconds 600
    Check ($count -eq @(Get-Downs $TargetLog).Count) 'nothing plays while paused'
    [Desk]::Tap($VkF21)
    Check (Wait-Until { @(Get-Downs $TargetLog).Count -gt $count } 4000) 'and resumes from the same note'
    [Desk]::Tap($VkF22)
    Check (Wait-Status 'Pronto') 'the stop shortcut stops'
    $keys = Get-Keys $TargetLog
    Check ($keys.Length -lt 27 -and $Scale.StartsWith($keys)) "the song stopped part of the way: $($keys.Length) of 27"

    Select-Id 'Level2'
    Clear-Log $TargetLog
    Assert-Target
    Set-Foreground $script:Hwnd | Out-Null
    Invoke-Id 'PlayButton'
    Check (Wait-Until { [Desk]::GetForegroundWindow() -eq $target.MainWindowHandle } 3000) 'Tocar hands the focus to the game'
    Check (Wait-Finished) 'and the song plays'
    Check ((Get-Typed $TargetLog) -eq (Get-Expected 'asdfghJkL')) 'with every note'
}

function Test-Mini {
    Write-Output 'Compact bar'
    Assert-Target
    $full = Get-WindowRect
    Invoke-Id 'MiniButton'
    $mini = Get-WindowRect
    $dip = ($full.Right - $full.Left) / 460.0
    Check ([Math]::Abs(($mini.Right - $mini.Left) - 400 * $dip) -le 2 -and ($mini.Bottom - $mini.Top) -lt 260 * $dip) 'the window shrinks into a bar'
    $style = Get-ExStyle
    Check (($style -band $WsExNoActivate) -ne 0 -and ($style -band $WsExTopmost) -ne 0) 'that stays on top and never takes the focus'
    Check (($style -band $WsExLayered) -ne 0) 'and is see-through when the setting says so'

    Clear-Log $TargetLog
    Set-Foreground $target.MainWindowHandle | Out-Null
    $play = Get-Rect 'MiniPlay'
    Click-At ($play.Left + $play.Width / 2) ($play.Top + $play.Height / 2)
    Check (Wait-Until { @(Get-Downs $TargetLog).Count -gt 0 } 4000) 'a real click on its play button starts the song'
    Check ([Desk]::GetForegroundWindow() -eq $target.MainWindowHandle) 'and the game keeps the focus'
    Check (Wait-Until { (Get-Name 'MiniStatus') -eq 'Pronto  ' + [char]0xB7 + '  F21 toca' } 20000) 'the bar shows when the song is over'
    Check ((Get-Typed $TargetLog) -eq (Get-Expected 'asdfghJkL')) 'every note reached the game'

    Invoke-Id 'MiniExpand'
    $back = Get-WindowRect
    Check ($back.Left -eq $full.Left -and $back.Top -eq $full.Top -and $back.Right -eq $full.Right -and $back.Bottom -eq $full.Bottom) 'the full window comes back where it was'
    $style = Get-ExStyle
    Check (($style -band $WsExNoActivate) -eq 0 -and ($style -band $WsExLayered) -eq 0) 'as a normal window'
}

function Test-Settings {
    Write-Output 'Settings'
    Invoke-Id 'BackButton'
    Invoke-Id 'SettingsButton'
    Set-Foreground $script:Hwnd | Out-Null
    Invoke-Id 'PlayKeyButton'
    Check ((Get-Name 'PlayKeyButton').StartsWith('Aperte')) 'a shortcut button waits for a key'
    [Desk]::Tap(0x83)   # F20
    Check (Wait-Until { (Get-Name 'PlayKeyButton') -eq 'F20' } 3000) 'and takes the key that is pressed'
    Check ([IO.File]::ReadAllText((Join-Path $data 'settings.ini')).Contains('playkey=F20')) 'the new shortcut is saved'

    Select-Id 'ThemeLight'
    Select-Id 'ThemeDark'
    Invoke-Id 'BackButton'
    Check ($null -ne (Find-Name 'E2E Scale' $Invokable)) 'the theme changes without closing anything'
}

function Test-Delete {
    Write-Output 'Delete'
    Open-TestSong 1
    Invoke-Id 'DeleteButton'
    Check (Test-Id 'DialogConfirm') 'deleting asks first'
    Invoke-Id 'DialogCancel'
    Check (Test-Path (Join-Path $data 'songs\E2E Scale.txt')) 'cancel keeps the song'
    Invoke-Id 'DeleteButton'
    Invoke-Id 'DialogConfirm'
    Check (Wait-Until { -not (Test-Path (Join-Path $data 'songs\E2E Scale.txt')) }) 'confirm removes its file (it goes to the Recycle Bin)'
    Check ($null -eq (Find-Name 'E2E Scale' $Invokable)) 'and the song leaves the list'
}

function Test-Import {
    Write-Output 'Import and single instance'
    $sheets = Join-Path $work 'sheets'
    New-Item -ItemType Directory -Force $sheets | Out-Null
    [IO.File]::WriteAllText((Join-Path $sheets 'Ode to Joy easy.txt'), "# bpm: 100`r`na s d f")
    [IO.File]::WriteAllText((Join-Path $sheets 'Ode to Joy hard -2.txt'), "# bpm: 140`r`n[as] d [fg]")
    [IO.File]::WriteAllText((Join-Path $sheets 'Beethoven - Moonlight.txt'), 'a s d')

    $data = New-DataFolder 'import' @('demosseeded=True', 'guideseen=True')
    Start-Batuta $Exe $data @($sheets)
    try {
        $ode = Join-Path $data 'songs\Ode to Joy.txt'
        $moon = Join-Path $data 'songs\Moonlight.txt'
        Check (Wait-Until { (Test-Path $ode) -and (Test-Path $moon) }) 'sheets given on the command line are imported'
        Check (@(Get-ChildItem (Join-Path $data 'songs') -Filter *.txt).Count -eq 2) 'two files with the same title become one song'
        $text = [IO.File]::ReadAllText($ode)
        Check ($text.Contains("# level: 1`r`n# bpm: 100") -and $text.Contains("# level: 3`r`n# bpm: 140`r`n# transpose: -2")) 'with the level and transposition taken from each file name'
        Check ([IO.File]::ReadAllText($moon).Contains('# artist: Beethoven')) 'and the artist too'
        Check ($null -ne (Find-Name 'Ode to Joy' $Invokable)) 'the imported songs are listed'

        $second = Start-Process -FilePath $Exe -ArgumentList '--data', ('"' + $data + '"') -PassThru
        Check ($second.WaitForExit(8000)) 'a second copy on the same data closes by itself'
        Check (-not $script:App.HasExited) 'and the first one keeps running'
        if (-not $second.HasExited) { $second.Kill() }
    }
    finally { Stop-Batuta }
}

# ----- run -----

$before = [Desk]::GetForegroundWindow()
$target = $null
$other = $null
try {
    $targetExe = Build-Target
    Test-FirstRun

    $target = Start-Target $targetExe $TargetTitle $TargetLog ($Left + 500) $Top
    $other = Start-Target $targetExe $OtherTitle $OtherLog ($Left + 500) ($Top + 220)
    $data = New-DataFolder 'play' @('demosseeded=True', 'guideseen=True', 'sendmode=Background')
    Add-TestSong $data
    Start-Batuta $Exe $data
    try {
        Test-Background
        Test-StartPoint
        Test-SpeedSave
        Test-Foreground
        Test-Mini
        Test-Settings
        Test-Delete
    }
    finally { Stop-Batuta }

    Test-Import
}
catch {
    Write-Output "  FAIL  $($_.Exception.Message)"
    Write-Output $_.ScriptStackTrace
    Get-ChildItem $work -Recurse -Filter crash.log | ForEach-Object { Get-Content $_.FullName -Encoding UTF8 -TotalCount 12 }
    $script:Failures++
}
finally {
    Stop-Batuta
    foreach ($process in @($target, $other)) {
        if ($process -and -not $process.HasExited) { $process.Kill() }
    }
    if ($before -ne [IntPtr]::Zero) { Set-Foreground $before | Out-Null }
    Start-Sleep -Milliseconds 300
    if ($Keep) { Write-Output "Kept: $work" }
    else { Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue }
}

if ($script:Failures -gt 0) {
    Write-Output "$($script:Failures) check(s) failed."
    exit 1
}
Write-Output 'All checks passed.'
exit 0
