# Burst capture: click station button then save 3 frames at fixed delays (ASCII only).
param(
    [Parameter(Position = 0)]
    [string]$BtnText = "",
    [Parameter(Position = 1)]
    [string]$OutDir = ""
)
$ErrorActionPreference = "Stop"
Add-Type -AssemblyName System.Drawing
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
Add-Type @"
using System;
using System.Runtime.InteropServices;
public class W32 {
  [DllImport("user32.dll")] public static extern bool GetWindowRect(IntPtr h, out R r);
  [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr h, int cmd);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  public struct R { public int L, T, Rt, B; }
}
"@
[W32]::SetProcessDPIAware() | Out-Null
$proc = Get-Process | Where-Object { $_.ProcessName -like "SpectroscopicAnalysis*" } | Select-Object -First 1
if (-not $proc -or $proc.MainWindowHandle -eq 0) { throw "main window not found" }
$h = $proc.MainWindowHandle
[W32]::ShowWindow($h, 3) | Out-Null
Start-Sleep -Milliseconds 500
$root = [System.Windows.Automation.AutomationElement]::FromHandle($h)
$nameCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::NameProperty, $BtnText)
$typeCond = New-Object System.Windows.Automation.PropertyCondition([System.Windows.Automation.AutomationElement]::ControlTypeProperty, [System.Windows.Automation.ControlType]::Button)
$cond = New-Object System.Windows.Automation.AndCondition($nameCond, $typeCond)
$btn = $root.FindFirst([System.Windows.Automation.TreeScope]::Descendants, $cond)
if (-not $btn) { throw "button not found: $BtnText" }
$btn.GetCurrentPattern([System.Windows.Automation.InvokePattern]::Pattern).Invoke()
$t0 = [DateTime]::UtcNow
$r = New-Object W32+R
[W32]::GetWindowRect($h, [ref]$r) | Out-Null
$w = $r.Rt - $r.L
$ht = $r.B - $r.T
foreach ($delay in @(2700, 3200, 3700)) {
    $wait = $delay - ([DateTime]::UtcNow - $t0).TotalMilliseconds
    if ($wait -gt 0) { Start-Sleep -Milliseconds $wait }
    $bmp = New-Object System.Drawing.Bitmap($w, $ht)
    $g = [System.Drawing.Graphics]::FromImage($bmp)
    $g.CopyFromScreen($r.L, $r.T, 0, 0, (New-Object System.Drawing.Size($w, $ht)))
    $out = Join-Path $OutDir ("burst_" + $delay + ".png")
    $bmp.Save($out, [System.Drawing.Imaging.ImageFormat]::Png)
    $g.Dispose(); $bmp.Dispose()
    $el = ([DateTime]::UtcNow - $t0).TotalMilliseconds
    Write-Output "burst shot at $([int]$el)ms -> $out"
}
