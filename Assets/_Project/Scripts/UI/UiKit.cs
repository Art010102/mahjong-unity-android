using System;
using Mahjong.Core;
using UnityEngine;
using UnityEngine.UI;

namespace Mahjong.UI
{
    /// <summary>Shared palette and widget factory for every screen.</summary>
    public static class UiKit
    {
        public static readonly Color Ink = new Color(0.10f, 0.13f, 0.16f, 1f);
        public static readonly Color Cream = new Color(1f, 0.97f, 0.90f, 1f);
        public static readonly Color Gold = new Color(0.96f, 0.76f, 0.32f, 1f);
        public static readonly Color GoldDeep = new Color(0.82f, 0.55f, 0.16f, 1f);
        public static readonly Color Jade = new Color(0.16f, 0.62f, 0.47f, 1f);
        public static readonly Color JadeDeep = new Color(0.07f, 0.38f, 0.31f, 1f);
        public static readonly Color Glass = new Color(0.05f, 0.10f, 0.12f, 0.62f);
        public static readonly Color GlassLight = new Color(1f, 1f, 1f, 0.14f);
        public static readonly Color Danger = new Color(0.85f, 0.30f, 0.26f, 1f);

        private static Font _font;
        private static Sprite _rounded;
        private static Sprite _circle;
        private static Sprite _googleG;

        /// <summary>
        /// One dynamic font for all 40 languages. The built-in legacy
        /// font has no Chinese or Japanese glyphs, so the game asks the
        /// operating system for a font chain instead: Android ships
        /// Noto Sans CJK and Noto Sans on every device, Windows ships
        /// Segoe UI with Yu Gothic and Microsoft YaHei. Unity falls
        /// through the list per glyph, so Latin, Cyrillic, Greek, zh
        /// and ja all render without boxes. The legacy font stays as
        /// the last resort so text never disappears entirely.
        /// </summary>
        public static Font Font
        {
            get
            {
                if (_font == null)
                {
                    _font = Font.CreateDynamicFontFromOSFont(new[]
                    {
                        "Noto Sans CJK JP", "Noto Sans CJK SC", "Noto Sans CJK",
                        "Noto Sans", "Roboto",
                        "Segoe UI", "Yu Gothic UI", "Yu Gothic",
                        "Microsoft YaHei UI", "Microsoft YaHei",
                        "PingFang SC", "Hiragino Sans",
                        "Arial Unicode MS", "Helvetica Neue", "Arial"
                    }, 32);
                    if (_font == null)
                        _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
                                ?? Resources.GetBuiltinResource<Font>("Arial.ttf");
                }
                return _font;
            }
        }

        /// <summary>9 sliced rounded rectangle, generated once.</summary>
        public static Sprite Rounded
        {
            get
            {
                if (_rounded == null) _rounded = MakeShapeSprite(96, 28f);
                return _rounded;
            }
        }

        public static Sprite Circle
        {
            get
            {
                if (_circle == null) _circle = MakeShapeSprite(96, 48f);
                return _circle;
            }
        }

        /// <summary>
        /// Google G mark drawn in the four standard brand colors,
        /// for the white sign in button that follows Google
        /// branding guidelines: white fill, gray stroke, dark text,
        /// standard color G, proportions preserved.
        /// </summary>
        public static Sprite GoogleG
        {
            get
            {
                if (_googleG == null) _googleG = MakeGoogleGSprite(128);
                return _googleG;
            }
        }

