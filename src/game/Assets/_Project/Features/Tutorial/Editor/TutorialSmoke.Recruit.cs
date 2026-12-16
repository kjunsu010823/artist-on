using System.Collections;
using System.Linq;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Recruit;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace MusicTycoon.Features.Tutorial.EditorTools
{
    public static partial class TutorialSmoke
    {
        // -smokeRecruit uses a fresh guest and normal player actions. Reopen the existing board
        // between actions to verify the service state independently of the rendered HUD.
        private static IEnumerator RecruitSteps()
        {
            PaidRecruitApi.Board board = null;
            IEnumerator ReadBoard(int artists, int funds)
            {
                board = null;
                yield return PaidRecruitApi.Open(data => board = data, error => failure = error.code);
                Check(board != null && board.ownedCount == artists && board.roster.Length == artists &&
                    board.balance == funds && Balance(funds), $"server and HUD: {artists} artists, {funds} funds");
            }

            yield return NewGuest("Hire");
            yield return Tap("건너뛰기", "skip");
            yield return Wait("guide dismissed", () => !GuideVisible());
            yield return Tap("Recruit room", "office");
            yield return Tap("Room action", "first");
            for (int remaining = 3; remaining > 0; remaining--)
            {
                int number = 5 - remaining;
                yield return Tap($"다시 굴리기   {remaining}회 남음", "reroll-" + number);
                yield return Wait("new roll " + number, () => Reachable(Find("Roll " + number)));
                yield return new WaitForSecondsRealtime(.3f);
                Check(Reachable(Find(number == 2 ? "1번으로 무료 영입" : "2번으로 무료 영입")),
                    "reroll preserves the selected result");
                if (number == 2) yield return Tap("Roll 2", "choose-second");
            }
            Check(Enumerable.Range(1, 4).All(i => Reachable(Find("Roll " + i))) &&
                Object.FindObjectsByType<Text>().Any(t => t.text == "모두 굴렸어요") &&
                Find("다시 굴리기   0회 남음") == null, "four results retained, no further reroll");
            yield return Tap("2번으로 무료 영입", "first-limit");
            yield return Wait("recruited", () => Reachable(Find("일반 영입")) && Balance(600));
            FirstRecruitApi.Result first = null;
            yield return FirstRecruitApi.Open(data => first = data, error => failure = error.code);
            Check(first?.Recruited == true && first.selectedRollNumber == 2 && first.rolls.Length == 4,
                "free contract saved the second roll without another confirmation");

            yield return Tap("일반 영입", "haram");
            yield return Wait("paid candidates", () => Reachable(Find("지금 교체")) && Reachable(Find("영입하기")));
            yield return ReadBoard(1, 600);
            var initial = board;
            Check(initial.maxCapacity >= initial.capacity, "recruit board reports the office limit");
            Check(initial.roster[0].artistId == first.artistId && initial.items.Length == 3 &&
                initial.items.All(c => !c.recruited && c.cost == 250), "three first offers at 250");
            yield return Tap("드럼", "candidates");
            yield return Tap("전체", "prioritize-drums");
            yield return Tap("영입하기", "choose-candidate");
            yield return Tap("닫기", "cancel-contract", "뒤로");
            yield return ReadBoard(1, 600);
            Check(board.boardId == initial.boardId && board.items.All(c => !c.recruited),
                "cancel leaves the same three candidates available");

            yield return Tap("영입하기", "reopen-contract");
            yield return TapRecruitPurchase("계약 확정", "confirm-contract");
            yield return Wait("single paid contract", () => Balance(350) && Reachable(Find("지금 교체")) &&
                Object.FindObjectsByType<Text>().Any(t => t.text == "영입했어요"));
            yield return ReadBoard(2, 350);
            var hired = board.items.Single(c => c.recruited);
            Check(board.boardId == initial.boardId && board.roster.Any(m => m.artistId == hired.artistId) &&
                board.items.Where(c => !c.recruited).All(c => c.cost == 300), "one hire, next price 300");
            yield return Tap("지금 교체", "contracted");
            yield return Tap("취소", "cancel-refresh", "뒤로");
            yield return ReadBoard(2, 350);
            Check(board.boardId == initial.boardId && board.refreshCost == 50, "cancel kept board, refresh costs 50");
            yield return Tap("지금 교체", "reopen-refresh");
            yield return TapRecruitPurchase("교체 확정", "confirm-refresh");
            yield return Wait("paid refresh", () => Balance(300) && Reachable(Find("지금 교체")));
            yield return new WaitForSecondsRealtime(.5f);
            yield return ReadBoard(2, 300);
            var refreshed = board;
            Check(refreshed.boardId != initial.boardId && refreshed.items.Length == 3 &&
                refreshed.items.All(c => !initial.items.Any(old => old.name == c.name) &&
                    !refreshed.roster.Any(m => m.name == c.name)), "three replacements exclude previous offers and roster");
            yield return Tap("뒤로", "replacements");
            yield return Tap("뒤로", "return-to-office");
            yield return Reconnect("SKIPPED", 300);
            yield return Wait("two artists on HUD", () => HubHudState.Current?.ArtistCount == 2);
            yield return Tap("Recruit room", "restored-hub");
            yield return Tap("Room action", "restored-office");
            yield return Wait("restored paid offers", () => Reachable(Find("지금 교체")));
            yield return ReadBoard(2, 300);
            Check(board.boardId == refreshed.boardId && board.roster.Any(m => m.artistId == first.artistId) &&
                board.roster.Any(m => m.artistId == hired.artistId), "both artists and new board persist, no second charge");
            yield return Capture("restored-candidates");

            // Render full boards without changing the guest's roster, wallet or auction bids.
            CheckFullOffice(3, 6, 0, true, "기획실을 넓히면");
            CheckFullOffice(4, 6, 0, true, "기획실을 넓히면");
            CheckFullOffice(6, 6, 0, false, "최대 정원(6명)");
            CheckFullOffice(6, 6, 1, false, "경매에 1자리 예약");
            CheckFullOffice(4, 4, 0, false, "최대 정원(4명)");
            CheckFullOffice(3, 0, 0, false, "기획실 정원이 가득");
        }

        private static void CheckFullOffice(int capacity, int maxCapacity, int reserved, bool upgrade, string message)
        {
            var board = new PaidRecruitApi.Board
            {
                capacity = capacity, maxCapacity = maxCapacity, ownedCount = capacity - reserved, reserved = reserved,
                items = System.Array.Empty<PaidRecruitApi.Candidate>()
            };
            var page = new GameObject("Full office check", typeof(RectTransform));
            try
            {
                var view = new PaidRecruitView((RectTransform)page.transform, null, null, null, null, null);
                view.Draw(new Vector2(652, 1329), board, 0, 0, null, false, null, false);
                Check(page.GetComponentsInChildren<Button>().Any(b => b.name == "시설 개선") == upgrade &&
                    page.GetComponentsInChildren<Text>().Any(t => t.text.Contains(message)),
                    $"full office: {board.ownedCount} members + {reserved} reserved, {capacity}/{maxCapacity}, upgrade={upgrade}");
            }
            finally
            {
                Object.Destroy(page);
            }
        }

        // Inspect the actual button in the same frame, before an HTTP reply can close its dialog.
        private static IEnumerator TapRecruitPurchase(string label, string screenshot)
        {
            yield return Wait(label, () => Reachable(Find(label)));
            yield return Capture(screenshot);
            var button = Find(label);
            Check(button != null && Hit(button, out var pointer) == button.gameObject &&
                ExecuteEvents.Execute(button.gameObject, pointer, ExecuteEvents.pointerClickHandler), "tap " + label);
            Check(!button.IsInteractable(), label + " locks immediately");
        }
    }
}
