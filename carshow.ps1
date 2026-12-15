# Drives the showcase cars inside the Windows build (CarShowTest.cs), saves pictures and a pass/fail report in Logs\carshow.
param([string]$Tier = 'High')
$out = Join-Path $PSScriptRoot 'Logs\carshow'; Remove-Item $out -Recurse -ErrorAction SilentlyContinue
$p = Start-Process (Join-Path $PSScriptRoot 'Builds\Cars\ApexCoast.exe') -PassThru -ArgumentList "-screen-fullscreen 0 -screen-width 1600 -screen-height 720 -carshow `"$out`" -tier $Tier"
if (-not $p.WaitForExit(420000)) { $p.Kill(); 'TIMEOUT' }
if (Test-Path "$out\report.txt") { Get-Content "$out\report.txt" } else { 'TEST FAILED: no report' }
Select-String "$env:USERPROFILE\AppData\LocalLow\ApexCoastDev\Apex Coast\Player.log" -Pattern 'Exception|Error' | Select-Object -First 15 | ForEach-Object { $_.Line }
