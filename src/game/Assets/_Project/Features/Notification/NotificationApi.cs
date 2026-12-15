using System;
using System.Collections;
using MusicTycoon.Core.Net;

namespace MusicTycoon.Features.Notification
{
    public static class NotificationApi
    {
        private const string Path = "api/v1/notifications";

        [Serializable] public sealed class Entry
        {
            public long notificationId;
            public string type, message, linkTarget, createdAt, readAt;
            public bool read;
        }

        [Serializable] public sealed class Page
        {
            public Entry[] notifications;
            public long unreadCount = -1;
            public long nextBeforeId;

            public bool Valid => unreadCount >= 0 && notifications != null &&
                !Array.Exists(notifications, item => item == null || item.notificationId <= 0 ||
                    string.IsNullOrWhiteSpace(item.message) || string.IsNullOrEmpty(item.createdAt)) &&
                (nextBeforeId == 0 || notifications.Length > 0 && nextBeforeId == notifications[^1].notificationId);
        }

        [Serializable] public sealed class ReadResult
        {
            public long updatedCount = -1, unreadCount = -1;
            public bool Valid => updatedCount >= 0 && unreadCount >= 0;
        }

        public static IEnumerator Get(long beforeId, Action<Page> done, Action<ApiError> fail) =>
            ApiClient.Get(beforeId > 0 ? $"{Path}?limit=30&beforeId={beforeId}" : $"{Path}?limit=30", done, fail);

        public static IEnumerator Read(long id, Action<ReadResult> done, Action<ApiError> fail) =>
            ApiClient.Post($"{Path}/{id}/read", null, done, fail);

        public static IEnumerator ReadAll(Action<ReadResult> done, Action<ApiError> fail) =>
            ApiClient.Post(Path + "/read-all", null, done, fail);
    }
}
