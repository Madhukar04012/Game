# Regenerates meshes + blueprints, then rebuilds prefabs and preview renders in Unity (batch mode, low priority).
$ErrorActionPreference = 'Stop'
$here = $PSScriptRoot
python "$here\make_cars.py"
if (Get-Process Unity -ErrorAction SilentlyContinue) { Write-Output 'Unity is already running (project may be locked); skipped Unity step.'; exit 0 }
$u = 'C:\Program Files\Unity\Hub\Editor\6000.7.0f1\Editor\Unity.exe'
$log = "$here\unity_render.log"
$p = Start-Process $u -ArgumentList '-batchmode','-quit','-projectPath','"C:\Game Project\ApexCoast"','-executeMethod','CarPreviewShot.Render','-logFile',"`"$log`"" -PassThru
$p.PriorityClass = 'BelowNormal'
$p.WaitForExit()
Select-String -Path $log -Pattern 'CarPrefabBuilder:|CarPreviewShot:|error CS|Exception' | Select-Object -First 10 | ForEach-Object { $_.Line }
