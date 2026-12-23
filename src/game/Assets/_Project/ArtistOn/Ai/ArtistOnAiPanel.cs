#if ARTIST_ON_AI || UNITY_EDITOR
using System;
using MusicTycoon.Core.UI.Kit;
using UnityEngine;
using UnityEngine.UI;

namespace MusicTycoon.ArtistOn.Ai
{
    /// <summary>
    /// The AI manager button and panel for ARTIST ON (AI build only). Its own canvas above the app, so nothing in the app's
    /// screens changes. Opens with the current screen as the entry and sends a fresh snapshot with every question.
    /// </summary>
    internal sealed class ArtistOnAiPanel : MonoBehaviour
    {
        const int MaxChars = 200;
        ArtistOnApp app;
        readonly ArtistOnAiClient client = new ArtistOnAiClient();
        RectTransform root, panel, bubble, actionStrip;
        Rect lastSafe;
        float lastScale;
        int lastWidth, lastHeight;
        float lastKeyboard=-1;
        bool lastPanelOpen;
        bool lastManualZoom;
        InputField input;
        Text answer, remaining, question, status;
        ScrollRect dialogue;
        Button open, send, go, up, down, dismiss;
        Text goLabel, thanks;
        string target, trace;
        bool busy;

#if ARTIST_ON_AI
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Attach()
        {
            if (FindFirstObjectByType<ArtistOnAiPanel>() != null) return;
            var host = new GameObject("ARTIST ON AI", typeof(RectTransform), typeof(Canvas), typeof(GraphicRaycaster));
            DontDestroyOnLoad(host);
            host.AddComponent<ArtistOnAiPanel>();
        }

#endif
        void Start()
        {
            var canvas = GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = 600; // above the app (500)
            var scaler = gameObject.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080, 1920);
            scaler.matchWidthOrHeight = .5f;
            root = Ui.Fill(Ui.Node(transform, "Root"));
            open = Ui.Button(root, "Open AI", ButtonKind.Secondary, "", click: Toggle, width: 120, height: 120);
            var r = (RectTransform)open.transform;
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(1, 0);
            r.anchoredPosition = new Vector2(-32, 220);
            r.sizeDelta = new Vector2(120, 120);
            Avatar(r,13,5,94);
            var badge=Ui.Place(Ui.Shape(r,"AI badge",Shapes.Fill(11),Theme.Amber).rectTransform,30,86,60,29);
            Ui.Fill(Ui.Label(badge,"AI",20,Theme.AmberInk,true,TextAnchor.MiddleCenter).rectTransform);
            BuildPanel();
            panel.gameObject.SetActive(false);
            LateUpdate();
        }

        void LateUpdate()
        {
            if (!app) app = FindFirstObjectByType<ArtistOnApp>();
            bool allowed = app && app.AiButtonVisible;
            if (!allowed && panel.gameObject.activeSelf) panel.gameObject.SetActive(false);
            // 같은 버튼으로 패널을 닫는다.
            bool floating=allowed && !app.AiAlbumHeader;
            if(open.gameObject.activeSelf!=floating)open.gameObject.SetActive(floating);
            if (!allowed) return;
            var safe = Screen.safeArea;
            float scale = Mathf.Max(.01f, root.lossyScale.x);
            bool manualZoom=app.AiManualZoom;
            bool opened=panel.gameObject.activeSelf;
            float keyboard=opened?KeyboardInset():0;
            if(lastSafe==safe && lastWidth==Screen.width && lastHeight==Screen.height &&
                Mathf.Approximately(lastScale,scale) && lastManualZoom==manualZoom &&
                Mathf.Abs(lastKeyboard-keyboard)<1 && lastPanelOpen==opened)return;
            lastManualZoom=manualZoom;
            lastSafe=safe;
            lastScale=scale;
            lastWidth=Screen.width;
            lastHeight=Screen.height;
            lastKeyboard=keyboard;
            lastPanelOpen=opened;
            float right=(Screen.width-safe.xMax)/scale+24;
            float bottom=safe.yMin/scale+(manualZoom || Screen.width>Screen.height?24:220);
            ((RectTransform)open.transform).anchoredPosition=new Vector2(-right,bottom);
            bool typing=keyboard>safe.yMin+12;
            float top=safe.yMax/scale-16;
            float panelBottom=typing?Mathf.Max(safe.yMin,keyboard)/scale+10:
                Mathf.Min(bottom+140,Mathf.Max(safe.yMin/scale+12,top-650));
            float left=Mathf.Max(safe.xMin/scale+16,Screen.width/scale+8-right-1000);
            panel.offsetMin=new Vector2(left,panelBottom);
            panel.offsetMax=new Vector2(8-right,Mathf.Min(panelBottom+900,top));
            float height=Mathf.Max(0,panel.rect.height);
            float composer=typing?76:100, edge=typing?12:30;
            Bottom(input.GetComponent<RectTransform>(),24,edge,-216,composer);
            Right((RectTransform)send.transform,24,edge,172,composer);
            actionStrip.gameObject.SetActive(!typing);
            float replyBottom=typing?composer+edge+12:252;
            float replyTop=typing?120:137;
            bubble.gameObject.SetActive(height>replyTop+replyBottom+44);
            Ui.Fill(bubble,24,replyTop,24,replyBottom);
            // Keep the close control and the composition row even when the keyboard leaves little space.
            if(height<210)
                Right((RectTransform)dismiss.transform,23,edge+composer+6,64,64);
            else
            {
                var closeRect=(RectTransform)dismiss.transform;
                closeRect.anchorMin=closeRect.anchorMax=closeRect.pivot=new Vector2(1,1);
                closeRect.anchoredPosition=new Vector2(-22,-18);
                closeRect.sizeDelta=new Vector2(64,64);
            }
        }

