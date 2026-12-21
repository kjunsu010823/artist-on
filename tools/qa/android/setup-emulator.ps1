<#
.SYNOPSIS
  Installs the Android emulator and creates the QA virtual phones (qa-test-plan TW-10). Run once per PC.

.DESCRIPTION
  Uses the SDK and JDK that ship with Unity's Android module, so the emulator, adb and Unity's builds share one SDK.
  Downloads about 2 GB (emulator + one x86_64 system image) and accepts the Android SDK licenses.
  The image is "google_apis" (no Play Store): it allows adb root, which the clock case (LC-04) needs.
  The game is ARM64 only (Unity 6.6 removed x86_64), so the x86_64 image runs it through ARM translation. Checked on
  2026-12-21: the Android 14 translator stops Unity at start-up (SIGILL); Android 16 runs it. Keep android-36.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools\qa\android\setup-emulator.ps1
  powershell -ExecutionPolicy Bypass -File tools\qa\android\setup-emulator.ps1 -Count 2
#>
param(
    [int]$Count = 2,
    [string]$Image = "system-images;android-36;google_apis;x86_64",
    [string]$Unity = "C:\Users\User\Unity\6000.6.11f1\6000.6.11f1\Editor"
)
# Native tools write progress to stderr; failures are checked explicitly below.
$ErrorActionPreference = "Continue"
. "$PSScriptRoot\sdk.ps1"
$sdk = Get-QaSdk -Unity $Unity

Write-Host "SDK: $($sdk.Root)"
# sdkmanager asks again during --install for licenses it has not seen; answer both times. Windows PowerShell does
# not hand piped text to a .bat file's java, so the answers go through cmd's stdin redirection.
$yes = Join-Path $env:TEMP "mt-qa-sdk-yes.txt"
Set-Content -Path $yes -Value (@("y") * 40) -Encoding ascii
cmd /c "`"$($sdk.SdkManager)`" --sdk_root=`"$($sdk.Root)`" --licenses < `"$yes`"" | Out-Null
cmd /c "`"$($sdk.SdkManager)`" --sdk_root=`"$($sdk.Root)`" --install emulator `"$Image`" < `"$yes`""
Remove-Item $yes -ErrorAction SilentlyContinue
$imageDir = Join-Path $sdk.Root (($Image -replace ';', '\'))
if (-not (Test-Path $sdk.Emulator) -or -not (Test-Path $imageDir)) { throw "emulator or $Image not installed (license or download failed)" }

for ($i = 1; $i -le $Count; $i++) {
    $name = "mt-qa-$i"
    "no" | & $sdk.AvdManager create avd --force --name $name --package $Image --device "pixel_6" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "avdmanager failed for $name ($LASTEXITCODE)" }
    $config = Join-Path $env:USERPROFILE ".android\avd\$name.avd\config.ini"
    $lines = Get-Content $config | Where-Object { $_ -notmatch '^(hw\.ramSize|hw\.keyboard|disk\.dataPartition\.size|hw\.gpu\.enabled|hw\.gpu\.mode|fastboot\.forceColdBoot)=' }
    $lines += "hw.ramSize=3072", "hw.keyboard=yes", "disk.dataPartition.size=6G", "hw.gpu.enabled=yes", "hw.gpu.mode=auto", "fastboot.forceColdBoot=no"
    Set-Content -Path $config -Value $lines -Encoding ascii
    Write-Host "AVD $name ready"
}

Write-Host "`nHardware acceleration:"
& $sdk.Emulator -accel-check
