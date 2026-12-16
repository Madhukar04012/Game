# Runs the Windows test build in a phone-shaped window (20:9 landscape) on the RTX GPU.
$exe = Join-Path $PSScriptRoot 'Builds\World\ApexCoast.exe'
# Tell Windows to use the high-performance GPU (RTX 3050) for this game.
New-Item -Path 'HKCU:\Software\Microsoft\DirectX\UserGpuPreferences' -Force | Out-Null
Set-ItemProperty -Path 'HKCU:\Software\Microsoft\DirectX\UserGpuPreferences' -Name $exe -Value 'GpuPreference=2;'
Start-Process $exe -ArgumentList '-screen-fullscreen 0 -screen-width 1280 -screen-height 576'
