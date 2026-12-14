using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using MusicTycoon.Core.UI;
using UnityEngine;
using UnityEngine.UI;
using static MusicTycoon.Features.Hub.HubWidgets;

namespace MusicTycoon.Features.Hub
{
    // Read-only entry points. The production and recruitment owners can replace either route independently.
    [DisallowMultipleComponent, RequireComponent(typeof(RectTransform))]
    public sealed class HubCatalogScreen : MonoBehaviour
    {
        private enum Catalog { Recruit, Production }
        [SerializeField] private Catalog catalog;

        private HubWidgets ui;
        private Canvas canvas;
        private RectTransform safe, back, list, viewport, rows, details, statusPanel, retry;
        private Text title, listTitle, selection, description, status;
        private ScrollRect scroll;
        private Button selected;
        private IEnumerator pending;
        private int requestVersion;
        private Rect lastCanvas, lastSafe;

        private bool IsRecruit => catalog == Catalog.Recruit;

        private void Awake()
        {
            canvas = GetComponentInParent<Canvas>().rootCanvas;
            ui = new HubWidgets(Resources.Load<Font>("HubTypography/Korean"));
            var background = Surface(transform, "Catalog background", CanvasColor);
            Fill(background);
            background.GetComponent<Image>().raycastTarget = true;
            safe = Node(background, "Screen safe area");
            title = ui.Text(safe, "Screen title", IsRecruit ? "아티스트 영입" : "곡 제작", 32, Ink);
            back = (RectTransform)ui.CaptionButton(safe, "Back to room", IsRecruit ? "기획실로" : "녹음실로",
                Control, Ink, () => UIRouter.Close(), out _).transform;

            list = Surface(safe, "Choices", Panel);
            listTitle = ui.Text(list, "List title", IsRecruit ? "영입 후보" : "장르 선택", 21, Accent);
            viewport = Surface(list, "Choice viewport", Color.clear);
            viewport.GetComponent<Image>().raycastTarget = true;
            viewport.gameObject.AddComponent<RectMask2D>();
            rows = Node(viewport, "Choice rows");
            rows.anchorMin = new Vector2(0, 1);
            rows.anchorMax = rows.pivot = new Vector2(1, 1);
            rows.offsetMin = rows.offsetMax = Vector2.zero;
            var group = rows.gameObject.AddComponent<VerticalLayoutGroup>();
            group.spacing = 8;
            group.childControlHeight = group.childControlWidth = true;
            group.childForceExpandWidth = true;
            group.childForceExpandHeight = false;
            rows.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
            scroll = viewport.gameObject.AddComponent<ScrollRect>();
            scroll.viewport = viewport;
            scroll.content = rows;
            scroll.horizontal = false;
            scroll.movementType = ScrollRect.MovementType.Clamped;

            details = Surface(safe, "Selection details", Panel);
            selection = ui.Text(details, "Selected name", "", 28, Ink);
            description = ui.Text(details, "Selected details", "", 22, Ink, TextAnchor.UpperLeft);
            selection.supportRichText = description.supportRichText = false;
            statusPanel = Surface(safe, "Catalog state", Panel);
            status = ui.Text(statusPanel, "Status message", "", 23, Ink, TextAnchor.MiddleCenter);
            status.supportRichText = false;
            retry = (RectTransform)ui.CaptionButton(statusPanel, "Reload", "다시 조회", Selected, Accent,
                Reload, out _).transform;
            Arrange();
        }

        private void OnEnable()
        {
            HubReadClient.SessionChanged += Reload;
            Reload();
        }

        private void OnDisable()
        {
            HubReadClient.SessionChanged -= Reload;
            CancelRequest();
        }

        private void CancelRequest()
        {
            requestVersion++;
            if (pending == null)
                return;
            StopCoroutine(pending);
            (pending as IDisposable)?.Dispose();
            pending = null;
        }

        private void Reload()
        {
            CancelRequest();
            selected = null;
            selection.text = description.text = "";
            foreach (Transform row in rows)
            {
                row.gameObject.SetActive(false);
                Destroy(row.gameObject);
            }
            ShowStatus(IsRecruit ? "영입 후보를 조회하고 있어요." : "제작 장르를 조회하고 있어요.", false);
            int version = requestVersion;
            void Failure(string message)
            {
                if (version == requestVersion)
                    ShowStatus(string.IsNullOrWhiteSpace(message) ? "서버 조회에 실패했어요." : message, true);
            }
            if (IsRecruit)
                pending = HubReadClient.GetRecruitCandidates(data =>
                {
                    if (version == requestVersion) ShowCandidates(data);
                }, Failure);
            else
                pending = HubReadClient.GetProductionGenres(data =>
                {
                    if (version == requestVersion) ShowGenres(data);
                }, Failure);
            StartCoroutine(pending);
        }