        float KeyboardInset()
        {
            if(!input || (!input.isFocused && !TouchScreenKeyboard.visible))return 0;
            float inset=TouchScreenKeyboard.area.height;
#if UNITY_ANDROID && !UNITY_EDITOR
            try
            {
                using var unity=new AndroidJavaClass("com.unity3d.player.UnityPlayer");
                using var activity=unity.GetStatic<AndroidJavaObject>("currentActivity");
                using var window=activity.Call<AndroidJavaObject>("getWindow");
                using var decor=window.Call<AndroidJavaObject>("getDecorView");
                using var frame=new AndroidJavaObject("android.graphics.Rect");
                decor.Call("getWindowVisibleDisplayFrame",frame);
                int visibleBottom=frame.Get<int>("bottom");
                // When Android resizes the surface itself, the visible frame already covers Screen.height.
                int physicalInset=Mathf.Max(0,Screen.height-visibleBottom);
                if(physicalInset>Screen.height*.10f)inset=Mathf.Max(inset,physicalInset);
            }
            catch(AndroidJavaException) { }
#endif
            return Mathf.Clamp(inset,0,Screen.height);
        }

        static void Avatar(Transform owner,float left,float top,float size)
        {
            var rim=Ui.Place(Ui.Shape(owner,"Manager",Shapes.Fill(22),Theme.Hex(0x4A3634)).rectTransform,left,top,size,size);
            rim.gameObject.AddComponent<Mask>().showMaskGraphic=true;
            ArtistOnApp.StaffPortrait(rim,Resources.Load<Texture2D>(AgencyWorld.Art+"Staff"),0,0,0,size);
            Ui.Fill(Ui.Shape(rim,"Trim",Shapes.Ring(22,2),Theme.AmberTop).rectTransform);
        }

        void Reply(string text,string state)
        {
            answer.text=text;
            status.text=state;
            dialogue.StopMovement();
            answer.rectTransform.anchoredPosition=Vector2.zero;
        }

