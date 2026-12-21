<#
.SYNOPSIS
  Automatic Android platform smoke test on the emulator (qa-test-plan TW-10/11, cases AND-01..05).

.DESCRIPTION
  Boots the QA virtual phone, installs the emulator QA APK, and plays each flow with the in-game QA autopilot
  (src/game/Assets/_Project/Core/Qa/QaAutopilot.cs). The script reads the autopilot's "[QA]" log lines and does what
  a person would do on the phone: home button, relaunch, airplane mode. Network conditions come from Toxiproxy
  (tools/qa/toxiproxy.ps1), because adb reverse traffic never passes the emulator's own virtual network.

  Needs: the staging stack with the QA entry points (tools/qa/compose.qa.yaml), setup-emulator.ps1 run once, and
  the APK from MusicTycoon.Editor.AndroidBuild.BuildQaEmulator. Writes a report to tools/qa/results/android-<time>.

.EXAMPLE
  powershell -ExecutionPolicy Bypass -File tools\qa\android\run.ps1
  powershell -ExecutionPolicy Bypass -File tools\qa\android\run.ps1 -Flows auction -Net N2
  # second phone at the same time, in another window:
  powershell -ExecutionPolicy Bypass -File tools\qa\android\run.ps1 -Avd mt-qa-2 -Port 5556
  # a real Android phone on USB instead (USB debugging on; `adb devices` shows its serial):
  powershell -ExecutionPolicy Bypass -File tools\qa\android\run.ps1 -Serial R5CT1234567
  # manual cases with the script hook (hooks.ps1 changes the server when a flow asks, see the README):
  powershell -ExecutionPolicy Bypass -Command "& tools\qa\android\run.ps1 -Flows kill-mail,after-kill -Hook tools\qa\android\hooks.ps1"
#>
param(
    [string]$Avd = "mt-qa-1",
    [int]$Port = 5554,
    [string]$Serial = "",
    [string[]]$Flows = @("first-release", "continue", "auction", "pause-resume", "offline-recovery"),
    [ValidateSet("N0", "N1", "N2", "N3", "N4", "N6")]
    [string]$Net = "N0",
    [string]$Apk = "",
    [int]$FlowTimeout = 360,
    [int]$BackgroundSeconds = 15,
    [switch]$Window,
    [switch]$KeepRunning,
    # Script called on "[QA] WAIT <signal> <args>" lines (and during the background of pause-resume). It returns
    # "ended" when it stopped the app on purpose, "go-sent" when it created the go file itself; otherwise this script
    # creates qa/go-<signal> after it returns.
    [string]$Hook = "",
    # adb root first (LC-04 sets the clock). Restarts adbd, so it runs before the port mapping.
    [switch]$Root,
    [string]$Unity = "C:\Users\User\Unity\6000.6.11f1\6000.6.11f1\Editor"
)
$ErrorActionPreference = "Stop"
[Console]::OutputEncoding = [Text.Encoding]::UTF8
$repo = (Resolve-Path (Join-Path $PSScriptRoot "..\..\..")).Path
. "$PSScriptRoot\sdk.ps1"
. "$PSScriptRoot\..\toxiproxy.ps1"
$sdk = Get-QaSdk -Unity $Unity
# PowerShell names are case-insensitive: $serial would be $Serial. $realPhone keeps "was -Serial given".
$realPhone = [bool]$Serial
if (-not $realPhone) { $Serial = "emulator-$Port" }
if (-not $Apk) { $Apk = Join-Path $repo "src\game\Builds\MusicTycoon-emulator-qa.apk" }
if (-not (Test-Path $Apk)) { throw "No APK at $Apk. Build it with MusicTycoon.Editor.AndroidBuild.BuildQaEmulator." }
$out = Join-Path $repo ("tools\qa\results\android-" + (Get-Date -Format "yyyyMMdd-HHmmss") + "-$Avd")
New-Item -ItemType Directory -Force $out | Out-Null

function Invoke-Adb {
    # adb writes progress to stderr; in Windows PowerShell 5.1 that must not stop the script.
    $ErrorActionPreference = "Continue"
    $result = & $sdk.Adb -s $serial @args 2>&1 | ForEach-Object { "$_" }
    return ($result | Out-String).Trim()
}

function Write-Step([string]$text) { Write-Host ("[{0}] {1}" -f (Get-Date -Format "HH:mm:ss"), $text) }

# 1. Stack ---------------------------------------------------------------------------------------------------------
try { Invoke-WebRequest -UseBasicParsing -TimeoutSec 5 "http://127.0.0.1:28088/actuator/health" | Out-Null }
catch { throw "Staging stack not reachable on 127.0.0.1:28088. Deploy with EXTRA_COMPOSE=../tools/qa/compose.qa.yaml." }
Initialize-EdgeProxy
Set-EdgeProfile -Name "N0"

