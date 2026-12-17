#if MUSIC_OFFLINE || UNITY_EDITOR
using System;
using System.Linq;
using System.Text.RegularExpressions;
using MusicTycoon.Features.Account;
using MusicTycoon.Features.Hub;
using MusicTycoon.Features.Settings;
using UnityEngine;

namespace MusicTycoon.Core.Net
{
    internal static partial class OfflineGame
    {
        [Serializable] private sealed class NameInput { public string name; }
        [Serializable] private sealed class TutorialState { public string state; }
        [Serializable] private sealed class Candidates { public HubRecruitCandidate[] items; }
        [Serializable] private sealed class Genres { public HubProductionGenre[] items; }
        [Serializable] private sealed class Hud
        {
            public long balance, unclaimedMail, notifications;
            public string agencyName;
            public int agencyLevel, agencyExp, levelStartExp, nextLevelExp, artistCount, artistCapacity;
            public HubActivity[] activities;
            public HubGoal goal;
        }

        private static object Dispatch(string method, string path, string query, string json)
        {
            switch (path)
            {
                case "auth/guest":
                case "auth/guest/session":
                    return Login(path == "auth/guest");
                case "agency/name-check":
                    return CheckName(Uri.UnescapeDataString(query.StartsWith("name=") ? query[5..] : ""));
                case "agency":
                    if (!string.IsNullOrEmpty(S.agency)) throw Error("AGENCY_EXISTS", "이미 기획사가 있어요.");
                    var check = CheckName(JsonUtility.FromJson<NameInput>(json).name);
                    if (!check.available) throw Error(check.code, check.message);
                    S.agency = check.name;
                    S.balance = 600;
                    return new AgencyApi.Created { agencyId = 1, name = S.agency, currency = S.balance };
                case "settings":
                    if (method == "PUT")
                    {
                        var volumes = JsonUtility.FromJson<SettingsApi.Values>(json);
                        S.sfx = Math.Clamp(volumes.sfxVolume, 0, 100);
                        S.bgm = Math.Clamp(volumes.bgmVolume, 0, 100);
                    }
                    return new SettingsApi.Values
                    {
                        sfxVolume = S.sfx, bgmVolume = S.bgm, provider = "GUEST",
                        currentBgmTitle = S.bgmSongId > 0 ? Showcase().Find(S.bgmSongId)?.title : ""
                    };
            }

            if (string.IsNullOrEmpty(S.agency)) throw Error("NO_AGENCY", "기획사를 먼저 만들어 주세요.");
            switch (path)
            {
                case "tutorial/open":
                case "tutorial/skip":
                    if (!S.released && S.tutorial != "SKIPPED") S.tutorial = path == "tutorial/skip" ? "SKIPPED" : "IN_PROGRESS";
                    return new TutorialState { state = S.tutorial == "SKIPPED" ? "SKIPPED" :
                        S.released ? "COMPLETED" : ProductionReady ? "READY" : HasProduction ? "PRODUCING" :
                        S.artists.Count == 0 ? "RECRUIT" : "STUDIO" };
                case "hub/hud": return ReadHud();
                case "hub/recruit-candidates": return new Candidates { items = RecruitPreview() };
                case "hub/production-genres":
                    return new Genres { items = ProductionBoard().genres.Select(genre => new HubProductionGenre
                    {
                        id = genre.id, name = genre.name, sessions = genre.sessions.Select(part => part.name).ToArray()
                    }).ToArray() };
            }

            return path.Split('/')[0] switch
            {
                "artists" => RecruitRequest(method, path, json),
                "trainings" or "gigs" or "facilities" => WorkRequest(method, path, json),
                "productions" or "songs" => ProductionRequest(method, path, json),
                "notifications" or "summary" or "mail" => InboxRequest(method, path, query, json),
                _ => throw Error("OFFLINE_ONLY", "오프라인에서는 사용할 수 없는 기능이에요.")
            };
        }

