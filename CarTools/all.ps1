# Re-exports the showcase cars, rebuilds and checks them in Unity, makes the review sheets, then a Windows test build and drives them in it: all.ps1 vexa_gt,orin_stradale,taiga_trekker VexaGT,OrinStradale,TaigaTrekker
param([string]$Modules, [string]$Ids)
$g = Split-Path $PSScriptRoot
if ($Modules) { & "$PSScriptRoot\run.ps1" export.py $Modules }
& "$g\cars-unity.ps1" CarStudio.BuildAndRender $Ids | Where-Object { $_ -notlike 'pass*' }
& "$g\sheets.ps1" $Ids | Out-Null; 'SHEETS DONE'
& "$g\cars-unity.ps1" CarStudio.BuildGame $Ids; & "$g\carshow.ps1"; 'ALL DONE'
