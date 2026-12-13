using System;
using System.Collections.Generic;
using System.Globalization;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Ending;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Playback;
using MusicTycoon.Features.Unlock;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Production
{
    /// <summary>
    /// The recording studio's production flow (SCR-009 ~ 012): pick a genre, fill the four slots and listen, start,
    /// wait, release, then the unlock reward and the ending when they happen. Opened by the Hub with
    /// <c>UIRouter.Open("Production")</c>. Everything comes from /api/v1/productions; the server decides the numbers.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(RectTransform))]
    public sealed class ProductionScreen : MonoBehaviour
    {
        private enum Mode { Loading, Board, Progress, Result, Failed }

        private static readonly Color Pass = new Color32(94, 205, 186, 255);
        private static readonly Color Fail = new Color32(232, 118, 104, 255);

        private ScreenKit kit;
        private ScreenKit.Frame frame;
        private StemPlayer player;
        private Button listenButton, secondButton, mainButton;
        private Text countdown, notice;
        private RectTransform progressFill;

        private Mode mode;
        private ProductionApi.Board board;
        private ProductionApi.Genre genre;
        private ProductionApi.Current current;
        private ProductionApi.ReleaseResult result;
        private ProductionApi.CurrentSlot[] releasedSlots = Array.Empty<ProductionApi.CurrentSlot>();
        private readonly Dictionary<long, ProductionApi.Artist> picks = new();
        private long openPicker = -1;
        private float endsAtRealtime, totalSeconds = 1;
        private bool busy;
        private long? balanceWithGig;
        private int version;

        private void Awake()
        {
            kit = new ScreenKit();
            frame = kit.Page(transform, "곡 제작", "녹음실로", () => UIRouter.Close(), belowHud: true);
            player = StemPlayer.Create(transform);
            listenButton = kit.Button(frame.Footer, "미리듣기", HubWidgets.Control, HubWidgets.Ink, ToggleListen);
            secondButton = kit.Button(frame.Footer, "", HubWidgets.Control, HubWidgets.Ink, Second);
            mainButton = kit.Button(frame.Footer, "", HubWidgets.Accent, HubWidgets.CanvasColor, Main);
        }

        private void OnEnable() => Reload();

        private void OnDisable()
        {
            version++;
            StopAllCoroutines();
            busy = false;
            player.Stop();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused && isActiveAndEnabled && mode != Mode.Result) Reload();
        }

        private void Update()
        {
            // A payout can return a member while the studio stays open. Reload keeps valid picks.
            if (mode == Mode.Board && !busy && balanceWithGig.HasValue &&
                HubHudState.Current is { } hud && hud.Balance != balanceWithGig.Value)
                Reload();
            if (mode != Mode.Progress || countdown == null) return;
            float left = Mathf.Max(0, endsAtRealtime - Time.realtimeSinceStartup);
            countdown.text = left > 0 ? "녹음 중   ·   남은 시간 " + Clock(Mathf.CeilToInt(left)) : "제작 완료! 발매할 수 있어요.";
            if (progressFill != null)
                progressFill.anchorMax = new Vector2(Mathf.Clamp01(1 - left / totalSeconds), 1);
            mainButton.interactable = left <= 0 && !busy;
        }

        // ---------- data ----------

        private void Reload()
        {
            version++;
            int mine = version;
            player.Stop();
            mode = Mode.Loading;
            Build();
            StartCoroutine(ProductionApi.GetBoard(data =>
            {
                if (mine != version) return;
                board = data;
                if (data.hasCurrent)
                {
                    current = data.current;
                    genre = Find(current.genreId) ?? genre;
                    StartTimer(current);
                    mode = Mode.Progress;
                }
                else
                {
                    current = null;
                    genre = Find(genre?.id ?? 0) ?? (data.genres != null && data.genres.Length > 0 ? data.genres[0] : null);
                    KeepValidPicks();
                    balanceWithGig = data.artists != null && Array.Exists(data.artists, a => a.status == "ON_GIG")
                        ? HubHudState.Current?.Balance : null;
                    mode = Mode.Board;
                }
                Build();
            }, error =>
            {
                if (mine != version) return;
                ShowFailure(error.message);
            }));
        }

        private void StartTimer(ProductionApi.Current c)
        {
            endsAtRealtime = Time.realtimeSinceStartup + c.secondsLeft;
            totalSeconds = Mathf.Max(1, (float)(ParseTime(c.endsAt) - ParseTime(c.startedAt)).TotalSeconds);
        }

        private ProductionApi.Genre Find(long id)
        {
            foreach (var g in board?.genres ?? Array.Empty<ProductionApi.Genre>())
                if (g.id == id) return g;
            return null;
        }

        /// <summary>After a reload drop picks whose artist is gone or busy, or whose session left the genre.</summary>
        private void KeepValidPicks()
        {
            var keep = new Dictionary<long, ProductionApi.Artist>();
            if (genre != null)
                foreach (var pair in picks)
                {
                    var fresh = Artist(pair.Value.id);
                    if (fresh != null && fresh.status == "IDLE" && HasSession(pair.Key)) keep[pair.Key] = fresh;
                }
            picks.Clear();
            foreach (var pair in keep) picks[pair.Key] = pair.Value;
        }

        private ProductionApi.Artist Artist(long id)
        {
            foreach (var a in board?.artists ?? Array.Empty<ProductionApi.Artist>())
                if (a.id == id) return a;
            return null;
        }

        private bool HasSession(long sessionId)
        {
            foreach (var s in genre.sessions) if (s.id == sessionId) return true;
            return false;
        }

        // ---------- actions ----------

        private void Main()
        {
            if (busy) return;
            switch (mode)
            {
                case Mode.Board: StartProduction(); break;
                case Mode.Progress: Release(); break;
                case Mode.Result: AfterResult(); break;
                case Mode.Failed: Reload(); break;
            }
        }

        private void Second()
        {
            if (busy) return;
            if (mode == Mode.Progress)
                while (UIRouter.Close()) { } // back to the Hub; production keeps going on the server
            else if (mode == Mode.Result && result != null && !result.unlockPassed)
                UIRouter.Open("Training");
            else if (mode == Mode.Board)
                Recommend();
        }

        /// <summary>UX-05: put the highest-ranked free artist in each slot, best matches first.</summary>
        private void Recommend()
        {
            if (genre == null) return;
            var pairs = new List<(int rank, long session, ProductionApi.Artist artist)>();
            foreach (var session in genre.sessions)
                foreach (var artist in board.artists ?? Array.Empty<ProductionApi.Artist>())
                    if (artist.status == "IDLE") pairs.Add((artist.RankIn(session.id), session.id, artist));
            pairs.Sort((a, b) => b.rank.CompareTo(a.rank));
            picks.Clear();
            var used = new HashSet<long>();
            foreach (var (rank, session, artist) in pairs)
            {
                if (picks.ContainsKey(session) || used.Contains(artist.id)) continue;
                picks[session] = artist;
                used.Add(artist.id);
            }
            openPicker = -1;
            if (player.IsPlaying) ApplyParts();
            Build();
        }

        private void StartProduction()
        {
            if (genre == null || picks.Count == 0)
            {
                Notice("슬롯에 아티스트를 한 명 이상 넣어 주세요.");
                return;
            }
            var slots = new List<ProductionApi.SlotRequest>();
            foreach (var pair in picks) slots.Add(new ProductionApi.SlotRequest { sessionId = pair.Key, artistId = pair.Value.id });
            busy = true;
            int mine = version;
            StartCoroutine(ProductionApi.Start(genre.id, slots.ToArray(), started =>
            {
                if (mine != version) return;
                busy = false;
                picks.Clear();
                current = started.current;
                StartTimer(current);
                mode = Mode.Progress;
                player.Stop();
                RefreshHud();
                ProductionEvents.RaiseStarted(current);
                Build();
            }, error =>
            {
                if (mine != version) return;
                busy = false;
                if (error.code == "PRODUCTION_ACTIVE" || error.code == "ARTIST_BUSY") Reload();
                Notice(error.message);
            }));
        }

        private void Release()
        {
            if (current == null) return;
            busy = true;
            int mine = version;
            var slots = current.slots ?? Array.Empty<ProductionApi.CurrentSlot>();
            StartCoroutine(ProductionApi.Release(current.id, released =>
            {
                if (mine != version) return;
                busy = false;
                result = released;
                releasedSlots = slots;
                mode = Mode.Result;
                player.Stop();
                RefreshHud();
                ProductionEvents.RaiseReleased(released);
                Build();
            }, error =>
            {
                if (mine != version) return;
                busy = false;
                if (error.code == "ALREADY_RELEASED" || error.code == "PRODUCTION_NOT_DONE") Reload();
                Notice(error.message);
            }));
        }

        private Button cancelButton;
        private bool cancelArmed;

        /// <summary>Two taps: the first asks, the second cancels (the money cannot come back fully).</summary>
        private void CancelProduction()
        {
            if (busy || current == null) return;
            if (!cancelArmed)
            {
                cancelArmed = true;
                ScreenKit.SetCaption(cancelButton, $"한 번 더 누르면 취소돼요 (+{Money(current.cost / 2)} 환불)");
                return;
            }
            busy = true;
            int mine = version;
            StartCoroutine(ProductionApi.Cancel(current.id, cancelled =>
            {
                if (mine != version) return;
                busy = false;
                RefreshHud();
                Reload();
            }, error =>
            {
                if (mine != version) return;
                busy = false;
                if (error.code == "CANNOT_CANCEL") Reload();
                Notice(error.message);
            }));
        }

        private void AfterResult()
        {
            var finished = result;
            result = null;
            if (finished != null && finished.HasUnlock)
            {
                var song = finished.unlockedSong;
                RewardOverlay.Show(song.id, song.title, song.flagship, song.fullMixKey, song.rewardVideoKey, finished.trueEnding,
                    () => { if (finished.trueEnding) EndingOverlay.Show(null); });
            }
            else if (finished != null && finished.trueEnding)
            {
                EndingOverlay.Show(null);
            }
            Reload();
        }

        private void ToggleListen()
        {
            if (player.IsPlaying)
            {
                player.Stop();
                ScreenKit.SetCaption(listenButton, mode == Mode.Progress ? "지금 소리 듣기" : "미리듣기");
                return;
            }
            if (mode == Mode.Board && genre != null)
            {
                player.Load(Stems(genre.stems), StemPlayer.Bpm(genre.code));
                ApplyParts();
            }
            else if (mode == Mode.Progress && current != null)
            {
                player.Load(Stems(current.stems), StemPlayer.Bpm(genre?.code));
                foreach (var stem in current.stems ?? Array.Empty<ProductionApi.Stem>()) player.SetPart(stem.sessionId, stem.soundLevel);
            }
            else return;
            player.Play();
            if (!player.IsPlaying)
            {
                Notice("세션 음원이 아직 준비 중이에요. (스템 " + player.Missing + "개)");
                return;
            }
            ScreenKit.SetCaption(listenButton, "정지");
        }

        private void ApplyParts()
        {
            player.ClearParts();
            foreach (var pair in picks) player.SetPart(pair.Key, StemPlayer.SoundLevel(pair.Value.RankIn(pair.Key)));
        }

        private static IEnumerable<(long, int, string)> Stems(ProductionApi.Stem[] stems)
        {
            foreach (var s in stems ?? Array.Empty<ProductionApi.Stem>()) yield return (s.sessionId, s.soundLevel, s.audioKey);
        }

        private static void RefreshHud()
        {
            var hud = UnityEngine.Object.FindAnyObjectByType<HubHudSync>();
            if (hud != null) hud.RefreshSoon();
        }

        // ---------- views ----------

        private void Build()
        {
            ScreenKit.Clear(frame.Content);
            countdown = null;
            notice = null;
            progressFill = null;
            frame.Title.text = genre != null && mode == Mode.Board ? "녹음실 · " + genre.name : "곡 제작";
            frame.Scroll.verticalNormalizedPosition = 1;
            listenButton.gameObject.SetActive(mode == Mode.Board || mode == Mode.Progress);
            ScreenKit.SetCaption(listenButton, mode == Mode.Progress ? "지금 소리 듣기" : "미리듣기");
            secondButton.gameObject.SetActive(false);
            mainButton.interactable = true;
            switch (mode)
            {
                case Mode.Loading:
                    kit.Paragraph(frame.Content, "녹음실 정보를 불러오고 있어요.", 22, HubWidgets.Muted);
                    mainButton.gameObject.SetActive(false);
                    break;
                case Mode.Board: BuildBoard(); break;
                case Mode.Progress: BuildProgress(); break;
                case Mode.Result: BuildResult(); break;
            }
            notice = kit.Paragraph(frame.Content, "", 20, HubWidgets.Accent);
        }

        private void BuildBoard()
        {
            mainButton.gameObject.SetActive(true);
            if (genre == null)
            {
                kit.Paragraph(frame.Content, "지금 제작할 수 있는 장르가 없어요.", 22, HubWidgets.Muted);
                mainButton.gameObject.SetActive(false);
                return;
            }

            var genres = kit.Row(frame.Content, 50);
            foreach (var g in board.genres)
            {
                var choice = g;
                kit.Button(genres, g.name, g.id == genre.id ? HubWidgets.Selected : HubWidgets.Control,
                    g.id == genre.id ? HubWidgets.Accent : HubWidgets.Ink, () =>
                    {
                        if (choice.id == genre.id) return;
                        player.Stop();
                        genre = choice;
                        picks.Clear();
                        openPicker = -1;
                        Build();
                    });
            }

            // The song stays a surprise until it is unlocked (SCR-010 "해금 대상 ???").
            var target = genre.target;
            string song = target.allUnlocked
                ? "모든 곡을 해금했어요. 대표곡을 다시 만들어요."
                : $"해금 대상 ???   ·   {target.unlockOrder}번째 곡{(target.flagship ? " · 대표곡" : "")}\n" +
                  $"기준  4파트 · 평점 {target.requiredScore} · 매출 {Money(target.requiredRevenue)}";
            kit.Paragraph(frame.Content, song, 21, HubWidgets.Ink);

            foreach (var session in genre.sessions) BuildSlot(session);
            BuildForecast();

            secondButton.gameObject.SetActive(true);
            ScreenKit.SetCaption(secondButton, "추천 배치");
            ScreenKit.SetCaption(mainButton, "제작");
            mainButton.interactable = picks.Count > 0;
        }

        /// <summary>The line under the slots: parts, expected score and revenue against the target, cost, time, warnings.</summary>
        private void BuildForecast()
        {
            int parts = picks.Count;
            if (parts == 0)
            {
                kit.Paragraph(frame.Content, "빈 슬롯이 있어도 제작할 수 있어요. 채운 파트만 소리가 나요.", 20, HubWidgets.Muted);
                return;
            }
            var ranks = new List<int>();
            foreach (var pair in picks) ranks.Add(pair.Value.RankIn(pair.Key));
            var target = genre.target;
            int score = board.scoring != null ? board.scoring.Score(ranks) : 0;
            long revenue = board.scoring != null ? board.scoring.Revenue(score, genre.streakPenaltyPercent) : 0;
            var plan = board.plans[parts - 1];
            string cost = plan.cost == 0 ? "무료" : Money(plan.cost);
            kit.Paragraph(frame.Content,
                $"{parts}/4파트   ·   예상 평점 {score} / {target.requiredScore}   ·   예상 매출 {Money(revenue)} / {Money(target.requiredRevenue)}\n" +
                $"제작비 {cost}   ·   제작 시간 {Clock((int)plan.seconds)}{(board.tutorial ? "   (첫 제작은 무료)" : "")}",
                21, HubWidgets.Accent);
            if (parts < 4) kit.Paragraph(frame.Content, "빈 세션이 있으면 해금되지 않아요.", 20, Fail);
            if (genre.streakPenaltyPercent > 0)
                kit.Paragraph(frame.Content, $"같은 장르를 연달아 내서 매출이 {genre.streakPenaltyPercent}% 줄어요.", 20, HubWidgets.Muted);
        }

        private void BuildSlot(ProductionApi.Session session)
        {
            picks.TryGetValue(session.id, out var picked);
            var row = kit.Row(frame.Content, 54);
            var name = kit.Label(row, $"{session.slotOrder}. {session.name}", 22, HubWidgets.Ink);
            name.gameObject.AddComponent<LayoutElement>().preferredWidth = 130;
            string caption = picked == null ? "+ 아티스트 투입"
                : $"{picked.name} · {RankName(picked.RankIn(session.id))}   트랙 ON";
            kit.Button(row, caption, picked == null ? HubWidgets.Control : HubWidgets.Selected, HubWidgets.Ink, () =>
            {
                openPicker = openPicker == session.id ? -1 : session.id;
                Build();
            });
            if (picked != null)
                kit.Button(row, "빼기", HubWidgets.Control, HubWidgets.Muted, () =>
                {
                    picks.Remove(session.id);
                    player.SetPart(session.id, 0);
                    Build();
                }, 90);

            if (openPicker != session.id) return;
            // UX-05: sorted by this session's rank; busy artists stay listed with what they are doing.
            var artists = new List<ProductionApi.Artist>(board.artists ?? Array.Empty<ProductionApi.Artist>());
            artists.Sort((a, b) =>
            {
                int free = (a.status == "IDLE" ? 0 : 1).CompareTo(b.status == "IDLE" ? 0 : 1);
                return free != 0 ? free : b.RankIn(session.id).CompareTo(a.RankIn(session.id));
            });
            if (artists.Count == 0)
                kit.Paragraph(frame.Content, "   아직 아티스트가 없어요. 기획실에서 영입해 주세요.", 19, HubWidgets.Muted);
            foreach (var artist in artists)
            {
                var choice = artist;
                int rank = artist.RankIn(session.id);
                string busyText = artist.status != "IDLE" ? StatusName(artist.status)
                    : IsPickedElsewhere(artist.id, session.id) ? "다른 세션" : null;
                string text = $"   {artist.name}  ·  {session.name} {RankName(rank)}  ·  잠재력 {artist.potentialGrade}" +
                              (busyText == null ? "" : "  ·  " + busyText);
                var button = kit.Button(frame.Content, text, HubWidgets.Panel, busyText == null ? HubWidgets.Ink : HubWidgets.Muted,
                    () =>
                    {
                        picks[session.id] = choice;
                        openPicker = -1;
                        player.SetPart(session.id, StemPlayer.SoundLevel(rank));
                        Build();
                    }, 0, 48);
                button.interactable = busyText == null;
            }
        }

        private bool IsPickedElsewhere(long artistId, long sessionId)
        {
            foreach (var pair in picks)
                if (pair.Key != sessionId && pair.Value.id == artistId) return true;
            return false;
        }

        private void BuildProgress()
        {
            frame.Title.text = "녹음실 · 제작 중";
            kit.Paragraph(frame.Content, $"{current.genreName}   ·   해금 대상 ???", 24, HubWidgets.Ink);
            var slots = kit.Row(frame.Content, 64);
            foreach (var slot in current.slots ?? Array.Empty<ProductionApi.CurrentSlot>())
            {
                var cell = kit.Label(slots, $"{slot.sessionName}\n{slot.artistName} · {RankName(slot.rank)}", 19,
                    HubWidgets.Ink, TextAnchor.MiddleCenter);
                cell.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            }
            var track = HubWidgets.Surface(frame.Content, "Progress track", HubWidgets.Control);
            track.gameObject.AddComponent<LayoutElement>().preferredHeight = 14;
            progressFill = HubWidgets.Surface(track, "Progress fill", Pass);
            progressFill.anchorMin = Vector2.zero;
            progressFill.anchorMax = new Vector2(0, 1);
            progressFill.offsetMin = progressFill.offsetMax = Vector2.zero;
            countdown = kit.Paragraph(frame.Content, "", 23, HubWidgets.Accent);
            kit.Paragraph(frame.Content, "다른 곳을 둘러봐도 제작은 계속돼요. 끝나면 알림으로 알려 드려요.", 19, HubWidgets.Muted);
            cancelArmed = false;
            cancelButton = kit.Button(kit.Row(frame.Content, 46), "제작 취소 (제작비 절반 환불)", HubWidgets.Panel, HubWidgets.Muted,
                CancelProduction, 320);
            secondButton.gameObject.SetActive(true);
            ScreenKit.SetCaption(secondButton, "허브");
            mainButton.gameObject.SetActive(true);
            ScreenKit.SetCaption(mainButton, "발매");
            Update();
        }

        private void BuildResult()
        {
            frame.Title.text = "발매 결과";
            var r = result;
            kit.Paragraph(frame.Content, $"발매 결과 · {r.genreName}\n「{r.songTitle}」", 27, HubWidgets.Accent);
            var credits = new List<string>();
            foreach (var slot in releasedSlots) credits.Add($"{slot.sessionName} {slot.artistName}");
            if (credits.Count > 0) kit.Paragraph(frame.Content, string.Join(" · ", credits), 19, HubWidgets.Muted);

            Compare("세션 충족", $"{r.filledSessions} / 4", "기준 4 / 4", r.filledSessions >= 4);
            Compare("전문가 평점", r.score.ToString(), $"기준 {r.requiredScore}", r.score >= r.requiredScore);
            string streak = r.streakPenaltyPercent > 0 ? $" (연속 −{r.streakPenaltyPercent}%)" : "";
            Compare("매출", Money(r.revenue) + streak, $"기준 {Money(r.requiredRevenue)}", r.revenue >= r.requiredRevenue);
            kit.Paragraph(frame.Content, $"수익 +{Money(r.revenue)}   ·   기획사 경험치 +{r.agencyExp}   ·   잔액 {Money(r.balance)}",
                21, HubWidgets.Ink);

            mainButton.gameObject.SetActive(true);
            if (r.HasUnlock)
            {
                kit.Paragraph(frame.Content, "해금 조건 달성!", 28, HubWidgets.Accent);
                ScreenKit.SetCaption(mainButton, "보상 보기");
            }
            else if (r.alreadyUnlocked)
            {
                kit.Paragraph(frame.Content, "해금 완료 · 이미 해금한 곡이에요.", 22, Pass);
                ScreenKit.SetCaption(mainButton, "확인");
            }
            else
            {
                kit.Paragraph(frame.Content, "해금 미달. 연습실에서 랭크를 올리거나 멤버를 채워 보세요.", 21, Fail);
                secondButton.gameObject.SetActive(true);
                ScreenKit.SetCaption(secondButton, "연습실로");
                ScreenKit.SetCaption(mainButton, "확인");
            }
        }

        private void Compare(string label, string value, string goal, bool passed)
        {
            var row = kit.Row(frame.Content, 46);
            kit.Label(row, label, 20, HubWidgets.Muted).gameObject.AddComponent<LayoutElement>().preferredWidth = 140;
            kit.Label(row, value, 23, HubWidgets.Ink).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            kit.Label(row, goal, 19, HubWidgets.Muted, TextAnchor.MiddleRight).gameObject.AddComponent<LayoutElement>().preferredWidth = 180;
            kit.Label(row, passed ? "통과" : "미달", 20, passed ? Pass : Fail, TextAnchor.MiddleCenter)
                .gameObject.AddComponent<LayoutElement>().preferredWidth = 70;
        }

        private void ShowFailure(string message)
        {
            mode = Mode.Failed;
            ScreenKit.Clear(frame.Content);
            kit.Paragraph(frame.Content, string.IsNullOrEmpty(message) ? "녹음실 정보를 불러오지 못했어요." : message, 22, HubWidgets.Ink);
            notice = kit.Paragraph(frame.Content, "", 20, HubWidgets.Accent);
            listenButton.gameObject.SetActive(false);
            secondButton.gameObject.SetActive(false);
            mainButton.gameObject.SetActive(true);
            mainButton.interactable = true;
            ScreenKit.SetCaption(mainButton, "다시 시도");
        }

        private void Notice(string message)
        {
            if (notice != null) notice.text = message;
        }

        private static string RankName(int rank) => ProductionApi.RankNames[Mathf.Clamp(rank, 0, 3)];

        private static string StatusName(string status) => status switch
        {
            "PRODUCING" => "제작 중",
            "TRAINING" => "훈련 중",
            "ON_GIG" => "일감 중",
            _ => "쉴 수 없음"
        };

        private static DateTimeOffset ParseTime(string iso) =>
            DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) ? t : DateTimeOffset.UtcNow;

        private static string Money(long value) => value.ToString("N0", CultureInfo.InvariantCulture);

        private static string Clock(int seconds) =>
            seconds >= 60 ? $"{seconds / 60}분 {seconds % 60:00}초" : $"{seconds}초";
    }
}
