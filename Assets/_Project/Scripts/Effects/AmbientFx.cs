using System.Collections.Generic;
using Mahjong.Core;
using Mahjong.UI;
using UnityEngine;
using UnityEngine.UI;

namespace Mahjong.Effects
{
    /// <summary>
    /// Lightweight UI particle layer: falling sakura petals in menus,
    /// spark bursts on matches, confetti rain on victory. All sprites
    /// are pooled Images. An adaptive quality tier watches frame
    /// time: on a weak phone petals spawn slower, fewer stay alive
    /// and bursts shrink, so beauty degrades gracefully instead of
    /// dragging the frame rate down.
    /// </summary>
    public sealed class AmbientFx : MonoBehaviour
    {
        private sealed class Particle
        {
            public RectTransform Rect;
            public Image Image;
            public Vector2 Velocity;
            public float Gravity;
            public float Spin;
            public float Life;
            public float MaxLife;
            public float SwayPhase;
            public float SwayAmount;
            public bool Petal;
            public bool Active;
        }

        private readonly List<Particle> _particles = new List<Particle>();
        private RectTransform _layer;
        private float _petalTimer;
        private bool _petalsOn;
        private bool _paused;
        private int _quality; // 0 full, 1 reduced, 2 minimal
        private float _frameEma = 1f / 60f;
        private float _qualityTimer;
        private readonly Rng _rng = new Rng(1234567u);

        private static readonly float[] PetalInterval = { 0.35f, 0.7f, 1.2f };
        private static readonly int[] MaxPetals = { 36, 22, 12 };
        private static readonly float[] BurstScale = { 1f, 0.65f, 0.4f };

        public void Init(RectTransform layer)
        {
            _layer = layer;
            for (int i = 0; i < 90; i++)
            {
                RectTransform rect = UiKit.Box(layer, "Fx" + i, new Vector2(0.5f, 0.5f),
                    Vector2.zero, new Vector2(24f, 24f));
                var image = rect.gameObject.AddComponent<Image>();
                image.raycastTarget = false;
                image.preserveAspect = true;
                rect.gameObject.SetActive(false);
                _particles.Add(new Particle { Rect = rect, Image = image });
            }
        }

        public void SetPetals(bool on)
        {
            _petalsOn = on;
        }

        private void OnApplicationPause(bool paused)
        {
            _paused = paused;
        }

        private int ScaledCount(int count)
        {
            return Mathf.Max(4, Mathf.RoundToInt(count * BurstScale[_quality]));
        }

        private Particle Take()
        {
            for (int i = 0; i < _particles.Count; i++)
                if (!_particles[i].Active) return _particles[i];
            return null;
        }

        private Vector2 LayerSize
        {
            get { return _layer != null ? _layer.rect.size : new Vector2(1080f, 1920f); }
        }

        private void SpawnPetal(bool anywhere)
        {
            int alive = 0;
            for (int i = 0; i < _particles.Count; i++)
                if (_particles[i].Active && _particles[i].Petal) alive++;
            if (alive >= MaxPetals[_quality]) return;
            Particle p = Take();
            if (p == null) return;
            Vector2 size = LayerSize;
            float scale = 0.6f + _rng.NextFloat() * 0.9f;
            p.Rect.sizeDelta = new Vector2(34f, 34f) * scale;
            p.Rect.anchoredPosition = new Vector2(
                (_rng.NextFloat() - 0.5f) * size.x,
                anywhere ? (_rng.NextFloat() - 0.5f) * size.y : size.y * 0.55f);
            p.Image.sprite = AssetBank.Sprite("petal");
            p.Image.color = new Color(1f, 0.85f + _rng.NextFloat() * 0.15f, 0.90f, 0.85f);
            p.Velocity = new Vector2(-18f - _rng.NextFloat() * 30f, -55f - _rng.NextFloat() * 55f);
            p.Gravity = 0f;
            p.Spin = (_rng.NextFloat() - 0.5f) * 160f;
            p.MaxLife = 14f;
            p.Life = 0f;
            p.SwayPhase = _rng.NextFloat() * 6.28f;
            p.SwayAmount = 26f + _rng.NextFloat() * 30f;
            p.Petal = true;
            p.Active = true;
            p.Rect.gameObject.SetActive(true);
        }

