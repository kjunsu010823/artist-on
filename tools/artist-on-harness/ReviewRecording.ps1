[CmdletBinding()]
param(
    [Parameter(Mandatory=$true)][string]$OutputRoot,
    [Parameter(Mandatory=$true)][int]$EditorPid,
    [switch]$Integration
)
# Run in a dedicated Android batch editor. Never operate on an interactive session.
$ErrorActionPreference='Stop'
$game=(Resolve-Path -LiteralPath "$PSScriptRoot/../../src/game").Path
$dir=[IO.Directory]::CreateDirectory($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($OutputRoot)).FullName
if(Test-Path -LiteralPath "$dir/LV1.rgb"){throw 'Use a fresh output directory'}
$bridge=Join-Path $game '.aibridge/cli/AIBridgeCLI.exe'
function Invoke-RecordingBridge([string[]]$Arguments){
    $output=& $bridge @Arguments
    $result=($output -join [Environment]::NewLine) | ConvertFrom-Json
    if($LASTEXITCODE -ne 0 -or !$result.success){throw "Bridge: $output"}
    $result.data
}
Push-Location -LiteralPath $game
try{
    $guard="Application.isBatchMode && !Application.isPlaying && System.Diagnostics.Process.GetCurrentProcess().Id == $EditorPid"
    $state=Invoke-RecordingBridge @('code','execute','--code',"return $guard;",'--timeout','30000')
    if($state.returnValue -ne $true){throw 'Wrong editor'}
    $compile=Invoke-RecordingBridge @('compile','unity','--timeout','150000')
    @{success=$true; data=$compile} | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath "$dir/compile.json"
    $assetRefresh=Invoke-RecordingBridge @('code','execute','--code',"if (!($guard)) return -1; UnityEditor.AssetDatabase.Refresh(UnityEditor.ImportAssetOptions.ForceSynchronousImport); return 1;",'--timeout','90000')
    if($assetRefresh.returnValue -ne 1){throw 'Asset database not ready'}
    $destination=$dir.Replace('\','/').Replace('"','""')
    $code="if (!($guard)) return -1; MusicTycoon.ArtistOn.Editor.ArtistOnChecks.Run(); return MusicTycoon.ArtistOn.AgencyWorld.CaptureRecording(@`"$destination`");"
    $run=Invoke-RecordingBridge @('code','execute','--code',$code,'--timeout','180000')
    $run | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath "$dir/checks.json"
    if ($run.returnValue -ne 360){throw 'Expected 360 frames'}
    foreach($level in 1..3){
        if((Get-Item "$dir/LV$level.rgb").Length -ne 331776000){throw "Incomplete LV$level"}
    }
    if($Integration){
        $code="if (!($guard)) return -1; System.Environment.SetEnvironmentVariable(`"ARTIST_ON_PREVIEWS`", @`"$destination/screens`"); return MusicTycoon.ArtistOn.ArtistOnApp.CaptureReview();"
        $ui=Invoke-RecordingBridge @('code','execute','--code',$code,'--timeout','180000')
        if($ui.returnValue -ne 42 -or @(Import-Csv "$dir/screens/states.csv").Count -ne 42){throw 'Expected 42 UI scenes with -artistRooms -artistFacilities'}
    }
    $errors=Invoke-RecordingBridge @('get_logs','--logType','Error','--count','50','--timeout','10000')
    $errors | ConvertTo-Json -Depth 7 | Set-Content "$dir/errors.json"
    if($errors.logs.Count){throw "Unity errors: $dir/errors.json"}
    "Recording PASS · 3 levels × 120 frames · 6 rosters · 3 views · Unity errors 0 · full UI pass $Integration" | Tee-Object "$dir/summary.txt"
}finally{Pop-Location}
