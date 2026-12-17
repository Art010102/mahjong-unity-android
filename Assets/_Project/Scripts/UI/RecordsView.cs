using System.Collections;
using Mahjong.Ads;
using Mahjong.Audio;
using Mahjong.Core;
using Mahjong.Effects;
using Mahjong.Levels;
using UnityEngine;
using UnityEngine.UI;

namespace Mahjong.UI
{
    /// <summary>
    /// Personal records screen: summary glass panel on top, then one
    /// row per level with stars, best score, best time and best combo.
    /// Levels without a record yet show a dash instead of a number.
    /// </summary>
    public sealed class RecordsView : MonoBehaviour
    {
        private GameApp _app;

        private const float RowHeight = 104f;
        private const float SummaryHeight = 330f;

        public void Init(GameApp app)
        {
            _app = app;
            RectTransform screen = (RectTransform)transform;
            var group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            StartCoroutine(Tween.Run(0.45f, Tween.EaseOutCubic, t => group.alpha = t));

            RectTransform header = UiKit.GlassPanel(screen, "Header",
                new Vector2(0.5f, 1f), new Vector2(0f, -86f), new Vector2(980f, 128f), 0.55f);
            // Stretch to the working width: a fixed 980u panel
            // overflows the 966u canvas of tall phones.
            header.anchorMin = new Vector2(0f, 1f);
            header.anchorMax = new Vector2(1f, 1f);
            header.offsetMin = new Vector2(22f, -150f);
            header.offsetMax = new Vector2(-22f, -22f);
            UiKit.IconButton(header, "Back", "icon_back", new Vector2(0f, 0.5f),
                new Vector2(76f, 0f), 92f, () =>
                {
                    AudioManager.Instance.Play("button");
                    _app.ShowMenu();
                });
            Text title = UiKit.Label(header, "Title", Loc.T("records_title"), 50, UiKit.Cream);
            title.rectTransform.offsetMin = new Vector2(-120f, 0f);
            RectTransform trophy = UiKit.Box(header, "Trophy", new Vector2(1f, 0.5f),
                new Vector2(-72f, 0f), new Vector2(84f, 84f));
            var trophyImage = trophy.gameObject.AddComponent<Image>();
            trophyImage.sprite = AssetBank.Sprite("icon_trophy");
            trophyImage.preserveAspect = true;
            trophyImage.raycastTarget = false;

            BuildSummary(screen);
            BuildList(screen);
            BuildFooter(screen);
        }

        private void BuildSummary(RectTransform screen)
        {
            RectTransform panel = UiKit.GlassPanel(screen, "Summary",
                new Vector2(0.5f, 1f), new Vector2(0f, -86f - 64f - SummaryHeight * 0.5f - 18f),
                new Vector2(980f, SummaryHeight), 0.55f);
            panel.anchorMin = new Vector2(0f, 1f);
            panel.anchorMax = new Vector2(1f, 1f);
            panel.offsetMin = new Vector2(22f, -498f);
            panel.offsetMax = new Vector2(-22f, -168f);

            string[] labels =
            {
                Loc.T("stat_stars"),
                Loc.T("stat_levels_done"),
                Loc.T("stat_total_score"),
                Loc.T("stat_best_combo"),
                Loc.T("stat_total_time")
            };
            int bestCombo = SaveData.OverallBestCombo;
            string[] values =
            {
                "★ " + SaveData.TotalStars + " / 300",
                SaveData.LevelsCompleted + " / 100",
                SaveData.TotalBestScore.ToString(),
                bestCombo > 0 ? "x" + bestCombo : "-",
                FormatDuration(SaveData.TotalPlayTime)
            };

            // Five stats: three on the first row, two centred below.
            for (int i = 0; i < labels.Length; i++)
            {
                bool firstRow = i < 3;
                float x = firstRow ? (i - 1) * 300f : (i - 3.5f) * 300f;
                float y = firstRow ? 78f : -78f;
                RectTransform cell = UiKit.Box(panel, "Stat" + i, new Vector2(0.5f, 0.5f),
                    new Vector2(x, y), new Vector2(280f, 140f));
                Text value = UiKit.Label(cell, "Value", values[i], 52, UiKit.Gold);
                value.rectTransform.offsetMin = new Vector2(0f, 34f);
                Text label = UiKit.Label(cell, "Label", labels[i], 30,
                    new Color(1f, 0.97f, 0.90f, 0.82f),
                    TextAnchor.MiddleCenter, false);
                label.rectTransform.offsetMax = new Vector2(0f, -52f);
            }
        }

