using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Account;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Playback;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.Features.Settings
{
    /// <summary>
    /// Settings (FR-020, SCR-019): effect and BGM volume (saved on the server), Google link for guests, logout.
    /// The Hub HUD's 설정 button opens it with <c>UIRouter.Open("Settings")</c>.
    /// </summary>
    [DisallowMultipleComponent, RequireComponent(typeof(RectTransform))]
    public sealed class SettingsScreen : MonoBehaviour
    {
        private const int Step = 10;

        private ScreenKit kit;
        private ScreenKit.Frame frame;
        private SettingsApi.Values values;
        private Text sfxText, bgmText, notice;
        private int version;
        private bool saving, dirty;

        private void Awake()
        {
            kit = new ScreenKit();
            frame = kit.Page(transform, "설정", "닫기", Close, belowHud: true);
            kit.Button(frame.Footer, "로그아웃", HubWidgets.Control, HubWidgets.Ink, Logout);
        }

        private void OnEnable() => Load();

        private void Load()
        {
            int mine = ++version;
            ScreenKit.Clear(frame.Content);
            kit.Paragraph(frame.Content, "설정을 불러오고 있어요.", 22, HubWidgets.Muted);
            StartCoroutine(SettingsApi.Get(v =>
            {
                if (mine != version) return;
                values = v;
                Build();
            }, error =>
            {
                if (mine != version) return;
                ScreenKit.Clear(frame.Content);
                kit.Paragraph(frame.Content, error.message, 22, HubWidgets.Ink);
                kit.Button(kit.Row(frame.Content, 52), "다시 시도", HubWidgets.Selected, HubWidgets.Accent, Load, 200);
            }));
        }

        private void OnDisable()
        {
            version++;
            StopAllCoroutines();
            saving = false;
        }

        private void Build()
        {
            ScreenKit.Clear(frame.Content);
            kit.Paragraph(frame.Content, "사운드", 24, HubWidgets.Accent);
            sfxText = VolumeRow("효과음", () => Change(-Step, 0), () => Change(Step, 0));
            kit.Paragraph(frame.Content, "BGM", 24, HubWidgets.Accent);
            bgmText = VolumeRow("BGM 볼륨", () => Change(0, -Step), () => Change(0, Step));
            var song = kit.Row(frame.Content, 52);
            kit.Label(song, "현재 곡   " + (string.IsNullOrEmpty(values.currentBgmTitle) ? "기본" : "「" + values.currentBgmTitle + "」"),
                21, HubWidgets.Ink).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            kit.Button(song, "음반 진열장에서 변경", HubWidgets.Control, HubWidgets.Ink, () => UIRouter.Open("Showcase"), 240);
            Show();

            kit.Paragraph(frame.Content, "계정", 24, HubWidgets.Accent);
            if (values.googleLinked)
                kit.Paragraph(frame.Content, "Google 계정과 연결되어 있어요. 다른 기기에서도 Google로 로그인하면 이어서 할 수 있어요.",
                    20, HubWidgets.Ink);
            else
            {
                kit.Paragraph(frame.Content, "로그인 상태   게스트 · 기기를 바꾸면 데이터가 사라질 수 있어요. 기기를 바꾸기 전에 Google과 연동해 두세요.",
                    20, HubWidgets.Ink);
                var row = kit.Row(frame.Content, 52);
                kit.Button(row, GoogleSignIn.Available ? "Google 계정과 연동" : "Google 계정과 연동 (준비 중)", HubWidgets.Selected,
                    HubWidgets.Accent, LinkGoogle);
            }
            notice = kit.Paragraph(frame.Content, "", 20, HubWidgets.Accent);
        }

        private Text VolumeRow(string name, UnityEngine.Events.UnityAction down, UnityEngine.Events.UnityAction up)
        {
            var row = kit.Row(frame.Content, 54);
            kit.Label(row, name, 22, HubWidgets.Ink).gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            kit.Button(row, "−", HubWidgets.Control, HubWidgets.Ink, down, 64);
            var value = kit.Label(row, "", 22, HubWidgets.Accent, TextAnchor.MiddleCenter);
            value.gameObject.AddComponent<LayoutElement>().preferredWidth = 80;
            kit.Button(row, "+", HubWidgets.Control, HubWidgets.Ink, up, 64);
            return value;
        }

        private void Change(int sfx, int bgm)
        {
            if (values == null) return;
            values.sfxVolume = Mathf.Clamp(values.sfxVolume + sfx, 0, 100);
            values.bgmVolume = Mathf.Clamp(values.bgmVolume + bgm, 0, 100);
            AudioPrefs.Set(values.sfxVolume, values.bgmVolume);
            Show();
            dirty = true;
            if (!saving) Save();
        }

        private void Show()
        {
            sfxText.text = values.sfxVolume.ToString();
            bgmText.text = values.bgmVolume.ToString();
        }

        /// <summary>One request at a time; taps during a save are sent right after it.</summary>
        private void Save()
        {
            saving = true;
            dirty = false;
            int mine = version;
            StartCoroutine(SettingsApi.Save(values.sfxVolume, values.bgmVolume, _ =>
            {
                if (mine != version) return;
                saving = false;
                if (dirty) Save();
            }, error =>
            {
                if (mine != version) return;
                saving = false;
                if (notice != null) notice.text = error.message;
            }));
        }

        private void LinkGoogle()
        {
            if (!GoogleSignIn.Available)
            {
                notice.text = "Google 로그인 연결을 준비하고 있어요.";
                return;
            }
            int mine = version;
            GoogleSignIn.RequestIdToken(token => StartCoroutine(AuthApi.LinkGoogle(token, _ =>
            {
                if (mine != version) return;
                GameSession.ForgetGuestKey();
                GameSession.RememberGoogle();
                values.googleLinked = true;
                Build();
                notice.text = "Google 계정과 연결했어요.";
            }, error =>
            {
                if (mine == version) notice.text = error.message;
            })), message =>
            {
                if (mine == version) notice.text = message;
            });
        }

        private void Logout()
        {
            while (UIRouter.Close()) { }
            GameSession.SignOut();
            LoginOverlay.Open();
        }

        private void Close() => UIRouter.Close();
    }
}
