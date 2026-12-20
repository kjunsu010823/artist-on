# Produce synchronized still and motion comparisons from Review.ps1 captures.
param(
    [Parameter(Mandatory=$true)][string]$Before,
    [Parameter(Mandatory=$true)][string]$After,
    [Parameter(Mandatory=$true)][ValidateSet('Recording','Workshop','Lounge','Office')][string]$Room,
    [Parameter(Mandatory=$true)][string]$Out
)
$ErrorActionPreference = 'Stop'
$ffmpeg = (Get-Command ffmpeg -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
$ffprobe = (Get-Command ffprobe -CommandType Application -ErrorAction Stop | Select-Object -First 1).Source
$old = (Resolve-Path -LiteralPath $Before).Path
$new = (Resolve-Path -LiteralPath $After).Path
$dest = [IO.Directory]::CreateDirectory($ExecutionContext.SessionState.Path.GetUnresolvedProviderPathFromPSPath($Out)).FullName
$png = Join-Path $dest "$Room.png"
$mp4 = Join-Path $dest "$Room.mp4"
foreach ($source in @($old,$new)) {
    if ($mp4 -eq (Join-Path $source "$Room.mp4")) { throw "Choose an output folder separate from the capture." }
}

$fontFile = Join-Path $env:WINDIR 'Fonts/malgunbd.ttf'
$korean = Test-Path -LiteralPath $fontFile
if (!$korean) { $fontFile = Join-Path $env:WINDIR 'Fonts/arialbd.ttf' }
if (!(Test-Path -LiteralPath $fontFile)) { throw "Install Malgun Gothic Bold or Arial Bold." }
$font = $fontFile.Replace('\','/').Replace(':','\:')
$primary = "$Room.mp4"
$stillTime = '5.3'
$detailCrop = 'null'
switch ($Room) {
    'Recording' {
        $title = '녹음실'; $still = 'roles/Room3-2.png'; $stillCrop = 'crop=1040:512:410:154'
        $focus = '플럼의 1인 녹음'; $enFocus = 'Plum recording drums'
        $clip = 'Transfer.mp4'; $sequence = '녹음실 이동'; $enSequence = 'Studio transfer'
    }
    'Workshop' {
        $title = '작업실'; $still = $primary; $stillCrop = 'crop=844:416:308:246'
        $focus = '작업 장비'; $enFocus = 'Workstations'
        $clip = 'Arrange.mp4'; $sequence = '편곡 작업'; $enSequence = 'Arranging'
        $detailCrop = 'crop=1054:520:202:141'
    }
    'Lounge' {
        $title = '휴게실'; $still = 'Rotation.mp4'; $stillTime = '0.7'; $stillCrop = 'crop=916:452:108:116'
        $focus = '네이비의 휴식'; $enFocus = 'Navy on break'
        $clip = 'Rotation.mp4'; $sequence = '휴식과 음악 감상'; $enSequence = 'Lounge rotation'
    }
    'Office' {
        $title = '기획실'; $still = 'roles/Room0-4.png'; $stillCrop = 'crop=1270:626:95:44'
        $focus = '매니저 단독 근무'; $enFocus = 'Manager only'
        $clip = $primary; $sequence = '기획 회의'; $enSequence = 'Planning meeting'
        $detailCrop = 'crop=868:428:282:78'
    }
}
$badges = @('수정 전','수정 후')
$full = '전체 화면'
if (!$korean) {
    $badges = @('BEFORE','AFTER'); $title = $Room; $full = 'Full room'
    $focus = $enFocus; $sequence = $enSequence
}

function Get-ComparisonInputs([string] $second) {
    foreach ($item in @($primary,$second)) {
        foreach ($root in @($old,$new)) {
            $path = Join-Path $root $item
            if (!(Test-Path -LiteralPath $path -PathType Leaf)) { throw "Missing capture $path" }
            '-i'; $path
        }
    }
}

function Get-ComparisonPanel([int] $index, [string] $timing, [string] $crop, [string] $caption, [string] $format) {
    $column = $index % 2
    $accent = @('0xF4B376','0xA1DEC7')[$column]
    $badge = $badges[$column]
    $label = "$title   ·   $caption"
    return ("[$index`:v]$timing,$crop,scale=960:474:flags=lanczos,setsar=1,format=$format," +
            "pad=968:534:4:56:0x241B19," +
            "drawbox=x=24:y=17:w=5:h=24:color=$accent`:t=fill," +
            "drawtext=fontfile='$font':text='$badge':x=42:y=(56-text_h)/2:fontsize=23:fontcolor=$accent," +
            "drawtext=fontfile='$font':text='$label':x=w-text_w-25:y=(56-text_h)/2:fontsize=21:fontcolor=0xFBE3CC[p$index]")
}

function Invoke-ComparisonEncode([string[]] $parameters) {
    & $ffmpeg -nostdin -v error -y -filter_complex_threads 4 @parameters
    if ($LASTEXITCODE -ne 0) { throw "ffmpeg exited with code $LASTEXITCODE" }
}

$arguments = @(Get-ComparisonInputs $still)
$filters = @()
for ($i=0; $i -lt 4; $i++) {
    $timing = 'trim=start=5.3:end=5.4,setpts=PTS-STARTPTS'
    $crop = 'null'; $caption = $full
    if ($i -ge 2) {
        $crop = $stillCrop; $caption = $focus
        if ($still.EndsWith('.png')) { $timing = 'setpts=PTS-STARTPTS' }
        else { $timing = "trim=start=$stillTime,setpts=PTS-STARTPTS" }
    }
    $filters += Get-ComparisonPanel $i $timing $crop $caption 'rgb24'
}
$filters += '[p0][p1]hstack=inputs=2[top]'
$filters += '[p2][p3]hstack=inputs=2[bottom]'
$filters += '[top][bottom]vstack=inputs=2[still]'
$arguments += @('-filter_complex',($filters -join ';'),'-map','[still]','-frames:v','1','-compression_level','8',$png)
Invoke-ComparisonEncode $arguments

$arguments = @(Get-ComparisonInputs $clip)
$filters = @()
for ($i=0; $i -lt 4; $i++) {
    $crop = 'null'; $caption = $full
    if ($i -ge 2) { $crop = $detailCrop; $caption = $sequence }
    $filters += Get-ComparisonPanel $i 'trim=duration=6,setpts=PTS-STARTPTS,fps=10' $crop $caption 'yuv420p'
}
$filters += '[p0][p1]hstack=inputs=2[first]'
$filters += '[p2][p3]hstack=inputs=2[second]'
$filters += '[first][second]concat=n=2:v=1:a=0[video]'
# Use the same single soundtrack for both columns. Silence-pad AAC timing
# before concatenating to keep the second clip aligned to frame 60.
foreach ($i in @(1,3)) {
    $filters += "[$i`:a]aresample=44100,apad=whole_dur=6,atrim=duration=6,asetpts=PTS-STARTPTS,afade=t=in:d=0.02,afade=t=out:st=5.94:d=0.06[a$i]"
}
$filters += '[a1][a3]concat=n=2:v=0:a=1[audio]'
$arguments += @('-filter_complex',($filters -join ';'),'-map','[video]','-map','[audio]',
                '-c:v','libx264','-preset','fast','-crf','17','-maxrate','2550k','-bufsize','1800k',
                '-pix_fmt','yuv420p','-c:a','aac','-b:a','128k','-movflags','+faststart',$mp4)
Invoke-ComparisonEncode $arguments
foreach ($file in @($png,$mp4)) {
    $item = Get-Item -LiteralPath $file
    if ($item.Length -ge 5000000) { throw "File exceeds 5 MB: $file" }
    Write-Output "$($item.Name) $($item.Length) bytes"
}
$probe = & $ffprobe -v error -select_streams v:0 -show_entries stream=nb_frames,duration -of json $mp4 | ConvertFrom-Json
if ($LASTEXITCODE -ne 0 -or $probe.streams[0].nb_frames -ne '120' -or [double]$probe.streams[0].duration -ne 12) {
    throw 'Expected a 12 second, 120 frame comparison.'
}
