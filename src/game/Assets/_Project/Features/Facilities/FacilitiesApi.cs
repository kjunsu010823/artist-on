using System;
using System.Collections;
using MusicTycoon.Core.Net;
using MusicTycoon.Features.Hub;

namespace MusicTycoon.Features.Facilities
{
    internal static class FacilitiesApi
    {
        private const string Path = "api/v1/facilities";

        [Serializable] internal sealed class Effect
        {
            public int capacity;
            public float multiplier;
        }

        [Serializable] internal sealed class Facility
        {
            public string type;
            public int level, maxLevel, requiredLevel;
            public long cost;
            public Effect current, next;
            public bool trainingBlocked;

            public bool Maxed => level >= maxLevel;
            public string Name => type switch { "OFFICE" => "기획실", "PRACTICE" => "연습실", _ => "녹음실" };
            public HubRoomId Room => type switch
            {
                "OFFICE" => HubRoomId.Office, "PRACTICE" => HubRoomId.Practice, _ => HubRoomId.Studio
            };

            public string Benefit(Effect effect) => type switch
            {
                "OFFICE" => $"멤버 정원 {effect.capacity}명",
                "PRACTICE" => $"좌석 {effect.capacity}개  ·  경험치 {effect.multiplier * 100:0}%",
                _ => $"부스 {effect.capacity}개  ·  제작 시간 {effect.multiplier * 100:0}%"
            };
        }

        [Serializable] internal sealed class Board
        {
            public int agencyLevel;
            public long balance;
            public Facility[] facilities;

            public string Blocked(Facility item)
            {
                if (item.Maxed) return "최고 단계";
                if (item.trainingBlocked) return "모든 훈련 종료 후 가능";
                if (agencyLevel < item.requiredLevel) return $"기획사 Lv.{item.requiredLevel} 필요";
                if (balance < item.cost) return $"재화 {item.cost - balance:N0} 부족";
                return null;
            }

            public bool Valid => agencyLevel > 0 && balance >= 0 && facilities?.Length == 3
                && Array.TrueForAll(facilities, f => f?.level > 0 && f.level <= f.maxLevel
                    && f.current?.capacity > 0 && (f.Maxed || (f.next?.capacity > 0 && f.cost > 0)))
                && Array.Exists(facilities, f => f.type == "OFFICE")
                && Array.Exists(facilities, f => f.type == "PRACTICE")
                && Array.Exists(facilities, f => f.type == "STUDIO");

            public void ApplyLevels()
            {
                if (!Valid) return;
                // An older login refresh can arrive after a successful upgrade.
                foreach (var item in facilities)
                    if (item.level > HubFacilityLevels.GetLevel(item.Room))
                        HubFacilityLevels.SetLevel(item.Room, item.level);
            }
        }

        [Serializable] private sealed class UpgradeRequest
        {
            public string type;
            public int expectedLevel;
            public long expectedCost;
        }

        internal static IEnumerator Get(Action<Board> done, Action<ApiError> fail) =>
            ApiClient.Get(Path, done, fail);

        internal static IEnumerator Upgrade(Facility item, Action<Board> done, Action<ApiError> fail) =>
            ApiClient.Post(Path + "/upgrade", new UpgradeRequest
            {
                type = item.type, expectedLevel = item.level, expectedCost = item.cost
            }, done, fail);
    }
}