        void BuildPanel()
        {
            panel = Ui.Card(root, "AI Panel", radius: 24);
            panel.anchorMin = new Vector2(0, 0);
            panel.anchorMax = new Vector2(1, 0);
            panel.pivot = new Vector2(.5f, 0);
            panel.offsetMin = new Vector2(24, 360);
            panel.offsetMax = new Vector2(-24, 360 + 900);
            panel.sizeDelta = new Vector2(-48, 900);
            panel.Find("Face").GetComponent<Image>().raycastTarget=true;
            Avatar(panel,28,22,94);
            Ui.Place(Ui.Label(panel,"매니저",32,Theme.Ink,true).rectTransform,144,24,125,46);
            var chip=Ui.Place(Ui.Shape(panel,"AI badge",Shapes.Fill(10),Theme.TealInk).rectTransform,254,30,58,33);
            Ui.Fill(Ui.Label(chip,"AI",20,Theme.Teal,true,TextAnchor.MiddleCenter).rectTransform);
            status=Ui.Label(panel,"업무 상담",21,Theme.Teal,true);
            Ui.Place(status.rectTransform,144,71,410,38);
            question=Ui.Label(panel,"",22,Theme.AmberTop,true,TextAnchor.MiddleRight);
            var qr=question.rectTransform;
            qr.anchorMin=new Vector2(0,1);qr.anchorMax=Vector2.one;
            qr.offsetMin=new Vector2(345,-116);qr.offsetMax=new Vector2(-32,-66);
            question.verticalOverflow=VerticalWrapMode.Truncate;
            remaining = Ui.Label(panel, "", Theme.Caption, Theme.Muted, align: TextAnchor.MiddleRight);
            var rr = remaining.rectTransform;
            rr.anchorMin = rr.anchorMax = rr.pivot = new Vector2(1, 1);
            rr.anchoredPosition = new Vector2(-100, -24);
            rr.sizeDelta = new Vector2(420, 56);
            bubble=Ui.Fill(Ui.Shape(panel,"Manager reply",Shapes.Fill(22),Theme.Card).rectTransform,28,137,28,260);
            var viewport=Ui.Fill(Ui.Shape(bubble,"Dialogue",null,Color.clear,Image.Type.Simple).rectTransform,26,22,26,22);
            viewport.GetComponent<Image>().raycastTarget=true;
            viewport.gameObject.AddComponent<RectMask2D>();
            dialogue=viewport.gameObject.AddComponent<ScrollRect>();
            dialogue.viewport=viewport;
            dialogue.horizontal=false;
            dialogue.movementType=ScrollRect.MovementType.Clamped;
            dialogue.scrollSensitivity=42;
            answer=Ui.Label(viewport,"",26,Theme.Ink,align:TextAnchor.UpperLeft);
            answer.lineSpacing=1.24f;
            var ar=answer.rectTransform;
            ar.anchorMin=new Vector2(0,1);ar.anchorMax=Vector2.one;ar.pivot=new Vector2(.5f,1);
            ar.sizeDelta=Vector2.zero;
            ar.gameObject.AddComponent<ContentSizeFitter>().verticalFit=ContentSizeFitter.FitMode.PreferredSize;
            dialogue.content=ar;
            Reply("대표님, 어떤 일이 궁금하세요?\n\n다음 곡을 내려면 어떤 파트를 연습해야 할지, 지금 사옥에서 수익을 더 올릴 방법이 있을지 물어보세요.","업무 상담");
            dismiss=Ui.Button(panel,"Close AI",ButtonKind.Secondary,null,"close",click:Toggle,width:64,height:64);
            var closeRect=(RectTransform)dismiss.transform;
            closeRect.anchorMin=closeRect.anchorMax=closeRect.pivot=new Vector2(1,1);
            closeRect.anchoredPosition=new Vector2(-22,-18);
            closeRect.sizeDelta=new Vector2(64,64);
            actionStrip=Ui.Fill(Ui.Node(panel,"Answer actions"));
            go = Ui.Button(actionStrip, "Go", ButtonKind.Secondary, "바로 가기", click: () => { if (target != null) { app?.AiOpen(target); Toggle(); } },
                height: 72);
            goLabel = go.GetComponentInChildren<Text>();
            Bottom((RectTransform)go.transform, 32, 170, 248, 72);
            go.gameObject.SetActive(false);
            up = Ui.Button(actionStrip, "Good", ButtonKind.Secondary, "좋아요", click: () => Rate(1), height: 72);
            down = Ui.Button(actionStrip, "Bad", ButtonKind.Secondary, "아쉬워요", click: () => Rate(-1), height: 72);
            Right((RectTransform)up.transform, 32 + 150 + 12, 170, 150, 72);
            Right((RectTransform)down.transform, 32, 170, 150, 72);
            thanks = Ui.Label(actionStrip, "의견 고마워요", Theme.Caption, Theme.Muted, align: TextAnchor.MiddleRight);
            Right(thanks.rectTransform, 32, 170, 270, 72);
            ShowRating(false);
            var field = Ui.Shape(panel, "Input", null, Theme.Raised, Image.Type.Simple);
            field.raycastTarget = true;
            Bottom(field.rectTransform, 32, 40, -240, 100);
            input = field.gameObject.AddComponent<InputField>();
            input.characterLimit = MaxChars;
            input.lineType = InputField.LineType.SingleLine;
            input.shouldHideMobileInput=true;
            var text = Ui.Label(field.transform, "", Theme.Body, Theme.Ink);
            Ui.Fill(text.rectTransform, 20, 8, 20, 8);
            var hint = Ui.Label(field.transform, "질문을 입력하세요", Theme.Body, Theme.Muted);
            Ui.Fill(hint.rectTransform, 20, 8, 20, 8);
            input.textComponent = text;
            input.placeholder = hint;
            send = Ui.Button(panel, "Send", ButtonKind.Primary, "보내기", click: Send, height: 100);
            var sr = (RectTransform)send.transform;
            sr.anchorMin = sr.anchorMax = sr.pivot = new Vector2(1, 0);
            sr.anchoredPosition = new Vector2(-32, 40);
            sr.sizeDelta = new Vector2(190, 100);
        }

