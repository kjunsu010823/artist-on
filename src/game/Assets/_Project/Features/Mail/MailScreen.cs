using System;
using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Hub;
using UnityEngine;
using static MusicTycoon.Features.Mail.MailApi;

namespace MusicTycoon.Features.Mail
{
    [DisallowMultipleComponent]
    public sealed class MailScreen : MonoBehaviour
    {
        private MailView view;
        private Board board;
        private bool busy, sending, inventory;
        private double refreshAt;

        private void Awake() => view = new MailView(transform, Refresh, SelectTab, ClaimLetter, Close);

        private void Close()
        {
            if (!sending && UIRouter.Current == gameObject) UIRouter.Close();
        }

        private void OnEnable()
        {
            AgencyHub.SetTitle("우편함", Close);
            HubReadClient.SessionChanged += ResetSession;
            HubHudState.Changed += CheckBadge;
            ResetSession();
        }

        private void OnDisable()
        {
            HubReadClient.SessionChanged -= ResetSession;
            HubHudState.Changed -= CheckBadge;
            StopAllCoroutines();
            // A request can finish on the server after the player leaves this screen.
            if (sending) FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
        }

        private void ResetSession()
        {
            StopAllCoroutines();
            busy = sending = inventory = false;
            board = null;
            view.Draw(null, false, null, true);
            Refresh();
        }

        private void OnApplicationPause(bool paused)
        {
            if (!paused && isActiveAndEnabled && !sending) ResetSession();
        }

        private void CheckBadge()
        {
            if (board != null && HubHudState.Current is HubHudSnapshot hud && hud.UnclaimedMail != board.unclaimedCount)
                Refresh();
        }

        private void Update()
        {
            if (!busy && board != null && Time.realtimeSinceStartupAsDouble >= refreshAt) Refresh();
        }

        private void LateUpdate() => view.Layout();

        private void Refresh() => Load(null);

        private void Load(string message)
        {
            if (busy) return;
            if (!GameSession.HasAgency || HubReadClient.IsPreviewSession)
            {
                view.Draw(null, false, "로그인하면 우편을 확인할 수 있어요.", true);
                return;
            }
            busy = true;
            view.Reading();
            StartCoroutine(Get(data => Receive(data, message), Failed));
        }

        private void SelectTab(bool showInventory)
        {
            if (busy || board == null || inventory == showInventory) return;
            inventory = showInventory;
            view.Draw(board, inventory, null, true);
            // An operator may have revoked an item without changing the mail badge.
            if (inventory && Application.isPlaying) Refresh();
        }

        private void ClaimLetter(Letter mail)
        {
            if (busy || inventory || board == null || board.unclaimedCount == 0) return;
            if (mail != null && (mail.claimed || Array.IndexOf(board.mails, mail) < 0)) return;
            if (Time.realtimeSinceStartupAsDouble >= refreshAt)
            {
                Refresh();
                return;
            }
            busy = sending = true;
            view.Wait("우편을 받고 있어요.");
            StartCoroutine(Send(mail));
        }

        private IEnumerator Send(Letter mail)
        {
            // Keep the old row inert through a double tap, even on a very fast local server.
            double unlock = Time.realtimeSinceStartupAsDouble + .35;
            Board result = null;
            ApiError failure = null;
            yield return mail == null
                ? ClaimAll(data => result = data, error => failure = error)
                : Claim(mail.mailId, data => result = data, error => failure = error);
            while (Time.realtimeSinceStartupAsDouble < unlock) yield return null;
            if (failure != null)
            {
                Failed(failure);
                yield break;
            }
            bool credited = result != null && result.Valid && result.claimedCount > 0 && result.currency > board.currency;
            Receive(result, result?.claimedCount > 0 ? $"우편 {result.claimedCount}건 수령 완료" : "받을 우편이 없어요");
            if (credited) view.FlyCoin(view.ClaimOrigin);
        }

        private void Receive(Board data, string message)
        {
            if (data == null || !data.Valid)
            {
                Failed(new ApiError { message = "우편 정보를 확인할 수 없어요." });
                return;
            }
            long? previous = board?.unclaimedCount ?? HubHudState.Current?.UnclaimedMail;
            if (sending || previous.HasValue && previous != data.unclaimedCount)
                FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
            bool resetScroll = board == null || sending;
            board = data;
            busy = sending = false;
            // Use the server's remaining lifetime, never the phone's wall clock.
            double now = Time.realtimeSinceStartupAsDouble;
            refreshAt = inventory ? now + 15 : double.PositiveInfinity;
            foreach (var mail in data.mails)
            {
                if (mail.remainingSeconds < 0) continue;
                long next = !mail.claimed && mail.remainingSeconds > MailView.UrgentSeconds
                    ? mail.remainingSeconds - MailView.UrgentSeconds : mail.remainingSeconds;
                refreshAt = Math.Min(refreshAt, now + Math.Max(1, next));
            }
            view.Draw(board, inventory, message, resetScroll);
        }

        private void Failed(ApiError error)
        {
            bool reconcile = sending;
            busy = sending = false;
            board = null;
            if (reconcile) FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
            // A lost POST response does not mean a lost grant. Only repeat the read.
            string message = error?.code switch
            {
                "MAIL_EXPIRED" => "수령 기한이 지난 우편이에요.",
                "MAIL_OVERFLOW" => "재화 또는 아이템 보유 한도를 초과해 받을 수 없어요.",
                _ => error?.message ?? "우편 정보를 확인할 수 없어요."
            };
            if (reconcile && isActiveAndEnabled && GameSession.HasAgency) Load(message);
            else view.Draw(null, inventory, message, true);
        }
    }
}
