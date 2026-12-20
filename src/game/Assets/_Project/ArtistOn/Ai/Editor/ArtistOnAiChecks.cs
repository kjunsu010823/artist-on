using System;
using System.IO;
using System.Linq;
using System.Text;
using MusicTycoon.ArtistOn.Ai;
using UnityEditor;
using UnityEditor.Build.Player;
using UnityEngine;

namespace MusicTycoon.ArtistOn.Editor
{
    /// <summary>
    /// ARTIST ON AI checks (docs/07-tech/ai-manager.md 15.6), without touching ProjectSettings:
    /// 1. snapshots of an early and a full agency stay under 8 KB and are written out for the Python schema check
    /// 2. player scripts compile with ARTIST_ON_LOCAL + ARTIST_ON_AI
    /// 3. the default ARTIST ON player (ARTIST_ON_LOCAL only) contains none of the AI code
    /// Unity -batchmode -quit -executeMethod MusicTycoon.ArtistOn.Editor.ArtistOnAiChecks.Run
    /// The snapshot file goes to ARTIST_ON_AI_SNAPSHOT_OUT, or Temp/artiston-ai-snapshots.json.
    /// </summary>
    public static class ArtistOnAiChecks
    {
        const long Epoch = 1800000000L;
        const int MaxBytes = 8 * 1024;
        static readonly string[] AiTypes = { "ArtistOnAiPanel", "ArtistOnAiClient", "AiSnapshot", "AiJson" };

        static void Require(bool condition, string test)
        {
            if (!condition) throw new InvalidOperationException("AI_CHECK failed: " + test);
        }

        public static void Run()
        {
            string snapshots = Snapshots();
            Compile(new[] { "ARTIST_ON_LOCAL", "ARTIST_ON_AI" }, true);
            Compile(new[] { "ARTIST_ON_LOCAL" }, false);
            Debug.Log("AI_CHECK PASS | snapshots " + snapshots + " | AI build compiles | offline build (-artistOffline) has no AI code");
        }

        static string Snapshots()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ArtistOnAiChecks-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var a = new AgencyStore(dir).Load();
                a.seed = 20261219;
                Require(a.StartAgency(0), "starter");
                for (int i = 1; i < 5; i++) Require(a.ImproveRoom(i) == "", "open room " + i);
                a.FinishTour(Epoch);
                a.Advance(Epoch);
                Require(a.Hire(0) == "", "manager");
                a.Advance(Epoch + 3000);
                string early = AiSnapshot.Build(a, a.clock);

                a.money = 500000000000L;
                var starter = a.Find(0);
                starter.xp[starter.Main] = 1000; // promotion needs a grade-B member
                Require(a.Promote() == "", "agency B");
                for (int tries = 0; a.artists.Count < 4; tries++)
                {
                    Require(tries < 200, "four members within 200 searches");
                    Require(a.Search(false, false) == "", "scouting");
                    var r = a.offers.FirstOrDefault(o => a.Find(o.id) == null);
                    if (r != null) a.Sign(r);
                }
                foreach (var x in a.artists) for (int s = 0; s < 6; s++) x.xp[s] = x.Cap(s) * .7;
                a.Advance(a.clock + 600);
                string full = AiSnapshot.Build(a, a.clock);

                foreach (var (name, json) in new[] { ("early", early), ("full", full) })
                {
                    int bytes = Encoding.UTF8.GetByteCount(json);
                    Require(json.StartsWith("{\"v\":1,") && json.EndsWith("}"), name + " shape");
                    Require(bytes <= MaxBytes, name + " snapshot " + bytes + " bytes > " + MaxBytes);
                }
                // MR !66 fields: operating income, runway, continuous rest, bonds and the studio quote.
                foreach (string key in new[] { "\"netPerMinute\":", "\"cashRunsOutSeconds\":", "\"restSeconds\":",
                                               "\"workPayPerMinute\":", "\"bonds\":[", "\"fans\":", "\"profit\":" })
                    Require(full.Contains(key), "full snapshot has " + key);
                Require(full.Contains("\"bonds\":[{"), "full snapshot lists member pairs");
                string output = Environment.GetEnvironmentVariable("ARTIST_ON_AI_SNAPSHOT_OUT");
                if (string.IsNullOrEmpty(output)) output = Path.GetFullPath("Temp/artiston-ai-snapshots.json");
                File.WriteAllText(output, "{\"early\":" + early + ",\"full\":" + full + "}", new UTF8Encoding(false));
                return $"early {Encoding.UTF8.GetByteCount(early)} B, full {Encoding.UTF8.GetByteCount(full)} B -> {output}";
            }
            finally
            {
                foreach (string file in new[] { "studio-0.json", "studio-1.json", "studio-0.json.tmp", "studio-1.json.tmp" })
                    File.Delete(Path.Combine(dir, file));
                if (!Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir);
            }
        }

        static void Compile(string[] defines, bool expectAi)
        {
            string output = Path.GetFullPath(Path.Combine("Temp", "ArtistOnAiCompile-" + string.Join("-", defines)));
            if (Directory.Exists(output)) Directory.Delete(output, true);
            Directory.CreateDirectory(output);
            var settings = new ScriptCompilationSettings
            {
                target = BuildTarget.Android,
                group = BuildTargetGroup.Android,
                extraScriptingDefines = defines,
            };
            var result = PlayerBuildInterface.CompilePlayerScripts(settings, output);
            Require(result.assemblies != null && result.assemblies.Contains("Assembly-CSharp.dll"),
                "player scripts compile with " + string.Join(",", defines));
            byte[] dll = File.ReadAllBytes(Path.Combine(output, "Assembly-CSharp.dll"));
            foreach (string type in AiTypes)
            {
                bool present = Contains(dll, Encoding.UTF8.GetBytes(type));
                Require(present == expectAi, (expectAi ? "AI build is missing " : "default build contains ") + type);
            }
        }

        static bool Contains(byte[] haystack, byte[] needle)
        {
            for (int i = 0; i <= haystack.Length - needle.Length; i++)
            {
                int j = 0;
                while (j < needle.Length && haystack[i + j] == needle[j]) j++;
                if (j == needle.Length) return true;
            }
            return false;
        }
    }
}