        /// <summary>Golden spark burst at a canvas position (layer local).</summary>
        public void Burst(Vector2 position, int count = 16, Color? tint = null)
        {
            Color color = tint.HasValue ? tint.Value : UiKit.Gold;
            count = ScaledCount(count);
            for (int i = 0; i < count; i++)
            {
                Particle p = Take();
                if (p == null) return;
                float angle = _rng.NextFloat() * Mathf.PI * 2f;
                float speed = 120f + _rng.NextFloat() * 340f;
                float scale = 0.5f + _rng.NextFloat() * 0.9f;
                p.Rect.sizeDelta = new Vector2(30f, 30f) * scale;
                p.Rect.anchoredPosition = position;
                p.Image.sprite = AssetBank.Sprite("spark");
                p.Image.color = color;
                p.Velocity = new Vector2(Mathf.Cos(angle) * speed, Mathf.Sin(angle) * speed);
                p.Gravity = -260f;
                p.Spin = 0f;
                p.MaxLife = 0.55f + _rng.NextFloat() * 0.45f;
                p.Life = 0f;
                p.SwayAmount = 0f;
                p.Petal = false;
                p.Active = true;
                p.Rect.gameObject.SetActive(true);
            }
        }

        /// <summary>Confetti rain from the top of the screen.</summary>
        public void Confetti(int count = 70)
        {
            Color[] palette =
            {
                UiKit.Gold, UiKit.Jade, new Color(0.95f, 0.45f, 0.55f),
                new Color(0.45f, 0.65f, 0.95f), new Color(0.98f, 0.85f, 0.45f),
                new Color(0.75f, 0.55f, 0.95f)
            };
            Vector2 size = LayerSize;
            count = ScaledCount(count);
            for (int i = 0; i < count; i++)
            {
                Particle p = Take();
                if (p == null) return;
                p.Rect.sizeDelta = new Vector2(16f + _rng.NextFloat() * 14f, 10f + _rng.NextFloat() * 10f);
                p.Rect.anchoredPosition = new Vector2(
                    (_rng.NextFloat() - 0.5f) * size.x,
                    size.y * (0.52f + _rng.NextFloat() * 0.25f));
                p.Image.sprite = UiKit.Rounded;
                p.Image.color = palette[_rng.NextInt(palette.Length)];
                p.Velocity = new Vector2((_rng.NextFloat() - 0.5f) * 90f,
                    -160f - _rng.NextFloat() * 190f);
                p.Gravity = -60f;
                p.Spin = (_rng.NextFloat() - 0.5f) * 540f;
                p.MaxLife = 3.2f + _rng.NextFloat() * 1.2f;
                p.Life = 0f;
                p.SwayPhase = _rng.NextFloat() * 6.28f;
                p.SwayAmount = 40f;
                p.Petal = false;
                p.Active = true;
                p.Rect.gameObject.SetActive(true);
            }
        }

        private void Update()
        {
            if (_layer == null || _paused) return;
            float dt = Time.deltaTime;

            // Adaptive quality from smoothed frame time, reviewed
            // every two seconds with hysteresis so it cannot flap.
            if (Time.unscaledDeltaTime > 0f)
                _frameEma = Mathf.Lerp(_frameEma,
                    Mathf.Min(Time.unscaledDeltaTime, 0.1f), 0.05f);
            _qualityTimer += dt;
            if (_qualityTimer > 2f)
            {
                _qualityTimer = 0f;
                float fps = 1f / Mathf.Max(_frameEma, 0.001f);
                if (fps < 28f) _quality = 2;
                else if (fps < 45f) _quality = Mathf.Max(_quality, 1);
                else if (fps > 55f && _quality > 0) _quality--;
            }

            if (_petalsOn)
            {
                _petalTimer -= dt;
                if (_petalTimer <= 0f)
                {
                    _petalTimer = PetalInterval[_quality];
                    SpawnPetal(false);
                }
            }

            Vector2 size = LayerSize;
            for (int i = 0; i < _particles.Count; i++)
            {
                Particle p = _particles[i];
                if (!p.Active) continue;
                p.Life += dt;
                p.Velocity.y += p.Gravity * dt;
                Vector2 pos = p.Rect.anchoredPosition + p.Velocity * dt;
                if (p.SwayAmount > 0f)
                    pos.x += Mathf.Sin(p.SwayPhase + p.Life * 2.1f) * p.SwayAmount * dt;
                p.Rect.anchoredPosition = pos;
                if (p.Spin != 0f)
                    p.Rect.localRotation = Quaternion.Euler(0f, 0f,
                        p.Rect.localEulerAngles.z + p.Spin * dt);

                float t = p.Life / p.MaxLife;
                Color color = p.Image.color;
                if (p.Petal)
                {
                    color.a = 0.85f * Mathf.Clamp01(Mathf.Min(p.Life * 2f, (1f - t) * 3f));
                }
                else
                {
                    color.a = Mathf.Clamp01(1f - t * t);
                }
                p.Image.color = color;

                bool below = pos.y < -size.y * 0.62f;
                if (p.Life >= p.MaxLife || below)
                {
                    p.Active = false;
                    p.Rect.gameObject.SetActive(false);
                }
            }
        }
    }
}
