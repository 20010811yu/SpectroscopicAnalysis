# Console robot 3D monitor verification helper (ASCII only for PS5.1 compatibility):
#   ui-probe.ps1 shot <png>       - maximize main window and capture window rect
#   ui-probe.ps1 click <text>     - UIA invoke button by name
param(
    [Parameter(Position = 0)]
    [string]$Action = "shot",
    [Parameter(Position = 1)]
    [string]$Arg1 = ""
)

$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class Win32 {
  [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
  [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  public struct R { public int L, T, Rt, B; }
}
"@
# 声明 DPI 感知：GetWindowRect 返回物理像素，与 CopyFromScreen 坐标一致
[Win32]::SetProcessDPIAware() | Out-Null

function Save-WindowShot {
    param([IntPtr]$h, [string]$png)
    # 把挡在应用前面的其他窗口最小化（后台进程 SetForegroundWindow 常被系统拒绝）
    $fg = [Win32]::GetForegroundWindow()
    if ([int64]$fg -ne 0 -and $fg -ne $h) {
        [Win32]::ShowWindow($fg, 6) | Out-Null   # SW_MINIMIZE
        Start-Sleep -Milliseconds 400
    }
    [Win32]::SetForegroundWindow($h) | Out-Null
    Start-Sleep -Milliseconds 300
    $r = New-Object Win32+R
    [Win32]::GetWindowRect($h, [ref]$r) | Out-Null
    $w = $r.Rt - $r.L
    $ht = $r.B - $r.T
    $bmp = New-Object System.Drawing.Bitmap($w, $ht)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($r.L, $r.T, 0, 0, (New-Object System.Drawing.Size($w, $ht)))
    $bmp.Save($png, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    Write-Output "saved $png ($w x $ht)"
}

function Get-AppWindow {
    $proc = Get-Process | Where-Object { $_.ProcessName -like "SpectroscopicAnalysis*" } | Select-Object -First 1
    if (-not $proc -or $proc.MainWindowHandle -eq 0) {
        throw "main window not found"
    }

    return $proc.MainWindowHandle
}

switch ($Action) {
    "shot" {
        if (-not $Arg1) { throw "missing output path" }
        $h = Get-AppWindow
        [Win32]::ShowWindow($h, 3) | Out-Null   # SW_MAXIMIZE
        Start-Sleep -Milliseconds 900
        Save-WindowShot -h $h -png $Arg1
    }
    "click" {
        if (-not $Arg1) { throw "missing button text" }
        $h = Get-AppWindow
        [Win32]::SetForegroundWindow($h) | Out-Null
        Start-Sleep -Milliseconds 300
        $root = [System.Windows.Automation.AutomationElement]::FromHandle($h)
        $nameCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $Arg1)
        $typeCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)
        $cond = New-Object System.Windows.Automation.AndCondition($nameCond, $typeCond)
        $btn = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
        if (-not $btn) { throw "button not found: $Arg1" }
        $invoke = $btn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
        $invoke.Invoke()
        Write-Output "clicked $Arg1"
    }
    "clickshot" {
        # clickshot <buttonText>|<delayMs>|<png> : click then capture after delay (PrintWindow, no need foreground)
        if (-not $Arg1) { throw "missing args" }
        $parts = $Arg1.Split("|")
        $btnText = $parts[0]
        $delayMs = [int]$parts[1]
        $png = $parts[2]
        $h = Get-AppWindow
        [Win32]::ShowWindow($h, 3) | Out-Null   # SW_MAXIMIZE
        Start-Sleep -Milliseconds 600
        $root = [System.Windows.Automation.AutomationElement]::FromHandle($h)
        $nameCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $btnText)
        $typeCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)
        $cond = New-Object System.Windows.Automation.AndCondition($nameCond, $typeCond)
        $btn = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
        if (-not $btn) { throw "button not found: $btnText" }
        $invoke = $btn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern)
        $clickAt = [DateTime]::UtcNow
        $invoke.Invoke()
        Start-Sleep -Milliseconds $delayMs
        Save-WindowShot -h $h -png $png
        $elapsed = ([DateTime]::UtcNow - $clickAt).TotalMilliseconds
        Write-Output "clicked+shot $btnText after $([int]$elapsed)ms -> $png"
    }
    default { throw "unknown action: $Action (shot/click/clickshot)" }
}
