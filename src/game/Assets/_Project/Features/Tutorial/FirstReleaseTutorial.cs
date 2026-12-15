using System;
using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Production;
using MusicTycoon.Features.Recruit;
using UnityEngine;

namespace MusicTycoon.Features.Tutorial
{
    /// <summary>FR-017 follows the real guest or Google agency. No local progress or simulated rewards.</summary>
    [DefaultExecutionOrder(200), DisallowMultipleComponent]
    public sealed class FirstReleaseTutorial : MonoBehaviour
    {
        [Serializable] private sealed class Progress { public string state; }

        private AgencyHub hub;
        private TutorialOverlay overlay;
        internal bool IsGuiding => overlay != null;
        private GameObject screen;
        private FirstRecruitScreen recruitment;
        private StudioGuide studio;
        private int version = -1;
        private bool hasArtist, skipping, skipped, producing, ready, checkingBoard;
        private string receipt;
        private float retryAt;

        private void OnEnable()
        {
            hub = GetComponent<AgencyHub>();
            GameSession.SignedOut += ResetGuide;
            ProductionEvents.Started += Started;
            ProductionEvents.Released += Released;
        }

        private void OnDisable()
        {
            GameSession.SignedOut -= ResetGuide;
            ProductionEvents.Started -= Started;
            ProductionEvents.Released -= Released;
            ResetGuide();
        }

        private void ResetGuide()
        {
            StopAllCoroutines();
            Hide();
            skipped = hasArtist = producing = ready = false;
            retryAt = 0;
            version = -1;
        }

        private void Hide()
        {
            studio?.Detach();
            studio = null;
            screen = null;
            recruitment = null;
            overlay?.Close();
            overlay = null;
            receipt = null;
            skipping = checkingBoard = false;
        }

        private void Update()
        {
            // Creating a new agency happens after SignedIn. A token renewal also invalidates in-flight calls.
            if (!GameSession.HasAgency || HubReadClient.IsPreviewSession) return;
            if (version == GameSession.Version && (retryAt <= 0 || Time.unscaledTime < retryAt)) return;
            bool repeatSkip = skipping;
            StopAllCoroutines();
            retryAt = 0;
            version = GameSession.Version;
            StartCoroutine(Request(repeatSkip));
        }

        private IEnumerator Request(bool skip)
        {
            yield return ApiClient.Post<Progress>(skip ? "api/v1/tutorial/skip" : "api/v1/tutorial/open",
                null, progress =>
                {
                    switch (progress.state)
                    {
                        case "SKIPPED":
                            skipped = true;
                            Hide();
                            return;
                        case "COMPLETED":
                            if (receipt == null) Hide();
                            return;
                        case "RECRUIT":
                        case "STUDIO":
                        case "PRODUCING":
                        case "READY":
                            if (skip) break;
                            hasArtist = progress.state != "RECRUIT";
                            ready = progress.state == "READY";
                            producing = ready || progress.state == "PRODUCING";
                            checkingBoard = false;
                            overlay ??= new TutorialOverlay(OnAction);
                            return;
                    }
                    Failed(skip);
                }, _ => Failed(skip));
        }

        private void Failed(bool skip)
        {
            if (skip)
            {
                skipping = false;
                if (overlay != null) overlay.SaveWarningUntil = Time.unscaledTime + 3;
                if (checkingBoard) StartCoroutine(Request(false));
            }
            else
            {
                // A missing guide service must not lock players out of the Hub.
                retryAt = Time.unscaledTime + 10;
            }
        }

        private void OnAction()
        {
            if (skipping) return;
            if (receipt != null)
            {
                Hide();
                return;
            }
            StopAllCoroutines();
            skipping = true;
            retryAt = 0;
            StartCoroutine(Request(true));
        }

        private void Started(ProductionApi.Current current)
        {
            if (overlay != null) hasArtist = producing = true;
        }

        private void Released(ProductionApi.ReleaseResult result)
        {
            if (!GameSession.HasAgency || (overlay == null && !skipped)) return;
            if (overlay != null && !skipping)
                receipt = $"첫 발매 성공!   수익 +{result.revenue:N0}   ·   잔액 {result.balance:N0}";
            // The server verifies the release itself. Reopening also repairs a lost completion response.
            if (!skipping) StartCoroutine(Request(false));
        }

        private void LateUpdate()
        {
            if (overlay == null) return;
            if (receipt != null)
            {
                // Moving on from the result also ends the guide.
                if (UIRouter.Current != screen)
                {
                    Hide();
                    return;
                }
                overlay.Show(7, receipt, null, "안내 마치기");
                return;
            }
            if (skipping || checkingBoard)
            {
                if (skipping) overlay.Show(0, "안내 종료를 저장하고 있어요.", null, "저장 중", false);
                else overlay.Show(7, "첫 발매 기록을 다시 확인하고 있어요.", null);
                return;
            }
            var current = UIRouter.Current;
            if (current != screen)
            {
                studio?.Detach();
                screen = current;
                recruitment = screen != null ? screen.GetComponent<FirstRecruitScreen>() : null;
                studio = screen != null && screen.TryGetComponent(out ProductionScreen _) ? new StudioGuide(screen) : null;
            }
            if (recruitment != null)
            {
                if (recruitment.Recruited) hasArtist = true;
                if (hasArtist)
                    overlay.Show(3, "영입을 마쳤어요. 녹음실로 이동하세요.", recruitment.GuideTarget);
                else
                    overlay.Show(2, recruitment.Confirming ? "선택한 결과를 확인하고 영입을 확정하세요." :
                        "초기 능력치를 고르고 하람을 무료로 영입하세요.", recruitment.GuideTarget);
            }
            else if (studio != null && hasArtist)
            {
                studio.Show(overlay);
                if (studio.HasProgress) producing = true;
                // Returning to a board after progress can mean that a release succeeded but its
                // response was lost. Check before ever suggesting another (paid) production.
                if (producing && studio.HasBoard)
                {
                    checkingBoard = true;
                    overlay.Show(7, "첫 발매 기록을 다시 확인하고 있어요.", null);
                    StartCoroutine(Request(false));
                }
            }
            else if (current == null)
            {
                var target = hub.GuideTarget(hasArtist ? HubRoomId.Studio : HubRoomId.Office, out bool inside);
                if (target == hub.HomeButton)
                {
                    int step = hasArtist ? 3 : 1;
                    if (producing) step = ready ? 7 : 6;
                    overlay.Show(step, "‘뒤로’를 눌러 건물로 돌아가세요.", target);
                }
                else if (producing)
                    overlay.Show(ready ? 7 : 6, inside ? "강조된 버튼을 눌러 녹음 상태를 확인하세요." :
                        ready ? "녹음실에서 완성한 곡을 발매하세요." : "녹음실에서 제작 중인 곡을 확인하세요.", target);
                else if (hasArtist)
                    overlay.Show(3, inside ? "‘곡 제작’을 눌러 첫 곡을 만들어 보세요." : "녹음실에서 첫 곡을 만들어 보세요.", target);
                else
                    overlay.Show(inside ? 2 : 1, inside ? "‘영입’을 눌러 첫 멤버를 만나세요." :
                        "기획실을 눌러 첫 아티스트를 영입해 보세요.", target);
            }
            else
                overlay.Show(1, "허브로 돌아가 첫 발매를 이어 가세요.", hub.HomeButton);
        }
    }
}