        private static AuthApi.SessionResponse Login(bool start)
        {
#if UNITY_EDITOR
            // TutorialSmoke explicitly forgets the first guest to test skipping on a second one.
            if (start && S.lastLogin != 0)
            {
                folder = null;
                Reload();
                ReadSave();
            }
#endif
            long previous = S.lastLogin;
            S.lastLogin = Now;
            return new AuthApi.SessionResponse
            {
                userId = 1, guestKey = "local", accessToken = "local", expiresAt = Iso(Now + 86400),
                hasAgency = !string.IsNullOrEmpty(S.agency), previousLoginAt = previous > 0 ? Iso(previous) : ""
            };
        }

        // Same reserved-name list as V20261213_1300. No global uniqueness check for a single local agency.
        private static readonly string[] Reserved = "운영자,관리자,운영팀,개발자,개발팀,공식,음악타이쿤,admin,administrator,operator,official,musictycoon,gm,시발,씨발,씨빨,씨팔,시팔,쓰발,병신,븅신,빙신,좆,존나,졸라,개새,개색,새끼,새기,지랄,염병,썅,닥쳐,등신,니미,니애미,느금,엠창,호로,쌍년,썅년,걸레,보지,자지,섹스,야동,창녀,씹,좃,뻐큐,애미뒤,틀딱,한남,김치녀,일베,메갈,fuck,shit,bitch,sex,porn,nigger,asshole".Split(',');

        private static AgencyApi.NameCheck CheckName(string input)
        {
            string name = (input ?? "").Trim().Normalize();
            var result = new AgencyApi.NameCheck { name = name };
            if (name.Length < 2 || name.Length > 12)
                (result.code, result.message) = ("NAME_LENGTH", "기획사 이름은 2~12자로 정해 주세요.");
            else if (!Regex.IsMatch(name, "^[가-힣A-Za-z0-9]+( [가-힣A-Za-z0-9]+)*$"))
                (result.code, result.message) = ("NAME_CHARACTERS", "한글 · 영문 · 숫자만 쓸 수 있어요. 띄어쓰기는 한 칸만 돼요.");
            else if (Reserved.Any(Regex.Replace(name, "[ 0-9]", "").ToLowerInvariant().Contains))
                (result.code, result.message) = ("NAME_BANNED", "쓸 수 없는 단어가 들어 있어요.");
            else result.available = true;
            return result;
        }

        private static Hud ReadHud()
        {
            var activities = WorkActivities().ToList();
            if (HasProduction) activities.Add(ProductionActivity());
            return new Hud
            {
                balance = S.balance, unclaimedMail = Unclaimed, notifications = Unread, agencyName = S.agency,
                agencyLevel = Level, agencyExp = S.exp, levelStartExp = AgencySteps[Level - 1],
                nextLevelExp = Level < AgencySteps.Length ? AgencySteps[Level] : 0,
                artistCount = S.artists.Count, artistCapacity = Capacity, goal = NextGoal(),
                activities = activities.OrderBy(a => a.remainingSeconds).ToArray()
            };
        }

        private static HubGoal NextGoal()
        {
            if (!S.released && S.tutorial != "SKIPPED" || S.endingAt != 0) return null;
            int count = S.artists.Count;
            if (count == 0) return new HubGoal { code = "FIRST_RECRUIT", need = 4 };
            if (HasProduction) return ProductionGoal();
            if (!S.released) return new HubGoal { code = "FIRST_SONG" };
            if (count >= 4) return ProductionGoal();
            HubGoal goal;
            if (count < Capacity)
                goal = new HubGoal { code = "RECRUIT", have = count, need = 4, cost = CPrices[count - 1] };
            else
            {
                var office = FacilityCard("OFFICE", S.office);
                if (Level < office.requiredLevel)
                    return new HubGoal { code = "AGENCY_LEVEL", have = S.exp, need = AgencySteps[office.requiredLevel - 1] };
                goal = new HubGoal { code = "UPGRADE_OFFICE", have = Capacity, need = office.next.capacity, cost = office.cost };
            }
            return S.balance >= goal.cost ? goal : new HubGoal { code = "EARN", have = S.balance, need = goal.cost, cost = goal.cost };
        }
    }
}
#endif
