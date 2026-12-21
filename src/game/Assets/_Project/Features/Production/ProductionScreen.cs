using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Ending;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Playback;
using MusicTycoon.Features.Unlock;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Production
{
    internal interface IStudioView
    {
        void Tick();
    }

    /// <summary>What the current line-up would give. Missing is the money short of the cost.</summary>
    internal struct Forecast
    {
        internal int Parts, Score;
        internal long Revenue, Cost, Seconds, Missing;
        internal ProductionApi.Target Target;
    }

    /// <summary>
    /// The recording studio's production flow (SCR-009 ~ 012): pick a genre, fill the four slots and listen, start,
    /// wait, release, then the unlock reward and the ending when they happen. Opened by the Hub with
    /// <c>UIRouter.Open("Production")</c>. Everything comes from /api/v1/productions; the server decides the numbers.
    /// This class owns the data and the requests. The views draw one mode each and are rebuilt after every change.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(RectTransform))]
    public sealed class ProductionScreen : MonoBehaviour
    {
        private enum Mode { Loading, Board, Progress, Result, Failed }

        // ---------- what the first-release guide points at (StudioGuide). Null while a target does not exist. ----------
        [NonSerialized] public RectTransform GuideGenre, GuideVocalSlot, GuideArtist, GuideClock, GuidePrimary;
        [NonSerialized] public bool HasBoard, HasProgress, GenreChosen;

        /// <summary>The genre another screen asks for (a locked song in the showcase). Read once by the next board.</summary>
        internal static long RequestedGenre;

        // ---------- what the views read ----------
        internal ProductionApi.Board Board { get; private set; }
        internal ProductionApi.Genre Genre { get; private set; }
        internal ProductionApi.Current Current { get; private set; }
        internal ProductionApi.ReleaseResult Result { get; private set; }
        internal ProductionApi.CurrentSlot[] ReleasedSlots { get; private set; } = Array.Empty<ProductionApi.CurrentSlot>();
        internal Dictionary<long, ProductionApi.Artist> Picks { get; } = new();
        internal long JustPlaced { get; private set; } = -1;
        internal bool BoothBusy { get; private set; }
        internal bool Listening => player.IsPlaying;
        internal string CurrentNotice { get; private set; }
        internal float[] Shown { get; } = new float[3];
        internal float TotalSeconds { get; private set; } = 1;
        internal float SecondsLeft => Mathf.Max(0, endsAtRealtime - Time.realtimeSinceStartup);
        internal bool CanRelease => Current is { id: > 0, status: "DONE", secondsLeft: 0 };
        internal bool CheckingCompletion { get; private set; }
        internal float ResultTime => Time.unscaledTime - resultAt;
        internal long Refund => Current.cost / 2;

        private KitPage page;
        private IStudioView view;
        private KitSheet sheet;
        private StemPlayer player;
        private Mode mode;
        private long openSession = -1;
        private bool askingCancel, sheetIsNew, busy, releaseUnknown;
        private string failure;
        private long? shownBalance, shownEstimate;
        private float endsAtRealtime, resultAt, noticeUntil;
        private int version;

        private void Awake()
        {
            page = new KitPage(transform, HubRoomId.Studio);
            player = StemPlayer.Create(transform);
        }

        private void OnEnable() => Reload();

        private void OnDisable()
        {
            if (busy) RefreshHud();
            version++;
            StopAllCoroutines();
            busy = askingCancel = CheckingCompletion = false;
            openSession = -1;
            sheet?.Close();
            sheet = null;
            view = null;
            player.Stop();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused && isActiveAndEnabled && mode != Mode.Result) Reload();
        }

        private void Update()
        {
            if (CurrentNotice != null && Time.unscaledTime > noticeUntil)
            {
                CurrentNotice = null;
                if (!busy) Build();
            }
            if (page.Resized()) Build();
            // A payout changes what is affordable and can return a member. Reload keeps valid picks.
            if (mode == Mode.Board && !busy && Balance != shownBalance)
            {
                shownBalance = Balance;
                shownEstimate = Quote;
                if (Board.artists != null && Board.artists.Any(a => a.status == "ON_GIG")) Reload();
                else Build();
            }
            // A change in the quote alone never reloads the board or frees an artist.
            if (mode == Mode.Board && !busy && shownEstimate != Quote)
            {
                shownEstimate = Quote;
                Build();
            }
            // The local countdown only tells us when to read again. Never release on a timer.
            if (mode == Mode.Progress && !busy && !CheckingCompletion && !CanRelease && SecondsLeft <= 0)
            {
                CheckingCompletion = true;
                askingCancel = false;
                Build();
                StartCoroutine(CheckCompletion(version, Current.id));
            }
            view?.Tick();
            sheet?.Tick();
        }

        // ---------- data ----------

        private static long? Balance => HubHudState.Current is { } hud ? hud.Balance : null;
        private static long? Quote => HubHudState.Current?.DisplayBalance;

        private void Reload()
        {
            version++;
            busy = CheckingCompletion = false;
            player.Stop();
            mode = Mode.Loading;
            ClearGuide();
            StartCoroutine(Load(version));
        }

        private IEnumerator Load(int mine)
        {
            // What is already on screen stays until the new board. A quick answer never flashes a placeholder.
            if (view == null) StartCoroutine(PlaceholderSoon(mine));
            yield return ProductionApi.GetBoard(data =>
            {
                if (mine != version) return;
                Board = data;
                BoothBusy = false;
                if (data.hasCurrent)
                {
                    Current = data.current;
                    Genre = Find(Current.genreId) ?? Genre;
                    StartTimer(Current);
                    mode = Mode.Progress;
                }
                else
                {
                    Current = null;
                    // Start where a song is still locked, not on a genre that is already complete.
                    Genre = Find(RequestedGenre) ?? Find(Genre?.id ?? 0)
                        ?? data.genres?.FirstOrDefault(g => !g.target.allUnlocked) ?? data.genres?.FirstOrDefault();
                    KeepValidPicks();
                    shownBalance = Balance;
                    shownEstimate = Quote;
                    mode = Mode.Board;
                    if (releaseUnknown) SetNotice("발매했어요. 결과를 불러오지 못했어요");
                }
                releaseUnknown = false;
                RequestedGenre = 0;
                Build();
            }, error =>
            {
                if (mine != version) return;
                mode = Mode.Failed;
                failure = error.code == "NETWORK" ? null : error.message;
                Build();
            });
        }

        private IEnumerator PlaceholderSoon(int mine)
        {
            yield return new WaitForSecondsRealtime(.3f);
            if (mine == version && mode == Mode.Loading) Placeholder();
        }

        private void Placeholder()
        {
            var body = page.Clear("곡 제작", .62f);
            float bottom = page.FooterTop - 16;
            void Block(float x, float y, float w, float h)
            {
                var card = Ui.Place(Ui.Card(body, "Loading"), x, y, w, h);
                Ui.Place(Ui.Shape(card, "Line", Shapes.Fill(12), Theme.Raised), 16, 16, w / 2, 32);
                Ui.Place(Ui.Shape(card, "Area", Shapes.Fill(12), Theme.Raised), 16, 64, w - 32, h - 80);
            }
            if (page.Tall)
            {
                Block(20, page.Top, page.Width - 40, 282);
                float y = page.Top + 298, w = (page.Width - 54) / 2, h = (bottom - y - 14) / 2;
                for (int i = 0; i < 4; i++) Block(20 + i % 2 * (w + 14), y + i / 2 * (h + 14), w, h);
                return;
            }
            Block(20, page.Top, 330, bottom - page.Top);
            float width = (page.Width - 422) / 4;
            for (int i = 0; i < 4; i++) Block(366 + i * (width + 12), page.Top, width, bottom - page.Top);
        }

        private void StartTimer(ProductionApi.Current c)
        {
            endsAtRealtime = Time.realtimeSinceStartup + c.secondsLeft;
            TotalSeconds = Mathf.Max(1, (float)(ParseTime(c.endsAt) - ParseTime(c.startedAt)).TotalSeconds);
        }

        private ProductionApi.Genre Find(long id) => Board?.genres?.FirstOrDefault(g => g.id == id);

        /// <summary>After a reload drop picks whose artist is gone or busy, or whose session left the genre.</summary>
        private void KeepValidPicks()
        {
            foreach (var pair in Picks.ToArray())
            {
                var fresh = Board.artists?.FirstOrDefault(a => a.id == pair.Value.id);
                if (fresh != null && fresh.status == "IDLE" && Genre != null && Genre.sessions.Any(s => s.id == pair.Key))
                    Picks[pair.Key] = fresh;
                else Picks.Remove(pair.Key);
            }
        }

        // ---------- numbers ----------

        internal Forecast Forecast()
        {
            int parts = Picks.Count, score = Board.scoring?.Score(Picks.Select(p => p.Value.RankIn(p.Key)).ToList()) ?? 0;
            var plan = parts > 0 ? Board.plans[parts - 1] : null;
            long cost = plan?.cost ?? 0;
            return new Forecast
            {
                Parts = parts, Score = score, Target = Genre.target, Cost = cost, Seconds = plan?.seconds ?? 0,
                Revenue = Board.scoring?.Revenue(score, Genre.streakPenaltyPercent) ?? 0,
                Missing = Quote is { } balance && balance < cost ? cost - balance : 0
            };
        }

        internal int PartScore(int rank) => Board.scoring?.Score(new List<int> { rank }) ?? 0;

        /// <summary>The lowest rank in the released song, or null when everyone is an expert.</summary>
        internal ProductionApi.CurrentSlot WeakestSlot =>
            ReleasedSlots.Where(s => s.rank < 3).OrderBy(s => s.rank).FirstOrDefault();

        internal int ScoreAfterRankUp(ProductionApi.CurrentSlot slot) =>
            Result.score - PartScore(slot.rank) + PartScore(slot.rank + 1);

        internal long RevenueOf(int score) => Board.scoring?.Revenue(score, Result.streakPenaltyPercent) ?? 0;

        /// <summary>The session this artist already plays in the line-up, if it is another one.</summary>
        internal string PickedElsewhere(long artistId, long sessionId)
        {
            foreach (var pair in Picks)
                if (pair.Key != sessionId && pair.Value.id == artistId)
                    return Genre.sessions.First(s => s.id == pair.Key).name;
            return null;
        }

        // ---------- board ----------

        internal void ChooseGenre(ProductionApi.Genre choice)
        {
            if (mode != Mode.Board || busy) return;
            GenreChosen = true;
            if (choice.id != Genre.id)
            {
                player.Stop();
                Genre = choice;
                KeepValidPicks(); // vocals and drums play in both genres
            }
            Build();
        }

        internal void OpenPicker(long session)
        {
            if (mode != Mode.Board || busy) return;
            openSession = session;
            sheetIsNew = true;
            Build();
        }

        internal void ClosePicker()
        {
            openSession = -1;
            Build();
        }

        internal void Pick(long session, ProductionApi.Artist artist)
        {
            if (mode != Mode.Board || busy) return;
            Picks[session] = artist;
            player.SetPart(session, StemPlayer.Skilled);
            openSession = -1;
            JustPlaced = session;
            Build();
            JustPlaced = -1;
        }

        internal void Remove(long session)
        {
            if (mode != Mode.Board || busy) return;
            Picks.Remove(session);
            player.SetPart(session, 0);
            openSession = -1;
            Build();
        }

        /// <summary>UX-05: put the highest-ranked free artist in each slot, best matches first.</summary>
        internal void Recommend()
        {
            if (mode != Mode.Board || busy) return;
            var pairs = new List<(int rank, long session, ProductionApi.Artist artist)>();
            foreach (var session in Genre.sessions)
                foreach (var artist in Board.artists ?? Array.Empty<ProductionApi.Artist>())
                    if (artist.status == "IDLE") pairs.Add((artist.RankIn(session.id), session.id, artist));
            if (pairs.Count == 0)
            {
                Notice("지금 쉬고 있는 멤버가 없어요");
                return;
            }
            Picks.Clear();
            var used = new HashSet<long>();
            foreach (var (_, session, artist) in pairs.OrderByDescending(p => p.rank))
            {
                if (Picks.ContainsKey(session) || used.Contains(artist.id)) continue;
                Picks[session] = artist;
                used.Add(artist.id);
            }
            if (player.IsPlaying) ApplyParts();
            Build();
        }

        internal void StartProduction()
        {
            if (mode != Mode.Board || busy || Picks.Count == 0) return;
            busy = true;
            int mine = version;
            var slots = Picks.Select(p => new ProductionApi.SlotRequest { sessionId = p.Key, artistId = p.Value.id }).ToArray();
            StartCoroutine(WaitOn(this, mine, "제작"));
            StartCoroutine(ProductionApi.Start(Genre.id, slots, started =>
            {
                if (mine != version) return;
                busy = false;
                Picks.Clear();
                Current = started.current;
                StartTimer(Current);
                mode = Mode.Progress;
                player.Stop();
                RefreshHud();
                ProductionEvents.RaiseStarted(Current);
                Sfx.Play("record_start");
                Build();
            }, error => Failed(mine, error, "PRODUCTION_ACTIVE", "ARTIST_BUSY")));
        }

        // ---------- recording ----------

        private IEnumerator CheckCompletion(int mine, long id)
        {
            ProductionApi.Current fresh = null;
            ApiError error = null;
            yield return ProductionApi.GetCurrent(value => fresh = value, e => error = e);
            if (mine != version || mode != Mode.Progress || Current?.id != id) yield break;
            CheckingCompletion = false;

            // Token renewal discards in-flight responses. A different or missing recording also needs a new board.
            if (error?.code == "NO_PRODUCTION" || (fresh == null && error == null) || (fresh != null && fresh.id != id))
            {
                Reload();
                yield break;
            }
            if (error != null || fresh == null || fresh.secondsLeft < 0 ||
                fresh.status is not ("DONE" or "IN_PROGRESS") || (fresh.secondsLeft == 0 && fresh.status != "DONE"))
            {
                mode = Mode.Failed;
                failure = error?.message ?? "녹음 상태를 확인하지 못했어요.";
                Build();
                yield break;
            }
            Current = fresh;
            StartTimer(fresh);
            Build();
        }

        internal void Release()
        {
            if (mode != Mode.Progress || busy || CheckingCompletion || !CanRelease) return;
            busy = true;
            int mine = version;
            StartCoroutine(WaitOn(this, mine, "발매"));
            StartCoroutine(ProductionApi.Release(Current.id, released =>
            {
                if (mine != version) return;
                busy = false;
                Result = released;
                ReleasedSlots = Current.slots ?? Array.Empty<ProductionApi.CurrentSlot>();
                resultAt = Time.unscaledTime;
                mode = Mode.Result;
                player.Stop();
                RefreshHud();
                ProductionEvents.RaiseReleased(released);
                Build();
            }, error =>
            {
                // The song may be out already. The board tells, and nothing is sent twice.
                if (mine == version && error.code == "NETWORK") releaseUnknown = true;
                Failed(mine, error, "ALREADY_RELEASED", "PRODUCTION_NOT_DONE", "PRODUCTION_CANCELLED", "NETWORK");
            }));
        }

        internal void AskCancel()
        {
            if (mode != Mode.Progress || busy || CheckingCompletion || SecondsLeft <= 0) return;
            askingCancel = sheetIsNew = true;
            Build();
        }

        internal void CloseCancel()
        {
            if (busy) return;
            askingCancel = false;
            Build();
        }

        internal void ConfirmCancel()
        {
            if (mode != Mode.Progress || busy || CheckingCompletion || SecondsLeft <= 0) return;
            busy = true;
            int mine = version;
            StartCoroutine(ProductionApi.Cancel(Current.id, _ =>
            {
                if (mine != version) return;
                askingCancel = false;
                RefreshHud();
                Reload();
            }, error =>
            {
                if (mine != version) return;
                askingCancel = false;
                Failed(mine, error, "CANNOT_CANCEL");
            }));
        }

        private void Failed(int mine, ApiError error, params string[] reload)
        {
            if (mine != version) return;
            RefreshHud();
            busy = false;
            if (error.code == "BOOTH_BUSY") BoothBusy = true;
            SetNotice(error.message);
            if (reload.Contains(error.code)) Reload();
            else Build();
        }

        // ---------- result ----------

        internal void FinishResult() => resultAt -= 10;

        /// <summary>Back to the board with the same people, ready to change one of them.</summary>
        internal void MakeAgain()
        {
            if (mode != Mode.Result) return;
            Picks.Clear();
            foreach (var slot in ReleasedSlots) Picks[slot.sessionId] = new ProductionApi.Artist { id = slot.artistId };
            Reload();
        }

        internal void ShowReward()
        {
            if (mode != Mode.Result) return;
            var finished = Result;
            var song = finished.unlockedSong;
            RewardOverlay.Show(new RewardOverlay.Reward
            {
                SongId = song.id, Title = song.title, GenreName = finished.genreName, Flagship = song.flagship,
                FullMixKey = song.fullMixKey, VideoKey = song.rewardVideoKey, EndingNext = finished.trueEnding
            }, () => { if (finished.trueEnding) EndingOverlay.Show(null); });
            Reload();
        }

        internal void LeaveResult()
        {
            // Leaving without the reward must not skip the only automatic showing of the ending.
            if (Result.trueEnding) EndingOverlay.Show(null);
            else UIRouter.Close();
        }

        // ---------- sound ----------

        internal void ToggleListen()
        {
            if (player.IsPlaying) player.Stop();
            else
            {
                if (mode == Mode.Board)
                {
                    player.Load(Stems(Genre.stems), StemPlayer.Bpm(Genre.target?.bpm ?? 0, Genre.code), Genre.target?.firstBeatMs ?? 0);
                    ApplyParts();
                }
                else if (mode == Mode.Progress)
                {
                    player.Load(Stems(Current.stems), StemPlayer.Bpm(Current.bpm, Genre?.code), Current.firstBeatMs);
                    foreach (var stem in Current.stems ?? Array.Empty<ProductionApi.Stem>()) player.SetPart(stem.sessionId, stem.soundLevel);
                }
                else return;
                player.Play();
                if (!player.IsPlaying) SetNotice("세션 음원이 아직 준비 중이에요");
            }
            if (!busy) Build();
        }

        private void ApplyParts()
        {
            player.ClearParts();
            foreach (var pair in Picks) player.SetPart(pair.Key, StemPlayer.Skilled);
        }

        private static IEnumerable<(long, int, string)> Stems(ProductionApi.Stem[] stems) =>
            (stems ?? Array.Empty<ProductionApi.Stem>()).Select(s => (s.sessionId, s.soundLevel, s.audioKey));

        private static void RefreshHud()
        {
            var hud = FindAnyObjectByType<HubHudSync>();
            if (hud != null) hud.RefreshSoon();
        }

        // ---------- drawing ----------

        private void ClearGuide()
        {
            GuideGenre = GuideVocalSlot = GuideArtist = GuideClock = GuidePrimary = null;
            HasBoard = HasProgress = false;
        }

        internal void Build()
        {
            if (mode == Mode.Loading) return;
            ClearGuide();
            sheet?.Close();
            sheet = null;
            view = null;
            switch (mode)
            {
                case Mode.Failed:
                    page.Clear("곡 제작", .78f);
                    page.Message("alert", "녹음실에 연결하지 못했어요", failure ?? "인터넷 연결을 확인하고 다시 시도해 주세요.",
                        "다시 시도", "replay", Reload);
                    GuidePrimary = FindButton("다시 시도")?.transform as RectTransform;
                    break;
                case Mode.Board when Genre == null:
                    page.Clear("곡 제작", .78f);
                    page.Message("music", "지금 만들 수 있는 장르가 없어요", "", "다시 시도", "replay", Reload);
                    break;
                case Mode.Board:
                    HasBoard = true;
                    view = new ProductionBoardView(this, page);
                    var session = Genre.sessions.FirstOrDefault(s => s.id == openSession);
                    if (session != null) sheet = ArtistPicker.Open(this, transform, session, sheetIsNew);
                    break;
                case Mode.Progress:
                    HasProgress = true;
                    view = new RecordingView(this, page);
                    askingCancel &= SecondsLeft > 0;
                    if (askingCancel) sheet = CancelDialog.Open(this, transform, sheetIsNew);
                    break;
                case Mode.Result:
                    view = new ReleaseResultView(this, page);
                    break;
            }
            sheetIsNew = false;
        }

        private Button FindButton(string label) => GetComponentsInChildren<Button>().FirstOrDefault(b => b.name == label);

        /// <summary>Locks the pressed button at once and changes its words only when the answer takes a while.</summary>
        private static IEnumerator WaitOn(ProductionScreen screen, int mine, string label)
        {
            var pressed = screen.FindButton(label);
            if (pressed == null) yield break;
            pressed.interactable = false;
            yield return new WaitForSecondsRealtime(.3f);
            if (mine == screen.version && screen.busy && pressed != null) pressed.GetComponentInChildren<Text>().text = "보내는 중";
        }

        internal void Notice(string message)
        {
            SetNotice(message);
            Build();
        }

        private void SetNotice(string message)
        {
            CurrentNotice = message;
            noticeUntil = Time.unscaledTime + 4;
        }

        private static DateTimeOffset ParseTime(string iso) =>
            DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var t) ? t : DateTimeOffset.UtcNow;
    }
}