        static void Bottom(RectTransform r, float left, float bottom, float width, float height)
        {
            r.anchorMin = new Vector2(0, 0);
            r.anchorMax = width < 0 ? new Vector2(1, 0) : new Vector2(0, 0);
            r.pivot = new Vector2(0, 0);
            r.anchoredPosition = new Vector2(left, bottom);
            r.sizeDelta = width < 0 ? new Vector2(width - left, height) : new Vector2(width, height);
        }

        static void Right(RectTransform r, float right, float bottom, float width, float height)
        {
            r.anchorMin = r.anchorMax = r.pivot = new Vector2(1, 0);
            r.anchoredPosition = new Vector2(-right, bottom);
            r.sizeDelta = new Vector2(width, height);
        }

        void ShowRating(bool open, bool rated = false)
        {
            up.gameObject.SetActive(open && !rated);
            down.gameObject.SetActive(open && !rated);
            thanks.gameObject.SetActive(rated);
        }

        void Rate(int score)
        {
            if (trace == null) return;
            StartCoroutine(client.Feedback(trace, score));
            trace = null;
            ShowRating(false, true);
        }

#if UNITY_EDITOR
        internal static void Preview(RectTransform parent)
        {
            var host=Ui.Fill(Ui.Node(parent,"Manager preview"));
            var sample=host.gameObject.AddComponent<ArtistOnAiPanel>();
            sample.enabled=false;
            sample.root=host;
            sample.BuildPanel();
            Ui.Fill(sample.panel,24,24,24,24);
            sample.question.text="다음 곡은 어떻게 해금해?";
            sample.Reply("대표님, 첫 발라드는 네 파트가 필요해요.\n\n윤하람은 보컬, 세이지는 피아노, 네이비는 스트링, 플럼은 드럼에 배정해 보세요. 평점 66과 발매 지수 650을 채우면 제작을 시작할 수 있어요.","대표님께 드리는 답변");
            sample.goLabel.text="편성 바로 가기";
            sample.go.gameObject.SetActive(true);
            sample.ShowRating(true);
        }
#endif
        internal static void ToggleFromAlbum()
        {
            var manager=FindFirstObjectByType<ArtistOnAiPanel>();
            if(manager && manager.panel)manager.Toggle();
        }

        void Toggle()
        {
            bool opening=!panel.gameObject.activeSelf;
            if(!opening)input.DeactivateInputField();
            panel.gameObject.SetActive(opening);
            if(opening)ShowRemaining();
            lastKeyboard=-1;
        }

        void ShowRemaining() =>
            remaining.text = client.Remaining >= 0 ? $"오늘 남은 질문 {client.Remaining}개" : "";

        void Send()
        {
            string message = (input.text ?? "").Trim();
            if (busy || message.Length == 0) return;
            input.DeactivateInputField();
            app ??= FindFirstObjectByType<ArtistOnApp>();
            var agency = app?.AiAgency;
            string snapshot = null;
            try
            {
                if (agency != null) snapshot = AiSnapshot.Build(agency, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            }
            catch (Exception e)
            {
                Debug.LogException(e); // a broken snapshot still lets rule questions through
            }
            busy = true;
            send.interactable = false;
            question.text=message.Length>21?message.Substring(0,20)+"…":message;
            Reply("대표님, 잠시만요. 지금 상황을 확인해 볼게요.","답변 준비 중");
            go.gameObject.SetActive(false);
            ShowRating(false);
            StartCoroutine(client.Ask(message, app?.AiPage ?? "", snapshot, (reply, error) =>
            {
                busy = false;
                send.interactable = true;
                if (error != null) { Reply(error,"연결을 확인해 주세요"); return; }
                input.text = "";
                Reply(reply.answer,"대표님께 드리는 답변");
                trace = reply.outcome == "answered" && !string.IsNullOrEmpty(reply.traceId) ? reply.traceId : null;
                ShowRating(trace != null);
                target = reply.action != null && !string.IsNullOrEmpty(reply.action.target) ? reply.action.target : null;
                if (target != null)
                {
                    goLabel.text = string.IsNullOrEmpty(reply.action.label) ? "바로 가기" : reply.action.label;
                    go.gameObject.SetActive(true);
                }
                ShowRemaining();
            }));
        }
    }
}
#endif
