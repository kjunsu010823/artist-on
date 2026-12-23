using System;
using System.Globalization;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Playback;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace MusicTycoon.Features.Hub
{
    /// <summary>One persistent row inside the hub's safe area. No navigation or requests live here.</summary>
    internal sealed class HubHeader
    {
        private const float Side = 64, Inset = 20, Step = 76;
        private const double CountSeconds = .4;
        private readonly RectTransform root, agency, emblem, progress, money, coin, mail, alerts, settings;
        private const string ConnectionLostText = "연결이 끊겼어요. 다시 연결하고 있어요";
        private readonly Text agencyName, level, title, balance, mailCount, unreadCount, disconnected;
        private Text localRate;
        internal void ShowIncome(string label,Color tint)
        {
            if(localRate==null)return;
            if(localRate.text!=label)
            {
                localRate.text=label;
                ArrangeWallet();
            }
            localRate.color=tint;
        }

        private readonly RectTransform earned, warning;
        private readonly Image settingsIcon;
        private readonly Sprite preferences, login;
        private float width;
        private bool wide, atHome, local, localHome;
        private string currentTitle;
        private long? target;
        private long start, shown;
        private double changedAt;
        internal RectTransform Back { get; }

        // The standalone hub has a local roster and ledger, without a server connection.
        internal void BindLocal(Texture portrait, UnityAction openLedger, bool locked, bool floating=false)
        {
            local = true;
            localHome = floating;
            if(floating)root.Find("HUD background").gameObject.SetActive(false);
            if(!locked)
            {
                localRate=Ui.Shrink(Ui.Label(money,"",19,Theme.Teal,true,TextAnchor.MiddleCenter),18);
                localRate.name="Net per minute";
            }
            mail.gameObject.SetActive(localHome);
            settings.gameObject.SetActive(localHome);
            alerts.gameObject.SetActive(!localHome);
            if(localHome)
            {
                Ui.Place(mail,width-Inset-Side-Step,10,Side,Side);
                Ui.Place(settings,width-Inset-Side,10,Side,Side);
            }
            else Ui.Place(alerts,width-Inset-Side,10,Side,Side);
            ArrangeWallet();
            if (portrait != null)
            {
                emblem.GetChild(0).gameObject.SetActive(false);
                var photo = Ui.Node(emblem, "Profile").gameObject.AddComponent<RawImage>();
                photo.texture = portrait;
                photo.raycastTarget = false;
                float size = Mathf.Min(1, (float)portrait.width / portrait.height);
                photo.uvRect = new Rect(0, 1-size, 1, size);
                Ui.Fill(photo.rectTransform, 2, 2, 2, 2);
            }
            Ui.Touch(money, openLedger);
            if (!locked) return;
            var group = root.gameObject.AddComponent<CanvasGroup>();
            group.interactable = false;
            group.blocksRaycasts = false;
            group.alpha = .68f;
        }

        internal HubHeader(RectTransform safe, UnityAction openAgency, UnityAction onBack, UnityAction openMail,
            UnityAction openNotifications, UnityAction openSettings)
        {
            root = Ui.Node(safe, "Agency HUD");
            var backdrop = Ui.Shape(root, "HUD background", null, Theme.Alpha(Theme.Bg, .88f), Image.Type.Simple);
            Ui.Fill(backdrop.rectTransform);

            agency = Ui.Card(root, "Hub home");
            Ui.Touch(agency, openAgency).GetComponent<Image>().raycastPadding = new Vector4(0, -7, 0, -7);
            emblem = Ui.Shape(agency, "Agency emblem", Shapes.Fill(12), Theme.Hex(0x554567)).rectTransform;
            Ui.Fill(Ui.Icon(emblem, "disc", 32, Theme.Ink).rectTransform, 10, 10, 10, 10);
            agencyName = Ui.Label(agency, "", Theme.Caption, Theme.Ink, true);
            agencyName.name = "Agency name";
            level = Ui.Label(agency, "", Theme.Caption, Theme.Amber, true, TextAnchor.MiddleRight);
            level.name = "Agency level";
            progress = Ui.Shape(agency, "Experience", Shapes.Fill(4), Theme.Track).rectTransform;
            earned = Ui.Fill(Ui.Shape(progress, "Earned", Shapes.Fill(4), Theme.Amber).rectTransform);

            Back = IconButton("뒤로", "back", onBack);
            title = Ui.Label(root, "", Theme.Heading, Theme.Ink, true);
            title.name = "HUD title";

            money = Ui.Node(root, "Wallet");
            Ui.Fill(Ui.Shape(money, "Pill", Shapes.Fill(32), Theme.Alpha(Theme.Bg, .92f)).rectTransform);
            Ui.Fill(Ui.Shape(money, "Rim", Shapes.Ring(32, 1.5f), Theme.Alpha(Theme.Amber, .42f)).rectTransform);
            coin = Ui.Shape(money, "Gold", Shapes.Circle, Theme.Amber, Image.Type.Simple).rectTransform;
            Ui.Fill(Ui.Icon(coin, "coin", 26, Theme.AmberInk).rectTransform, 3, 3, 3, 3);
            balance = Ui.Shrink(Ui.Label(money, "—", Theme.Title, Theme.Ink, true, TextAnchor.MiddleCenter), Theme.Caption);
            balance.name = "Balance";
            balance.horizontalOverflow = HorizontalWrapMode.Overflow;

            mail = IconButton("Mail", "mail", openMail);
            mailCount = Badge(mail, "Mail count");
            alerts = IconButton("Notifications", "bell", openNotifications);
            unreadCount = Badge(alerts, "Notification count");
            settings = IconButton("Settings", "settings", openSettings);
            // Icon centers are 76 units apart. Expand the outside edges so all three 82-unit hits meet without overlapping.
            mail.GetComponent<Image>().raycastPadding = new Vector4(-15, -9, -3, -9);
            settings.GetComponent<Image>().raycastPadding = new Vector4(-3, -9, -15, -9);
            settingsIcon = settings.GetComponentInChildren<LayoutElement>(true).GetComponent<Image>();
            preferences = settingsIcon.sprite;
            login = Resources.Load<Sprite>("Icons/ic_user");

            warning = Ui.Shape(root, "Connection banner", Shapes.Fill(10), Theme.Alpha(Theme.Bg, .96f)).rectTransform;
            disconnected = Ui.Shrink(Ui.Label(warning, ConnectionLostText, Theme.Caption, Theme.Coral,
                true, TextAnchor.MiddleCenter), 16);
            disconnected.name = "Connection warning";
            Ui.Fill(disconnected.rectTransform);
            warning.gameObject.SetActive(false);
        }

        private RectTransform IconButton(string name, string icon, UnityAction pressed)
        {
            var button = Ui.Button(root, name, ButtonKind.Secondary, null, icon, click: pressed, width: Side, height: Side);
            button.GetComponent<Image>().raycastPadding = new Vector4(-9, -9, -9, -9);
            var layout = button.GetComponentInChildren<LayoutElement>(true);
            layout.minWidth = layout.preferredWidth = 32;
            ((RectTransform)layout.transform).sizeDelta = new Vector2(32, 32);
            return (RectTransform)button.transform;
        }

        private static Text Badge(RectTransform parent, string name)
        {
            var badge = Ui.Shape(parent, "Badge", Shapes.Fill(13), Theme.Alert).rectTransform;
            var count = Ui.Label(badge, "", 18, Color.white, true, TextAnchor.MiddleCenter);
            count.name = name;
            Ui.Fill(count.rectTransform);
            return count;
        }

        private static void ShowCount(Text count, long value)
        {
            var badge = (RectTransform)count.transform.parent;
            badge.gameObject.SetActive(value > 0);
            count.text = value > 99 ? "99+" : value > 0 ? value.ToString() : "";
            float w = value > 99 ? 42 : value > 9 ? 32 : 26;
            Ui.Place(badge, Side + 8 - w, -7, w, 26);
        }

        internal void Refresh(HubHudSnapshot? state, bool preview, bool lost)
        {
            settingsIcon.sprite = preview ? login : preferences;
            warning.gameObject.SetActive(lost);
            // Maintenance shows the operator's text and end time; anything else is a lost connection (QA-D-008).
            string maintenance = HubHudState.Maintenance;
            bool down = string.IsNullOrWhiteSpace(maintenance);
            disconnected.text = down ? ConnectionLostText : maintenance;
            disconnected.color = down ? Theme.Coral : Theme.Amber;
            ShowCount(mailCount, (state?.UnclaimedMail ?? 0) + (localHome ? state?.Notifications ?? 0 : 0));
            ShowCount(unreadCount, state?.Notifications ?? 0);
            SetBalance(state?.Balance);
            if (state is { HasAgency: true } data)
            {
                level.text = local ? new[] {"C 랭크","B 랭크","A 랭크","S 랭크"}[Mathf.Clamp(data.AgencyLevel-1,0,3)] : "Lv." + data.AgencyLevel;
                earned.anchorMax = new Vector2(data.LevelProgress, 1);
                earned.gameObject.SetActive(data.LevelProgress > 0);
            }
            UpdateAgency(state);
        }

        private void SetBalance(long? value)
        {
            if (target == value) return;
            bool initial = !target.HasValue;
            target = value;
            if (value == null) balance.text = "—";
            else if (initial) ShowBalance(value.Value);
            else
            {
                start = shown;
                changedAt = Time.unscaledTimeAsDouble;
                Sfx.Play("coin_gain");
            }
            ArrangeWallet();
        }

        internal void Tick()
        {
            if (target == null || shown == target) return;
            double fraction = (Time.unscaledTimeAsDouble - changedAt) / CountSeconds;
            long next = fraction >= 1 ? target.Value :
                start + (long)Math.Round((target.Value - start) * fraction);
            if (next != shown) ShowBalance(next);
        }

        private void ShowBalance(long value)
        {
            shown = value;
            balance.text = Format(value);
        }

        private static string Format(long value) => value.ToString("N0", CultureInfo.InvariantCulture);

        private void ArrangeWallet()
        {
            if (width <= 0) return;
            float right = width - Inset - (localHome ? 2 : local ? 1 : 3) * Step;
            int chars = Math.Max(balance.text.Length, Format(target ?? 0).Length);
            float w = Mathf.Min(Mathf.Max(127, 62 + chars * 14), Mathf.Max(100, right - 204));
            if(localRate!=null)
            {
                // A recording assignment can change the number of digits independently of wallet balance.
                localRate.fontSize=19;
                w=Mathf.Clamp(Mathf.Max(w,localRate.preferredWidth+20),238,304);
                Ui.Place(money,right-w,5,w,74);
                Ui.Place(coin,17,11,28,28);
                Ui.Place(balance,50,4,w-71,39);
                Ui.Place(localRate,10,39,w-20,30);
                Ui.FitAmount(localRate,19);
            }
            else
            {
                Ui.Place(money, right - w, 10, w, Side);
                Ui.Place(coin, 13, 16, 32, 32);
                Ui.Place(balance, 49, 0, w - 60, Side);
            }
            float left = right - w - 12;
            Ui.Place(title, 96, 10, left - 96, Side);
            if (!string.IsNullOrEmpty(currentTitle)) Fit(title, currentTitle);
            float cardWidth = Mathf.Min(local ? (wide ? 312 : 259) : (wide ? 244 : 206), left - Inset);
            Ui.Place(agency, Inset, 8, cardWidth, 68);
            bool showIcon = cardWidth >= (local?250:186);
            emblem.gameObject.SetActive(showIcon);
            Ui.Place(emblem,8,local?12:8,local?44:52,local?44:52);
            float x = showIcon ? (local?60:70) : 12;
            if(local)
            {
                Ui.Place(agencyName,x,3,cardWidth-x-10,34);
                Ui.Place(level,x,36,72,27);
                level.alignment=TextAnchor.MiddleLeft;
                Ui.Place(progress,x+78,46,Mathf.Max(8,cardWidth-x-88),8);
            }
            else
            {
                Ui.Place(agencyName,x,8,cardWidth-x-60,36);
                Ui.Place(level,cardWidth-59,8,49,36);
                Ui.Place(progress,x,49,cardWidth-x-12,8);
            }
        }

        private void UpdateAgency(HubHudSnapshot? state)
        {
            bool show = atHome && state is { HasAgency: true };
            agency.gameObject.SetActive(show);
            if (show)
            {
                agencyName.fontSize=Theme.Caption;
                if(local)
                {
                    agencyName.text=state.Value.AgencyName;
                    while(agencyName.fontSize>15 && agencyName.preferredWidth>agencyName.rectTransform.rect.width-2)
                        agencyName.fontSize--;
                }
                Fit(agencyName,state.Value.AgencyName);
            }
        }

        // User-chosen names can be twelve Hangul characters. Keep the level and wallet legible.
        private static void Fit(Text label, string copy)
        {
            label.horizontalOverflow = HorizontalWrapMode.Overflow;
            label.text = copy;
            int n = copy.Length;
            while (n > 0 && label.preferredWidth > label.rectTransform.rect.width - 2)
                label.text = copy.Substring(0, --n) + "…";
        }

        internal void Navigate(string heading)
        {
            atHome = string.IsNullOrEmpty(heading);
            Back.gameObject.SetActive(!atHome);
            title.gameObject.SetActive(!atHome);
            currentTitle = atHome ? null : heading;
            if (currentTitle != null) Fit(title, currentTitle);
            UpdateAgency(HubHudState.Current);
        }

        internal void Arrange(float w, bool landscape)
        {
            width = w;
            wide = landscape;
            Ui.Place(root, 0, 0, w, Theme.Hud);
            Ui.Place(Back, Inset, 10, Side, Side);
            title.fontSize = wide ? Theme.Heading : Theme.Title;
            Ui.Place(mail, w - Inset - Side - 2 * Step, 10, Side, Side);
            Ui.Place(alerts, w - Inset - Side - Step, 10, Side, Side);
            Ui.Place(settings, w - Inset - Side, 10, Side, Side);
            float banner = Mathf.Min(w - Inset * 2, 390);
            Ui.Place(warning, (w - banner) / 2, Theme.Hud, banner, 32);
            ArrangeWallet();
        }
    }
}
