using System.Collections;
using Mahjong.Audio;
using Mahjong.Core;
using Mahjong.Effects;
using UnityEngine;
using UnityEngine.UI;

namespace Mahjong.UI
{
    /// <summary>
    /// Language picker: 40 languages in a scrolling two column grid,
    /// each named in its own language. German is the default and sits
    /// first. Picking a language applies it at once and returns to the
    /// menu, which rebuilds in the new language.
    /// </summary>
    public sealed class LanguageView : MonoBehaviour
    {
        private GameApp _app;

        private const float RowHeight = 118f;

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
            Text title = UiKit.Label(header, "Title", Loc.T("language_title"), 50, UiKit.Cream);
            title.rectTransform.offsetMin = new Vector2(-120f, 0f);

            RectTransform scrollRect = UiKit.Rect(screen, "Scroll",
                Vector2.zero, Vector2.one, new Vector2(0f, 24f), new Vector2(0f, -168f));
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

            int rows = (Loc.Languages.Length + 1) / 2;
            float contentHeight = rows * RowHeight + 80f;
            RectTransform content = UiKit.Rect(viewport, "Content",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, new Vector2(0f, contentHeight));
            content.pivot = new Vector2(0.5f, 1f);
            scroll.content = content;

            for (int i = 0; i < Loc.Languages.Length; i++)
            {
                Loc.LanguageInfo info = Loc.Languages[i];
                int row = i / 2;
                float x = i % 2 == 0 ? -245f : 245f;
                float y = -40f - RowHeight * (row + 0.5f);
                bool current = info.Code == Loc.Current;
                Button button = UiKit.PrimaryButton(content, "Lang_" + info.Code,
                    info.NativeName, new Vector2(0.5f, 1f), new Vector2(x, y),
                    new Vector2(460f, 100f), () =>
                    {
                        AudioManager.Instance.Play("button");
                        Loc.SetLanguage(info.Code);
                        _app.ShowMenu();
                    }, null, current
                        ? UiKit.GoldDeep
                        : new Color(0.16f, 0.34f, 0.48f, 0.92f), 8f);
                if (current)
                {
                    Text label = button.GetComponentInChildren<Text>();
                    if (label != null) label.color = UiKit.Cream;
                }
            }
        }
    }
}