        private void ShowCandidates(HubRecruitCandidate[] data)
        {
            if (data == null || data.Length == 0)
            {
                ShowStatus("현재 영입할 수 있는 후보가 없어요.", true);
                return;
            }
            ShowChoices();
            foreach (var candidate in data)
            {
                string fee = candidate.cost == 0 ? "무료" : candidate.cost.ToString("N0", CultureInfo.InvariantCulture);
                AddChoice(candidate.name, $"계약금   {fee}\n필요 기획사 레벨   {candidate.requiredLevel}");
            }
        }

        private void ShowGenres(HubProductionGenre[] data)
        {
            if (data == null || data.Length == 0)
            {
                ShowStatus("현재 제작할 수 있는 장르가 없어요.", true);
                return;
            }
            ShowChoices();
            foreach (var genre in data)
            {
                var sessions = new List<string>();
                foreach (string session in genre.sessions ?? Array.Empty<string>())
                    sessions.Add($"{sessions.Count + 1}.  {session}");
                string summary = sessions.Count == 0 ? "등록된 세션이 없어요." : "세션 순서\n" + string.Join("\n", sessions);
                AddChoice(genre.name, summary);
            }
        }

        private void AddChoice(string name, string detail)
        {
            var button = ui.CaptionButton(rows, "Choose " + name, name, Control, Ink, null, out Text caption);
            caption.supportRichText = false;
            button.gameObject.AddComponent<LayoutElement>().preferredHeight = 54;
            void Select()
            {
                if (selected != null) selected.image.color = Control;
                selected = button;
                selected.image.color = Selected;
                selection.text = name;
                description.text = detail;
            }
            button.onClick.AddListener(Select);
            if (selected == null) Select();
        }

        private void ShowChoices()
        {
            list.gameObject.SetActive(true);
            details.gameObject.SetActive(true);
            statusPanel.gameObject.SetActive(false);
            scroll.StopMovement();
            rows.anchoredPosition = Vector2.zero;
        }

        private void ShowStatus(string message, bool canReload)
        {
            list.gameObject.SetActive(false);
            details.gameObject.SetActive(false);
            statusPanel.gameObject.SetActive(true);
            status.text = message;
            retry.gameObject.SetActive(canReload);
        }

        private void LateUpdate()
        {
            if (Screen.safeArea != lastSafe || ((RectTransform)canvas.transform).rect != lastCanvas)
                Arrange();
        }

        private void Arrange()
        {
            lastSafe = Screen.safeArea;
            lastCanvas = ((RectTransform)canvas.transform).rect;
            if (lastCanvas.width < 1 || lastCanvas.height < 1 || Screen.width < 1 || Screen.height < 1)
                return;
            safe.anchorMin = new Vector2(lastSafe.xMin / Screen.width, lastSafe.yMin / Screen.height);
            safe.anchorMax = new Vector2(lastSafe.xMax / Screen.width, lastSafe.yMax / Screen.height);
            safe.offsetMin = safe.offsetMax = Vector2.zero;
            float w = lastCanvas.width * lastSafe.width / Screen.width;
            float h = lastCanvas.height * lastSafe.height / Screen.height;
            bool wide = w >= h;
            float pad = Mathf.Clamp(w * .02f, 12, 26);
            float y = HudHeight(wide) + pad;
            const float header = 50;
            Place(title.rectTransform, pad, y, w - 3 * pad - 132, header);
            Place(back, w - pad - 132, y, 132, header);
            y += header + pad;
            float contentWidth = w - 2 * pad;
            float contentHeight = Mathf.Max(1, h - y - pad);
            float listWidth = wide ? (contentWidth - pad) * .42f : contentWidth;
            float listHeight = wide ? contentHeight : (contentHeight - pad) * .45f;
            float detailWidth = wide ? contentWidth - pad - listWidth : contentWidth;
            float detailHeight = wide ? contentHeight : contentHeight - pad - listHeight;
            Place(list, pad, y, listWidth, listHeight);
            Place(listTitle.rectTransform, pad, 6, listWidth - 2 * pad, 38);
            Place(viewport, pad, 46, listWidth - 2 * pad, listHeight - 46 - pad);
            Place(details, wide ? 2 * pad + listWidth : pad, wide ? y : y + listHeight + pad, detailWidth, detailHeight);
            Place(selection.rectTransform, pad, 8, detailWidth - 2 * pad, 40);
            Place(description.rectTransform, pad, 58, detailWidth - 2 * pad, detailHeight - 60 - pad);
            Place(statusPanel, pad, y, contentWidth, contentHeight);
            float middle = contentHeight / 2;
            Place(status.rectTransform, pad, middle - 60, contentWidth - 2 * pad, 60);
            Place(retry, (contentWidth - 150) / 2, middle + 10, 150, 48);
        }
    }
}
