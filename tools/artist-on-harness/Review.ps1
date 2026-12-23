[CmdletBinding()]
param(
    [string]$Editor = $env:UNITY_EDITOR,
    [string]$OutputRoot,
    [string]$Baseline,
    [string]$Python = 'python',
    [switch]$Studio,
    [switch]$Rooms,
    [switch]$Facilities,
    [switch]$BandRewards,
    [switch]$Recovery,
    [switch]$Readability,
    [switch]$Slots,
    [switch]$Income,
    [switch]$Weekly,
    [switch]$MailUX,
    [switch]$StorageUX,
    [switch]$ScoutUX,
    [switch]$FoundingUX,
    [switch]$PuzzleUX,
    [switch]$Motion,
    [string]$AuctionRaceTrace,
    [ValidateSet("all","Recording","Workshop","Office","Lounge")][string]$RoomPixels
)
$ErrorActionPreference = 'Stop'
if ($RoomPixels) { $Facilities=$true; $Motion=$true }
if ($Facilities) { $Rooms = $true }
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
if ($AuctionRaceTrace) {$AuctionRaceTrace=(Resolve-Path -LiteralPath $AuctionRaceTrace).Path}
if ($Baseline) { $Baseline = (Resolve-Path -LiteralPath $Baseline).Path }
if (!$OutputRoot) { $OutputRoot = "$game/Library/ArtistOnReview" }
$run = (New-Item -ItemType Directory -Path (Join-Path $OutputRoot (Get-Date -Format 'yyyyMMdd-HHmmss-fff'))).FullName
$log = Join-Path $run 'unity.log'
$shots = Join-Path $run 'screens'
$cli = Join-Path $game '.aibridge/cli/AIBridgeCLI.exe'
Write-Host "Review: $run"
function Invoke-ArtistOnBridge {
    param([string[]]$Arguments)
    $response = & $cli @Arguments
    $result = ($response -join [Environment]::NewLine) | ConvertFrom-Json
    if ($LASTEXITCODE -ne 0 -or !$result.success) { throw "AIBridge failed: $response" }
    return $result.data
}
$checkLounge = $RoomPixels -in 'Lounge','all'
$loungeShots = Join-Path $run 'pixels/Lounge/roster'
$oldLounge = $env:ARTIST_ON_LOUNGE_PREVIEWS
$oldPixels = $env:ARTIST_ROOM_PIXELS
$oldPreviews = $env:ARTIST_ON_PREVIEWS
$oldRaceTrace = $env:ARTIST_AUCTION_RACE_TRACE
$unity = $null
Push-Location -LiteralPath $game
try {
    $env:ARTIST_ON_PREVIEWS = $shots
    if ($AuctionRaceTrace) {$env:ARTIST_AUCTION_RACE_TRACE=$AuctionRaceTrace}
    $env:ARTIST_ROOM_PIXELS = $RoomPixels
    if ($checkLounge) { $env:ARTIST_ON_LOUNGE_PREVIEWS = $loungeShots }
    $launch = @('-batchmode', '-projectPath', ('"' + $game + '"'), '-buildTarget', 'Android', '-logFile', ('"' + $log + '"'))
    if ($Motion) {
        $ffmpeg = (Get-Command ffmpeg -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
        $launch += '-artistMotion'
    }
    if ($BandRewards) { $launch += "-artistBandRewards" }
    if ($PuzzleUX) { $launch += "-artistPuzzleUX" }
    if ($Weekly) { $launch += "-artistWeekly" }
    if ($MailUX) { $launch += "-artistMailUX" }
    if ($StorageUX) { $launch += "-artistStorageUX" }
    if ($ScoutUX) { $launch += "-artistScoutUX" }
    if ($FoundingUX) { $launch += "-artistFoundingUX" }
    if ($Income) { $launch += "-artistIncome" }
    if ($Slots) { $launch += "-artistSlots" }
    if ($Readability) { $launch += "-artistReadability" }
    if ($Recovery) { $launch += "-artistRecovery" }
    if ($Rooms) { $launch += '-artistRooms' }
    elseif ($Studio) { $launch += '-artistStudio' }
    if ($Facilities) { $launch += '-artistFacilities' }
    $unity = Start-Process -FilePath $Editor -WindowStyle Hidden -PassThru -WorkingDirectory $game -ArgumentList $launch
    $env:ARTIST_ON_PREVIEWS = $oldPreviews
    $env:ARTIST_AUCTION_RACE_TRACE=$oldRaceTrace
    $env:ARTIST_ROOM_PIXELS = $oldPixels
    $env:ARTIST_ON_LOUNGE_PREVIEWS = $oldLounge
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
    # The bridge limits a single execution to 60 seconds. Separate logic checks from image/video capture.
    $logicCode = "if (!($guard)) return -1; MusicTycoon.ArtistOn.Editor.ArtistOnChecks.Run(); return 1;"
    $logic = Invoke-ArtistOnBridge @('code','execute','--code',$logicCode,'--timeout','180000')
    if ($logic.returnValue -ne 1) { throw 'Logic check failed or wrong Unity instance.' }
    $method = if ($AuctionRaceTrace) {"CaptureAuctionRace"} else {"CaptureReview"}
    $code = "if (!($guard)) return -1; return MusicTycoon.ArtistOn.ArtistOnApp.$method();"
    $check = Invoke-ArtistOnBridge @('code','execute','--code',$code,'--timeout','180000')
    if ($check.returnValue -eq -1) { throw 'Wrong Unity instance, review skipped.' }
    if ($checkLounge) {
        # Use the same guarded batch editor. Keep roster evidence outside screens/states.csv.
        $loungeCode = "if (!($guard)) return -1; MusicTycoon.ArtistOn.LoungeReview.Capture(); return 1;"
        $roster = Invoke-ArtistOnBridge @('code','execute','--code',$loungeCode,'--timeout','120000')
        if ($roster.returnValue -ne 1) { throw "Lounge roster capture failed or wrong editor. Inspect $log" }
        foreach ($mask in 0..15) {
            $labels = @('overview','seated')
            if ($mask -in 1,2,3,4,5,6,8,9,10,12) { $labels += 'outbound','vinyl','return','home' }
            foreach ($label in $labels) {
                $shot = Join-Path $loungeShots ('{0:D2}-{1}.png' -f $mask,$label)
                if (!(Test-Path -LiteralPath $shot -PathType Leaf) -or (Get-Item -LiteralPath $shot).Length -lt 100) {
                    throw "Missing lounge roster evidence: $shot"
                }
            }
        }
    }
    $errors = Invoke-ArtistOnBridge @('get_logs','--logType','Error','--count','50','--timeout','10000')
    $errors | ConvertTo-Json -Depth 6 | Set-Content "$run/errors.json" -Encoding utf8
    if ($errors.logs.Count) { throw "Unity errors detected. Inspect $run/errors.json" }
    $pass = (Select-String -LiteralPath $log -SimpleMatch 'LOCAL_TEST PASS checks=' | Select-Object -Last 1).Line
    if ($AuctionRaceTrace) {
        $racePass=(Select-String -LiteralPath $log -SimpleMatch 'AUCTION RACE PASS' | Select-Object -Last 1).Line
        $timeline=@(Import-Csv -LiteralPath "$shots/race/timeline.csv")
        if (!$pass -or !$racePass -or $check.returnValue -ne 1 -or $timeline.Count -le 100) {throw "Incomplete auction replay. Inspect $log"}
        foreach($row in $timeline) {
            if (!(Test-Path -LiteralPath "$shots/race/$($row.image)" -PathType Leaf) -or [int]$row.ticks -le 0) {throw "Invalid replay frame"}
        }
        @($pass,$racePass,"Unity console errors: 0") | Tee-Object -FilePath "$run/summary.txt"
        return
    }
    $rows = @(Import-Csv -LiteralPath "$shots/states.csv")
    $expected = if ($FoundingUX) { 32 } elseif ($ScoutUX) { 54 } elseif ($StorageUX) { 27 } elseif ($MailUX) { 15 } elseif ($Weekly) { 80 } elseif ($PuzzleUX) { 185 } elseif ($Income) { 75 } elseif ($Slots) { 80 } elseif ($Readability) { 357 } elseif ($Recovery) { 30 } elseif ($BandRewards) { 18 } elseif ($Facilities) { 42 } elseif ($Studio -or $Rooms) { 30 } else { 174 }
    if (!$pass -or $check.returnValue -ne $expected -or $rows.Count -ne $check.returnValue -or
        @($rows.image | Sort-Object -Unique).Count -ne $rows.Count) { throw "Incomplete checks or captures. Inspect $log" }
    foreach ($row in $rows) {
        if ((Get-Item -LiteralPath "$shots/$($row.image)").Length -lt 100) { throw "Invalid capture $($row.image)" }
    }
    $pending = @($rows | Where-Object { $_.image -like 'FocusMusic*' -and $_.rewardsPending -eq 'True' }).Count
    $summary = @($pass, "Captures: $($rows.Count) | Unity console errors: 0", "Opening library from focus triggered settlement: $pending/3")
    if ($FoundingUX) {
        $summary = @($pass, "Captures: $($rows.Count) | Unity console errors: 0")
        $summary += (Select-String -LiteralPath $log -Pattern '^(FOUNDING (NAME UI|HOME NAME) PASS|WORK SHORTCUT (CANCEL|START) PASS)').Line
    }
    if ($Weekly) {
        $summary = @($pass, "Captures: $($rows.Count) | Unity console errors: 0")
        $summary += (Select-String -LiteralPath $log -Pattern '^(WEEKLY .* PASS|STUDIO (PLAYS|LISTENING) PASS)').Line
    }
    if ($ScoutUX) {
        $summary = @($pass, "Captures: $($rows.Count) | Unity console errors: 0")
        $summary += (Select-String -LiteralPath $log -Pattern '^SCOUT UI PASS').Line
    }
    if ($checkLounge) { $summary += 'LOUNGE ROSTER PASS masks=16 permutations=2 vinyl_round_trips=20 captures=72' }
    $summary | Tee-Object -FilePath "$run/summary.txt"
}
finally {
    $env:ARTIST_ON_PREVIEWS = $oldPreviews
    $env:ARTIST_AUCTION_RACE_TRACE=$oldRaceTrace
    $env:ARTIST_ROOM_PIXELS = $oldPixels
    $env:ARTIST_ON_LOUNGE_PREVIEWS = $oldLounge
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
if ($Motion -and $ScoutUX) {
    foreach ($clip in 'ScoutSleeves','ScoutUpgrade','ScoutNew') {
        $raw = "$shots/${clip}1280.rgb"
        $seconds = if ($clip -eq 'ScoutSleeves') { 8 } else { 3 }
        $video = if ($clip -eq 'ScoutSleeves') { 'Scout' } else { $clip }
        if ((Get-Item -LiteralPath $raw).Length -ne (1280*720*3*$seconds*24)) { throw "Incomplete $clip frames" }
        & $ffmpeg -nostdin -v error -n -f rawvideo -pix_fmt rgb24 -video_size 1280x720 -framerate 24 -i $raw -vf vflip -c:v libx264 -preset veryfast -crf 16 -pix_fmt yuv420p -movflags +faststart "$run/$video.mp4"
        if ($LASTEXITCODE -ne 0) { throw "Could not encode $video.mp4" }
    }
}
elseif ($Motion) {
    $audio = "$game/Assets/_Project/Audio/Resources/Audio"
    $clips = @('Practice','AltBand','Focus','FocusOffice','FocusBand','FocusAlt','FocusRecording','FocusLounge','CityRain','CitySnow','CityCycle','FocusIntro','FocusLift','FocusEnd','FocusTired','FocusBond','FocusDuet','FocusHaram','FocusSage','FocusPlum','FocusNavy','FocusBallad','FocusRnb','TakeDuet','TakeLetter','TakeLive')
    if ($Rooms) { $clips = 'Booth','Mix','Midi','Sofa','Vinyl','Takes','Arrange','Break','Rotation','Transfer' }
    elseif ($Studio) { $clips = 'Loft','Piano','Arrival','Ensemble','Unison','Finish','Interiors','Founders','Rise','Sessions' }
    if ($Studio -and (Test-Path -LiteralPath "$run/BandArrival.rgb")) { $clips += 'BandArrival' }
    if ($Facilities) { $clips += 'Office','Workshop','Recording','Lounge' }
    foreach ($name in $clips) {
        $music = switch ($name) {
            'FocusBallad' { "$audio/mix/ballad/1.wav" }
            'FocusRnb' { "$audio/mix/rnb/1.wav" }
            default { "$audio/bgm_default_theme.ogg" }
        }
        $startSecond = switch($name){ 'FocusIntro' {0} 'FocusLift' {57} 'FocusEnd' {105} 'FocusBallad' {170} 'FocusRnb' {170} default {60} }
        $fps = if ($name -eq 'BandArrival') { 20 } elseif ($Studio -or $Rooms) { 10 } elseif ($name -like 'Focus*') { 8 } elseif ($name -like 'City*' -or $name -like 'Take*') { 10 } else { 20 }
        if ($name -eq 'TakeLive') {
            & $Python "$PSScriptRoot/encore_mix.py" build $run $audio
            if ($LASTEXITCODE -ne 0) { throw "Cannot render concert audio" }
            $music="$run/encore.wav"
            $startSecond=0
        }
        $raw = Join-Path $run "$name.rgb"
        if ((Get-Item -LiteralPath $raw).Length -ne (1460*720*3*6*$fps)) { throw "Incomplete frames for $name" }
        & $ffmpeg -nostdin -v error -n -f rawvideo -pix_fmt rgb24 -video_size 1460x720 -framerate $fps -i $raw -ss $startSecond -t 6 -i $music -vf vflip -c:a aac -b:a 192k -c:v libx264 -preset veryfast -crf 16 -pix_fmt yuv420p -movflags +faststart "$run/$name.mp4"
        if ($LASTEXITCODE -ne 0) { throw "Could not encode $name.mp4" }
        if ($name -eq 'TakeLive') {
            & $Python "$PSScriptRoot/encore_mix.py" verify $run
            if ($LASTEXITCODE -ne 0) { throw "Concert audio mismatch" }
        }
        if ($RoomPixels -and (($RoomPixels -eq "all" -and $name -in 'Office','Workshop','Recording','Lounge','Rotation','Transfer') -or
            $name -eq $RoomPixels -or ($RoomPixels -eq "Recording" -and $name -eq "Transfer") -or ($RoomPixels -eq "Lounge" -and $name -eq "Rotation"))) {
            $folder = "$run/pixels/$name/frames"
            New-Item -ItemType Directory -Path $folder -Force | Out-Null
            & $ffmpeg -nostdin -v error -n -f rawvideo -pix_fmt rgb24 -video_size 1460x720 -framerate $fps -i $raw -vf vflip -compression_level 1 -start_number 0 "$folder/%03d.png"
            if ($LASTEXITCODE -ne 0 -or (Get-ChildItem "$folder/*.png").Count -ne 60) { throw "Missing lossless $name frames" }
        }
        Remove-Item -LiteralPath $raw
    }
}
if ($Baseline) {
    $oldUtf8 = $env:PYTHONUTF8
    try {
        $env:PYTHONUTF8 = '1'
        & $Python "$repo/.agents/skills/unity-debug/scripts/golden_diff.py" $Baseline $shots |
            Tee-Object -FilePath "$run/golden.txt"
        if ($LASTEXITCODE -ne 0) { throw "Screenshot comparison returned $LASTEXITCODE. Inspect $run/golden.txt" }
    } finally { $env:PYTHONUTF8 = $oldUtf8 }
}
