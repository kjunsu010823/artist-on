using UnityEngine;

namespace MusicTycoon.Features.Notification
{
    [DisallowMultipleComponent]
    public sealed class NotificationScreen : MonoBehaviour
    {
        private NotificationFeed feed;
        private NotificationView view;

        private void Awake()
        {
            feed = GetComponentInParent<NotificationFeed>();
            view = new NotificationView(transform, feed.Refresh, feed.More, feed.ReadAll, feed.Select);
        }

        private void OnEnable()
        {
            view.Open();
            feed.Show(view);
        }

        private void LateUpdate() => view.Update();

        private void OnDisable()
        {
            if (feed != null) feed.Hide(view);
        }
    }
}
