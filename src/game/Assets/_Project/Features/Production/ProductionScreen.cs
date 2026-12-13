using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using MusicTycoon.Core.Net;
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
    /// The recording studio's production flow (SCR-009 ~ 012): pick a genre, put artists in the four slots and
    /// listen, start, wait, release, then the unlock reward and the ending when they happen. Opened by the Hub with
    /// <c>UIRouter.Open("Production")</c>. Everything comes from /api/v1/productions; the server decides the numbers.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(RectTransform))]
    public sealed class ProductionScreen : MonoBehaviour
    {
        private enum Mode { Loading, Board, Progress, Result, Failed }

        private ScreenKit kit;
        private ScreenKit.Frame frame;
        private StemPlayer player;
        private Button listenButton, secondButton, mainButton;
        private Text countdown, notice;

        private Mode mode;
        private ProductionApi.Board board;
        private ProductionApi.Genre genre;
        private ProductionApi.Current current;
        private ProductionApi.ReleaseResult result;
        private readonly Dictionary<long, ProductionApi.Artist> picks = new();
        private long openPicker = -1;
        private float endsAtRealtime;
        private bool busy;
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
            if (mode != Mode.Progress || countdown == null) return;
            float left = Mathf.Max(0, endsAtRealtime - Time.realtimeSinceStartup);
            countdown.text = left > 0 ? "남은 시간  " + Clock(Mathf.CeilToInt(left)) : "제작 완료! 발매할 수 있어요.";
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
                    endsAtRealtime = Time.realtimeSinceStartup + current.secondsLeft;
                    mode = Mode.Progress;
                }
                else
                {
                    current = null;
                    genre = Find(genre?.id ?? 0) ?? (data.genres != null && data.genres.Length > 0 ? data.genres[0] : null);
                    KeepValidPicks();
                    mode = Mode.Board;
                }
                Build();
            }, error =>
            {
                if (mine != version) return;
                ShowFailure(error.message);
            }));
        }

        private ProductionApi.Genre Find(long id)
        {
            foreach (var g in board?.genres ?? new ProductionApi.Genre[0])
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
            foreach (var a in board?.artists ?? new ProductionApi.Artist[0])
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
            if (mode == Mode.Progress) Reload();
            else if (mode == Mode.Result && result != null && !result.unlockPassed) UIRouter.Open("Training");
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
                endsAtRealtime = Time.realtimeSinceStartup + current.secondsLeft;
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
            StartCoroutine(ProductionApi.Release(current.id, released =>
            {
                if (mine != version) return;
                busy = false;
                result = released;
                mode = Mode.Result;
                player.Stop();
                RefreshHud();
                ProductionEvents.RaiseReleased(released);
                Build();
            }, error =>
            {
                if (mine != version) return;
                busy = false;
                if (error.code == "ALREADY_RELEASED") Reload();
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
                RewardOverlay.Show(song.title, song.flagship, song.fullMixKey, song.rewardVideoKey, () =>
                {
                    if (finished.trueEnding) EndingOverlay.Show(null);
                });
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
                foreach (var pair in picks) player.SetPart(pair.Key, StemPlayer.SoundLevel(pair.Value.RankIn(pair.Key)));
            }
            else if (mode == Mode.Progress && current != null)
            {
                player.Load(Stems(current.stems), StemPlayer.Bpm(genre?.code));
                foreach (var stem in current.stems) player.SetPart(stem.sessionId, stem.soundLevel);
            }
            else return;
            player.Play();
            if (!player.IsPlaying)
            {
                Notice("음원 파일이 아직 없습니다. (스템 " + player.Missing + "개 준비 중)");
                return;
            }
            ScreenKit.SetCaption(listenButton, "정지");
        }

        private static IEnumerable<(long, int, string)> Stems(ProductionApi.Stem[] stems)
        {
            foreach (var s in stems ?? new ProductionApi.Stem[0]) yield return (s.sessionId, s.soundLevel, s.audioKey);
        }

        private static void RefreshHud()
        {
            var hud = Object.FindAnyObjectByType<HubHudSync>();
            if (hud != null) hud.RefreshSoon();
        }

        // ---------- views ----------

        private void Build()
        {
            ScreenKit.Clear(frame.Content);
            countdown = null;
            notice = null;
            frame.Title.text = "곡 제작";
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

            var target = genre.target;
            string song = target.allUnlocked
                ? $"모든 곡을 해금했어요. 대표곡 「{target.title}」을 다시 만들어요."
                : $"이번 곡  「{target.title}」 · {target.unlockOrder}번째{(target.flagship ? " · 대표곡" : "")}\n" +
                  $"해금 기준  4파트 + 평점 {target.requiredScore} + 매출 {Money(target.requiredRevenue)}";
            kit.Paragraph(frame.Content, song, 21, HubWidgets.Ink);

            foreach (var session in genre.sessions) BuildSlot(session);

            int parts = picks.Count;
            if (parts > 0)
            {
                var plan = board.plans[parts - 1];
                string cost = plan.cost == 0 ? "무료" : Money(plan.cost);
                kit.Paragraph(frame.Content, $"{parts}파트 · 제작비 {cost} · 제작 시간 {Clock((int)plan.seconds)}" +
                    (board.tutorial ? "  (첫 제작은 무료)" : ""), 21, HubWidgets.Accent);
            }
            else
            {
                kit.Paragraph(frame.Content, "빈 슬롯이 있어도 제작할 수 있어요. 채운 파트만 소리가 나요.", 20, HubWidgets.Muted);
            }
            ScreenKit.SetCaption(mainButton, "제작 시작");
            mainButton.interactable = parts > 0;
        }

        private void BuildSlot(ProductionApi.Session session)
        {
            picks.TryGetValue(session.id, out var picked);
            var row = kit.Row(frame.Content, 54);
            var name = kit.Label(row, $"{session.slotOrder}. {session.name}", 22, HubWidgets.Ink);
            name.gameObject.AddComponent<LayoutElement>().preferredWidth = 130;
            string caption = picked == null ? "비어 있음 · 아티스트 고르기"
                : $"{picked.name} · {ProductionApi.RankNames[Mathf.Clamp(picked.RankIn(session.id), 0, 3)]}";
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
            bool any = false;
            foreach (var artist in board.artists ?? new ProductionApi.Artist[0])
            {
                if (artist.status != "IDLE" || IsPickedElsewhere(artist.id, session.id)) continue;
                any = true;
                var choice = artist;
                int rank = artist.RankIn(session.id);
                kit.Button(frame.Content, $"   {artist.name}  ·  {session.name} {ProductionApi.RankNames[Mathf.Clamp(rank, 0, 3)]}" +
                    $"  ·  잠재력 {artist.potentialGrade}", HubWidgets.Panel, HubWidgets.Ink, () =>
                    {
                        picks[session.id] = choice;
                        openPicker = -1;
                        player.SetPart(session.id, StemPlayer.SoundLevel(rank));
                        Build();
                    }, 0, 48);
            }
            if (!any) kit.Paragraph(frame.Content, "   넣을 수 있는 아티스트가 없어요. (대기실에 있는 아티스트만 넣을 수 있어요)", 19, HubWidgets.Muted);
        }

        private bool IsPickedElsewhere(long artistId, long sessionId)
        {
            foreach (var pair in picks)
                if (pair.Key != sessionId && pair.Value.id == artistId) return true;
            return false;
        }

        private void BuildProgress()
        {
            frame.Title.text = "곡 제작 · 진행 중";
            kit.Paragraph(frame.Content, $"「{current.songTitle}」 · {current.genreName}", 26, HubWidgets.Ink);
            countdown = kit.Paragraph(frame.Content, "", 24, HubWidgets.Accent);
            foreach (var slot in current.slots ?? new ProductionApi.CurrentSlot[0])
                kit.Paragraph(frame.Content, $"{slot.sessionName}  ·  {slot.artistName} ({ProductionApi.RankNames[Mathf.Clamp(slot.rank, 0, 3)]})",
                    21, HubWidgets.Ink);
            kit.Paragraph(frame.Content, "참여한 아티스트는 녹음실에서 작업하고, 발매하면 대기실로 돌아가요.", 19, HubWidgets.Muted);
            secondButton.gameObject.SetActive(true);
            ScreenKit.SetCaption(secondButton, "새로고침");
            mainButton.gameObject.SetActive(true);
            ScreenKit.SetCaption(mainButton, "발매하기");
            Update();
        }

        private void BuildResult()
        {
            frame.Title.text = "발매 결과";
            var r = result;
            kit.Paragraph(frame.Content, $"「{r.songTitle}」 발매!", 28, HubWidgets.Accent);
            kit.Paragraph(frame.Content, $"평점  {r.score}   ·   {r.filledSessions}파트", 23, HubWidgets.Ink);
            string streak = r.streakPenaltyPercent > 0 ? $"  (같은 장르 연속 발매 −{r.streakPenaltyPercent}%)" : "";
            kit.Paragraph(frame.Content, $"매출  {Money(r.revenue)}{streak}", 23, HubWidgets.Ink);
            kit.Paragraph(frame.Content, $"잔액  {Money(r.balance)}", 21, HubWidgets.Muted);

            if (r.HasUnlock)
                kit.Paragraph(frame.Content, $"새 곡 해금! 「{r.unlockedSong.title}」", 25, HubWidgets.Accent);
            else if (r.unlockPassed)
                kit.Paragraph(frame.Content, "해금 기준을 넘었어요. (이미 해금한 곡)", 21, HubWidgets.Ink);
            else
            {
                var target = genre?.target;
                var reasons = new List<string>();
                if (r.filledSessions < 4) reasons.Add($"파트 {r.filledSessions}/4");
                if (target != null && r.score < target.requiredScore) reasons.Add($"평점 {r.score}/{target.requiredScore}");
                if (target != null && r.revenue < target.requiredRevenue)
                    reasons.Add($"매출 {Money(r.revenue)}/{Money(target.requiredRevenue)}");
                kit.Paragraph(frame.Content, "해금 미달  " + string.Join(" · ", reasons) +
                    "\n연습실에서 랭크를 올리거나 멤버를 채워 보세요.", 21, HubWidgets.Muted);
                secondButton.gameObject.SetActive(true);
                ScreenKit.SetCaption(secondButton, "연습실로");
            }
            mainButton.gameObject.SetActive(true);
            ScreenKit.SetCaption(mainButton, "확인");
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

        private static string Money(long value) => value.ToString("N0", CultureInfo.InvariantCulture);

        private static string Clock(int seconds) =>
            seconds >= 60 ? $"{seconds / 60}분 {seconds % 60:00}초" : $"{seconds}초";
    }
}
