using System;
using MusicTycoon.Core.Net;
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

        private void Awake() => view = new MailView(transform, Refresh, SelectTab, ClaimLetter);

        private void OnEnable()
        {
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
            view.Wait("우편함을 확인하고 있어요.");
            StartCoroutine(Get(data => Receive(data, message), Failed));
        }

        private void SelectTab(bool showInventory)
        {
            if (busy || board == null || inventory == showInventory) return;
            inventory = showInventory;
            view.Draw(board, inventory, null, true);
            // An operator may have revoked an item without changing the mail badge.
            if (inventory) Refresh();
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
            StartCoroutine(mail == null ? ClaimAll(Claimed, Failed) : Claim(mail.mailId, Claimed, Failed));
        }

        private void Claimed(Board data) => Receive(data, data?.claimedCount > 0
            ? $"우편 {data.claimedCount}건 수령 완료" : "받을 우편이 없어요.");

        private void Receive(Board data, string message)
        {
            if (data == null || !data.Valid)
            {
                Failed(new ApiError { message = "우편 정보를 확인할 수 없어요." });
                return;
            }
            bool resetScroll = board == null || sending;
            board = data;
            busy = sending = false;
            // Use the server's remaining lifetime, never the phone's wall clock.
            double now = Time.realtimeSinceStartupAsDouble;
            refreshAt = inventory ? now + 15 : double.PositiveInfinity;
            foreach (var mail in data.mails)
                if (mail.remainingSeconds >= 0) refreshAt = Math.Min(refreshAt, now + Math.Max(1, mail.remainingSeconds));
            view.Draw(board, inventory, message, resetScroll);
            FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
        }

        private void Failed(ApiError error)
        {
            bool reconcile = sending;
            busy = sending = false;
            board = null;
            FindAnyObjectByType<HubHudSync>()?.RefreshSoon();
            // A lost POST response does not mean a lost grant. Only repeat the read.
            if (reconcile && isActiveAndEnabled && GameSession.HasAgency) Load(error.message);
            else view.Draw(null, inventory, error.message, true);
        }
    }
}
