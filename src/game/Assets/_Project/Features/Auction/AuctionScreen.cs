using System;
using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Core.UI.Kit;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Auction.AuctionApi;

namespace MusicTycoon.Features.Auction
{
    [DisallowMultipleComponent]
    public sealed class AuctionScreen : MonoBehaviour
    {
        private AuctionView view;
        private RectTransform page, dialog;
        private Board board;
        private Lot offered, retryOffer;
        private Vector2 lastSize;
        private string notice;
        private bool reading, sending, dirty, results, showingRefunds, revised;
        private double receivedAt, hideAt, retryAt;
        // With no board (maintenance, lost connection) the screen reads again on its own (QA-D-009).
        private const double RetrySeconds = 5;
        private int elapsed;

        private bool Interactive => !sending && board != null && dialog == null;
        private static double Now => Time.realtimeSinceStartupAsDouble;
        private int Remaining => Math.Max(0, board.remainingSeconds - (int)(Now - receivedAt));

        private void Awake()
        {
            var background = Ui.Fill(Ui.Node(transform, "Auction board"));
            var room = background.gameObject.AddComponent<Picture>();
            room.Texture = RoomBackground.Load(HubRoomId.Office)?.GetTexture(HubFacilityLevels.GetLevel(HubRoomId.Office));
            room.Radius = 0;
            room.FocusY = .6f;
            room.raycastTarget = true;
            Ui.Fill(Ui.Shape(background, "Shade", null, Theme.Alpha(Theme.Bg, .8f), Image.Type.Simple).rectTransform);
            Ui.Fill(Ui.Shape(background, "Tint", null, Theme.Alpha(Theme.TealInk, .4f), Image.Type.Simple).rectTransform);
            page = Ui.Node(background, "Auction page");
            page.gameObject.AddComponent<SafePage>().BelowHud = true;
            view = new AuctionView(page, Refresh, Holding, Refunds, ToggleResults, Confirm);
        }

        private void OnEnable()
        {
            HubReadClient.SessionChanged += ResetSession;
            ResetSession();
        }

        private void OnDisable()
        {
            HubReadClient.SessionChanged -= ResetSession;
            StopAllCoroutines();
            CloseDialog();
        }

        private void ResetSession()
        {
            StopAllCoroutines();
            CloseDialog();
            sending = reading = results = false;
            board = null;
            retryOffer = null;
            notice = null;
            Refresh();
        }

        private void OnApplicationPause(bool paused)
        {
            // A suspended app may have missed an outbid, extension or even an entire round.
            if (!paused && isActiveAndEnabled && !sending) ResetSession();
        }

        private void Refresh()
        {
            if (reading || sending) return;
            if (!GameSession.HasAgency)
            {
                Failed(new ApiError { message = "기획사에 로그인해 주세요." });
                return;
            }
            reading = true;
            if (board == null)
            {
                dirty = true;
                // Keep the last reason (for example the maintenance text) on screen while reading again.
                notice ??= "경매 정보를 확인하고 있어요.";
            }
            StartCoroutine(AuctionApi.Get(data => Receive(data, null), Failed));
        }

        private void Failed(ApiError error)
        {
            bool reconcile = sending && GameSession.HasAgency && isActiveAndEnabled;
            retryOffer = null;
            notice = error?.message ?? "경매 정보를 확인하지 못했어요.";
            hideAt = Now + 5;
            if (reconcile)
            {
                // Read once after an uncertain write. Never resend a bid or a refund request.
                reading = true;
                StartCoroutine(AuctionApi.Get(data => Receive(data, notice), ReadFailed));
                return;
            }
            CloseDialog();
            board = null;
            sending = reading = false;
            dirty = true;
            retryAt = Now + RetrySeconds;
            FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
        }

        private void ReadFailed(ApiError error)
        {
            sending = false;
            Failed(error);
        }

