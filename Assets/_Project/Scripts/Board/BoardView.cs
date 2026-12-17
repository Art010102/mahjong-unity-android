using System;
using System.Collections;
using System.Collections.Generic;
using Mahjong.Core;
using Mahjong.Effects;
using Mahjong.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Mahjong.Board
{
    /// <summary>
    /// Renders the board as layered, dimensional tiles inside the canvas:
    /// drop shadow, jade side wall, ivory face, selection glow and a dim
    /// veil on blocked tiles. Owns tile animations: cascade deal, select
    /// lift, match flight, error shake and hint pulse.
    /// </summary>
    public sealed class BoardView : MonoBehaviour
    {
        private sealed class TileWidget
        {
            public TileData Data;
            public RectTransform Rect;
            public CanvasGroup Group;
            public Image Face;
            public Image Dim;
            public Image Glow;
            public Vector2 Home;
            public bool Selected;
        }

        public event Action<TileData> TileClicked;

        private RectTransform _boardRect;
        private AmbientFx _fx;
        private readonly List<TileWidget> _widgets = new List<TileWidget>();
        private readonly Dictionary<TileData, TileWidget> _byData =
            new Dictionary<TileData, TileWidget>();
        private float _tileW = 72f;
        private float _tileH = 96f;
        private Coroutine _hintRoutine;

        public void Init(RectTransform boardRect, AmbientFx fx)
        {
            _boardRect = boardRect;
            _fx = fx;
        }

        public void Build(List<TileData> tiles, Vector2 areaSize)
        {
            Clear();
            foreach (TileData tile in tiles) CreateWidget(tile);
            Layout(areaSize);
            SortSiblings();
            RefreshStates(null, null);
        }

        public void Clear()
        {
            foreach (TileWidget widget in _widgets)
                if (widget.Rect != null) Destroy(widget.Rect.gameObject);
            _widgets.Clear();
            _byData.Clear();
        }

        private void CreateWidget(TileData tile)
        {
            RectTransform rect = UiKit.Box(_boardRect, "Tile_" + tile.X + "_" + tile.Y + "_" + tile.Z,
                new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(_tileW, _tileH));
            var group = rect.gameObject.AddComponent<CanvasGroup>();

            // Soft drop shadow.
            RectTransform shadowRect = UiKit.Rect(rect, "Shadow",
                new Vector2(0.02f, -0.06f), new Vector2(1.02f, 0.94f),
                Vector2.zero, Vector2.zero);
            var shadow = shadowRect.gameObject.AddComponent<Image>();
            shadow.sprite = UiKit.Rounded;
            shadow.type = Image.Type.Sliced;
            shadow.color = new Color(0f, 0f, 0f, 0.38f);
            shadow.raycastTarget = false;

            // Jade side wall, offset down-left from the face.
            RectTransform sideRect = UiKit.Rect(rect, "Side",
                new Vector2(-0.055f, -0.045f), new Vector2(0.945f, 0.955f),
                Vector2.zero, Vector2.zero);
            var side = sideRect.gameObject.AddComponent<Image>();
            side.sprite = UiKit.Rounded;
            side.type = Image.Type.Sliced;
            side.color = new Color(0.10f, 0.45f, 0.34f, 1f);
            side.raycastTarget = false;

            RectTransform faceRect = UiKit.Full(rect, "Face");
            var face = faceRect.gameObject.AddComponent<Image>();
            face.sprite = AssetBank.TileSprite(tile.Type);
            face.preserveAspect = false;

            RectTransform dimRect = UiKit.Full(rect, "Dim");
            var dim = dimRect.gameObject.AddComponent<Image>();
            dim.sprite = UiKit.Rounded;
            dim.type = Image.Type.Sliced;
            dim.color = new Color(0.16f, 0.22f, 0.30f, 0.34f);
            dim.raycastTarget = false;

            RectTransform glowRect = UiKit.Rect(rect, "Glow",
                new Vector2(-0.07f, -0.055f), new Vector2(1.07f, 1.055f),
                Vector2.zero, Vector2.zero);
            var glow = glowRect.gameObject.AddComponent<Image>();
            glow.sprite = UiKit.Rounded;
            glow.type = Image.Type.Sliced;
            glow.color = new Color(1f, 0.80f, 0.30f, 0f);
            glow.raycastTarget = false;
            // Inactive until selected or hinted: an alpha zero image
            // on every tile is still a drawn quad on weak phones.
            glowRect.gameObject.SetActive(false);

            var button = rect.gameObject.AddComponent<Button>();
            button.targetGraphic = face;
            var colors = button.colors;
            colors.highlightedColor = Color.white;
            colors.pressedColor = new Color(0.92f, 0.92f, 0.92f, 1f);
            colors.fadeDuration = 0.05f;
            button.colors = colors;
            TileData captured = tile;
            button.onClick.AddListener(() =>
            {
                if (TileClicked != null) TileClicked(captured);
            });

            var widget = new TileWidget
            {
                Data = tile,
                Rect = rect,
                Group = group,
                Face = face,
                Dim = dim,
                Glow = glow
            };
            _widgets.Add(widget);
            _byData[tile] = widget;
        }

        /// <summary>Fit tile size and positions into the given area.</summary>
        public void Layout(Vector2 areaSize)
        {
            if (_widgets.Count == 0 || areaSize.x < 50f || areaSize.y < 50f) return;
            float minX = float.MaxValue, maxX = float.MinValue;
            float minY = float.MaxValue, maxY = float.MinValue;
            foreach (TileWidget w in _widgets)
            {
                minX = Mathf.Min(minX, w.Data.X);
                maxX = Mathf.Max(maxX, w.Data.X);
                minY = Mathf.Min(minY, w.Data.Y);
                maxY = Mathf.Max(maxY, w.Data.Y);
            }
            float cols = (maxX - minX) * 0.5f + 1f;
            float rows = (maxY - minY) * 0.5f + 1f;
            int maxZ = 0;
            foreach (TileWidget w in _widgets)
                maxZ = Mathf.Max(maxZ, w.Data.Z);
            float depthX = 0.10f; // in tile widths, per layer
            float depthY = 0.075f;
            // Extent includes the layer depth shift and the glow
            // margin, and positions are centred on that extent, so
            // the whole board, glow included, stays inside the area
            // above the banner on every screen. Mirrored in
            // tools/check_screens.py.
            float fitW = areaSize.x / (cols + depthX * maxZ + 0.14f);
            float fitH = areaSize.y / ((rows + depthY * maxZ + 0.11f) * 1.3333f);
            _tileW = Mathf.Min(fitW, fitH);
            _tileH = _tileW * 1.3333f;

            float boardW = cols * _tileW;
            float boardH = rows * _tileH;
            float centreX = maxZ * depthX * _tileW * 0.5f;
            float centreY = maxZ * depthY * _tileH * 0.5f;
            foreach (TileWidget w in _widgets)
            {
                w.Rect.sizeDelta = new Vector2(_tileW, _tileH);
                float px = (w.Data.X - minX) * 0.5f * _tileW + _tileW * 0.5f - boardW * 0.5f
                           + w.Data.Z * _tileW * depthX - centreX;
                float py = (w.Data.Y - minY) * 0.5f * _tileH + _tileH * 0.5f - boardH * 0.5f
                           + w.Data.Z * _tileH * depthY - centreY;
                w.Home = new Vector2(px, py);
                if (!w.Data.Removed && !w.Selected)
                    w.Rect.anchoredPosition = w.Home;
            }
        }

        private void SortSiblings()
        {
            var ordered = new List<TileWidget>(_widgets);
            ordered.Sort((a, b) =>
            {
                int byZ = a.Data.Z.CompareTo(b.Data.Z);
                if (byZ != 0) return byZ;
                int byY = b.Data.Y.CompareTo(a.Data.Y);
                if (byY != 0) return byY;
                return a.Data.X.CompareTo(b.Data.X);
            });
            for (int i = 0; i < ordered.Count; i++)
                ordered[i].Rect.SetSiblingIndex(i);
        }

        public void RefreshStates(TileData selected, List<TileData> allTiles)
        {
            foreach (TileWidget w in _widgets)
            {
                if (w.Data.Removed)
                {
                    w.Rect.gameObject.SetActive(false);
                    continue;
                }
                w.Rect.gameObject.SetActive(true);
                bool free = allTiles == null || BoardModel.IsFree(allTiles, w.Data);
                w.Dim.gameObject.SetActive(!free);
                w.Selected = w.Data == selected;
                if (w.Selected)
                {
                    w.Rect.anchoredPosition = w.Home + new Vector2(0f, _tileH * 0.10f);
                    w.Rect.localScale = Vector3.one * 1.07f;
                    w.Glow.gameObject.SetActive(true);
                    w.Glow.color = new Color(1f, 0.80f, 0.30f, 0.55f);
                    w.Rect.SetAsLastSibling();
                }
                else
                {
                    w.Rect.anchoredPosition = w.Home;
                    w.Rect.localScale = Vector3.one;
                    if (_hintRoutine == null)
                    {
                        w.Glow.color = new Color(1f, 0.80f, 0.30f, 0f);
                        w.Glow.gameObject.SetActive(false);
                    }
                }
            }
        }

        public void RefreshFaces()
        {
            foreach (TileWidget w in _widgets)
                w.Face.sprite = AssetBank.TileSprite(w.Data.Type);
        }

        // ---------- animations ----------

        public IEnumerator DealAnimation()
        {
            var ordered = new List<TileWidget>(_widgets);
            ordered.Sort((a, b) => a.Home.magnitude.CompareTo(b.Home.magnitude));
            foreach (TileWidget w in ordered)
            {
                w.Group.alpha = 0f;
                w.Rect.anchoredPosition = w.Home + new Vector2(0f, _tileH * 2.2f);
                w.Rect.localScale = Vector3.one * 0.6f;
            }
            float total = 0.85f;
            float start = Time.realtimeSinceStartup;
            while (true)
            {
                float elapsed = Time.realtimeSinceStartup - start;
                bool allDone = true;
                for (int i = 0; i < ordered.Count; i++)
                {
                    TileWidget w = ordered[i];
                    float delay = total * 0.55f * i / Mathf.Max(1, ordered.Count);
                    float t = Mathf.Clamp01((elapsed - delay) / 0.42f);
                    if (t < 1f) allDone = false;
                    float e = Tween.EaseOutCubic(t);
                    w.Group.alpha = t;
                    w.Rect.anchoredPosition = Vector2.Lerp(
                        w.Home + new Vector2(0f, _tileH * 2.2f), w.Home, e);
                    float scale = Mathf.Lerp(0.6f, 1f, Tween.EaseOutBack(t));
                    w.Rect.localScale = Vector3.one * scale;
                }
                if (allDone) break;
                yield return null;
            }
            foreach (TileWidget w in ordered)
            {
                w.Group.alpha = 1f;
                w.Rect.anchoredPosition = w.Home;
                w.Rect.localScale = Vector3.one;
            }
            SortSiblings();
        }

        public IEnumerator MatchAnimation(TileData a, TileData b)
        {
            TileWidget wa, wb;
            if (!_byData.TryGetValue(a, out wa) || !_byData.TryGetValue(b, out wb))
                yield break;
            wa.Rect.SetAsLastSibling();
            wb.Rect.SetAsLastSibling();
            Vector2 startA = wa.Rect.anchoredPosition;
            Vector2 startB = wb.Rect.anchoredPosition;
            Vector2 meet = (startA + startB) * 0.5f + new Vector2(0f, _tileH * 0.9f);

            float duration = 0.42f;
            float start = Time.realtimeSinceStartup;
            bool burstDone = false;
            while (true)
            {
                float t = Mathf.Clamp01((Time.realtimeSinceStartup - start) / duration);
                float e = Tween.EaseInOutCubic(t);
                wa.Rect.anchoredPosition = Vector2.Lerp(startA, meet, e);
                wb.Rect.anchoredPosition = Vector2.Lerp(startB, meet, e);
                float scale = 1f + Mathf.Sin(t * Mathf.PI) * 0.22f;
                wa.Rect.localScale = Vector3.one * scale;
                wb.Rect.localScale = Vector3.one * scale;
                float alpha = t < 0.72f ? 1f : 1f - (t - 0.72f) / 0.28f;
                wa.Group.alpha = alpha;
                wb.Group.alpha = alpha;
                if (!burstDone && t > 0.55f)
                {
                    burstDone = true;
                    if (_fx != null) _fx.Burst(meet, 22);
                }
                if (t >= 1f) break;
                yield return null;
            }
            wa.Rect.gameObject.SetActive(false);
            wb.Rect.gameObject.SetActive(false);
            wa.Group.alpha = 1f;
            wb.Group.alpha = 1f;
            wa.Rect.localScale = Vector3.one;
            wb.Rect.localScale = Vector3.one;
        }

        public void RestoreTile(TileData tile)
        {
            TileWidget w;
            if (!_byData.TryGetValue(tile, out w)) return;
            w.Rect.gameObject.SetActive(true);
            w.Group.alpha = 1f;
            w.Rect.anchoredPosition = w.Home;
            w.Rect.localScale = Vector3.one;
            StartCoroutine(PopIn(w));
            SortSiblings();
        }

        private IEnumerator PopIn(TileWidget w)
        {
            float start = Time.realtimeSinceStartup;
            while (true)
            {
                float t = Mathf.Clamp01((Time.realtimeSinceStartup - start) / 0.30f);
                w.Rect.localScale = Vector3.one * Mathf.Lerp(0.5f, 1f, Tween.EaseOutBack(t));
                if (t >= 1f) break;
                yield return null;
            }
            w.Rect.localScale = Vector3.one;
        }

        public void Shake(TileData tile)
        {
            TileWidget w;
            if (_byData.TryGetValue(tile, out w))
                StartCoroutine(ShakeRoutine(w));
        }

        private IEnumerator ShakeRoutine(TileWidget w)
        {
            Vector2 home = w.Rect.anchoredPosition;
            float start = Time.realtimeSinceStartup;
            while (true)
            {
                float t = Mathf.Clamp01((Time.realtimeSinceStartup - start) / 0.34f);
                float offset = Mathf.Sin(t * Mathf.PI * 5f) * (1f - t) * _tileW * 0.10f;
                w.Rect.anchoredPosition = home + new Vector2(offset, 0f);
                if (t >= 1f) break;
                yield return null;
            }
            w.Rect.anchoredPosition = w.Selected
                ? w.Home + new Vector2(0f, _tileH * 0.10f)
                : w.Home;
        }

        public void PulseHint(TileData a, TileData b)
        {
            if (_hintRoutine != null) StopCoroutine(_hintRoutine);
            _hintRoutine = StartCoroutine(HintRoutine(a, b));
        }

        private IEnumerator HintRoutine(TileData a, TileData b)
        {
            TileWidget wa, wb;
            _byData.TryGetValue(a, out wa);
            _byData.TryGetValue(b, out wb);
            if (wa != null) wa.Glow.gameObject.SetActive(true);
            if (wb != null) wb.Glow.gameObject.SetActive(true);
            float start = Time.realtimeSinceStartup;
            while (Time.realtimeSinceStartup - start < 2.4f)
            {
                float pulse = 0.35f + 0.35f * Mathf.Sin((Time.realtimeSinceStartup - start) * 7f);
                if (wa != null && !wa.Selected)
                    wa.Glow.color = new Color(0.45f, 0.95f, 0.75f, pulse);
                if (wb != null && !wb.Selected)
                    wb.Glow.color = new Color(0.45f, 0.95f, 0.75f, pulse);
                yield return null;
            }
            if (wa != null && !wa.Selected)
            {
                wa.Glow.color = new Color(1f, 0.8f, 0.3f, 0f);
                wa.Glow.gameObject.SetActive(false);
            }
            if (wb != null && !wb.Selected)
            {
                wb.Glow.color = new Color(1f, 0.8f, 0.3f, 0f);
                wb.Glow.gameObject.SetActive(false);
            }
            _hintRoutine = null;
        }

        /// <summary>Flip remaining tiles after a shuffle.</summary>
        public IEnumerator ShuffleAnimation()
        {
            var alive = new List<TileWidget>();
            foreach (TileWidget w in _widgets)
                if (!w.Data.Removed) alive.Add(w);
            float start = Time.realtimeSinceStartup;
            bool swapped = false;
            while (true)
            {
                float t = Mathf.Clamp01((Time.realtimeSinceStartup - start) / 0.55f);
                float flip = Mathf.Abs(Mathf.Cos(t * Mathf.PI));
                foreach (TileWidget w in alive)
                    w.Rect.localScale = new Vector3(Mathf.Max(0.06f, flip), 1f, 1f);
                if (!swapped && t >= 0.5f)
                {
                    swapped = true;
                    RefreshFaces();
                }
                if (t >= 1f) break;
                yield return null;
            }
            foreach (TileWidget w in alive) w.Rect.localScale = Vector3.one;
        }
    }
}
