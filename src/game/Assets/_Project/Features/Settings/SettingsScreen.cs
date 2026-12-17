using System;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Account;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Playback;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Settings
{
    /// <summary>
    /// Settings (FR-020, SCR-019): music and effect volume (saved on the server), the current BGM, the Google link for
    /// guests and logout. The Hub HUD's 설정 button opens it with <c>UIRouter.Open("Settings")</c>.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(RectTransform))]
    public sealed class SettingsScreen : MonoBehaviour
    {
        [Serializable] private sealed class Hud { public string agencyName; }

        private const float SaveDelay = .5f, RetryDelay = 5;

        private KitPage page;
        private KitSheet sheet;
        private SettingsApi.Values values;
        private string agency, failure, accountNote, soundNote;
        private bool failed, saving, dirty, linking, accountBad;
        private Text soundText;
        private float saveAt;
        private int heardSfx;
        private int version;

        private void Awake() => page = new KitPage(transform, HubRoomId.Lounge);

        private void OnEnable() => Load();

        private void OnDisable()
        {
            version++;
            StopAllCoroutines();
            CloseSheet();
            saving = linking = false;
            if (!dirty || !GameSession.IsLoggedIn) return;
            // Left within half a second of the last change: the Hub, which stays, sends it.
            dirty = false;
            var hub = FindAnyObjectByType<AgencyHub>();
            if (hub != null) hub.StartCoroutine(SettingsApi.Save(values.sfxVolume, values.bgmVolume, _ => { }, _ => { }));
        }

        private void Update()
        {
            if (page.Resized())
            {
                Draw();
                if (sheet != null) AskLogout(false);
            }
            sheet?.Tick();
            if (dirty && !saving && Time.unscaledTime >= saveAt) Save();
        }

        private void Load()
        {
            int mine = ++version;
            failed = false;
            accountNote = soundNote = null;
            Draw();
            StartCoroutine(SettingsApi.Get(v =>
            {
                if (mine != version) return;
                values = v;
                heardSfx = v.sfxVolume;
                Draw();
            }, error =>
            {
                if (mine != version) return;
                failed = true;
                failure = error.code == "NETWORK" ? "인터넷 연결을 확인하고 다시 시도해 주세요." : error.message;
                Draw();
            }));
            StartCoroutine(ApiClient.Get<Hud>("api/v1/hub/hud", hud =>
            {
                if (mine != version || string.IsNullOrEmpty(hud.agencyName) || hud.agencyName == agency) return;
                agency = hud.agencyName;
                if (values != null && !failed) Draw();
            }, _ => { }));
        }

        // ---------- drawing ----------

        private void Draw()
        {
            var body = page.Clear("설정", .82f);
            soundText = null;
            if (failed)
            {
                page.Message("alert", "설정을 불러오지 못했어요", failure, "다시 시도", "replay", Load);
                // Logging out needs no answer from the server.
                Logout(body, page.Width - 20 - 130, page.Height - 76);
                return;
            }
            if (values == null) return;
            float top = page.Top, bottom = page.Height - 20;
            if (page.Tall)
            {
                float w = page.Width - 40;
                Sound(20, top, w, 346);
                Account(20, top + 362, w, values.googleLinked || !GoogleSignIn.Available ? 312 : 388);
                return;
            }
            float half = (page.Width - 56) / 2;
            Sound(20, top, half, bottom - top);
            Account(36 + half, top, half, bottom - top);
        }

        private Transform Panel(string icon, string title, float x, float y, float w, float h)
        {
            var card = Ui.Place(Ui.Card(page.Body, title), x, y, w, h);
            Ui.Icon(card, icon, 28, Theme.Teal, 24, 24);
            Ui.Line(card, title, Theme.Title, Theme.Ink, 64, 18, w - 90, 40, true);
            return card;
        }

        private void Sound(float x, float y, float w, float h)
        {
            var card = Panel("volume", "소리", x, y, w, h);
            Volume(card, "music", "음악", 64, w, values.bgmVolume, v => values.bgmVolume = v);
            Volume(card, "pointer", "효과음", 136, w, values.sfxVolume, v => values.sfxVolume = v);
            Ui.Place(Ui.Shape(card, "Rule", null, Theme.Line, Image.Type.Simple), 24, 218, w - 48, 2);
            bool none = string.IsNullOrEmpty(values.currentBgmTitle);
            Ui.Place(Ui.Record(card, 64, none ? Theme.Disabled : Theme.Teal), 24, 236, 64, 64);
            Ui.Line(card, "지금 흐르는 곡", Theme.Caption, Theme.Muted, 104, 234, w - 280, 30);
            Ui.Shrink(Ui.Line(card, none ? "기본 음악" : values.currentBgmTitle, Theme.Body, Theme.Ink, 104, 264, w - 284, 36, true), 16);
            Ui.Place(Ui.Button(card, "바꾸기", ButtonKind.Secondary, none ? "고르기" : "바꾸기", "disc", null, () => UIRouter.Open("Showcase")),
                w - 24 - 152, 232, 152, 72);
            soundText = Ui.Line(card, soundNote ?? "", Theme.Caption, Theme.Coral, 24, 308, w - 48, 30);
        }

        private void Volume(Transform card, string icon, string label, float y, float w, int value, Action<int> set)
        {
            Ui.Icon(card, icon, 28, Theme.Muted, 26, y + 22);
            Ui.Line(card, label, Theme.Body, Theme.Ink, 68, y, 90, 72);
            var number = Ui.Line(card, value.ToString(), Theme.Body, Theme.Ink, w - 84, y, 60, 72, true, TextAnchor.MiddleRight);
            Ui.Place(Ui.Slider(card, label + " 크기", value, v =>
            {
                set(v);
                number.text = v.ToString();
                AudioPrefs.Set(values.sfxVolume, values.bgmVolume); // heard while dragging
                dirty = true;
                saveAt = Time.unscaledTime + SaveDelay;
            }), 150, y, w - 150 - 92, 72);
        }

        private void Account(float x, float y, float w, float h)
        {
            var card = Panel("user", "계정", x, y, w, h);
            var box = Ui.Shape(card, "Player", Shapes.Fill(14), Theme.Alpha(Theme.Bg, .7f)).rectTransform;
            Ui.Place(box, 24, 72, w - 48, 88);
            Ui.Place(Ui.Shape(box, "Icon face", Shapes.Fill(12), Theme.Raised), 16, 14, 60, 60);
            Ui.Icon(box, "disc", 32, Theme.Amber, 30, 28);
            Ui.Shrink(Ui.Line(box, agency ?? "내 기획사", Theme.Body, Theme.Ink, 92, 10, w - 160, 36, true), 16);
            Ui.Line(box, GameSession.Offline ? "오프라인 · 기기에 저장" :
                values.googleLinked ? "Google 계정과 연결됨" : "게스트로 플레이 중", Theme.Caption, Theme.Muted, 92, 46, w - 160, 30);

            bool google = GoogleSignIn.Available;
            string note = accountNote ?? (values.googleLinked ? "다른 기기에서도 Google로 이어서 할 수 있어요"
                : google ? "기기를 바꾸면 기록이 사라져요. Google과 연동해 두세요" : "기기를 바꾸거나 앱을 지우면 기록이 사라져요");
            bool bad = accountNote != null ? accountBad : !values.googleLinked;
            Color color = bad ? Theme.Coral : Theme.Teal;
            Ui.Icon(card, bad ? "alert" : "check", 24, color, 26, 176);
            Ui.Line(card, note, Theme.Caption, color, 60, 164, w - 84, 48);
            if (!values.googleLinked && google)
            {
                var link = Ui.Button(card, "Google 계정과 연동", ButtonKind.Primary, linking ? "연결하는 중" : "Google 계정과 연동", "link",
                    null, LinkGoogle);
                link.interactable = !linking;
                Ui.Place(link, 24, 222, w - 48, 72);
            }
            Ui.Line(card, "v" + Application.version, Theme.Caption, Theme.Disabled, 26, h - 76, 200, 56);
            Logout(card, w - 24 - 130, h - 76);
        }

        private void Logout(Transform parent, float x, float y)
        {
            var button = Ui.Button(parent, "로그아웃", ButtonKind.Quiet, GameSession.Offline ? "타이틀로" : "로그아웃", null, null, () => AskLogout(true));
            button.GetComponentInChildren<Text>().fontSize = Theme.Caption;
            Ui.Place(button, x, y, 130, 56);
        }

        // ---------- volume ----------

        private void Save()
        {
            saving = true;
            dirty = false;
            if (values.sfxVolume != heardSfx) Sfx.Play("button"); // lets the player hear the new size
            heardSfx = values.sfxVolume;
            int mine = version;
            StartCoroutine(SettingsApi.Save(values.sfxVolume, values.bgmVolume, _ =>
            {
                if (mine != version) return;
                saving = false;
                SoundNote("");
            }, _ =>
            {
                if (mine != version) return;
                saving = false;
                dirty = true;
                saveAt = Time.unscaledTime + RetryDelay;
                SoundNote("저장하지 못했어요. 잠시 뒤 다시 시도할게요");
            }));
        }

        /// <summary>Changes one line only: redrawing would take the slider out of the player's fingers.</summary>
        private void SoundNote(string note)
        {
            soundNote = note;
            if (soundText != null) soundText.text = note;
        }

        // ---------- account ----------

        private void LinkGoogle()
        {
            if (linking) return;
            int mine = version;
            linking = true;
            accountNote = null;
            Draw();
            void End(string note)
            {
                if (mine != version) return;
                (linking, accountNote, accountBad) = (false, note, note != null);
                Draw();
            }
            GoogleSignIn.RequestIdToken(token => StartCoroutine(AuthApi.LinkGoogle(token, _ =>
            {
                // Even when the screen closed meanwhile: the guest key no longer works.
                GameSession.ForgetGuestKey();
                GameSession.RememberGoogle();
                values.googleLinked = true;
                End(null);
            }, error => End(error.message))), End);
        }

        private void AskLogout(bool animate)
        {
            CloseSheet();
            sheet = new KitSheet("Logout", this, 618, 296, true, CloseSheet, animate);
            float w = sheet.Width - 56;
            bool linked = values != null && values.googleLinked;
            Ui.Line(sheet.Panel, GameSession.Offline ? "타이틀로 돌아갈까요?" : "로그아웃할까요?", Theme.Heading, Theme.Ink, 28, 24, w, 46, true);
            Ui.Line(sheet.Panel, linked ? "같은 Google 계정으로 다시 들어오면\n지금 기록 그대로 이어서 할 수 있어요."
                : "이 기기에서는 다시 이어 할 수 있어요.\n앱을 지우거나 기기를 바꾸면 기록이 사라져요.", Theme.Body, Theme.Muted, 28, 78, w, 80);
            var leave = Ui.Button(sheet.Panel, "로그아웃 확정", ButtonKind.Secondary, GameSession.Offline ? "돌아가기" : "로그아웃", null, null, () =>
            {
                UIRouter.CloseAll();
                GameSession.SignOut();
                LoginOverlay.Open();
            });
            leave.GetComponentInChildren<Text>().color = Theme.Coral;
            Ui.Place(leave, 28, 184, 170, 72);
            Ui.Place(Ui.Button(sheet.Panel, "계속 플레이", ButtonKind.Primary, "계속 플레이", "play", null, CloseSheet), 210, 184, w - 182, 72);
        }

        private void CloseSheet()
        {
            sheet?.Close();
            sheet = null;
        }
    }
}
