# Runs one ApexBuild method in Unity batch mode at low CPU priority, waits, prints the result lines.
param([string]$Method, [string]$Target)
$proj = $PSScriptRoot
while (Get-Process Unity -ErrorAction SilentlyContinue | Where-Object { $_.Path -like '*6000.7.0f1*' }) { Start-Sleep 5 } # another Unity run on the project
$log = "$proj\Logs\$Method.log"
$p = Start-Process "C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe" -PassThru -WindowStyle Hidden -ArgumentList @('-batchmode','-quit','-projectPath',"`"$proj`"",'-buildTarget',$Target,'-executeMethod',"ApexBuild.$Method",'-logFile',"`"$log`"")
Start-Sleep 2; try { $p.PriorityClass = 'BelowNormal' } catch {}
$p.WaitForExit()
"EXIT $($p.ExitCode)"
Select-String -Path $log -Pattern 'error CS|Shader error|\[NZ\]|\[ApexBuild\] Result|Exception:' | Select-Object -First 15 | ForEach-Object { $_.Line }
if ($p.ExitCode -ne 0 -or -not (Select-String -Path $log -Pattern '\[ApexBuild\] Result Succeeded' -Quiet)) { throw "BUILD FAILED, see $log" }
if (Select-String -Path $log -Pattern 'Shader error in' -Quiet) { throw "SHADER ERROR (would show pink), see $log" }
