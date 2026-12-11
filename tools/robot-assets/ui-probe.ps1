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
  public struct R { public int L, T, Rt, B; }
}
"@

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
        [Win32]::SetForegroundWindow($h) | Out-Null
        Start-Sleep -Milliseconds 500
        $r = New-Object Win32+R
        [Win32]::GetWindowRect($h, [ref]$r) | Out-Null
        $w = $r.Rt - $r.L
        $ht = $r.B - $r.T
        $bmp = New-Object System.Drawing.Bitmap($w, $ht)
        $g = [System.Drawing.Graphics]::FromImage($bmp)
        $g.CopyFromScreen($r.L, $r.T, 0, 0, (New-Object System.Drawing.Size($w, $ht)))
        $bmp.Save($Arg1, [System.Drawing.Imaging.ImageFormat]::Png)
        $g.Dispose(); $bmp.Dispose()
        Write-Output "saved $Arg1 ($w x $ht)"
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
    default { throw "unknown action: $Action (shot/click)" }
}
