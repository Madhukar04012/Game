# Runs a Python script inside the Store copy of Blender, with no window, and prints what it printed.
param([string]$Script, [string[]]$A = @(), [int]$Timeout = 1500)
$b = "$env:LOCALAPPDATA\Microsoft\WindowsApps\blender-launcher.exe"; $log = Join-Path $env:TEMP "cartools_$PID.txt"; Remove-Item $log -ErrorAction SilentlyContinue
$env:CARTOOLS_LOG = $log; $env:CARTOOLS_ARGS = ($A -join '|'); $env:CARTOOLS_SCRIPT = Join-Path $PSScriptRoot $Script
& $b -b --factory-startup -P (Join-Path $PSScriptRoot 'boot.py')
$t = Get-Date
while (-not ((Test-Path $log) -and (Select-String '^\[\[(OK|FAIL)\]\]' $log -Quiet))) { Start-Sleep -Milliseconds 400; if (((Get-Date) - $t).TotalSeconds -gt $Timeout) { 'TIMEOUT'; break } }
Get-Content $log; "took $([int]((Get-Date) - $t).TotalSeconds) s"