# 2. Phone ---------------------------------------------------------------------------------------------------------
$started = $false
if (-not ((& $sdk.Adb devices) -match "^$serial\s+device")) {
    if ($realPhone) { throw "Phone $Serial is not connected (adb devices)." }
    Write-Step "booting $Avd on $serial"
    # -gpu host: the PC's GPU. The software renderer offers Unity neither Vulkan nor GLES 3.1.
    $emuArgs = @("-avd", $Avd, "-port", $Port, "-no-snapshot-save", "-no-boot-anim", "-no-audio", "-gpu", "host")
    if (-not $Window) { $emuArgs += "-no-window" }
    Start-Process -FilePath $sdk.Emulator -ArgumentList $emuArgs -WindowStyle Hidden | Out-Null
    $started = $true
    & $sdk.Adb -s $serial wait-for-device
    $until = (Get-Date).AddSeconds(300)
    while ((Invoke-Adb shell getprop sys.boot_completed) -ne "1") {
        if ((Get-Date) -gt $until) { throw "$Avd did not boot in 300 s" }
        Start-Sleep -Seconds 2
    }
}
foreach ($setting in "window_animation_scale", "transition_animation_scale", "animator_duration_scale") {
    Invoke-Adb shell settings put global $setting 0 | Out-Null
}
Invoke-Adb shell input keyevent KEYCODE_WAKEUP | Out-Null
Invoke-Adb shell wm dismiss-keyguard | Out-Null
Invoke-Adb shell svc power stayon true | Out-Null
# Android's first-time "Viewing full screen" sheet would cover the game and pause it.
Invoke-Adb shell settings put secure immersive_mode_confirmations confirmed | Out-Null
Invoke-Adb shell cmd connectivity airplane-mode disable | Out-Null
if ($Root) {
    Invoke-Adb root | Out-Null
    & $sdk.Adb -s $serial wait-for-device
    Start-Sleep -Seconds 2
}
# Long flows (RES-05) log for minutes: a larger buffer keeps the first lines.
Invoke-Adb logcat -G 16M | Out-Null
$device = Invoke-Adb shell getprop ro.build.version.release
$model = Invoke-Adb shell getprop ro.product.model
$abi = Invoke-Adb shell getprop ro.product.cpu.abilist
if ($abi -notmatch "arm64-v8a") { throw "$serial cannot run ARM64 apps ($abi). Use an image with ARM translation (Android 11+ x86_64)." }
Write-Step "phone ready: $model ($serial), Android $device, ABIs $abi"

# 3. App -----------------------------------------------------------------------------------------------------------
$badging = & $sdk.Aapt dump badging $Apk | Out-String
if ($badging -notmatch "package: name='([^']+)'") { throw "Cannot read the package name of $Apk" }
$package = $Matches[1]
Write-Step "installing $package"
$install = Invoke-Adb install -r -d -g $Apk   # -d: an older build may replace a newer one (DEP-03)
if ($install -notmatch "Success") { throw "install failed: $install" }
$activity = ((Invoke-Adb shell cmd package resolve-activity --brief $package) -split "`n" | Select-Object -Last 1).Trim()
# The emulator's Vulkan driver crashes on the debug names a development build sets (vkSetDebugUtilsObjectNameEXT),
# so on the emulator Unity starts with OpenGL ES ("unity" extra = Unity command line). Real phones keep Vulkan.
$unityArgs = @()
if (-not $realPhone) { $unityArgs = @("--es", "unity", "-force-gles") }
if ($activity -notmatch "/") { throw "No launcher activity for $package" }
Invoke-Adb reverse tcp:8080 tcp:28089 | Out-Null   # the development default http://127.0.0.1:8080/ -> Toxiproxy -> Caddy
$goDir = "/sdcard/Android/data/$package/files/qa"
$context = @{ Serial = $serial; Package = $package; Activity = $activity; Adb = $sdk.Adb; Out = $out; Repo = $repo
    Go = { param([string]$name) & $sdk.Adb -s $serial shell touch "$goDir/go-$name" 2>&1 | Out-Null } }
if ($Hook) { $Hook = (Resolve-Path $Hook).Path }
function Invoke-Hook([string]$signal, [string]$arguments) {
    if (-not $Hook) { return "" }
    Write-Step "  hook $signal $arguments"
    $output = @(& $Hook -Signal $signal -Arguments $arguments -Context $context)
    if ($output.Count -eq 0) { return "" }
    return "$($output[-1])"
}

