param(
    [string]$Apk = "$PSScriptRoot\Builds\ApexCoast-0.2.4-MuMu.apk",
    [string]$Manager = "C:\Program Files\Netease\MuMuPlayer\nx_main\MuMuManager.exe",
    [int]$Index = 0
)
# Update in place. Never uninstall, clear app data or change emulator settings.
$ErrorActionPreference = "Stop"
$package = "com.apexcoastdev.apexcoast"
$path = (Resolve-Path -LiteralPath $Apk).Path
$device = & $Manager info -v $Index | Out-String
if ($device -notmatch '"is_android_started"\s*:\s*true') { throw "Start MuMu instance $Index before installing" }
$install = & $Manager control -v $Index app install -apk $path | Out-String
Write-Output $install
if ($LASTEXITCODE -ne 0 -or $install -match 'INSTALL_FAILED|INSTALL_PARSE_FAILED') { throw "Installation failed" }
$until = (Get-Date).AddSeconds(45)
do {
    Start-Sleep -Seconds 2
    $details = & $Manager sh -v $Index -c "dumpsys package $package" | Out-String
} while ($details -notmatch 'versionName=0\.2\.4\s' -and (Get-Date) -lt $until)
if ($details -notmatch 'versionName=0\.2\.4\s' -or $details -notmatch 'versionCode=6\s') { throw "Installed version is not 0.2.4 (6)" }
& $Manager control -v $Index app launch -pkg $package
$until = (Get-Date).AddSeconds(120)
do {
    Start-Sleep -Seconds 3
    $appId = (& $Manager sh -v $Index -c "pidof $package" | Out-String).Trim()
    if ($appId -match '^[0-9]+$') {
        $lines = & $Manager sh -v $Index -c "logcat -d --pid=$appId -s Unity AndroidRuntime" | Out-String
        if ($lines -match 'FATAL EXCEPTION|NullReferenceException|MissingMethodException|\[ApexCoast\] Ready') { break }
    }
} while ((Get-Date) -lt $until)
$lines | Set-Content "$PSScriptRoot\Logs\MuMuLaunch.log"
if ($lines -notmatch '\[ApexCoast\] Ready 0\.2\.4' -or $lines -match 'FATAL EXCEPTION|NullReferenceException|MissingMethodException') { throw "Launch not confirmed. Check Logs\MuMuLaunch.log" }
Start-Sleep -Seconds 5
$current = (& $Manager sh -v $Index -c "pidof $package" | Out-String).Trim()
if ($current -ne $appId) { throw "Game exited during startup" }
$lines -split '\r?\n' | Select-String 'ApplicationInfo|\[Tiers\]|\[ApexCoast\] Ready'
