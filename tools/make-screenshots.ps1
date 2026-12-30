# Retakes the screenshots in docs\screenshots from the real app, with the example songs only.
#
#   powershell -ExecutionPolicy Bypass -File tools\make-screenshots.ps1 [-Left 40] [-Top 40]
#
# Build the app first (build.cmd). The app opens at -Left/-Top with a data folder of its own and
# plays an example song into a stand-in window, which takes the keyboard for a few seconds:
# leave it alone meanwhile. A game that happens to be open is never played into.
# ASCII only: Windows PowerShell reads a script with no BOM as ANSI.
param(
    [string]$Exe = '',
    [int]$Left = 40,
    [int]$Top = 40
)

$ErrorActionPreference = 'Stop'
$repo = Split-Path $PSScriptRoot
. (Join-Path $repo 'tests\e2e\Driver.ps1')

if (-not $Exe) { $Exe = Join-Path $repo 'artifacts\bin\Batuta.exe' }
if (-not (Test-Path $Exe)) { throw "Batuta.exe not found at $Exe. Run build.cmd first." }

$shots = Join-Path $repo 'docs\screenshots'
$work = Join-Path ([IO.Path]::GetTempPath()) ('batuta-shots-' + $PID)
$data = Join-Path $work 'data'
$GameTitle = 'Jogo de piano'
$FurElise = 'F' + [char]0xFC + 'r Elise (in' + [char]0xED + 'cio)'
$OdeToJoy = 'Ode ' + [char]0xE0 + ' Alegria'
$VkF7 = 0x76
$VkF8 = 0x77
$Interrupted = 'The song stopped while the screenshots were being taken. Leave the keyboard and the mouse alone and run this again.'

function Shot([string]$name) { Save-Shot (Join-Path $shots ($name + '.png')) }

function Test-Playing { return (Get-Name 'StatusText').StartsWith('Tocando') }

# Tocar hands the keyboard to the game, which only works while Batuta is the window in front.
function Start-Song {
    if (-not (Set-Foreground $script:Hwnd)) { throw 'Could not bring Batuta to the front.' }
    Invoke-Id 'PlayButton'
    if (-not (Wait-Until { Test-Playing } 5000)) { throw 'The song did not start.' }
}

# After a key press WPF draws a focus ring around whatever takes the focus next, and the keys
# pressed here would leave one in the pictures. A mouse move over the window turns that off.
function Hide-FocusRing {
    $window = Get-WindowRect
    $cursor = [Windows.Forms.Cursor]::Position
    [Windows.Forms.Cursor]::Position = New-Object Drawing.Point ($window.Left + 150), ($window.Top + 16)
    Start-Sleep -Milliseconds 150
    [Windows.Forms.Cursor]::Position = $cursor
}

# The shortcuts start on keys no keyboard has and only move to the usual F8 and F7 once the
# stand-in window is the target, so a key pressed meanwhile cannot start a song in a real game.
function Set-Shortcut([string]$button, [int]$key, [string]$name) {
    if (-not (Set-Foreground $script:Hwnd)) { throw 'Could not bring Batuta to the front.' }
    Invoke-Id $button
    [Desk]::Tap($key)
    if (-not (Wait-Until { (Get-Name $button) -eq $name } 3000)) { throw "The shortcut did not change to $name." }
}

$before = [Desk]::GetForegroundWindow()
$game = $null
try {
    New-Item -ItemType Directory -Force $shots, (Join-Path $data 'songs') | Out-Null
    $settings = @('playkey=F21', 'stopkey=F22', 'alwaysontop=False', "left=$Left", "top=$Top")
    [IO.File]::WriteAllLines((Join-Path $data 'settings.ini'), [string[]]$settings)

    $compiler = Join-Path ([Runtime.InteropServices.RuntimeEnvironment]::GetRuntimeDirectory()) 'csc.exe'
    $gameExe = Join-Path $work 'Target.exe'
    & $compiler /nologo /target:winexe "/out:$gameExe" /r:System.Windows.Forms.dll /r:System.Drawing.dll (Join-Path $repo 'tests\e2e\Target.cs') | Out-Null
    $game = Start-Target $gameExe $GameTitle (Join-Path $work 'game.log') ($Left + 500) $Top

    Start-Batuta $Exe $data
    Invoke-Name $FurElise
    Select-Id 'Level2'
    Invoke-Id 'TargetButton'
    Invoke-Name $GameTitle
    if ((Get-Name 'TargetText') -ne $GameTitle) { throw 'The stand-in window is not the target. Stopping before any key is sent.' }

    Invoke-Id 'BackButton'
    Invoke-Id 'SettingsButton'
    Set-Shortcut 'PlayKeyButton' $VkF8 'F8'
    Set-Shortcut 'StopKeyButton' $VkF7 'F7'
    Invoke-Id 'BackButton'
    Shot 'library'

    Invoke-Name $FurElise
    Start-Song
    Start-Sleep -Milliseconds 2400
    Shot 'player'
    if (-not (Test-Playing)) { throw $Interrupted }
    Invoke-Id 'StopButton'

    Hide-FocusRing
    Select-Id 'ShowFalling'
    Start-Song
    Start-Sleep -Milliseconds 2600
    Shot 'falling-notes'
    if (-not (Test-Playing)) { throw $Interrupted }

    Invoke-Id 'MiniButton'
    if ([Desk]::GetForegroundWindow() -ne $game.MainWindowHandle) { Set-Foreground $game.MainWindowHandle | Out-Null }
    if (-not (Wait-Until { (Get-Name 'MiniStatus') -eq 'Tocando' } 5000)) { throw $Interrupted }
    Start-Sleep -Milliseconds 600
    Shot 'compact-bar'
    if ((Get-Name 'MiniStatus') -ne 'Tocando') { throw $Interrupted }
    Invoke-Id 'MiniExpand'
    Invoke-Id 'StopButton'
    Select-Id 'ShowSheet'

    Invoke-Id 'EditButton'
    Shot 'editor'
    Invoke-Id 'CancelButton'

    Invoke-Id 'BackButton'
    Invoke-Id 'SettingsButton'
    Select-Id 'ThemeLight'
    Invoke-Id 'BackButton'
    Invoke-Name $OdeToJoy
    Shot 'light-theme'
}
finally {
    Stop-Batuta
    if ($game -and -not $game.HasExited) { $game.Kill() }
    if ($before -ne [IntPtr]::Zero) { Set-Foreground $before | Out-Null }
    Start-Sleep -Milliseconds 300
    Remove-Item -Recurse -Force $work -ErrorAction SilentlyContinue
}
Write-Output "Screenshots saved in $shots"
