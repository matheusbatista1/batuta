# Helpers for the end-to-end tests: start the app, drive it through UI Automation, press real
# keys and capture its window. ASCII only: Windows PowerShell reads a script with no BOM as ANSI.

Add-Type -AssemblyName UIAutomationClient, UIAutomationTypes, System.Drawing, System.Windows.Forms, WindowsBase
Add-Type @"
using System;
using System.Runtime.InteropServices;

public static class Desk
{
    [StructLayout(LayoutKind.Sequential)] public struct RECT { public int Left, Top, Right, Bottom; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public MOUSEINPUT mi; }

    [DllImport("user32.dll")] static extern uint SendInput(uint count, INPUT[] inputs, int size);
    [DllImport("user32.dll")] static extern int GetSystemMetrics(int index);
    [DllImport("user32.dll")] static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
    [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(POINT point);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr window, uint flags);
    [DllImport("user32.dll")] static extern bool SetCursorPos(int x, int y);
    [DllImport("user32.dll")] public static extern bool GetCursorPos(out POINT point);
    [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
    [DllImport("user32.dll")] public static extern bool PrintWindow(IntPtr window, IntPtr dc, uint flags);
    [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr window, out RECT rect);
    [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr window, int index);

    public static void Tap(byte vk)
    {
        keybd_event(vk, 0, 0, UIntPtr.Zero);
        keybd_event(vk, 0, 2, UIntPtr.Zero);
    }

    // A real click: WPF only trusts those. Nothing is clicked unless the point belongs to the
    // window that is meant, and the cursor goes back to where it was.
    public static bool RealClick(IntPtr window, int screenX, int screenY)
    {
        POINT target = new POINT { X = screenX, Y = screenY };
        if (GetAncestor(WindowFromPoint(target), 2) != window) return false;

        POINT before;
        GetCursorPos(out before);
        int left = GetSystemMetrics(76), top = GetSystemMetrics(77), width = GetSystemMetrics(78), height = GetSystemMetrics(79);
        INPUT[] inputs = new INPUT[3];
        for (int i = 0; i < inputs.Length; i++)
        {
            inputs[i].type = 0;
            inputs[i].mi.dx = (int)Math.Round((screenX - left) * 65535.0 / (width - 1));
            inputs[i].mi.dy = (int)Math.Round((screenY - top) * 65535.0 / (height - 1));
        }
        inputs[0].mi.dwFlags = 0x0001 | 0x8000 | 0x4000;
        inputs[1].mi.dwFlags = 0x0002 | 0x8000 | 0x4000;
        inputs[2].mi.dwFlags = 0x0004 | 0x8000 | 0x4000;
        SendInput(3, inputs, Marshal.SizeOf(typeof(INPUT)));
        System.Threading.Thread.Sleep(60);
        SetCursorPos(before.X, before.Y);
        return true;
    }
}
"@
[Desk]::SetProcessDPIAware() | Out-Null

$script:App = $null
$script:Hwnd = [IntPtr]::Zero
$script:UiRoot = $null
$script:Failures = 0
$script:LogStart = @{}

$VkF21 = 0x84
$VkF22 = 0x85
$VkF24 = 0x87

function Check([bool]$ok, [string]$what) {
    if ($ok) { Write-Output "  ok    $what" }
    else { Write-Output "  FAIL  $what"; $script:Failures++ }
}

function Wait-Until([scriptblock]$condition, [int]$timeoutMs = 5000) {
    $watch = [Diagnostics.Stopwatch]::StartNew()
    while ($watch.ElapsedMilliseconds -lt $timeoutMs) {
        if (& $condition) { return $true }
        Start-Sleep -Milliseconds 40
    }
    return $false
}

function Start-Batuta([string]$exe, [string]$data, [string[]]$more = @()) {
    $arguments = @('--data', ('"' + $data + '"')) + ($more | ForEach-Object { '"' + $_ + '"' })
    $script:App = Start-Process -FilePath $exe -ArgumentList $arguments -PassThru
    $found = Wait-Until { $script:App.Refresh(); $script:App.MainWindowHandle -ne [IntPtr]::Zero } 15000
    if (-not $found) { throw 'The Batuta window did not appear.' }
    $script:Hwnd = $script:App.MainWindowHandle
    $script:UiRoot = [Windows.Automation.AutomationElement]::FromHandle($script:Hwnd)
    Start-Sleep -Milliseconds 500
}

function Stop-Batuta {
    if ($script:App -and -not $script:App.HasExited) {
        $script:App.CloseMainWindow() | Out-Null
        if (-not $script:App.WaitForExit(4000)) { $script:App.Kill() }
    }
    $script:App = $null
}

$Invokable = [Windows.Automation.AutomationElement]::IsInvokePatternAvailableProperty
$Selectable = [Windows.Automation.AutomationElement]::IsSelectionItemPatternAvailableProperty
$Togglable = [Windows.Automation.AutomationElement]::IsTogglePatternAvailableProperty
$Editable = [Windows.Automation.AutomationElement]::IsValuePatternAvailableProperty
$Scrollable = [Windows.Automation.AutomationElement]::IsScrollPatternAvailableProperty

# The first element on screen with that property, and with that pattern when one is asked for.
# Views that are not showing keep their elements, and some ids repeat from one view to the next.
function Find-Element($property, [string]$value, $pattern = $null) {
    $condition = New-Object Windows.Automation.PropertyCondition $property, $value
    if ($null -ne $pattern) {
        $has = New-Object Windows.Automation.PropertyCondition $pattern, $true
        $condition = [Windows.Automation.AndCondition]::new([Windows.Automation.Condition[]]@($condition, $has))
    }
    foreach ($element in $script:UiRoot.FindAll([Windows.Automation.TreeScope]::Descendants, $condition)) {
        if (-not $element.Current.IsOffscreen) { return $element }
    }
    return $null
}

function Find-Id([string]$id, $pattern = $null) {
    return Find-Element ([Windows.Automation.AutomationElement]::AutomationIdProperty) $id $pattern
}

function Find-Name([string]$name, $pattern = $null) {
    return Find-Element ([Windows.Automation.AutomationElement]::NameProperty) $name $pattern
}

function Need($element, [string]$what) {
    if ($null -eq $element) { throw "Element not found: $what" }
    return $element
}

function Test-Id([string]$id) { return $null -ne (Find-Id $id) }

function Get-Name([string]$id) {
    $element = Find-Id $id
    if ($null -eq $element) { return "" }
    return [string]$element.Current.Name
}

function Invoke-Element($element) {
    $element.GetCurrentPattern([Windows.Automation.InvokePattern]::Pattern).Invoke()
    Start-Sleep -Milliseconds 300
}

function Invoke-Id([string]$id) { Invoke-Element (Need (Find-Id $id $Invokable) $id) }
function Invoke-Name([string]$name) { Invoke-Element (Need (Find-Name $name $Invokable) $name) }

function Select-Id([string]$id) {
    (Need (Find-Id $id $Selectable) $id).GetCurrentPattern([Windows.Automation.SelectionItemPattern]::Pattern).Select()
    Start-Sleep -Milliseconds 300
}

function Set-Toggle([string]$id, [bool]$on) {
    $pattern = (Need (Find-Id $id $Togglable) $id).GetCurrentPattern([Windows.Automation.TogglePattern]::Pattern)
    $isOn = $pattern.Current.ToggleState -eq [Windows.Automation.ToggleState]::On
    if ($isOn -ne $on) { $pattern.Toggle() }
    Start-Sleep -Milliseconds 300
}

function Set-Value([string]$id, [string]$text) {
    (Need (Find-Id $id $Editable) $id).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).SetValue($text)
    Start-Sleep -Milliseconds 200
}

