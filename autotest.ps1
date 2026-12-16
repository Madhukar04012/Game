param([string]$Extra = '', [switch]$Hidden) # -Hidden: no window and no sound, but no pictures either
# Runs the Windows build hands-free (AutoTest.cs) in a phone-shaped window and prints the report.
$out = Join-Path $PSScriptRoot 'Logs\autotest'
Remove-Item $out -Recurse -ErrorAction SilentlyContinue
$log = "$env:USERPROFILE\AppData\LocalLow\ApexCoastDev\Apex Coast\Player.log"
Remove-Item $log -ErrorAction SilentlyContinue # never report an old run
$p = Start-Process (Join-Path $PSScriptRoot 'Builds\World\ApexCoast.exe') -PassThru -ArgumentList "-screen-fullscreen 0 -screen-width 1280 -screen-height 576 -autotest `"$out`" $Extra $(if ($Hidden) { '-batchmode' })"
try { $p.PriorityClass = 'BelowNormal' } catch {}
if (-not $p.WaitForExit(1500000)) { $p.Kill(); 'TIMEOUT' }
if (Test-Path "$out\report.txt") { Get-Content "$out\report.txt" } else { 'TEST FAILED: no report' }
Select-String -Path $log -Pattern 'Exception|Error|\[respawn\]|\[ai\]|\[tile\]|\[probe\]' | Select-Object -First 40 | ForEach-Object { $_.Line }
