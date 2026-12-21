# Paths of the Android SDK inside Unity's Android module. Dot-source it. Windows PowerShell 5.1 compatible.
function Get-QaSdk([string]$Unity = "C:\Users\User\Unity\6000.6.11f1\6000.6.11f1\Editor") {
    $player = Join-Path $Unity "Data\PlaybackEngines\AndroidPlayer"
    $root = Join-Path $player "SDK"
    if (-not (Test-Path $root)) { throw "No Android SDK at $root. Install Unity's Android Build Support." }
    $env:JAVA_HOME = Join-Path $player "OpenJDK"
    $env:ANDROID_HOME = $root
    $env:ANDROID_SDK_ROOT = $root
    $tools = Get-ChildItem (Join-Path $root "cmdline-tools") -Directory | Sort-Object Name -Descending | Select-Object -First 1
    $build = Get-ChildItem (Join-Path $root "build-tools") -Directory | Sort-Object Name -Descending | Select-Object -First 1
    [pscustomobject]@{
        Root       = $root
        SdkManager = Join-Path $tools.FullName "bin\sdkmanager.bat"
        AvdManager = Join-Path $tools.FullName "bin\avdmanager.bat"
        Adb        = Join-Path $root "platform-tools\adb.exe"
        Emulator   = Join-Path $root "emulator\emulator.exe"
        Aapt       = Join-Path $build.FullName "aapt.exe"
    }
}