        private void BuildList(RectTransform screen)
        {
            float top = 86f + 64f + SummaryHeight + 36f;
            RectTransform scrollRect = UiKit.Rect(screen, "Scroll",
                Vector2.zero, Vector2.one, new Vector2(0f, 182f), new Vector2(0f, -top));
            var scrollImage = scrollRect.gameObject.AddComponent<Image>();
            scrollImage.color = new Color(0f, 0f, 0f, 0.01f);
            var scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
            scroll.horizontal = false;
            scroll.vertical = true;
            scroll.movementType = ScrollRect.MovementType.Elastic;
            scroll.scrollSensitivity = 42f;
            scroll.decelerationRate = 0.12f;

            RectTransform viewport = UiKit.Full(scrollRect, "Viewport");
            viewport.gameObject.AddComponent<RectMask2D>();
            scroll.viewport = viewport;

            float contentHeight = 76f + 100 * RowHeight + 60f;
            RectTransform content = UiKit.Rect(viewport, "Content",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, new Vector2(0f, contentHeight));
            content.pivot = new Vector2(0.5f, 1f);
            scroll.content = content;

            BuildColumnHeader(content);
            int unlocked = SaveData.Unlocked;
            for (int level = 0; level < 100; level++)
                BuildRow(content, level, level <= unlocked,
                    -76f - RowHeight * (level + 0.5f));

            if (SaveData.LevelsCompleted == 0)
            {
                Text empty = UiKit.Label(content, "Empty", Loc.T("records_empty"), 34,
                    new Color(1f, 0.97f, 0.90f, 0.75f),
                    TextAnchor.MiddleCenter, false);
                empty.rectTransform.anchorMin = new Vector2(0.5f, 1f);
                empty.rectTransform.anchorMax = new Vector2(0.5f, 1f);
                empty.rectTransform.anchoredPosition = new Vector2(0f, -170f);
                empty.rectTransform.sizeDelta = new Vector2(860f, 90f);
            }
        }

        /// <summary>
        /// Anonymous local User ID for support, with copy button,
        /// plus the UMP privacy options entry when required. The
        /// User ID is never linked to the Advertising ID.
        /// </summary>
        private void BuildFooter(RectTransform screen)
        {
            // Two rows: the full User ID on top, buttons below.
            // The old single row squeezed the German
            // Datenschutzeinstellungen into a 190u button, where it
            // could not shrink enough to fit.
            RectTransform panel = UiKit.GlassPanel(screen, "UserIdPanel",
                new Vector2(0.5f, 0f), new Vector2(0f, 91f),
                new Vector2(980f, 150f), 0.55f);
            panel.anchorMin = new Vector2(0f, 0f);
            panel.anchorMax = new Vector2(1f, 0f);
            panel.offsetMin = new Vector2(22f, 16f);
            panel.offsetMax = new Vector2(-22f, 166f);

            Text idLabel = UiKit.Label(panel, "UserId",
                Loc.T("user_id") + ": " + SaveData.UserId, 28,
                new Color(1f, 0.97f, 0.90f, 0.88f),
                TextAnchor.MiddleLeft, false);
            idLabel.rectTransform.anchorMin = new Vector2(0f, 1f);
            idLabel.rectTransform.anchorMax = new Vector2(1f, 1f);
            idLabel.rectTransform.offsetMin = new Vector2(30f, -62f);
            idLabel.rectTransform.offsetMax = new Vector2(-30f, -10f);

            Button copy = UiKit.PrimaryButton(panel, "CopyUserId",
                Loc.T("copy"), new Vector2(0f, 0f),
                new Vector2(150f, 48f), new Vector2(240f, 76f), null, null,
                new Color(0.16f, 0.34f, 0.48f, 1f), 16f);
            copy.onClick.AddListener(() =>
            {
                GUIUtility.systemCopyBuffer = SaveData.UserId;
                AudioManager.Instance.Play("button");
                Text label = copy.GetComponentInChildren<Text>();
                if (label != null) label.text = Loc.T("copied");
            });

            Button privacy = UiKit.PrimaryButton(panel, "Privacy",
                Loc.T("privacy_settings"), new Vector2(1f, 0f),
                new Vector2(-290f, 48f), new Vector2(520f, 76f),
                () =>
                {
                    AudioManager.Instance.Play("button");
                    if (!AdsManager.Instance.ShowPrivacyOptions())
                        _app.ShowToast(Loc.T("privacy_unavailable"));
                }, null, new Color(0.16f, 0.30f, 0.34f, 0.92f), 16f);
            privacy.gameObject.SetActive(AdsManager.PrivacyOptionsRequired);
            _privacyButton = privacy;
        }

        private Button _privacyButton;

