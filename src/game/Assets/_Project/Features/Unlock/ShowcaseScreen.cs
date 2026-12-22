using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Ending;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Playback;
using MusicTycoon.Features.Production;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Unlock
{
    /// <summary>
    /// The showcase (SCR-014): one shelf per genre, and everything about the chosen song beside it (below it when
    /// tall). Playing a song makes it the agency BGM, so what the player hears is what keeps playing. The next locked
    /// song shows its targets and leads to the studio. Opened with <c>UIRouter.Open("Showcase")</c>.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(RectTransform))]
    public sealed class ShowcaseScreen : MonoBehaviour
    {
        private KitPage page;
        private SongsApi.Showcase data;
        private long chosen, chosenTrack;
        private string notice, failure;
        private bool failed, saving;
        private int version;

        private void Awake() => page = new KitPage(transform, HubRoomId.Lounge);

        private void OnEnable() => Reload();

        private void OnDisable()
        {
            version++;
            StopAllCoroutines();
            saving = false;
        }

        private void Update()
        {
            if (page.Resized()) Draw();
        }

        private void Reload()
        {
            int mine = ++version;
            failed = saving = false;
            notice = null;
            Draw();
            StartCoroutine(SongsApi.Get(showcase =>
            {
                if (mine != version) return;
                bool first = data == null;
                data = showcase;
                if (data.Find(chosen) == null)
                    chosen = (data.Find(data.currentBgmSongId) ?? Songs.FirstOrDefault(s => s.next) ?? Songs.FirstOrDefault())?.id ?? 0;
                if (first && chosenTrack == 0 && Tracks.Any(t => t.id == data.currentBgmTrackId)) chosenTrack = data.currentBgmTrackId;
                if (Tracks.All(t => t.id != chosenTrack)) chosenTrack = 0;
                Draw();
            }, error =>
            {
                if (mine != version) return;
                failed = data == null;
                failure = error.code == "NETWORK" ? "인터넷 연결을 확인하고 다시 시도해 주세요." : error.message;
                notice = failed ? null : "새로 불러오지 못해 지난 모습을 보여 드려요";
                Draw();
            }));
        }

        private SongsApi.Song[] Songs => data?.songs ?? Array.Empty<SongsApi.Song>();

        /// <summary>Default lo-fi tracks this build carries: a track appears once its file is added.</summary>
        private IEnumerable<SongsApi.Track> Tracks =>
            (data?.tracks ?? Array.Empty<SongsApi.Track>()).Where(t => BgmPlayer.Has(t.fullMixKey));

        // ---------- drawing ----------

        private void Draw()
        {
            var body = page.Clear("음반 진열장", .82f);
            if (failed)
            {
                page.Message("alert", "진열장을 불러오지 못했어요", failure, "다시 시도", "replay", Reload);
                return;
            }
            if (data == null)
            {
                Ui.Line(body, "진열장을 여는 중", Theme.Body, Theme.Muted, 0, page.Height / 2, page.Width, 40, false, TextAnchor.MiddleCenter);
                return;
            }
            var genres = Songs.GroupBy(s => s.genreId).ToArray();
            var tracks = Tracks.ToList();
            int shelves = genres.Length + (tracks.Count > 0 ? 1 : 0);
            var song = data.Find(chosen);
            var track = tracks.FirstOrDefault(t => t.id == chosenTrack);
            float top = page.Top, bottom = page.Height - 20;
            if (page.Tall)
            {
                float height = Mathf.Min(268, (bottom - top - 470) / Mathf.Max(1, shelves) - 12);
                if (tracks.Count > 0) TrackShelf(tracks, 20, top, page.Width - 40, height);
                int first = shelves - genres.Length;
                for (int i = 0; i < genres.Length; i++) Shelf(genres[i].ToList(), 20, top + (first + i) * (height + 12), page.Width - 40, height);
                float y = top + shelves * (height + 12) + 4;
                if (track != null) TrackDetail(track, 20, y, page.Width - 40, Mathf.Min(520, bottom - y));
                else if (song != null) Detail(song, 20, y, page.Width - 40, Mathf.Min(520, bottom - y));
                return;
            }
            float w = Mathf.Min(640, (page.Width - 64) * .48f), h = (bottom - top) / Mathf.Max(1, shelves);
            if (tracks.Count > 0) TrackShelf(tracks, 20, top, w, h - 8);
            int offset = shelves - genres.Length;
            for (int i = 0; i < genres.Length; i++) Shelf(genres[i].ToList(), 20, top + (offset + i) * h, w, h - 8);
            if (track != null) TrackDetail(track, 20 + w + 24, top, page.Width - 64 - w, bottom - top);
            else if (song != null) Detail(song, 20 + w + 24, top, page.Width - 64 - w, bottom - top);
        }

        // ---------- default lo-fi tracks: free from the start, outside the unlock count ----------

        private void TrackShelf(IReadOnlyList<SongsApi.Track> tracks, float x, float y, float w, float h)
        {
            var body = page.Body;
            Ui.Place(Ui.Shape(body, "Dot", Shapes.Circle, Theme.Teal, Image.Type.Simple), x + 2, y + 10, 14, 14);
            var name = Ui.Line(body, "기본 음악", Theme.Body, Theme.Ink, x + 26, y, 200, 34, true);
            Ui.Line(body, "해금 없이 들어요", Theme.Caption, Theme.Muted, x + 38 + name.preferredWidth, y, 200, 34);
            float cell = w / Mathf.Max(3, tracks.Count), tile = Mathf.Min(cell - 44, h - 34 - 14 - 34 - 16);
            for (int i = 0; i < tracks.Count; i++) TrackTile(tracks[i], x + i * cell, y + 44, cell, tile);
            Ui.Place(Ui.Shape(body, "Shelf", Shapes.Fill(4), Theme.Hex(0x7A4B2A)), x, y + h - 12, w, 10);
        }

        private void TrackTile(SongsApi.Track track, float x, float y, float cell, float size)
        {
            bool on = track.id == chosenTrack;
            var node = Ui.Place(Ui.Node(page.Body, "Track " + track.id), x, y, cell, size + 40);
            Ui.Touch(node, () =>
            {
                chosenTrack = track.id;
                notice = null;
                Draw();
            });
            var tile = Ui.Place(Ui.Node(node, "Tile"), (cell - size) / 2, 0, size, size);
            float disc = size * .88f;
            Ui.Place(Ui.Record(tile, disc, Theme.Teal), size - disc + size * .18f, (size - disc) / 2, disc, disc);
            Ui.Fill(Ui.Cover(tile, Theme.Teal));
            if (TrackPlaying(track)) Bars(tile, 5, 10, size - 46, 48, 30);
            if (on)
            {
                Ui.Fill(Ui.Shape(tile, "Chosen", Shapes.Ring(18, 4), Theme.Ink).rectTransform, -6, -6, -6, -6);
                tile.pivot = new Vector2(.5f, .5f);
                tile.anchoredPosition += new Vector2(size / 2, -size / 2);
                tile.localScale = Vector3.one * 1.03f;
            }
            Ui.Shrink(Ui.Line(node, track.title, Theme.Caption, on ? Theme.Ink : Theme.Muted, 2, size + 8, cell - 4, 32, true, TextAnchor.MiddleCenter), 15);
        }

        private void TrackDetail(SongsApi.Track track, float x, float y, float w, float h)
        {
            var card = Ui.Place(Ui.Card(page.Body, "Detail"), x, y, w, h);
            Ui.Place(Ui.Record(card, 116, Theme.Teal), 24, 20, 116, 116);
            bool bgm = data.currentBgmTrackId == track.id;
            var chip = bgm ? Ui.Chip(card, "지금 BGM", Theme.Teal, "volume") : Ui.Chip(card, "기본 음악", Theme.Teal);
            Ui.Place(chip, 160, 16, chip.sizeDelta.x, 40);
            Ui.Shrink(Ui.Line(card, track.title, Theme.Heading, Theme.Ink, 160, 60, w - 180, 44, true), 20);
            Ui.Line(card, "로파이  ·  처음부터 들을 수 있어요", Theme.Caption, Theme.Muted, 160, 104, w - 180, 32);

            float inner = w - 48, top = 152, gap = Mathf.Clamp((h - 466) / 3, 4, 28);
            Bars(card, 32, 24, top, inner, 40).Playing = TrackPlaying(track);
            top += 40 + gap;
            var play = Ui.Button(card, bgm ? "정지" : "재생", ButtonKind.Sound, bgm ? "기본 테마로" : "재생", bgm ? "replay" : "play", null,
                () => PlayTrack(bgm ? null : track));
            play.interactable = !saving;
            Ui.Place(play, 24, top, inner, 72);
            top += 76;
            string hint = notice ?? (bgm && AudioPrefs.Bgm <= 0 ? "음악 크기가 0이에요. 설정에서 키워 주세요"
                : bgm ? "기획사에 있는 동안 계속 흘러요" : "재생하면 기획사 BGM이 돼요. 진엔딩 곡 수에는 들어가지 않아요");
            Ui.Line(card, hint, Theme.Caption, notice != null ? Theme.Coral : Theme.Muted, 24, top, inner, 32);
        }

        private bool TrackPlaying(SongsApi.Track track) => data.currentBgmTrackId == track.id && AudioPrefs.Bgm > 0;

        /// <summary>Like <see cref="Play"/>, for a default track; null goes back to the default theme.</summary>
        private void PlayTrack(SongsApi.Track track)
        {
            if (saving) return;
            saving = true;
            notice = null;
            long beforeSong = data.currentBgmSongId, beforeTrack = data.currentBgmTrackId;
            int mine = version;
            data.currentBgmSongId = 0;
            data.currentBgmTrackId = track?.id ?? 0;
            BgmPlayer.PlayMix(track?.fullMixKey);
            Draw();
            StartCoroutine(SongsApi.SetBgmTrack(track?.id ?? 0, showcase =>
            {
                if (mine != version) return;
                saving = false;
                data = showcase;
                Draw();
            }, error =>
            {
                if (mine != version) return;
                saving = false;
                data.currentBgmSongId = beforeSong;
                data.currentBgmTrackId = beforeTrack;
                BgmPlayer.PlayMix(data.CurrentMixKey);
                notice = error.code == "NETWORK" ? "연결이 끊겨 바꾸지 못했어요. 다시 눌러 주세요" : error.message;
                Draw();
            }));
        }

        private void Shelf(IReadOnlyList<SongsApi.Song> songs, float x, float y, float w, float h)
        {
            var body = page.Body;
            Color genre = Theme.Genre(songs[0].genreName);
            Ui.Place(Ui.Shape(body, "Dot", Shapes.Circle, genre, Image.Type.Simple), x + 2, y + 10, 14, 14);
            var name = Ui.Line(body, songs[0].genreName, Theme.Body, Theme.Ink, x + 26, y, 200, 34, true);
            Ui.Line(body, $"{songs.Count(s => s.unlocked)} / {songs.Count}", Theme.Caption, Theme.Muted, x + 38 + name.preferredWidth, y, 100, 34);
            float cell = w / songs.Count, tile = Mathf.Min(cell - 44, h - 34 - 14 - 34 - 16);
            for (int i = 0; i < songs.Count; i++) Tile(songs[i], x + i * cell, y + 44, cell, tile, genre);
            Ui.Place(Ui.Shape(body, "Shelf", Shapes.Fill(4), Theme.Hex(0x7A4B2A)), x, y + h - 12, w, 10);
        }

        private void Tile(SongsApi.Song song, float x, float y, float cell, float size, Color genre)
        {
            bool on = chosenTrack == 0 && song.id == chosen;
            var node = Ui.Place(Ui.Node(page.Body, "Song " + song.id), x, y, cell, size + 40);
            Ui.Touch(node, () =>
            {
                chosen = song.id;
                chosenTrack = 0;
                notice = null;
                Draw();
            });
            var tile = Ui.Place(Ui.Node(node, "Tile"), (cell - size) / 2, 0, size, size);
            if (song.unlocked)
            {
                float disc = size * .88f;
                Ui.Place(Ui.Record(tile, disc, genre), size - disc + size * .18f, (size - disc) / 2, disc, disc);
                Ui.Fill(Ui.Cover(tile, genre));
                if (Playing(song)) Bars(tile, 5, 10, size - 46, 48, 30);
            }
            else
            {
                Color line = song.next ? Theme.Amber : Theme.LineStrong;
                Ui.Fill(Ui.Shape(tile, "Face", Shapes.Fill(14), song.next ? Theme.Alpha(Theme.Amber, .14f) : Theme.Alpha(Theme.Surface, .7f)).rectTransform);
                Ui.Fill((song.next ? Ui.Shape(tile, "Line", Shapes.Ring(14, 2.5f), line)
                    : Ui.Shape(tile, "Line", Shapes.Dashed(14, 2), line, Image.Type.Tiled)).rectTransform);
                float icon = size * .3f;
                Ui.Icon(tile, song.next ? "disc" : "lock", icon, song.next ? Theme.Amber : Theme.Disabled, (size - icon) / 2,
                    song.next ? size * .22f : (size - icon) / 2);
                if (song.next) Ui.Line(tile, "다음 목표", Theme.Caption, Theme.Amber, 0, size * .6f, size, 30, true, TextAnchor.MiddleCenter);
            }
            if (on)
            {
                Ui.Fill(Ui.Shape(tile, "Chosen", Shapes.Ring(18, 4), Theme.Ink).rectTransform, -6, -6, -6, -6);
                tile.pivot = new Vector2(.5f, .5f);
                tile.anchoredPosition += new Vector2(size / 2, -size / 2);
                tile.localScale = Vector3.one * 1.03f;
            }
            Ui.Shrink(Ui.Line(node, Name(song), Theme.Caption, on ? Theme.Ink : Theme.Muted, 2, size + 8, cell - 4, 32, true, TextAnchor.MiddleCenter), 15);
        }

        private void Detail(SongsApi.Song song, float x, float y, float w, float h)
        {
            var card = Ui.Place(Ui.Card(page.Body, "Detail"), x, y, w, h);
            Color genre = Theme.Genre(song.genreName);
            Ui.Place(Ui.Record(card, 116, genre), 24, 20, 116, 116);
            if (song.next) Ui.Line(card, "?", 34, Theme.Bg, 24, 20, 116, 116, false, TextAnchor.MiddleCenter, Theme.Display);
            bool bgm = data.currentBgmSongId == song.id;
            var chip = song.unlocked ? bgm ? Ui.Chip(card, "지금 BGM", Theme.Teal, "volume") : Ui.Chip(card, song.genreName, genre)
                : song.next ? Ui.Chip(card, "다음 목표", Theme.Amber, "pointer") : Ui.Chip(card, "아직 잠겼어요", Theme.Muted, "lock");
            Ui.Place(chip, 160, 16, chip.sizeDelta.x, 40);
            Ui.Shrink(Ui.Line(card, Name(song), Theme.Heading, Theme.Ink, 160, 60, w - 180, 44, true), 20);
            Ui.Line(card, song.unlocked ? $"{song.genreName}{(song.flagship ? " 대표곡" : "")}{Day(song.unlockedAt)}"
                : song.next ? "해금하면 제목이 공개돼요" : "앞 곡을 먼저 해금하세요", Theme.Caption, Theme.Muted, 160, 104, w - 180, 32);
            if (song.unlocked) Unlocked(card, song, bgm, w, h);
            else Locked(card, song, w, h);
        }

        private void Unlocked(Transform card, SongsApi.Song song, bool bgm, float w, float h)
        {
            float inner = w - 48, y = 152, half = (inner - 12) / 2, gap = Mathf.Clamp((h - 466) / 3, 4, 28);
            Bars(card, 32, 24, y, inner, 40).Playing = Playing(song);
            y += 40 + gap;
            var play = Ui.Button(card, bgm ? "정지" : "재생", ButtonKind.Sound, bgm ? "기본 음악으로" : "재생", bgm ? "replay" : "play", null,
                () => Play(bgm ? null : song));
            play.interactable = !saving;
            Ui.Place(play, 24, y, half, 72);
            Ui.Place(Ui.Button(card, "보상 씬", ButtonKind.Secondary, "보상 씬", "film", null, () => Replay(song)), 36 + half, y, half, 72);
            y += 76;
            string hint = notice ?? (bgm && AudioPrefs.Bgm <= 0 ? "음악 크기가 0이에요. 설정에서 키워 주세요"
                : bgm ? "기획사에 있는 동안 계속 흘러요" : "재생하면 기획사 BGM이 돼요");
            Ui.Line(card, hint, Theme.Caption, notice != null ? Theme.Coral : Theme.Muted, 24, y, inner, 32);
            y += 36 + gap;
            Ui.Line(card, "진엔딩까지", Theme.Body, Theme.Muted, 24, y, 200, 34);
            Ui.Line(card, $"{data.unlockedCount} / {data.totalCount}곡", Theme.Body, Theme.Ink, 24, y, inner, 34, true, TextAnchor.MiddleRight);
            Ui.Place(Ui.Bar(card, (float)data.unlockedCount / Mathf.Max(1, data.totalCount), Theme.Amber), 24, y + 38, inner, 12);

            var next = Songs.FirstOrDefault(s => s.next && s.genreId == song.genreId) ?? Songs.FirstOrDefault(s => s.next);
            if (next != null) Main(card, next.genreName + " 다음 곡 만들러 가기", "mic", () => Make(next), w, h);
            else if (data.trueEnding) Main(card, "엔딩 다시 보기", "award", () => EndingOverlay.Show(() => { }), w, h);
        }

        private void Locked(Transform card, SongsApi.Song song, float w, float h)
        {
            float inner = w - 48, step = Mathf.Clamp((h - 320) / 3, 38, 52);
            Ui.Line(card, "한 번의 발매로 세 가지를 모두 넘기면 열려요", Theme.Body, Theme.Ink, 24, 154, inner, 36, true);
            void Fact(int index, string icon, string label, string value)
            {
                float y = 194 + index * step;
                Ui.Icon(card, icon, 26, Theme.Muted, 26, y + (step - 26) / 2);
                Ui.Line(card, label, Theme.Body, Theme.Muted, 66, y, 160, step);
                Ui.Line(card, value, Theme.Body, Theme.Ink, 24, y, inner, step, true, TextAnchor.MiddleRight);
            }
            Fact(0, "users", "파트", "4개 모두");
            Fact(1, "star", "평점", song.requiredScore + " 이상");
            Fact(2, "coin", "매출", StudioText.Money(song.requiredRevenue) + " 이상");
            Ui.Line(card, notice ?? "멤버의 랭크를 올리면 평점과 매출이 함께 올라요", Theme.Caption, notice != null ? Theme.Coral : Theme.Muted,
                24, 196 + step * 3, inner, 32);
            if (song.next)
            {
                Main(card, song.genreName + " 만들러 가기", "mic", () => Make(song), w, h);
                return;
            }
            var next = Songs.FirstOrDefault(s => s.next && s.genreId == song.genreId);
            if (next == null) return;
            Main(card, "다음 목표 보기", "pointer", () =>
            {
                chosen = next.id;
                Draw();
            }, w, h);
        }

        private static void Main(Transform card, string caption, string icon, Action click, float w, float h) =>
            Ui.Place(Ui.Button(card, caption, ButtonKind.Primary, caption, icon, null, () => click()), 24, h - 92, w - 48, 72);

        private static Equalizer Bars(Transform parent, int bars, float x, float y, float w, float h)
        {
            var holder = Ui.Isolate(Ui.Place(Ui.Node(parent, "Sound"), x, y, w, h));
            var equalizer = Ui.Fill(Ui.Node(holder, "Equalizer")).gameObject.AddComponent<Equalizer>();
            equalizer.Bars = bars;
            equalizer.color = Theme.Teal;
            equalizer.Playing = true;
            equalizer.raycastTarget = false;
            return equalizer;
        }

        private bool Playing(SongsApi.Song song) => data.currentBgmSongId == song.id && AudioPrefs.Bgm > 0;

        /// <summary>A locked song keeps its title secret.</summary>
        private static string Name(SongsApi.Song song) => song.unlocked ? song.title
            : (song.flagship ? "대표곡" : song.unlockOrder switch { 1 => "첫 번째 곡", 2 => "두 번째 곡", _ => song.unlockOrder + "번째 곡" })
                + (song.next ? " ???" : "");

        private static string Day(string iso)
        {
            if (!DateTimeOffset.TryParse(iso, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var at)) return "";
            var local = at.ToLocalTime();
            return $" · {local.Month}월 {local.Day}일 해금";
        }

        // ---------- actions ----------

        private static void Make(SongsApi.Song song)
        {
            ProductionScreen.RequestedGenre = song.genreId;
            UIRouter.Open("Production");
        }

        private void Replay(SongsApi.Song song) => RewardOverlay.Show(new RewardOverlay.Reward
        {
            SongId = song.id, Title = song.title, GenreName = song.genreName, Flagship = song.flagship, FullMixKey = song.fullMixKey,
            VideoKey = song.rewardVideoKey, Replay = true, IsBgm = data.currentBgmSongId == song.id
        }, Reload);

        /// <summary>The sound changes at once. If the server refuses, the earlier BGM comes back.</summary>
        private void Play(SongsApi.Song song)
        {
            if (saving) return;
            saving = true;
            notice = null;
            long before = data.currentBgmSongId, beforeTrack = data.currentBgmTrackId;
            int mine = version;
            data.currentBgmSongId = song?.id ?? 0;
            data.currentBgmTrackId = 0;
            BgmPlayer.PlayMix(song?.fullMixKey);
            Draw();
            StartCoroutine(SongsApi.SetBgm(song?.id ?? 0, showcase =>
            {
                if (mine != version) return;
                saving = false;
                data = showcase;
                Draw();
            }, error =>
            {
                if (mine != version) return;
                saving = false;
                data.currentBgmSongId = before;
                data.currentBgmTrackId = beforeTrack;
                BgmPlayer.PlayMix(data.CurrentMixKey);
                notice = error.code == "NETWORK" ? "연결이 끊겨 바꾸지 못했어요. 다시 눌러 주세요" : error.message;
                Draw();
            }));
        }
    }
}
