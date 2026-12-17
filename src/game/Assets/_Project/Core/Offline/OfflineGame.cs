#if MUSIC_OFFLINE || UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEngine;

namespace MusicTycoon.Core.Net
{
    // Single-player rules. All operations run on Unity's main thread without yielding between
    // checking a quote, updating the balance and committing the corresponding game action.
    internal static partial class OfflineGame
    {
        [Serializable] internal sealed partial class Save
        {
            public int format = 1;
            public long sequence, lastId, lastLogin, lastVisit;
            public string agency, tutorial = "NEW";
            public long balance;
            public int exp, office = 1, practice = 1, studio = 1, sfx = 80, bgm = 80;
            public bool released;
            public List<Member> artists = new();
        }

        [Serializable] internal sealed class Member
        {
            public long id, until;
            public string name, potentialGrade, status = "IDLE";
            public int[] exp = new int[6], limits = new int[6];
        }

        internal sealed class GameError : Exception
        {
            internal readonly string Code;
            internal GameError(string code, string message) : base(message) => Code = code;
        }

        private static GameError Error(string code, string message) => new(code, message);

        internal static Save S { get; private set; }
        internal static long Now { get; private set; }
        private static long NextId() => ++S.lastId;
        private static int Left(long until) => (int)Math.Clamp(until - Now, 0L, int.MaxValue);
        private static string Iso(long at) => DateTimeOffset.FromUnixTimeSeconds(at).UtcDateTime.ToString("O");
        private static readonly int[] AgencySteps = { 0, 100, 300, 600, 1000 };
        private static readonly int[] RankExp = { 0, 120, 480, 1200 };
        private static readonly string[] SessionCodes = { "VOCAL", "PIANO", "STRINGS", "DRUM", "SYNTH_PAD", "BASS" };
        private static readonly string[] SessionNames = { "보컬", "피아노", "스트링", "드럼", "신스패드", "베이스" };
        private static int Level => Array.FindLastIndex(AgencySteps, bound => S.exp >= bound) + 1;
        private static int Capacity => S.office == 1 ? 3 : S.office == 2 ? 4 : 6;
        private static int Rank(int exp) => Array.FindLastIndex(RankExp, bound => exp >= bound);
        private static void Gain(Member member, long sessionId, int gain)
        {
            int i = (int)sessionId - 1, limit = member.limits[i];
            int cap = limit == 3 ? int.MaxValue : RankExp[limit + 1] - 1;
            member.exp[i] = Math.Max(member.exp[i], (int)Math.Min((long)member.exp[i] + gain, cap));
        }

        // Keep the previous generation intact until a complete new file has been flushed and renamed.
        private static string folder, committed;
        private static string Folder
        {
            get
            {
                if (folder != null) return folder;
#if UNITY_EDITOR
                // A smoke run cannot load a previous test, let alone the player's save.
                return folder = Path.Combine(Application.temporaryCachePath, "OfflineTests", Guid.NewGuid().ToString("N"));
#elif UNITY_ANDROID
                using var player = new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity = player.GetStatic<AndroidJavaObject>("currentActivity");
                using var directory = activity.Call<AndroidJavaObject>("getNoBackupFilesDir");
                return folder = directory.Call<string>("getAbsolutePath");
#else
                return folder = Application.persistentDataPath;
#endif
            }
        }

        private static string Slot(long sequence) => Path.Combine(Folder, "agency-" + (sequence % 2) + ".json");

        internal static void Reload()
        {
            S = null;
            committed = null;
        }

        private static void ReadSave()
        {
            if (S != null) return;
            bool found = false;
            for (int i = 0; i < 2; i++)
            {
                var path = Slot(i);
                if (!File.Exists(path)) continue;
                found = true;
                string json = File.ReadAllText(path);
                Save candidate;
                try { candidate = JsonUtility.FromJson<Save>(json); }
                catch (ArgumentException) { continue; }
                if (candidate == null || candidate.sequence <= 0) continue;
                if (candidate.format != 1) throw Error("SAVE_VERSION", "더 새로운 버전에서 저장한 기록이에요.");
                if (S == null || candidate.sequence > S.sequence)
                {
                    S = candidate;
                    committed = json;
                }
            }
            if (S == null && found) throw Error("SAVE_INVALID", "저장한 기록을 불러올 수 없어요. 기존 파일은 보존했어요.");
            S ??= new Save();
        }

        private static void Commit()
        {
            if (committed == JsonUtility.ToJson(S)) return;
            S.sequence++;
            string json = JsonUtility.ToJson(S);
            Directory.CreateDirectory(Folder);
            string target = Slot(S.sequence), temp = target + ".tmp";
            using (var file = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                byte[] bytes = Encoding.UTF8.GetBytes(json);
                file.Write(bytes, 0, bytes.Length);
                file.Flush(true);
            }
            if (File.Exists(target)) File.Delete(target);
            File.Move(temp, target);
            committed = json;
        }

        // Use the same DTO boundary as the network client. Views never own save objects or mutate old quotes.
        internal static T Call<T>(string method, string path, object body) where T : class, new()
        {
            if (!GameSession.Offline) throw new InvalidOperationException("Offline mode is disabled.");
            try
            {
                Now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
                ReadSave();
                string[] parts = path.TrimStart('/').Split(new[] { '?' }, 2);
                string route = parts[0].StartsWith("api/v1/", StringComparison.Ordinal) ? parts[0][7..] : parts[0];
                if (!string.IsNullOrEmpty(S.agency))
                {
                    // A failed UI action must not roll back work that already finished.
                    bool changed = HasProduction && !S.productionDone && ProductionReady ||
                                   S.work.Any(job => job.until <= Now);
                    if (changed)
                    {
                        SettleProduction();
                        SettleWork();
                        Commit();
                    }
                }
                var response = Dispatch(method, route, parts.Length > 1 ? parts[1] : "",
                    body == null ? "{}" : JsonUtility.ToJson(body));
                var data = new T();
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(response), data);
                Commit();
                return data;
            }
            catch
            {
                // Re-read only the last successful transaction on the next request.
                Reload();
                throw;
            }
        }
    }
}
#endif