        private void Update()
        {
            if (_privacyButton != null)
            {
                bool show = AdsManager.PrivacyOptionsRequired;
                if (_privacyButton.gameObject.activeSelf != show)
                    _privacyButton.gameObject.SetActive(show);
            }
        }

        private void BuildColumnHeader(RectTransform content)
        {
            RectTransform row = UiKit.Box(content, "Columns", new Vector2(0.5f, 1f),
                new Vector2(0f, -38f), new Vector2(980f, 64f));
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.offsetMin = new Vector2(22f, -70f);
            row.offsetMax = new Vector2(-22f, -6f);
            Color color = new Color(0.96f, 0.76f, 0.32f, 0.95f);
            ColumnLabel(row, Loc.T("col_level"), -320f, 250f, color, TextAnchor.MiddleLeft);
            ColumnLabel(row, Loc.T("col_stars"), -150f, 150f, color, TextAnchor.MiddleCenter);
            ColumnLabel(row, Loc.T("col_score"), 30f, 170f, color, TextAnchor.MiddleRight);
            ColumnLabel(row, Loc.T("col_time"), 210f, 170f, color, TextAnchor.MiddleRight);
            ColumnLabel(row, Loc.T("col_combo"), 370f, 150f, color, TextAnchor.MiddleRight);
        }

        private void BuildRow(RectTransform content, int level, bool isUnlocked, float y)
        {
            int stars = SaveData.Stars(level);
            int bestScore = SaveData.BestScore(level);
            float bestTime = SaveData.BestTime(level);
            int bestCombo = SaveData.BestCombo(level);
            bool hasRecord = stars > 0 || bestScore > 0;

            RectTransform row = UiKit.GlassPanel(content, "Record" + (level + 1),
                new Vector2(0.5f, 1f), new Vector2(0f, y),
                new Vector2(980f, RowHeight - 14f), level % 2 == 0 ? 0.50f : 0.34f);
            row.anchorMin = new Vector2(0f, 1f);
            row.anchorMax = new Vector2(1f, 1f);
            row.offsetMin = new Vector2(22f, y - (RowHeight - 14f) * 0.5f);
            row.offsetMax = new Vector2(-22f, y + (RowHeight - 14f) * 0.5f);

            float alpha = isUnlocked ? 1f : 0.45f;
            LevelDef def = LevelCatalog.Get(level);
            ColumnLabel(row, (level + 1) + "  ·  " + def.Name, -320f, 250f,
                new Color(1f, 0.97f, 0.90f, alpha), TextAnchor.MiddleLeft);

            // Three small stars, filled by the record, empty otherwise.
            for (int s = 0; s < 3; s++)
            {
                RectTransform starRect = UiKit.Box(row, "Star" + s, new Vector2(0.5f, 0.5f),
                    new Vector2(-194f + s * 44f, 0f), new Vector2(40f, 40f));
                var star = starRect.gameObject.AddComponent<Image>();
                star.sprite = AssetBank.Sprite(s < stars ? "icon_star" : "icon_star_empty");
                star.preserveAspect = true;
                star.color = new Color(1f, 1f, 1f, alpha);
                star.raycastTarget = false;
            }

            Color valueColor = new Color(1f, 0.97f, 0.90f, hasRecord ? 0.96f : 0.55f);
            ColumnLabel(row, hasRecord ? bestScore.ToString() : "-", 30f, 170f,
                valueColor, TextAnchor.MiddleRight);
            ColumnLabel(row, bestTime > 0f ? FormatTime(bestTime) : "-", 210f, 170f,
                valueColor, TextAnchor.MiddleRight);
            ColumnLabel(row, bestCombo > 0 ? "x" + bestCombo : "-", 370f, 150f,
                valueColor, TextAnchor.MiddleRight);
        }

        private static void ColumnLabel(RectTransform row, string text, float x,
            float width, Color color, TextAnchor alignment)
        {
            Text label = UiKit.Label(row, "Cell", text, 34, color, alignment);
            label.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            label.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            label.rectTransform.pivot = new Vector2(0.5f, 0.5f);
            label.rectTransform.anchoredPosition = new Vector2(x, 0f);
            label.rectTransform.sizeDelta = new Vector2(width, 52f);
        }

        public static string FormatTime(float seconds)
        {
            int total = Mathf.FloorToInt(seconds);
            return (total / 60) + ":" + (total % 60).ToString("00");
        }

        private static string FormatDuration(float seconds)
        {
            int total = Mathf.FloorToInt(seconds);
            int hours = total / 3600;
            int minutes = (total % 3600) / 60;
            if (hours > 0) return hours + ":" + minutes.ToString("00") + ":" +
                                   (total % 60).ToString("00");
            return FormatTime(seconds);
        }
    }
}