        private void Receive(Board data, string message)
        {
            if (data == null || !data.Valid)
            {
                ReadFailed(new ApiError { message = "경매 정보를 확인하지 못했어요." });
                return;
            }

            var old = board;
            bool changed = !data.SameContent(old);
            bool newRound = old == null || data.roundId != old.roundId || data.status != old.status;
            Lot update = null;
            bool priceChanged = false;
            var pending = offered ?? retryOffer;
            if (!newRound && data.Open && pending != null && (changed || retryOffer != null))
            {
                var latest = Array.Find(data.lots, item => item.id == pending.id);
                priceChanged = latest != null && (latest.version != pending.version ||
                    latest.minimumBid != pending.minimumBid || latest.currentPrice != pending.currentPrice);
                if (latest == null || !latest.CanBid && (latest.minimumBid - latest.Held <= data.currency ||
                    data.ownedCount == 0 || data.ownedCount >= data.capacity || data.held > 0 && !latest.mine))
                    CloseDialog();
                else if (retryOffer != null || priceChanged || data.currency != old.currency || !latest.CanBid)
                {
                    update = latest;
                    CloseDialog();
                }
            }
            else if (sending || newRound || retryOffer != null || dialog != null && offered == null &&
                (showingRefunds ? !data.SameRefunds(old) : data.held != old.held)) CloseDialog();
            retryOffer = null;
            if (newRound)
            {
                // Returning bidders should land on the outcome, including from the away summary.
                results = !data.Open && data.lots.Length > 0 &&
                    (old?.Open == true || Array.Exists(data.lots, l => l.mine || l.outbid));
                notice = null;
                if (results && old?.Open == true)
                {
                    var winner = Array.Find(data.lots, l => l.mine);
                    message = winner == null ? "경매가 끝났어요" : $"경매가 끝났어요 · {winner.name} 낙찰!";
                }
                else if (old != null && data.Open) message = "새 경매가 열렸어요.";
            }
            else if (data.Open && old.ActiveIndex != data.ActiveIndex)
            {
                var previous = data.lots[old.ActiveIndex];
                string outcome = previous.status == "UNSOLD" ? "유찰" : previous.mine ? "낙찰 성공" : "낙찰";
                message = $"{previous.name} {outcome} · {data.lots[data.ActiveIndex].name} 입찰 시작";
            }
            else if (old.held > 0 && data.held == 0)
                message = data.budgetRequired?"더 높은 입찰이 나왔어요. 예산으로 반환됐어요.":"더 높은 입찰이 나왔어요. 반환 우편을 확인해 주세요.";
            else if (message == null && data.extendCount > old.extendCount)
                message = data.rollingMode?"새 입찰로 20초가 초기화됐어요.":"마감이 연장됐어요. 남은 시간을 확인해 주세요.";

            if (message != null)
            {
                notice = message;
                hideAt = Now + 5;
            }
            if (changed || sending) FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
            dirty |= changed || sending || message != null;
            sending = reading = false;
            if (changed) view.Changed(old, data);
            board = data;
            receivedAt = Now;
            elapsed = -1;
            if (update != null && Remaining > 0) ShowBid(update, priceChanged);
        }

        private void ToggleResults()
        {
            if (!Interactive || board.Open) return;
            results = !results;
            dirty = true;
        }

        private void CloseDialog()
        {
            if (dialog != null)
            {
                dialog.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(dialog.gameObject);
                else DestroyImmediate(dialog.gameObject);
            }
            dialog = null;
            offered = null;
            showingRefunds = false;
        }

        private void Holding()
        {
            if (!Interactive || board.held <= 0) return;
            var lot = Array.Find(board.lots, l => l.mine);
            if (lot != null) dialog = view.Holding(lot, CloseDialog);
        }

        private void Refunds()
        {
            if (!Interactive || board.refunds.Length == 0) return;
            showingRefunds = true;
            dialog = view.Refunds(board.refunds, CloseDialog, ClaimRefund);
        }

        private void ClaimRefund(Refund item)
        {
            if (sending || dialog == null || !Array.Exists(board.refunds, r => r.mailId == item.mailId)) return;
            BeginSend("반환금을 받고 있어요.");
            StartCoroutine(Write(null, 0, item));
        }