function Get-Value([string]$id) {
    return (Need (Find-Id $id $Editable) $id).GetCurrentPattern([Windows.Automation.ValuePattern]::Pattern).Current.Value
}

function Set-ScrollPercent([string]$id, [double]$percent) {
    (Need (Find-Id $id $Scrollable) $id).GetCurrentPattern([Windows.Automation.ScrollPattern]::Pattern).SetScrollPercent(-1, $percent)
    Start-Sleep -Milliseconds 250
}

function Set-Focus([string]$id) {
    (Need (Find-Id $id) $id).SetFocus()
    Start-Sleep -Milliseconds 150
}

function Get-Rect([string]$id) {
    return (Need (Find-Id $id) $id).Current.BoundingRectangle
}

function Get-WindowRect {
    $rect = New-Object Desk+RECT
    [Desk]::GetWindowRect($script:Hwnd, [ref]$rect) | Out-Null
    return $rect
}

# Brings a window to the front. A background process may only do that right after it has
# sent input, hence the tap on a key nothing uses.
function Set-Foreground([IntPtr]$window) {
    [Desk]::Tap($VkF24)
    [Desk]::SetForegroundWindow($window) | Out-Null
    return (Wait-Until { [Desk]::GetForegroundWindow() -eq $window } 1500)
}

