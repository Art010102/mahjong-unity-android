using System.Collections;
using Mahjong.Audio;
using Mahjong.Core;
using Mahjong.Effects;
using Mahjong.Levels;
using UnityEngine;
using UnityEngine.UI;

namespace Mahjong.UI
{
    /// <summary>
    /// Winding path of 100 level nodes with chapter banners, stars and
    /// locks. Scrolls to the current level on open.
    /// </summary>
    public sealed class LevelMapView : MonoBehaviour
    {
        private GameApp _app;
        private ScrollRect _scroll;
        private RectTransform _content;
        private RectTransform _currentNode;

        private const float RowHeight = 168f;
        private const float BannerHeight = 150f;

        public void Init(GameApp app)
        {
            _app = app;
            RectTransform screen = (RectTransform)transform;
            var group = gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            StartCoroutine(Tween.Run(0.45f, Tween.EaseOutCubic, t => group.alpha = t));

            // Header.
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
            Text title = UiKit.Label(header, "Title", Loc.T("levels_title"), 54, UiKit.Cream);
            title.rectTransform.offsetMin = new Vector2(-160f, 0f);
            Text stars = UiKit.Label(header, "Stars",
                "★ " + SaveData.TotalStars + " / 300", 40, UiKit.Gold,
                TextAnchor.MiddleRight);
            stars.rectTransform.offsetMax = new Vector2(-44f, 0f);

            // Scroll area under the header.
            RectTransform scrollRect = UiKit.Rect(screen, "Scroll",
                Vector2.zero, Vector2.one, new Vector2(0f, 24f), new Vector2(0f, -168f));
            var scrollImage = scrollRect.gameObject.AddComponent<Image>();
            scrollImage.color = new Color(0f, 0f, 0f, 0.01f);
            _scroll = scrollRect.gameObject.AddComponent<ScrollRect>();
            _scroll.horizontal = false;
            _scroll.vertical = true;
            _scroll.movementType = ScrollRect.MovementType.Elastic;
            _scroll.scrollSensitivity = 42f;
            _scroll.decelerationRate = 0.12f;

            RectTransform viewport = UiKit.Full(scrollRect, "Viewport");
            viewport.gameObject.AddComponent<RectMask2D>();
            _scroll.viewport = viewport;

            float contentHeight = 10 * BannerHeight + 100 * RowHeight + 220f;
            _content = UiKit.Rect(viewport, "Content",
                new Vector2(0f, 1f), new Vector2(1f, 1f),
                Vector2.zero, new Vector2(0f, contentHeight));
            _content.pivot = new Vector2(0.5f, 1f);
            _scroll.content = _content;

            BuildNodes(contentHeight);
            StartCoroutine(ScrollToCurrent());
        }

        private void BuildNodes(float contentHeight)
        {
            int unlocked = SaveData.Unlocked;
            float y = -70f;
            for (int chapter = 0; chapter < 10; chapter++)
            {
                y -= BannerHeight * 0.5f;
                RectTransform banner = UiKit.GlassPanel(_content, "Chapter" + chapter,
                    new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(820f, 116f), 0.50f);
                Text chapterTitle = UiKit.Label(banner, "Title",
                    Loc.F("chapter_format", chapter + 1, Loc.Chapter(chapter)),
                    42, UiKit.Gold);
                chapterTitle.rectTransform.offsetMin = new Vector2(0f, 8f);
                int chapterStars = 0;
                for (int i = 0; i < 10; i++) chapterStars += SaveData.Stars(chapter * 10 + i);
                Text chapterStarsLabel = UiKit.Label(banner, "Stars",
                    "★ " + chapterStars + " / 30", 32,
                    new Color(1f, 0.97f, 0.90f, 0.85f));
                chapterStarsLabel.rectTransform.offsetMax = new Vector2(0f, -58f);
                y -= BannerHeight * 0.5f;

                for (int i = 0; i < 10; i++)
                {
                    int level = chapter * 10 + i;
                    y -= RowHeight * 0.5f;
                    float x = Mathf.Sin(level * 0.85f) * 270f;
                    BuildNode(level, unlocked, new Vector2(x, y));
                    y -= RowHeight * 0.5f;
                }
            }
        }