        private void Confirm(int index)
        {
            if (!Interactive || dirty || !board.Open || Remaining == 0 || !board.lots[index].CanBid) return;
            ShowBid(board.lots[index], false);
        }

        private void ShowBid(Lot lot, bool changed, long amount = 0)
        {
            offered = lot;
            revised = changed;
            dialog = view.Confirm(lot, board.currency, Remaining, changed, CloseDialog, Submit, amount,board.rollingMode);
        }

        private void Submit(long amount)
        {
            if (sending || dialog == null || offered == null || !offered.CanBid || !board.Open ||
                amount < offered.minimumBid || board.rollingMode && amount!=offered.minimumBid || amount - offered.Held > board.currency) return;
            if (Remaining == 0)
            {
                CloseDialog();
                Refresh();
                return;
            }
            var lot = offered;
            BeginSend("입찰 결과를 확인하고 있어요.");
            StartCoroutine(Write(lot, amount, null));
        }

        private IEnumerator Write(Lot lot, long amount, Refund refund)
        {
            // Do not let the second touch of a double tap fall through a fast response.
            double releaseAt = Now + .35;
            Board result = null;
            ApiError error = null;
            if (refund != null)
                yield return Claim(refund.mailId, data => result = data, e => error = e);
            else
                yield return Bid(board.roundId, lot, amount, data => result = data, e => error = e);
            while (Now < releaseAt) yield return null;
            if (error != null)
            {
                if (lot != null && error.code is "BID_CHANGED" or "BID_TOO_LOW" or "INSUFFICIENT_CURRENCY")
                {
                    // Only a rejected quote can reopen. Keep the shield up until a fresh GET arrives.
                    retryOffer = lot;
                    reading = true;
                    yield return AuctionApi.Get(data => Receive(data, null), ReadFailed);
                }
                else Failed(error);
                yield break;
            }
            if (refund != null) Receive(result, $"반환금 +{refund.amount:N0} 수령 완료");
            else
            {
                bool outbid = result?.lots != null && Array.Exists(result.lots, l => l?.id == lot.id && l.outbid);
                Receive(result, outbid ? (board.budgetRequired?"더 높은 입찰이 나왔어요. 예산으로 반환됐어요.":"더 높은 입찰이 나왔어요. 반환 우편을 확인해 주세요.")
                    : $"{lot.name} · {amount:N0} 입찰 완료 · 추가로 묶인 재화 {amount - lot.Held:N0}");
            }
        }

        private void BeginSend(string message)
        {
            // A background GET must not overwrite the POST result.
            StopAllCoroutines();
            reading = false;
            sending = true;
            CloseDialog();
            dialog = view.Sending(message);
        }

        private void Update()
        {
            if (sending) return;
            if (board == null)
            {
                if (!reading && GameSession.HasAgency && Now >= retryAt) Refresh();
                return;
            }
            if (notice != null && Now >= hideAt)
            {
                notice = null;
                dirty = true;
            }
            if (reading) return;
            double interval = board.Open ? 2 : 15;
            if (Now - receivedAt >= Math.Min(interval, Math.Max(1, board.remainingSeconds))) Refresh();
        }

        private long budgetDraftRound;
        private int budgetDraftPosition=10000;