# Clicks a point of the app window with the real mouse.
function Click-At([double]$x, [double]$y) {
    if (-not [Desk]::RealClick($script:Hwnd, [int]$x, [int]$y)) { throw "Another window covers the point to click ($([int]$x), $([int]$y))." }
    Start-Sleep -Milliseconds 300
}

function Save-Shot([string]$path) {
    Start-Sleep -Milliseconds 250
    $rect = Get-WindowRect
    $bitmap = New-Object Drawing.Bitmap ($rect.Right - $rect.Left), ($rect.Bottom - $rect.Top)
    $graphics = [Drawing.Graphics]::FromImage($bitmap)
    $dc = $graphics.GetHdc()
    [Desk]::PrintWindow($script:Hwnd, $dc, 2) | Out-Null
    $graphics.ReleaseHdc($dc)
    $graphics.Dispose()
    $bitmap.Save($path, [Drawing.Imaging.ImageFormat]::Png)
    $bitmap.Dispose()
}

# ----- the stand-in game window -----

function Start-Target([string]$exe, [string]$title, [string]$log, [int]$left, [int]$top) {
    $process = Start-Process -FilePath $exe -ArgumentList ('"' + $title + '"'), ('"' + $log + '"'), $left, $top -PassThru
    $shown = Wait-Until { $process.Refresh(); $process.MainWindowHandle -ne [IntPtr]::Zero } 10000
    if (-not $shown) { throw "Target window '$title' did not appear." }
    return $process
}

# The events a target has logged so far: objects with Ms, Kind (down, up, char) and Value.
function Read-Log([string]$path) {
    $events = @()
    if (-not (Test-Path $path)) { return $events }
    $stream = New-Object IO.FileStream $path, ([IO.FileMode]::Open), ([IO.FileAccess]::Read), ([IO.FileShare]::ReadWrite)
    if ($script:LogStart.ContainsKey($path)) { $stream.Position = $script:LogStart[$path] }
    $reader = New-Object IO.StreamReader $stream
    while ($null -ne ($line = $reader.ReadLine())) {
        $parts = $line.Split("`t")
        if ($parts.Length -eq 3) { $events += New-Object psobject -Property @{ Ms = [int]$parts[0]; Kind = $parts[1]; Value = $parts[2] } }
    }
    $reader.Dispose()
    return $events
}

function Get-Typed([string]$path) {
    return -join (Read-Log $path | Where-Object { $_.Kind -eq 'char' } | ForEach-Object { $_.Value })
}

# The piano keys that went down: digits and letters. Shift and the F-keys the tests tap are left out.
function Get-Downs([string]$path) {
    return @(Read-Log $path | Where-Object { $_.Kind -eq 'down' } | Where-Object {
        $code = [int]$_.Value
        ($code -ge 48 -and $code -le 57) -or ($code -ge 65 -and $code -le 90)
    })
}

# Forgets what a target has logged so far. The target keeps writing at the end of its file,
# so the old lines are skipped from now on, not erased.
function Clear-Log([string]$path) {
    $stream = New-Object IO.FileStream $path, ([IO.FileMode]::Open), ([IO.FileAccess]::Read), ([IO.FileShare]::ReadWrite)
    $script:LogStart[$path] = $stream.Length
    $stream.Dispose()
}
