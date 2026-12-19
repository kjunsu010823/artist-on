[CmdletBinding()]
param(
    [Parameter(Mandatory, Position=0)][string]$Before,
    [Parameter(Mandatory, Position=1)][string]$After,
    [Parameter(Mandatory, Position=2)][string]$Out
)

$ErrorActionPreference = 'Stop'
$encoder = (Get-Command ffmpeg -CommandType Application).Source
$probe = (Get-Command ffprobe -CommandType Application).Source
$old = (Resolve-Path -LiteralPath $Before).Path
$new = (Resolve-Path -LiteralPath $After).Path
$dest = $ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)
$font = (Join-Path $env:WINDIR 'Fonts/arialbd.ttf').Replace('\','/').Replace(':','\:')
foreach ($dir in @($old, $new)) {
    foreach ($file in @('frames/000.png','frames/081.png','frames/219.png')) {
        if (!(Test-Path -LiteralPath (Join-Path $dir $file) -PathType Leaf)) { throw "Missing capture $dir/$file" }
    }
}
if (!(Test-Path -LiteralPath "$new/band.mp4" -PathType Leaf)) { throw 'The After capture needs band.mp4 for its synchronized audio.' }
[void][IO.Directory]::CreateDirectory($dest)

function Invoke-BandRender([string[]]$Arguments) {
    & $encoder -nostdin -hide_banner -loglevel error -y -filter_complex_threads 4 @Arguments
    if ($LASTEXITCODE) { throw "FFmpeg failed with exit code $LASTEXITCODE." }
}

function Confirm-BandVideo([string]$Path, [int]$Frames, [double]$Duration, [bool]$Sound) {
    $probeResult = & $probe -v error -of json -show_entries stream=codec_type,nb_frames,width,height,duration $Path
    if ($LASTEXITCODE) { throw "Cannot probe $Path" }
    $streams = ($probeResult | ConvertFrom-Json).streams
    $v = $streams | Where-Object { $_.codec_type -eq 'video' }
    $a = $streams | Where-Object { $_.codec_type -eq 'audio' }
    if ([int]$v.nb_frames -ne $Frames -or [Math]::Abs([double]$v.duration - $Duration) -gt .01 -or [bool]$a -ne $Sound) {
        throw "Unexpected video or audio length in $Path."
    }
    Write-Output ("{0}   {1}x{2}   {3} frames   {4}s   {5:N2} MiB" -f $Path,$v.width,$v.height,$Frames,$Duration,((Get-Item -LiteralPath $Path).Length/1MB))
}

# Source footage is always the lossless, same-index PNG pair. No interpolation or retouching.
function Get-BandLayout([int]$PanelWidth, [string]$Title, [int]$TextSize) {
    $right = $PanelWidth + 48
    $rightText = $right + 16
    $total = 2*$PanelWidth + 80
    $leftPad = $PanelWidth + 16
    $labelY = 36 - [int]($TextSize/2)
    $centerSize = $TextSize - 3
    $bg = '0x1D191E'
    return @(
        "[a]pad=${leftPad}:ih:0:0:${bg}[left];[left][b]hstack=inputs=2:shortest=1"
        "pad=${total}:ih+100:32:72:${bg}"
        "drawbox=x=32:y=${labelY}:w=5:h=${TextSize}:color=0xF2B584:t=fill"
        "drawbox=x=${right}:y=${labelY}:w=5:h=${TextSize}:color=0x93D9C2:t=fill"
        "drawtext=fontfile='$font':text='BEFORE':fontcolor=0xF3CAA5:fontsize=${TextSize}:x=48:y=36-text_h/2"
        "drawtext=fontfile='$font':text='AFTER':fontcolor=0xA7E3CE:fontsize=${TextSize}:x=${rightText}:y=36-text_h/2"
        "drawtext=fontfile='$font':text='$Title':fontcolor=0xE9DFD5:fontsize=${centerSize}:x=w-tw-32:y=36-text_h/2"
        'setsar=1'
    ) -join ','
}

$encode = @('-c:v','libx264','-threads','4','-preset','veryfast','-crf','16','-pix_fmt','yuv420p','-movflags','+faststart')
$movie = Join-Path $dest 'comparison.mp4'
$poster = Join-Path $dest 'comparison.png'
$detail = Join-Path $dest 'details.mp4'
$still = '[0:v]format=rgb24[a];[1:v]format=rgb24[b];' + (Get-BandLayout 1460 'ARTIST ON    /    BAND REHEARSAL       04.05 s' 28) + '[out]'
Invoke-BandRender @('-i',"$old/frames/081.png",'-i',"$new/frames/081.png",'-filter_complex',$still,'-map','[out]','-frames:v','1','-update','1',$poster)
Write-Output $poster

$main = '[0:v]scale=920:454:flags=lanczos[a];[1:v]scale=920:454:flags=lanczos[b];' + (Get-BandLayout 920 'ARTIST ON    /    BAND REHEARSAL' 23) + '[out]'
$sources = @('-threads','2','-framerate','20','-t','11','-i',"$old/frames/%03d.png",'-threads','2','-framerate','20','-t','11','-i',"$new/frames/%03d.png",'-i',"$new/band.mp4")
Invoke-BandRender ($sources + @('-filter_complex',$main,'-map','[out]','-map','2:a:0','-c:a','copy','-t','11') + $encode + @($movie))
Confirm-BandVideo $movie 220 11 $true

# Each 30-frame segment includes an eyelid change and an instrument or singing cycle.
$players = @(
    @{ start=75;  x=366; y=110; title='01     HARAM    /    VOCAL' }
    @{ start=102; x=178; y=214; title='02     SAGE    /    PIANO' }
    @{ start=132; x=664; y=100; title='03     PLUM    /    DRUMS' }
    @{ start=108; x=958; y=218; title='04     NAVY    /    GUITAR' }
)
$travel = @(
    @{ start=5;   x=1140; y=68;  title='01     WINDOW    /    RAIN' }
    @{ start=12;  x=248;  y=360; title='02     PIANO    /    SHOES' }
    @{ start=12;  x=770;  y=242; title='03     DRUMS    /    STANDS' }
    @{ start=180; x=48;   y=420; title='04     EXIT    /    MUSIC BOOK' }
)

function Write-BandDetails([object[]]$Segments, [string]$OutputFile) {
    $sources = @()
    $filters = @()
    for ($i=0; $i -lt $Segments.Length; $i++) {
        $player = $Segments[$i]
        foreach ($dir in @($old, $new)) {
            $sources += @('-threads','1','-framerate','10','-start_number',"$($player.start)",'-t','3','-i',"$dir/frames/%03d.png")
        }
        $crop = "crop=320:288:$($player.x):$($player.y),scale=640:576:flags=neighbor"
        $filters += "[$(2*$i):v]$crop[a];[$(2*$i+1):v]$crop[b];" + (Get-BandLayout 640 ($player.title + '      0.5x') 21) + "[v$i]"
    }
    $filters += '[v0][v1][v2][v3]concat=n=4:v=1:a=0,fps=20[out]'
    Invoke-BandRender ($sources + @('-filter_complex',($filters -join ';'),'-map','[out]','-an') + $encode + @($OutputFile))
    Confirm-BandVideo $OutputFile 240 12 $false
}
Write-BandDetails $players $detail
Write-BandDetails $travel (Join-Path $dest 'walk.mp4')
