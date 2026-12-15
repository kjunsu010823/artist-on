using MusicTycoon.Core.Net;
using MusicTycoon.Core.UI;
using MusicTycoon.Features.Training;
using UnityEngine;

namespace MusicTycoon.Features.Hub
{
    // Full-size child of the background. The parent RawImage owns the room crop.
    internal sealed class PracticeWalkers : MonoBehaviour
    {
        private PracticeWalkerGraphic haram, plum;
        private bool covered;

        public static PracticeWalkers Create(RectTransform art)
        {
            RectTransform root = HubWidgets.Node(art, "Practice walkers");
            root.gameObject.SetActive(false);
            HubWidgets.Fill(root);
            return root.gameObject.AddComponent<PracticeWalkers>();
        }

        private void OnEnable()
        {
            HubReadClient.SessionChanged += Refresh;
            Refresh();
        }

        private void OnDisable()
        {
            HubReadClient.SessionChanged -= Refresh;
            StopAllCoroutines();
            Hide();
        }

        private void Update()
        {
            if (covered != (UIRouter.Current != null)) Refresh();
        }

        private void Hide()
        {
            if (haram) haram.gameObject.SetActive(false);
            if (plum) plum.gameObject.SetActive(false);
        }

        private void Refresh()
        {
            StopAllCoroutines();
            Hide();
            covered = UIRouter.Current != null;
            if (covered) return;

            if (HubReadClient.IsPreviewSession)
            {
                Show(true, true);
                return;
            }
            if (!GameSession.HasAgency || !GameSession.IsLoggedIn) return;

            // One existing roster read per visit. Never recruit or mutate an account here.
            StartCoroutine(TrainingApi.Get(board =>
            {
                Show(CanWalk(board?.artists, "하람"), CanWalk(board?.artists, "플럼"));
            }, _ => Hide()));
        }

        internal static bool CanWalk(TrainingApi.Artist[] artists, string name)
        {
            if (artists == null) return false;
            foreach (TrainingApi.Artist artist in artists)
                if (artist != null && artist.id > 0 && artist.status == "IDLE" && artist.name == name)
                    return true;
            return false;
        }

        private void Show(bool hasHaram, bool hasPlum)
        {
            if (!hasHaram && !hasPlum) return;
            bool pair = hasHaram && hasPlum;
            if (hasPlum) StartActor(ref plum, "Plum", pair, pair);
            if (hasHaram) StartActor(ref haram, "Haram", false, pair);
            if (haram && pair) haram.transform.SetAsLastSibling();
        }

        private void StartActor(ref PracticeWalkerGraphic actor, string id, bool far, bool pair)
        {
            if (!actor)
            {
                var node = HubWidgets.Node(transform, id + " walk");
                node.gameObject.SetActive(false);
                HubWidgets.Fill(node);
                actor = node.gameObject.AddComponent<PracticeWalkerGraphic>();
                actor.Initialize(id);
            }
            actor.Begin(far, pair);
        }
    }
}