        private void BuildNode(int level, int unlocked, Vector2 position)
        {
            bool isUnlocked = level <= unlocked;
            bool isCurrent = level == unlocked;
            int stars = SaveData.Stars(level);
            float size = isCurrent ? 138f : 118f;

            RectTransform node = UiKit.Box(_content, "Level" + (level + 1),
                new Vector2(0.5f, 1f), position, new Vector2(size, size));

            // Halo behind the current level.
            if (isCurrent)
            {
                RectTransform halo = UiKit.Rect(node, "Halo",
                    new Vector2(-0.22f, -0.22f), new Vector2(1.22f, 1.22f),
                    Vector2.zero, Vector2.zero);
                var haloImage = halo.gameObject.AddComponent<Image>();
                haloImage.sprite = AssetBank.Sprite("spark");
                haloImage.color = new Color(1f, 0.80f, 0.30f, 0.55f);
                haloImage.raycastTarget = false;
                StartCoroutine(PulseHalo(halo, haloImage));
                _currentNode = node;
            }

            var image = node.gameObject.AddComponent<Image>();
            image.sprite = UiKit.Circle;
            image.type = Image.Type.Sliced;
            image.color = !isUnlocked
                ? new Color(0.22f, 0.26f, 0.32f, 0.92f)
                : stars > 0
                    ? UiKit.Jade
                    : UiKit.GoldDeep;

            RectTransform shine = UiKit.Rect(node, "Shine",
                new Vector2(0.14f, 0.58f), new Vector2(0.86f, 0.92f),
                Vector2.zero, Vector2.zero);
            var shineImage = shine.gameObject.AddComponent<Image>();
            shineImage.sprite = UiKit.Circle;
            shineImage.type = Image.Type.Sliced;
            shineImage.color = new Color(1f, 1f, 1f, 0.20f);
            shineImage.raycastTarget = false;

            if (isUnlocked)
            {
                Text number = UiKit.Label(node, "Number", (level + 1).ToString(),
                    isCurrent ? 56 : 48, UiKit.Cream);
                number.rectTransform.offsetMin = new Vector2(0f, 12f);
            }
            else
            {
                RectTransform lockRect = UiKit.Rect(node, "Lock",
                    new Vector2(0.28f, 0.30f), new Vector2(0.72f, 0.74f),
                    Vector2.zero, Vector2.zero);
                var lockImage = lockRect.gameObject.AddComponent<Image>();
                lockImage.sprite = AssetBank.Sprite("icon_lock");
                lockImage.preserveAspect = true;
                lockImage.color = new Color(1f, 1f, 1f, 0.75f);
                lockImage.raycastTarget = false;
            }

            // Stars row under the node.
            for (int s = 0; s < 3; s++)
            {
                RectTransform starRect = UiKit.Box(node, "Star" + s,
                    new Vector2(0.5f, 0f), new Vector2((s - 1) * 40f, -16f),
                    new Vector2(38f, 38f));
                var star = starRect.gameObject.AddComponent<Image>();
                star.sprite = AssetBank.Sprite(s < stars ? "icon_star" : "icon_star_empty");
                star.preserveAspect = true;
                star.raycastTarget = false;
            }

            LevelDef def = LevelCatalog.Get(level);
            Text name = UiKit.Label(node, "Name", def.Name, 28,
                new Color(1f, 0.97f, 0.90f, isUnlocked ? 0.92f : 0.45f));
            name.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            name.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            name.rectTransform.anchoredPosition = new Vector2(0f, -58f);
            name.rectTransform.sizeDelta = new Vector2(300f, 40f);

            UiKit.AddHitArea(node, 11f, 11f);
            var button = node.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            button.interactable = isUnlocked;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.10f, 1.10f, 1.10f, 1f);
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            colors.disabledColor = Color.white;
            button.colors = colors;
            int captured = level;
            button.onClick.AddListener(() =>
            {
                AudioManager.Instance.Play("button");
                _app.StartLevel(captured);
            });
            node.gameObject.AddComponent<ButtonPop>();
        }

        private IEnumerator PulseHalo(RectTransform halo, Image image)
        {
            while (halo != null)
            {
                float t = 0.5f + 0.5f * Mathf.Sin(Time.realtimeSinceStartup * 3.2f);
                float scale = 1f + t * 0.16f;
                halo.localScale = new Vector3(scale, scale, 1f);
                image.color = new Color(1f, 0.80f, 0.30f, 0.35f + t * 0.35f);
                yield return null;
            }
        }

        private IEnumerator ScrollToCurrent()
        {
            yield return null;
            Canvas.ForceUpdateCanvases();
            if (_currentNode == null || _content == null) yield break;
            float contentHeight = _content.rect.height;
            float viewportHeight = _scroll.viewport.rect.height;
            if (contentHeight <= viewportHeight) yield break;
            // Node y is negative from the top; convert to scroll fraction.
            float nodeFromTop = -_currentNode.anchoredPosition.y;
            float target = nodeFromTop - viewportHeight * 0.42f;
            float maxScroll = contentHeight - viewportHeight;
            float fraction = 1f - Mathf.Clamp01(target / maxScroll);
            _scroll.verticalNormalizedPosition = fraction;
        }
    }
}
