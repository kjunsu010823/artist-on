using System;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Hub;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Auction.AuctionApi;
using static MusicTycoon.Features.Hub.HubWidgets;

namespace MusicTycoon.Features.Auction
{
    [DisallowMultipleComponent]
    public sealed class AuctionScreen : MonoBehaviour
    {
        private AuctionView view;
        private RectTransform page, dialog;
        private Board board;
        private Lot offered;
        private Vector2 lastSize;
        private string notice;
        private bool reading, sending, dirty, results, showingRefunds;
        private double receivedAt, hideAt;
        private int elapsed;

        private bool Interactive => !sending && board != null && dialog == null;
        private static double Now => Time.realtimeSinceStartupAsDouble;
        private int Remaining => Math.Max(0, board.remainingSeconds - (int)(Now - receivedAt));

        private void Awake()
        {
            var background = Surface(transform, "Auction board", CanvasColor);
            Fill(background);
            background.GetComponent<Image>().raycastTarget = true;
            page = Node(background, "Auction page");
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
                notice = "경매 정보를 확인하고 있어요.";
            }
            StartCoroutine(AuctionApi.Get(data => Receive(data, null), Failed));
        }

        private void Failed(ApiError error)
        {
            bool unknownResult = sending;
            CloseDialog();
            board = null;
            reading = sending = false;
            dirty = true;
            notice = error.message;
            FindAnyObjectByType<HubHudSync>()?.RefreshSoon();

            // A lost response might have committed. Reconcile by GET, never replay a bid or a claim.
            if (!unknownResult || !GameSession.HasAgency || !isActiveAndEnabled) return;
            reading = true;
            StartCoroutine(AuctionApi.Get(data => Receive(data, error.message), Failed));
        }

        private void Receive(Board data, string message)
        {
            if (data == null || !data.Valid)
            {
                Failed(new ApiError { message = "경매 정보를 확인하지 못했어요." });
                return;
            }

            var old = board;
            bool changed = !data.SameContent(old);
            bool newRound = old == null || data.roundId != old.roundId || data.status != old.status;
            if (sending || newRound) CloseDialog();
            else if (changed && dialog != null)
            {
                // Don't silently accept a higher price while the player is reading the modal.
                if (offered != null)
                {
                    var lot = Array.Find(data.lots, l => l.id == offered.id);
                    if (lot == null || lot.version != offered.version || lot.minimumBid != offered.minimumBid ||
                        data.currency != old.currency || !lot.CanBid)
                    {
                        CloseDialog();
                        message = "입찰 조건이 바뀌었어요. 새 금액을 확인해 주세요.";
                    }
                }
                else if (showingRefunds ? !data.SameRefunds(old) : data.held != old.held) CloseDialog();
            }
            if (newRound)
            {
                // Returning bidders should land on the outcome, including from the away summary.
                results = !data.Open && data.lots.Length > 0 &&
                    (old?.Open == true || Array.Exists(data.lots, l => l.mine || l.outbid));
                notice = null;
                if (results && old?.Open == true)
                {
                    var winner = Array.Find(data.lots, l => l.mine);
                    message = winner == null ? "경매가 마감됐어요." : $"{winner.name} 낙찰! 아티스트 명단에 합류했어요.";
                }
                else if (old != null && data.Open) message = "새 경매가 열렸어요.";
            }
            else if (old.held > 0 && data.held == 0)
                message = "더 높은 입찰이 들어왔어요. 반환 우편을 받은 뒤 다시 입찰해 보세요.";
            else if (message == null && data.extendCount > old.extendCount)
                message = "마감이 연장됐어요. 남은 시간을 확인해 주세요.";

            if (message != null)
            {
                notice = message;
                hideAt = Now + 5;
            }
            if (changed || sending) FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
            dirty |= changed || sending || message != null;
            sending = reading = false;
            board = data;
            receivedAt = Now;
            elapsed = -1;
        }

        private void ToggleResults()
        {
            if (!Interactive || board.Open) return;
            results = !results;
            dirty = true;
        }

        private void CloseDialog()
        {
            if (dialog != null) Destroy(dialog.gameObject);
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
            StartCoroutine(Claim(item.mailId, data => Receive(data, $"반환금 +{item.amount:N0} 수령 완료"), Failed));
        }

        private void Confirm(int index)
        {
            if (!Interactive || dirty || !board.Open || Remaining == 0 || !board.lots[index].CanBid) return;
            offered = board.lots[index];
            dialog = view.Confirm(offered, board.currency, CloseDialog, Submit);
        }

        private void Submit(long amount)
        {
            if (sending || dialog == null || offered == null || !board.Open ||
                amount < offered.minimumBid || amount - offered.Held > board.currency) return;
            if (Remaining == 0)
            {
                CloseDialog();
                Refresh();
                return;
            }
            var lot = offered;
            BeginSend("입찰 결과를 확인하고 있어요.");
            StartCoroutine(Bid(board.roundId, lot, amount, data =>
            {
                // A competing bid can land between the server's write and the returned board.
                bool outbid = data?.lots != null && Array.Exists(data.lots, l => l?.id == lot.id && l.outbid);
                Receive(data, outbid ? "더 높은 입찰이 들어왔어요. 반환 우편을 확인해 주세요."
                    : $"{lot.name}   ·   {amount:N0} 입찰 완료    추가로 묶인 재화 {amount - lot.Held:N0}");
            }, Failed));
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
            if (sending || board == null) return;
            if (dialog != null && Input.GetKeyDown(KeyCode.Escape)) CloseDialog();
            if (notice != null && Now >= hideAt)
            {
                notice = null;
                dirty = true;
            }
            if (reading) return;
            double interval = board.Open ? 2 : 15;
            if (Now - receivedAt >= Math.Min(interval, Math.Max(1, board.remainingSeconds))) Refresh();
        }

        private void LateUpdate()
        {
            Vector2 size = page.rect.size;
            if (size.x <= 0 || size.y <= 0) return;
            if (dirty || size != lastSize)
            {
                dirty = false;
                lastSize = size;
                ScreenKit.Clear(page);
                view.Draw(size, board, notice, sending || board == null && reading, results);
                elapsed = -1;
            }
            if (board == null || Remaining == elapsed) return;
            elapsed = Remaining;
            view.Tick(board.Open, elapsed);
        }
    }
}
