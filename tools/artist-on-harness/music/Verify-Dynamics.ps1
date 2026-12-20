# Run with PowerShell 7. Compile the generated class in memory as C# 9.
[CmdletBinding()]
param(
    [string] $Source = (Join-Path $PSScriptRoot 'SongDynamics.cs'),
    [string] $Data = $PSScriptRoot
)

$ErrorActionPreference = 'Stop'
$probe = @'
public static class DynamicsProbe
{
    static float At(int track, float time) => MusicTycoon.ArtistOn.SongDynamics.Sample(track, time);
    static void Require(bool ok, string test)
    {
        if (!ok) throw new System.Exception(test);
    }
    public static void Invalid()
    {
        foreach (int track in new int[] { -1, 7, int.MaxValue, int.MinValue })
            Require(At(track, 0) == 0.5f, "invalid index");
        foreach (float time in new float[] { -1f, float.NaN, float.NegativeInfinity, float.PositiveInfinity, float.MaxValue })
            Require(At(0, time) == 0.5f, "invalid time");
    }
    public static string Scan(int track, float duration)
    {
        float prev = At(track, 0f), low = prev, high = prev, step = 0;
        float first = prev, last = At(track, duration);
        Require(System.Math.Abs(last - first) < 0.02f, "loop seam");
        Require(At(track, duration + 0.001f) == 0.5f, "past end");
        int frames = (int)System.Math.Ceiling(duration * 120);
        for (int i = 1; i <= frames; i++)
        {
            float t = System.Math.Min(duration, i / 120f);
            float v = At(track, t);
            Require(v >= 0 && v <= 1, "range");
            step = System.Math.Max(step, System.Math.Abs(v - prev));
            low = System.Math.Min(low, v);
            high = System.Math.Max(high, v);
            prev = v;
        }
        Require(high - low > 0.6f && step < 0.01f, "dynamics");
        return System.FormattableString.Invariant($"track={track} samples={frames + 1} min={low:F4} max={high:F4} max_step_120hz={step:F5} seam={System.Math.Abs(last - first):F5}");
    }
    public static void Compare(int track, float time, float expected)
    {
        Require(System.Math.Abs(At(track, time) - expected) < 0.00002f, "python vs c#");
    }
    public static void Clip(int track, int start, float expected)
    {
        float total = 0;
        for (int i = 0; i < 60; i++) total += At(track, start + i / 10f);
        Require(System.Math.Abs(total / 60 - expected) < 0.0001f, "clip mean");
    }
    public static long Allocations()
    {
        float total = 0;
        long start = System.GC.GetAllocatedBytesForCurrentThread();
        for (int i = 0; i < 100000; i++) total += At(i % 7, (i % 11100) / 100f);
        long count = System.GC.GetAllocatedBytesForCurrentThread() - start;
        Require(total > 0 && count == 0, "heap allocations");
        return count;
    }
}
'@
$code = (Get-Content -LiteralPath $Source -Raw -Encoding UTF8) + [Environment]::NewLine + $probe
Add-Type -TypeDefinition $code -CompilerOptions '/langversion:9.0', '/optimize+', '/checked+'
$mixes = Import-Csv -LiteralPath (Join-Path $Data 'mixes.csv')
$keys = Import-Csv -LiteralPath (Join-Path $Data 'envelope.csv')
$clips = Import-Csv -LiteralPath (Join-Path $Data 'clips.csv')
if ($mixes.Count -ne 7 -or $clips.Count -ne 35 -or $keys.Count -lt 1000) { throw 'missing data' }
[DynamicsProbe]::Invalid()
foreach ($mix in $mixes) { [DynamicsProbe]::Scan($mix.track, $mix.seconds) }
foreach ($point in $keys) { [DynamicsProbe]::Compare($point.track, $point.at_s, $point.sample) }
foreach ($clip in $clips) { [DynamicsProbe]::Clip($clip.track, $clip.start_s, $clip.mean) }
$alloc = [DynamicsProbe]::Allocations()
"SONG_DYNAMICS PASS tracks=7 reference_samples=$($keys.Count) clips=$($clips.Count) allocated_bytes_per_100k_calls=$alloc"