# 4. Flows ---------------------------------------------------------------------------------------------------------
function Invoke-Flow([string]$flow) {
    $result = [ordered]@{ flow = $flow; result = "FAILED"; seconds = 0; detail = "" }
    if ($flow -eq "first-release") { Invoke-Adb shell pm clear $package | Out-Null }
    Set-EdgeProfile -Name $Net
    Invoke-Adb logcat -c | Out-Null
    $begin = Get-Date
    Invoke-Adb shell am start -S -W -n $activity @unityArgs --es qaFlow $flow --es qaWait 40 --es qaLimit ($FlowTimeout - 20) | Out-Null
    $seen = 0
    $until = $begin.AddSeconds($FlowTimeout)
    $lastAlive = Get-Date
    while ($true) {
        Start-Sleep -Seconds 1
        $lines = @((Invoke-Adb logcat -d -v time -s Unity:V) -split "`r?`n" | Where-Object { $_ -match "\[QA\] " })
        for ($i = $seen; $i -lt $lines.Count; $i++) {
            $line = $lines[$i]
            $text = $line.Substring($line.IndexOf("[QA] ") + 5)
            Write-Step "  $text"
            if ($text -eq "WAIT background") {
                Invoke-Adb shell input keyevent KEYCODE_HOME | Out-Null
                $back = (Get-Date).AddSeconds($BackgroundSeconds)
                Invoke-Hook "background" "" | Out-Null
                $rest = ($back - (Get-Date)).TotalSeconds
                if ($rest -gt 0) { Start-Sleep -Seconds ([int][math]::Ceiling($rest)) }
                Invoke-Adb shell am start -n $activity | Out-Null
            }
            elseif ($text -eq "WAIT offline") {
                Invoke-Adb shell cmd connectivity airplane-mode enable | Out-Null
                Set-EdgeProfile -Name "N5"
            }
            elseif ($text -eq "WAIT online") {
                Set-EdgeProfile -Name $Net
                Invoke-Adb shell cmd connectivity airplane-mode disable | Out-Null
            }
            elseif ($text -match "^WAIT (\S+)\s*(.*)$") {
                $signal = $Matches[1]
                $reply = Invoke-Hook $signal $Matches[2]
                if ($reply -eq "ended") {
                    $result.result = "PASSED"
                    $result.detail = "ended by the script at $signal"
                }
                elseif ($reply -ne "go-sent") { & $context.Go $signal }
            }
            elseif ($text -match "^RESULT (PASSED|FAILED)") {
                $result.result = $Matches[1]
                $result.detail = $text
            }
        }
        $seen = $lines.Count
        if ($result.detail) { break }
        if (Invoke-Adb shell pidof $package) { $lastAlive = Get-Date }
        elseif (((Get-Date) - $lastAlive).TotalSeconds -gt 10) { $result.detail = "app process ended (crash?)"; break }
        if ((Get-Date) -gt $until) { $result.detail = "no RESULT line in $FlowTimeout s"; break }
    }
    $result.seconds = [int]((Get-Date) - $begin).TotalSeconds
    $log = Join-Path $out "$flow.log"
    Invoke-Adb logcat -d -v time -s Unity:V | Set-Content -Path $log -Encoding UTF8
    Invoke-Adb logcat -d -v time -b crash | Add-Content -Path $log -Encoding UTF8
    if ($result.result -ne "PASSED") {
        Invoke-Adb shell screencap -p /sdcard/qa-failed.png | Out-Null
        Invoke-Adb pull /sdcard/qa-failed.png (Join-Path $out "$flow-device.png") | Out-Null
    }
    Invoke-Adb shell cmd connectivity airplane-mode disable | Out-Null
    Set-EdgeProfile -Name "N0"
    return [pscustomobject]$result
}

$results = @()
foreach ($flow in $Flows) {
    Write-Step "flow $flow (network $Net)"
    $results += Invoke-Flow $flow
    Write-Step ("  -> {0} in {1} s" -f $results[-1].result, $results[-1].seconds)
}
Invoke-Adb pull "/sdcard/Android/data/$package/files/qa" (Join-Path $out "shots") | Out-Null

# 5. Report --------------------------------------------------------------------------------------------------------
$report = @("# Android platform smoke test", "",
    "- Phone: $model ($serial), Android $device, ABIs $abi, package $package",
    "- APK: $Apk ($([int]((Get-Item $Apk).Length / 1MB)) MB, built $((Get-Item $Apk).LastWriteTime.ToString('yyyy-MM-dd HH:mm')))",
    "- Network: $Net (Toxiproxy edge_http)", "- Started: $(Get-Date -Format 'yyyy-MM-dd HH:mm')", "",
    "| Flow | Result | Seconds | Detail |", "| --- | --- | --- | --- |")
foreach ($r in $results) { $report += "| $($r.flow) | $($r.result) | $($r.seconds) | $($r.detail -replace '\|', '/') |" }
$report | Set-Content -Path (Join-Path $out "summary.md") -Encoding UTF8
$results | Format-Table -AutoSize | Out-String | Write-Host
Write-Step "report: $out"

if ($started -and -not $KeepRunning) { Invoke-Adb emu kill | Out-Null }
if (@($results | Where-Object { $_.result -ne "PASSED" }).Count -gt 0) { exit 1 }
