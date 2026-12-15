param([string]$Extra = '')
# Runs the Windows build hands-free (AutoTest.cs) in a phone-shaped window and prints the report.
$out = Join-Path $PSScriptRoot 'Logs\autotest'
Remove-Item $out -Recurse -ErrorAction SilentlyContinue
$p = Start-Process (Join-Path $PSScriptRoot 'Builds\Win\ApexCoast.exe') -PassThru -ArgumentList "-screen-fullscreen 0 -screen-width 1280 -screen-height 576 -autotest `"$out`" $Extra"
if (-not $p.WaitForExit(1500000)) { $p.Kill(); 'TIMEOUT' }
Get-Content "$out\report.txt" -ErrorAction SilentlyContinue
Select-String -Path "$env:USERPROFILE\AppData\LocalLow\ApexCoastDev\Apex Coast\Player.log" -Pattern 'Exception|Error|\[respawn\]|\[ai\]|\[tile\]|\[probe\]' | Select-Object -First 40 | ForEach-Object { $_.Line }