        private void DrawBudgetEntry(Vector2 size)
        {
            float width=Mathf.Min(size.x-40,550);
            var overlay=Ui.Fill(Ui.Shape(page,"Budget shade",null,Theme.Alpha(Theme.Bg,.95f),Image.Type.Simple).rectTransform);
            overlay.GetComponent<Image>().raycastTarget=true;
            var panel=Ui.Place(Ui.Card(overlay,"Auction budget"),(size.x-width)/2,(size.y-470)/2,width,470);
            Ui.Line(panel,"경매 예산 확정",28,Theme.Ink,20,14,width-40,48,true,TextAnchor.MiddleCenter);
            long balance=board.walletBalance;
            long entryRound=board.Open?board.roundId:board.nextRoundId;
            if(budgetDraftRound!=entryRound)
            {
                budgetDraftRound=entryRound;
                budgetDraftPosition=10000;
            }
            Ui.Line(panel,$"보유 {balance:N0}원",26,Theme.Amber,20,71,width-40,46,true,TextAnchor.MiddleCenter);
            var amountText=Ui.Line(panel,"",34,Theme.Amber,20,121,width-40,54,true,TextAnchor.MiddleCenter);
            var reserveText=Ui.Line(panel,"",20,Theme.Teal,20,320,width-40,32,true,TextAnchor.MiddleCenter);
            Ui.Line(panel,"회차 종료까지 예산을 묶고 남은 골드는 반환해요.",20,Theme.Muted,20,355,width-40,42,false,TextAnchor.MiddleCenter);
            long amount=0;
            Button enter=null;
            Slider slider=null;
            slider=Ui.Slider(panel,"Budget slider",0,position=>Set(position));
            slider.maxValue=10000;
            slider.fillRect.GetComponent<Image>().color=Theme.Amber;
            Ui.Place(slider,20,188,width-40,60);
            float cell=(width-52)/2;
            var half=Ui.Button(panel,"Half budget",ButtonKind.Secondary,"절반",null,null,
                ()=>Set(5000),cell,56);
            Ui.Place(half,20,254,cell,56);
            var all=Ui.Button(panel,"Full budget",ButtonKind.Secondary,"전액",null,null,
                ()=>Set(10000),cell,56);
            Ui.Place(all,32+cell,254,cell,56);
            enter=Ui.Button(panel,"Join budget",ButtonKind.Primary,"경매 참여",null,null,
                ()=>JoinBudget(amount),width-40,60);
            Ui.Place(enter,20,401,width-40,60);
            Set(budgetDraftPosition);

            void Set(int position)
            {
                budgetDraftPosition=position;
                if(slider!=null)slider.SetValueWithoutNotify(position);
                amount=(long)Math.Round(balance*(position/10000m),MidpointRounding.AwayFromZero);
                amountText.text=$"경매 예산 {amount:N0}원";
                reserveText.text=$"운영 여유금 {balance-amount:N0}원";
                if(enter!=null)enter.interactable=amount>0;
            }
        }

        private void JoinBudget(long amount)
        {
            if(!Interactive || amount<=0 || (board.Open?(board.budget!=null):(!board.preEntryOpen || board.upcomingBudget!=null)))return;
            long round=board.Open?board.roundId:board.nextRoundId;
            BeginSend("경매 예산을 확정하고 있어요.");
            dirty=true;
            StartCoroutine(AuctionApi.Join(round,amount,data=>{CloseDialog();Receive(data,null);},Failed));
        }

        private void LateUpdate()
        {
            if (!sending && dialog != null && Input.GetKeyDown(KeyCode.Escape)) CloseDialog();
            Vector2 size = page.rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            if (dirty || size != lastSize)
            {
                if (offered != null && size != lastSize)
                {
                    // Rotate the sheet without discarding a reviewed amount or accepting a new price.
                    var lot = offered;
                    long amount = view.Amount;
                    CloseDialog();
                    ShowBid(lot, revised, amount);
                }
                dirty = false;
                lastSize = size;
                if (Application.isPlaying) ScreenKit.Clear(page);
                else while (page.childCount > 0) DestroyImmediate(page.GetChild(0).gameObject);
                view.Draw(size, board, notice, sending || board == null && reading, results);
                if(board!=null && !sending && (board.Open?board.budgetRequired && board.budget==null:board.preEntryOpen && board.upcomingBudget==null))
                    DrawBudgetEntry(size);
                elapsed = -1;
            }
            if (board == null) return;
            view.Animate();
            if (Remaining == elapsed) return;
            elapsed = Remaining;
            view.Tick(board.Open, elapsed);
        }
    }
}
