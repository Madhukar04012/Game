# Runs one car tool in Unity batch mode for the named cars only, e.g. cars-unity.ps1 CarStudio.BuildAndRender VexaGT
param([string]$Method, [string]$Cars)
$proj = $PSScriptRoot
while (Get-Process Unity, ApexCoast -ErrorAction SilentlyContinue | Where-Object { $_.Path -like '*6000.7.0f1*' -or ($_.Name -eq 'ApexCoast' -and -not $_.HasExited) }) { Start-Sleep 5 } # someone else's run on the project
$log = "$proj\Logs\cars.log"
$p = Start-Process "C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe" -PassThru -WindowStyle Hidden -ArgumentList @('-batchmode','-quit','-projectPath',"`"$proj`"",'-executeMethod',$Method,'-cars',$Cars,'-logFile',"`"$log`"")
Start-Sleep 2; try { $p.PriorityClass = 'BelowNormal' } catch {}
$p.WaitForExit(); "EXIT $($p.ExitCode)"
Select-String -Path $log -Pattern 'error CS|Shader error|\[Cars\]|^(pass|FAIL)|Exception:' | Select-Object -First 90 | ForEach-Object { $_.Line }
