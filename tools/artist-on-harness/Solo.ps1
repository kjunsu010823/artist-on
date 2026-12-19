[CmdletBinding()]
param(
    [string]$Editor = $env:UNITY_EDITOR,
    [switch]$Microphone,
    [switch]$Band,
    [string]$OutputRoot,
    [string]$Python = 'python'
)
$ErrorActionPreference = 'Stop'
$repo = (Resolve-Path -LiteralPath "$PSScriptRoot/../..").Path
$game = Join-Path $repo 'src/game'
$version = ((Get-Content "$game/ProjectSettings/ProjectVersion.txt" -First 1) -split ' ')[-1]
if (!$Editor) {
    $Editor = @("D:/Tools/Unity/$version/Editor/Unity.exe",
                "$env:ProgramFiles/Unity/Hub/Editor/$version/Editor/Unity.exe") |
        Where-Object {Test-Path -LiteralPath $_} | Select-Object -First 1
}
if (!$Editor -or !(Test-Path -LiteralPath $Editor -PathType Leaf)) { throw "Specify -Editor <path to Unity $version Unity.exe>" }
if (Test-Path -LiteralPath "$game/Temp/UnityLockfile") { throw "Close this project's editor before starting an isolated review." }
$ffmpeg = (Get-Command ffmpeg -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
if (!$OutputRoot) { $OutputRoot = "$game/Library/ArtistOnSolo" }
$run = (New-Item -ItemType Directory -Path (Join-Path $OutputRoot (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))).FullName
$log = Join-Path $run 'unity.log'
$cli = Join-Path $game '.aibridge/cli/AIBridgeCLI.exe'
Write-Host "Review: $run"
function Invoke-ArtistOnBridge {
    param([string[]]$Arguments)
    $response = & $cli @Arguments
    $result = ($response -join [Environment]::NewLine) | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0 -or !$result.success) { throw "AIBridge failed: $response" }
    return $result.data
}
$oldSolo = $env:ARTIST_ON_SOLO
$unity = $null
Push-Location -LiteralPath $game
try {
    $env:ARTIST_ON_SOLO = $run
    $launch = @('-batchmode', '-projectPath', ('"' + $game + '"'), '-buildTarget', 'Android', '-logFile', ('"' + $log + '"'))
    $unity = Start-Process -FilePath $Editor -WindowStyle Hidden -PassThru -WorkingDirectory $game -ArgumentList $launch
    $env:ARTIST_ON_SOLO = $oldSolo
    $guard = "Application.isBatchMode && !Application.isPlaying && System.Diagnostics.Process.GetCurrentProcess().Id == $($unity.Id)"
    $deadline = [DateTime]::UtcNow.AddMinutes(5)
    do {
        Start-Sleep -Seconds 2
        if ($unity.HasExited) { throw "Unity exited during startup. Inspect $log" }
        if ([DateTime]::UtcNow -gt $deadline) { throw "AIBridge startup timed out. Inspect $log" }
        if (!(Test-Path $cli) -or !(Test-Path $log) -or !(Select-String -LiteralPath $log -Quiet -SimpleMatch 'AI Bridge initialized')) { continue }
        try { $state = Invoke-ArtistOnBridge @('editor','get_state','--timeout','7000') }
        catch { continue }
        if (!$state.isUpdating -and !$state.isCompiling) { break }
    } while ($true)
    $state | ConvertTo-Json | Set-Content "$run/editor.json" -Encoding utf8
    $compile = Invoke-ArtistOnBridge @('compile','unity','--timeout','120000')
    @{ success=$true; data=$compile } | ConvertTo-Json -Depth 5 | Set-Content "$run/compile.json" -Encoding utf8
    $micFlag = if ($Microphone) { 'true' } else { 'false' }
    $extra = if ($Band) { 'MusicTycoon.ArtistOn.BandReview.Capture();' } else { '' }
    $code = "if (!($guard)) return -1; MusicTycoon.ArtistOn.Editor.ArtistOnChecks.Run(); $extra return MusicTycoon.ArtistOn.SoloReview.Capture($micFlag);"
    $check = Invoke-ArtistOnBridge @('code','execute','--code',$code,'--timeout','360000')
    if ($check.returnValue -eq -1) { throw 'Wrong Unity instance, review skipped.' }
    $errors = Invoke-ArtistOnBridge @('get_logs','--logType','Error','--count','50','--timeout','10000')
    $errors | ConvertTo-Json -Depth 6 | Set-Content "$run/errors.json" -Encoding utf8
    if ($errors.logs.Count) { throw "Unity errors detected. Inspect $run/errors.json" }
    $pass = (Select-String -LiteralPath $log -SimpleMatch 'LOCAL_TEST PASS checks=' | Select-Object -Last 1).Line
    $solo = (Select-String -LiteralPath $log -SimpleMatch 'SOLO PASS level=' | Select-Object -Last 1).Line
    $total = Import-Csv -LiteralPath "$run/textures.csv" | Select-Object -Last 1
    if (!$pass -or !$solo -or $check.returnValue -ne 120 -or $total.name -ne 'TOTAL' -or
        [long]$total.pngBytes -le 0 -or [long]$total.textureBytes -le 0) { throw "Incomplete solo review. Inspect $log" }
    foreach ($name in 'still','empty','hold') {
        if ((Get-Item -LiteralPath "$run/$name.png").Length -lt 100) { throw "Invalid capture $name" }
    }
}
finally {
    $env:ARTIST_ON_SOLO = $oldSolo
    try {
        if ($unity -and !$unity.HasExited) {
            # Never exit an interactive or other user's editor. Let the CLI send its reply before exit.
            $close = "if (!($guard)) return false; var end = UnityEditor.EditorApplication.timeSinceStartup + 1; UnityEditor.EditorApplication.update += () => { if (UnityEditor.EditorApplication.timeSinceStartup > end) UnityEditor.EditorApplication.Exit(0); }; return true;"
            if (Test-Path $cli) {
                try { $null = Invoke-ArtistOnBridge @('code','execute','--code',$close,'--timeout','15000') }
                catch { Write-Warning $_ }
            }
            if (!$unity.WaitForExit(30000)) {
                Write-Warning "Closing the unresponsive batch process started by this review (PID $($unity.Id))."
                $unity.Kill()
                $unity.WaitForExit()
            }
        }
    } finally { Pop-Location }
}
if ($unity.ExitCode -ne 0) { throw "Batch editor exited with $($unity.ExitCode). Inspect $log" }
$raw = Join-Path $run 'SOLO.rgb'
if ((Get-Item -LiteralPath $raw).Length -ne (1460*720*3*120)) { throw "Incomplete video frames" }
$music = "$game/Assets/_Project/Audio/Resources/Audio/bgm_default_theme.ogg"
& $ffmpeg -nostdin -v error -n -f rawvideo -pix_fmt rgb24 -video_size 1460x720 -framerate 20 -i $raw -ss 60 -t 6 -i $music -vf vflip -c:a aac -b:a 192k -c:v libx264 -preset veryfast -crf 16 -pix_fmt yuv420p -movflags +faststart "$run/SOLO.mp4"
if ($LASTEXITCODE -ne 0) { throw "Could not encode SOLO.mp4" }
Remove-Item -LiteralPath $raw
# Composite the separately rendered alpha film over a light paper background for playback.
& $ffmpeg -nostdin -v error -n -f lavfi -i 'color=c=0xfff7ec:s=320x512:r=20:d=6' -framerate 20 -i "$run/alpha/%03d.png" -i "$run/SOLO.mp4" -filter_complex '[0:v][1:v]overlay=shortest=1[v]' -map '[v]' -map 2:a -c:a copy -c:v libx264 -crf 14 -pix_fmt yuv420p -movflags +faststart "$run/actor.mp4"
if ($LASTEXITCODE -ne 0) { throw "Could not encode actor.mp4" }
$motion = (Select-String -LiteralPath $log -SimpleMatch 'HARAM PASS steps=' | Select-Object -Last 1).Line
if (!$motion -or (Get-ChildItem -LiteralPath "$run/alpha" -Filter '*.png').Count -ne 120) { throw 'Incomplete alpha test' }
$face = (Select-String -LiteralPath $log -SimpleMatch 'HARAM FACE PASS combinations=9 leaks=0' | Select-Object -Last 1).Line
if (!$face) { throw 'Incomplete face test' }
if ($Band) {
    $dir = "$run/Band"
    if (!(Select-String -LiteralPath $log -SimpleMatch 'BAND PASS frames=220' -Quiet) -or
        (Get-Item "$dir/band.rgb").Length -ne (1460*720*3*220)) { throw 'Incomplete band film' }
    New-Item -ItemType Directory -Path "$dir/frames" | Out-Null
    & $ffmpeg -nostdin -v error -n -f rawvideo -pix_fmt rgb24 -video_size 1460x720 -framerate 20 -i "$dir/band.rgb" -ss 60 -t 8 -i $music -vf vflip -start_number 0 -compression_level 1 "$dir/frames/%03d.png" -map 0:v -map 1:a -vf vflip -af 'afade=t=out:st=7.96:d=0.04,apad=whole_dur=11' -c:a aac -b:a 192k -c:v libx264 -preset veryfast -crf 13 -pix_fmt yuv420p -movflags +faststart "$dir/band.mp4"
    if ($LASTEXITCODE -ne 0 -or (Get-ChildItem "$dir/frames/*.png").Count -ne 220) { throw 'Band encoding failed' }
    Remove-Item -LiteralPath "$dir/band.rgb"
    & $Python -B "$PSScriptRoot/verify_band.py" $dir --out "$dir/verify.json"
    if ($LASTEXITCODE -ne 0) { throw 'Band pose or sequence verification failed' }
    & $Python -B "$PSScriptRoot/verify_band_travel.py" $dir
    if ($LASTEXITCODE -ne 0) { throw 'Band transition verification failed' }
}
if ($Microphone) {
    foreach ($level in 1..3) {
        $dir = "$run/LV$level"
        if (!(Select-String -LiteralPath $log -SimpleMatch "MIC PASS level=$level frames=160" -Quiet) -or
            (Get-Item "$dir/mic.rgb").Length -ne (1460*720*3*160)) { throw "Incomplete LV$level" }
        New-Item -ItemType Directory -Path "$dir/frames" | Out-Null
        & $ffmpeg -nostdin -v error -n -f rawvideo -pix_fmt rgb24 -video_size 1460x720 -framerate 20 -i "$dir/mic.rgb" -ss 60 -t 6 -i $music -vf vflip -start_number 0 -compression_level 1 "$dir/frames/%03d.png" -map 0:v -map 1:a -vf vflip -af 'afade=t=out:st=5.96:d=0.04,apad=whole_dur=8' -c:a aac -b:a 192k -c:v libx264 -preset veryfast -crf 15 -pix_fmt yuv420p -movflags +faststart "$dir/mic.mp4"
        if ($LASTEXITCODE -ne 0 -or (Get-ChildItem "$dir/frames" -Filter '*.png').Count -ne 160) { throw "LV$level encoding failed" }
        Remove-Item -LiteralPath "$dir/mic.rgb"
        Get-Content "$dir/textures.csv" -Tail 1
    }
}
@($pass, $solo, $motion, $face, "Frames: 120 | Unity console errors: 0", "PNG bytes: $($total.pngBytes) | Texture bytes incl. mipmaps: $($total.textureBytes)") |
    Tee-Object -FilePath "$run/summary.txt"