        private static Sprite MakeGoogleGSprite(int size)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            float outer = half * 0.92f;
            float inner = half * 0.58f;
            var blue = new Color32(66, 133, 244, 255);
            var red = new Color32(234, 67, 53, 255);
            var yellow = new Color32(251, 188, 5, 255);
            var green = new Color32(52, 168, 83, 255);
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = x + 0.5f - half;
                    float dy = y + 0.5f - half;
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float angle = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                    if (angle < 0f) angle += 360f;
                    Color32 color = new Color32(0, 0, 0, 0);
                    // Horizontal blue bar of the G.
                    bool bar = dx > -half * 0.05f && dx < outer &&
                               Mathf.Abs(dy) < half * 0.17f;
                    // Ring with the opening on the right.
                    bool ring = dist <= outer && dist >= inner &&
                                !(angle < 32f || angle > 328f);
                    if (bar) color = blue;
                    else if (ring)
                    {
                        if (angle >= 32f && angle < 140f) color = red;
                        else if (angle >= 140f && angle < 235f) color = yellow;
                        else if (angle >= 235f && angle < 328f) color = green;
                        else color = blue;
                    }
                    pixels[y * size + x] = color;
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            return Sprite.Create(texture, new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f), 100f);
        }

        /// <summary>
        /// White Google sign in pill: standard color G on the left,
        /// dark text, gray stroke, per Google branding guidelines.
        /// </summary>
        public static Button GoogleButton(Transform parent, string name,
            string text, Vector2 anchor, Vector2 position, Vector2 size,
            Action onClick)
        {
            RectTransform rect = Box(parent, name, anchor, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = Rounded;
            image.type = Image.Type.Sliced;
            image.color = Color.white;

            RectTransform stroke = Rect(rect, "Stroke",
                Vector2.zero, Vector2.one,
                new Vector2(2f, 2f), new Vector2(-2f, -2f));
            var strokeImage = stroke.gameObject.AddComponent<Image>();
            strokeImage.sprite = Rounded;
            strokeImage.type = Image.Type.Sliced;
            strokeImage.color = new Color(0.455f, 0.467f, 0.463f, 0.35f);
            strokeImage.raycastTarget = false;
            RectTransform fill = Rect(rect, "Fill",
                Vector2.zero, Vector2.one,
                new Vector2(4f, 4f), new Vector2(-4f, -4f));
            var fillImage = fill.gameObject.AddComponent<Image>();
            fillImage.sprite = Rounded;
            fillImage.type = Image.Type.Sliced;
            fillImage.color = Color.white;
            fillImage.raycastTarget = false;

            float iconSize = size.y * 0.58f;
            RectTransform iconRect = Box(rect, "GoogleG",
                new Vector2(0f, 0.5f),
                new Vector2(iconSize * 0.85f, 0f),
                new Vector2(iconSize, iconSize));
            var icon = iconRect.gameObject.AddComponent<Image>();
            icon.sprite = GoogleG;
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            Text label = Label(rect, "Label", text,
                Mathf.RoundToInt(size.y * 0.36f),
                new Color(0.122f, 0.122f, 0.122f, 1f));
            label.rectTransform.offsetMin =
                new Vector2(iconSize * 1.55f, 0f);
            label.rectTransform.offsetMax = new Vector2(-16f, 0f);
            // No text shadow on the white Google button.
            Shadow shadow = label.gameObject.GetComponent<Shadow>();
            if (shadow != null) UnityEngine.Object.Destroy(shadow);
            AddHitArea(rect, 0f, 8f);

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(0.96f, 0.96f, 0.96f, 1f);
            colors.pressedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(() => onClick());
            rect.gameObject.AddComponent<ButtonPop>();
            return button;
        }

        private static Sprite MakeShapeSprite(int size, float radius)
        {
            var texture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            var pixels = new Color32[size * size];
            float half = size * 0.5f;
            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = Mathf.Max(Mathf.Abs(x + 0.5f - half) - (half - radius), 0f);
                    float dy = Mathf.Max(Mathf.Abs(y + 0.5f - half) - (half - radius), 0f);
                    float dist = Mathf.Sqrt(dx * dx + dy * dy);
                    float alpha = Mathf.Clamp01(radius - dist + 0.5f);
                    pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
                }
            }
            texture.SetPixels32(pixels);
            texture.Apply();
            float border = Mathf.Min(radius + 2f, half - 1f);
            return Sprite.Create(texture, new Rect(0, 0, size, size),
                new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect,
                new Vector4(border, border, border, border));
        }

        public static RectTransform Rect(Transform parent, string name,
            Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchorMin;
            rect.anchorMax = anchorMax;
            rect.offsetMin = offsetMin;
            rect.offsetMax = offsetMax;
            return rect;
        }

        public static RectTransform Full(Transform parent, string name)
        {
            return Rect(parent, name, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        }

        public static RectTransform Box(Transform parent, string name, Vector2 anchor,
            Vector2 position, Vector2 size)
        {
            var go = new GameObject(name, typeof(RectTransform));
            go.transform.SetParent(parent, false);
            var rect = (RectTransform)go.transform;
            rect.anchorMin = anchor;
            rect.anchorMax = anchor;
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
            return rect;
        }

        /// <summary>
        /// Invisible touch padding around a control. The visual size
        /// stays as designed, the finger target grows. Clicks on the
        /// padding bubble up to the button on the parent rect.
        /// </summary>
        public static void AddHitArea(RectTransform rect, float padX, float padY)
        {
            if (padX <= 0f && padY <= 0f) return;
            RectTransform hit = Rect(rect, "HitArea", Vector2.zero, Vector2.one,
                new Vector2(-padX, -padY), new Vector2(padX, padY));
            var image = hit.gameObject.AddComponent<Image>();
            image.color = new Color(0f, 0f, 0f, 0f);
            image.raycastTarget = true;
        }

        public static Image MakeImage(Transform parent, string name, Sprite sprite, Color color)
        {
            RectTransform rect = Full(parent, name);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return image;
        }

        /// <summary>Frosted glass style panel with a soft top highlight.</summary>
        public static RectTransform GlassPanel(Transform parent, string name,
            Vector2 anchor, Vector2 position, Vector2 size, float alpha = 0.62f)
        {
            RectTransform rect = Box(parent, name, anchor, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = Rounded;
            image.type = Image.Type.Sliced;
            image.color = new Color(Glass.r, Glass.g, Glass.b, alpha);
            image.raycastTarget = false;

            RectTransform shine = Rect(rect, "Shine",
                new Vector2(0.04f, 0.72f), new Vector2(0.96f, 0.97f),
                Vector2.zero, Vector2.zero);
            var shineImage = shine.gameObject.AddComponent<Image>();
            shineImage.sprite = Rounded;
            shineImage.type = Image.Type.Sliced;
            shineImage.color = new Color(1f, 1f, 1f, 0.07f);
            shineImage.raycastTarget = false;
            return rect;
        }

        public static Text Label(Transform parent, string name, string text, int fontSize,
            Color color, TextAnchor alignment = TextAnchor.MiddleCenter, bool bold = true)
        {
            RectTransform rect = Full(parent, name);
            var label = rect.gameObject.AddComponent<Text>();
            label.font = Font;
            label.text = text;
            label.fontSize = fontSize;
            label.color = color;
            label.alignment = alignment;
            label.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            // Long words in some of the 40 languages shrink to fit
            // their box instead of spilling over the glass.
            label.resizeTextForBestFit = true;
            label.resizeTextMaxSize = fontSize;
            label.resizeTextMinSize = Mathf.Max(16, Mathf.RoundToInt(fontSize * 0.52f));
            label.raycastTarget = false;
            // Wrap, not Overflow: best fit only shrinks text that is
            // allowed to wrap, and long German or Finnish strings
            // must shrink or wrap inside their box, never spill
            // over the glass or off the screen.
            label.horizontalOverflow = HorizontalWrapMode.Wrap;
            label.verticalOverflow = VerticalWrapMode.Truncate;
            var shadow = rect.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            shadow.effectDistance = new Vector2(2f, -3f);
            return label;
        }

        /// <summary>Big glossy call to action button with optional icon.</summary>
        public static Button PrimaryButton(Transform parent, string name, string text,
            Vector2 anchor, Vector2 position, Vector2 size, Action onClick,
            string iconName = null, Color? tint = null, float hitPadY = 5f)
        {
            RectTransform rect = Box(parent, name, anchor, position, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = Rounded;
            image.type = Image.Type.Sliced;
            image.color = tint.HasValue ? tint.Value : Jade;

            // Bottom shade gives the button a molded, physical edge.
            RectTransform shade = Rect(rect, "Shade",
                new Vector2(0.02f, 0.02f), new Vector2(0.98f, 0.30f),
                Vector2.zero, Vector2.zero);
            var shadeImage = shade.gameObject.AddComponent<Image>();
            shadeImage.sprite = Rounded;
            shadeImage.type = Image.Type.Sliced;
            shadeImage.color = new Color(0f, 0f, 0f, 0.18f);
            shadeImage.raycastTarget = false;

            RectTransform shine = Rect(rect, "Shine",
                new Vector2(0.03f, 0.58f), new Vector2(0.97f, 0.95f),
                Vector2.zero, Vector2.zero);
            var shineImage = shine.gameObject.AddComponent<Image>();
            shineImage.sprite = Rounded;
            shineImage.type = Image.Type.Sliced;
            shineImage.color = new Color(1f, 1f, 1f, 0.16f);
            shineImage.raycastTarget = false;

            float textLeft = 14f;
            if (!string.IsNullOrEmpty(iconName))
            {
                float iconSize = size.y * 0.56f;
                RectTransform iconRect = Box(rect, "Icon", new Vector2(0f, 0.5f),
                    new Vector2(iconSize * 0.75f, 0f), new Vector2(iconSize, iconSize));
                var icon = iconRect.gameObject.AddComponent<Image>();
                icon.sprite = AssetBank.Sprite(iconName);
                icon.preserveAspect = true;
                icon.raycastTarget = false;
                // Text box starts right of the icon, so even the
                // longest string, shrunk by best fit, never runs
                // over the icon.
                textLeft = iconSize * 1.45f;
            }

            Text label = Label(rect, "Label", text, Mathf.RoundToInt(size.y * 0.40f), Cream);
            label.rectTransform.offsetMin = new Vector2(textLeft, 0f);
            label.rectTransform.offsetMax = new Vector2(-14f, 0f);
            AddHitArea(rect, 0f, hitPadY);

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.08f, 1.08f, 1.08f, 1f);
            colors.pressedColor = new Color(0.82f, 0.82f, 0.82f, 1f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(() => onClick());
            rect.gameObject.AddComponent<ButtonPop>();
            return button;
        }

        /// <summary>Round glass icon button used in the HUD.</summary>
        public static Button IconButton(Transform parent, string name, string iconName,
            Vector2 anchor, Vector2 position, float size, Action onClick)
        {
            RectTransform rect = Box(parent, name, anchor, position, new Vector2(size, size));
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = Circle;
            image.type = Image.Type.Sliced;
            image.color = Glass;

            RectTransform iconRect = Rect(rect, "Icon",
                new Vector2(0.20f, 0.20f), new Vector2(0.80f, 0.80f),
                Vector2.zero, Vector2.zero);
            var icon = iconRect.gameObject.AddComponent<Image>();
            icon.sprite = AssetBank.Sprite(iconName);
            icon.preserveAspect = true;
            icon.raycastTarget = false;

            float hitPad = Mathf.Max(0f, (132f - size) * 0.5f);
            AddHitArea(rect, hitPad, hitPad);

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = image;
            var colors = button.colors;
            colors.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
            colors.pressedColor = new Color(0.80f, 0.80f, 0.80f, 1f);
            colors.fadeDuration = 0.08f;
            button.colors = colors;
            if (onClick != null) button.onClick.AddListener(() => onClick());
            rect.gameObject.AddComponent<ButtonPop>();
            return button;
        }

        public static void SetIcon(Button button, string iconName)
        {
            Transform icon = button.transform.Find("Icon");
            if (icon == null) return;
            var image = icon.GetComponent<Image>();
            if (image != null) image.sprite = AssetBank.Sprite(iconName);
        }
    }

    /// <summary>Springy press feedback for every button.</summary>
    public sealed class ButtonPop : MonoBehaviour,
        UnityEngine.EventSystems.IPointerDownHandler,
        UnityEngine.EventSystems.IPointerUpHandler
    {
        private Vector3 _baseScale = Vector3.one;
        private bool _captured;

        private void Capture()
        {
            if (_captured) return;
            _baseScale = transform.localScale;
            _captured = true;
        }

        public void OnPointerDown(UnityEngine.EventSystems.PointerEventData eventData)
        {
            Capture();
            transform.localScale = _baseScale * 0.92f;
        }

        public void OnPointerUp(UnityEngine.EventSystems.PointerEventData eventData)
        {
            Capture();
            StopAllCoroutines();
            StartCoroutine(PopBack());
        }

        private System.Collections.IEnumerator PopBack()
        {
            float start = Time.realtimeSinceStartup;
            while (true)
            {
                float t = Mathf.Clamp01((Time.realtimeSinceStartup - start) / 0.28f);
                float scale = Mathf.Lerp(0.92f, 1f, Effects.Tween.EaseOutBack(t));
                transform.localScale = _baseScale * scale;
                if (t >= 1f) break;
                yield return null;
            }
            transform.localScale = _baseScale;
        }
    }

    /// <summary>
    /// Keeps content inside the device safe area (notches) and above
    /// the reserved banner strip, so ads never cover game content.
    /// </summary>
    public sealed class SafeAreaFitter : MonoBehaviour
    {
        private RectTransform _rect;
        private Rect _lastSafeArea;
        private Vector2Int _lastScreen;
        private float _lastReserved;

        private void Awake()
        {
            _rect = (RectTransform)transform;
            Apply();
        }

        private void Update()
        {
            if (Screen.safeArea != _lastSafeArea ||
                Screen.width != _lastScreen.x || Screen.height != _lastScreen.y ||
                !Mathf.Approximately(Ads.AdsManager.ReservedBottomPixels, _lastReserved))
                Apply();
        }

        private void Apply()
        {
            _lastSafeArea = Screen.safeArea;
            _lastScreen = new Vector2Int(Screen.width, Screen.height);
            _lastReserved = Ads.AdsManager.ReservedBottomPixels;
            if (Screen.width <= 0 || Screen.height <= 0) return;
            Vector2 min = _lastSafeArea.position;
            Vector2 max = _lastSafeArea.position + _lastSafeArea.size;
            min.x /= Screen.width;
            min.y = (min.y + _lastReserved) / Screen.height;
            max.x /= Screen.width;
            max.y /= Screen.height;
            min.x = Mathf.Clamp01(min.x);
            min.y = Mathf.Clamp01(min.y);
            max.x = Mathf.Clamp01(max.x);
            max.y = Mathf.Clamp01(max.y);
            if (min.x > max.x) min.x = max.x;
            if (min.y > max.y) min.y = max.y;
            _rect.anchorMin = min;
            _rect.anchorMax = max;
            _rect.offsetMin = Vector2.zero;
            _rect.offsetMax = Vector2.zero;
        }
    }

    /// <summary>
    /// CanvasScaler match by aspect. Portrait keeps the designed
    /// 0.5 match. Wider screens move toward matching height, so the
    /// canvas never gets shorter than the 1920 reference and menu,
    /// popups and board always fit above the banner, even when a
    /// tablet or foldable ignores the portrait lock. Mirrored in
    /// tools/check_screens.py.
    /// </summary>
    public sealed class ResponsiveScaler : MonoBehaviour
    {
        private CanvasScaler _scaler;
        private Vector2Int _lastScreen;

        private void Awake()
        {
            _scaler = GetComponent<CanvasScaler>();
            Apply();
        }

        private void Update()
        {
            if (Screen.width != _lastScreen.x || Screen.height != _lastScreen.y)
                Apply();
        }

        private void Apply()
        {
            _lastScreen = new Vector2Int(Screen.width, Screen.height);
            if (_scaler == null || Screen.height <= 0) return;
            float aspect = Screen.width / (float)Screen.height;
            float match;
            if (aspect <= 0.75f) match = 0.5f;
            else if (aspect >= 1.3f) match = 1f;
            else match = 0.5f + 0.5f * (aspect - 0.75f) / 0.55f;
            _scaler.matchWidthOrHeight = match;
        }
    }
}
