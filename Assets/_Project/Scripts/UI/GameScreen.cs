using System.Collections;
using System.Collections.Generic;
using Mahjong.Ads;
using Mahjong.Audio;
using Mahjong.Board;
using Mahjong.Core;
using Mahjong.Crash;
using Mahjong.PlayGames;
using Mahjong.Effects;
using Mahjong.Levels;
using UnityEngine;
using UnityEngine.UI;

namespace Mahjong.UI
{
    /// <summary>
    /// One level: glass HUD, board, combo scoring, hint, undo, shuffle,
    /// pause, victory and no-moves flow.
    /// </summary>
    public sealed class GameScreen : MonoBehaviour
    {
        private GameApp _app;
        private LevelDef _def;
        private List<TileData> _tiles;
        private BoardView _board;
        private RectTransform _boardRect;
        private Vector2 _lastBoardSize;

        private Text _scoreLabel;
        private Text _timeLabel;
        private Text _comboLabel;
        private Text _leftLabel;
        private Text _hintCountLabel;
        private Text _undoCountLabel;
        private Text _shuffleCountLabel;

        private TileData _selected;
        private readonly Stack<TileData[]> _undoStack = new Stack<TileData[]>();
        private int _score;
        private int _combo;
        private int _bestCombo;
        private float _comboTimer;
        private float _elapsed;
        private int _hintsUsed;
        private int _shufflesUsed;
        private int _undosUsed;
        private bool _busy;
        private bool _paused;
        private bool _finished;
        private int _lastShownSecond = -1;
        private Rng _rng;

        private const int HintLimit = 5;
        private const int ShuffleLimit = 3;
        private const int UndoLimit = 10;

        public void Init(GameApp app, int level)
        {
            _app = app;
            _def = LevelCatalog.Get(level);
            _rng = new Rng(_def.Seed ^ 0xABCDEF01u);
            _tiles = LevelCatalog.Generate(_def);
            RectTransform screen = (RectTransform)transform;

            BuildHud(screen);

            _boardRect = UiKit.Rect(screen, "BoardArea",
                Vector2.zero, Vector2.one,
                new Vector2(18f, 168f), new Vector2(-18f, -184f));
            var boardGo = new GameObject("BoardView", typeof(RectTransform));
            boardGo.transform.SetParent(screen, false);
            var boardRectFull = (RectTransform)boardGo.transform;
            boardRectFull.anchorMin = Vector2.zero;
            boardRectFull.anchorMax = Vector2.one;
            boardRectFull.offsetMin = Vector2.zero;
            boardRectFull.offsetMax = Vector2.zero;
            _board = boardGo.AddComponent<BoardView>();
            _board.Init(_boardRect, _app.Fx);
            _board.TileClicked += OnTileClicked;

            BuildBottomBar(screen);
            StartCoroutine(StartLevelFlow());
        }

        private void BuildHud(RectTransform screen)
        {
            RectTransform hud = UiKit.GlassPanel(screen, "Hud",
                new Vector2(0.5f, 1f), new Vector2(0f, -92f), new Vector2(1020f, 148f), 0.58f);
            hud.anchorMin = new Vector2(0f, 1f);
            hud.anchorMax = new Vector2(1f, 1f);
            hud.offsetMin = new Vector2(22f, -166f);
            hud.offsetMax = new Vector2(-22f, -18f);

            UiKit.IconButton(hud, "Back", "icon_back", new Vector2(0f, 0.5f),
                new Vector2(70f, 0f), 88f, () =>
                {
                    AudioManager.Instance.Play("button");
                    _app.ShowMap();
                });

            Text title = UiKit.Label(hud, "Title",
                Loc.T("level_word") + " " + (_def.Index + 1) + "  ·  " + _def.Name, 42, UiKit.Cream,
                TextAnchor.MiddleLeft);
            // Stretch between the back button and the chips, so a
            // long chapter name shrinks inside its own box and
            // never runs under the score chip on narrow canvases.
            title.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            title.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            title.rectTransform.offsetMin = new Vector2(140f, -2f);
            title.rectTransform.offsetMax = new Vector2(-355f, 54f);

            _leftLabel = UiKit.Label(hud, "Left", "", 32,
                new Color(1f, 0.97f, 0.90f, 0.80f), TextAnchor.MiddleLeft, false);
            _leftLabel.rectTransform.anchorMin = new Vector2(0f, 0.5f);
            _leftLabel.rectTransform.anchorMax = new Vector2(1f, 0.5f);
            _leftLabel.rectTransform.offsetMin = new Vector2(142f, -54f);
            _leftLabel.rectTransform.offsetMax = new Vector2(-355f, -10f);

            _scoreLabel = MakeChip(hud, "Score", new Vector2(-250f, 26f), "0");
            _timeLabel = MakeChip(hud, "Time", new Vector2(-250f, -34f), "0:00");

            UiKit.IconButton(hud, "Pause", "icon_pause", new Vector2(1f, 0.5f),
                new Vector2(-70f, 0f), 88f, () =>
                {
                    AudioManager.Instance.Play("button");
                    ShowPause();
                });

            _comboLabel = UiKit.Label(screen, "Combo", "", 54, UiKit.Gold);
            _comboLabel.rectTransform.anchorMin = new Vector2(0.5f, 1f);
            _comboLabel.rectTransform.anchorMax = new Vector2(0.5f, 1f);
            _comboLabel.rectTransform.anchoredPosition = new Vector2(0f, -232f);
            _comboLabel.rectTransform.sizeDelta = new Vector2(600f, 70f);
        }

        private Text MakeChip(RectTransform parent, string name, Vector2 position, string value)
        {
            RectTransform chip = UiKit.Box(parent, name, new Vector2(1f, 0.5f),
                position, new Vector2(180f, 54f));
            var image = chip.gameObject.AddComponent<Image>();
            image.sprite = UiKit.Rounded;
            image.type = Image.Type.Sliced;
            image.color = UiKit.GlassLight;
            image.raycastTarget = false;
            return UiKit.Label(chip, "Value", value, 36, UiKit.Cream);
        }

        private void BuildBottomBar(RectTransform screen)
        {
            RectTransform bar = UiKit.GlassPanel(screen, "BottomBar",
                new Vector2(0.5f, 0f), new Vector2(0f, 84f), new Vector2(1020f, 140f), 0.58f);
            bar.anchorMin = new Vector2(0f, 0f);
            bar.anchorMax = new Vector2(1f, 0f);
            bar.offsetMin = new Vector2(22f, 16f);
            bar.offsetMax = new Vector2(-22f, 156f);

            _hintCountLabel = MakeToolButton(bar, "Hint", "icon_hint", Loc.T("hint"),
                new Vector2(-300f, 6f), OnHint);
            _undoCountLabel = MakeToolButton(bar, "Undo", "icon_undo", Loc.T("undo"),
                new Vector2(0f, 6f), OnUndo);
            _shuffleCountLabel = MakeToolButton(bar, "Shuffle", "icon_shuffle", Loc.T("shuffle"),
                new Vector2(300f, 6f), OnShuffle);
            RefreshCounts();
        }

        private Text MakeToolButton(RectTransform parent, string name, string icon,
            string caption, Vector2 position, System.Action onClick)
        {
            RectTransform holder = UiKit.Box(parent, name, new Vector2(0.5f, 0.5f),
                position, new Vector2(270f, 126f));
            UiKit.IconButton(holder, "Button", icon, new Vector2(0.5f, 0.5f),
                new Vector2(-52f, 8f), 96f, onClick);
            Text count = UiKit.Label(holder, "Count", "", 40, UiKit.Gold,
                TextAnchor.MiddleLeft);
            count.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            count.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            count.rectTransform.pivot = new Vector2(0f, 0.5f);
            count.rectTransform.anchoredPosition = new Vector2(6f, 10f);
            count.rectTransform.sizeDelta = new Vector2(110f, 52f);
            Text label = UiKit.Label(holder, "Caption", caption, 29,
                new Color(1f, 0.97f, 0.90f, 0.85f), TextAnchor.MiddleCenter, false);
            label.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            label.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            label.rectTransform.anchoredPosition = new Vector2(0f, 12f);
            label.rectTransform.sizeDelta = new Vector2(270f, 40f);
            return count;
        }

        private IEnumerator StartLevelFlow()
        {
            _busy = true;
            yield return null;
            Canvas.ForceUpdateCanvases();
            _board.Build(_tiles, _boardRect.rect.size);
            _lastBoardSize = _boardRect.rect.size;
            RefreshHud();
            AudioManager.Instance.Play("deal", 0.8f);
            yield return _board.DealAnimation();
            _busy = false;
            CheckNoMoves();
        }

        private void Update()
        {
            if (_boardRect != null && _boardRect.rect.size != _lastBoardSize &&
                _boardRect.rect.size.x > 50f)
            {
                _lastBoardSize = _boardRect.rect.size;
                _board.Layout(_lastBoardSize);
                _board.RefreshStates(_selected, _tiles);
            }

            if (_paused || _finished || _busy) return;
            _elapsed += Time.deltaTime;
            int shownSecond = Mathf.FloorToInt(_elapsed);
            if (shownSecond != _lastShownSecond)
            {
                _lastShownSecond = shownSecond;
                _timeLabel.text = FormatTime(_elapsed);
            }
            if (_combo > 0)
            {
                _comboTimer -= Time.deltaTime;
                if (_comboTimer <= 0f)
                {
                    _combo = 0;
                    _comboLabel.text = "";
                }
            }
        }

        private static string FormatTime(float seconds)
        {
            int total = Mathf.FloorToInt(seconds);
            return (total / 60) + ":" + (total % 60).ToString("00");
        }

        private void RefreshHud()
        {
            _scoreLabel.text = _score.ToString();
            _timeLabel.text = FormatTime(_elapsed);
            _leftLabel.text = Loc.F("tiles_left",
                BoardModel.Remaining(_tiles), _def.ChapterName);
        }

        private void RefreshCounts()
        {
            _hintCountLabel.text = (HintLimit - _hintsUsed).ToString();
            _undoCountLabel.text = (UndoLimit - _undosUsed).ToString();
            _shuffleCountLabel.text = (ShuffleLimit - _shufflesUsed).ToString();
        }

        // ---------- gameplay ----------

        private void OnTileClicked(TileData tile)
        {
            if (_busy || _paused || _finished || tile.Removed) return;

            if (!BoardModel.IsFree(_tiles, tile))
            {
                AudioManager.Instance.Play("error", 0.7f);
                _board.Shake(tile);
                return;
            }

            if (_selected == null)
            {
                _selected = tile;
                AudioManager.Instance.Play("select", 0.85f);
                _board.RefreshStates(_selected, _tiles);
                return;
            }

            if (_selected == tile)
            {
                _selected = null;
                AudioManager.Instance.Play("click", 0.7f);
                _board.RefreshStates(null, _tiles);
                return;
            }

            if (BoardModel.Matches(_selected, tile))
            {
                TileData first = _selected;
                _selected = null;
                StartCoroutine(MatchFlow(first, tile));
            }
            else
            {
                AudioManager.Instance.Play("error", 0.8f);
                _board.Shake(tile);
                _board.Shake(_selected);
                _combo = 0;
                _comboLabel.text = "";
                _selected = tile;
                _board.RefreshStates(_selected, _tiles);
            }
        }

        private IEnumerator MatchFlow(TileData a, TileData b)
        {
            _busy = true;
            a.Removed = true;
            b.Removed = true;
            _undoStack.Push(new[] { a, b });
            _combo = _comboTimer > 0f ? _combo + 1 : 1;
            if (_combo > _bestCombo) _bestCombo = _combo;
            _comboTimer = 4.5f;
            int gained = 100 + (_combo - 1) * 40 + a.Z * 15;
            _score += gained;
            AudioManager.Instance.PlayMatch(_combo);
            if (_combo >= 2)
            {
                _comboLabel.text = Loc.F("combo", _combo, gained);
                _comboLabel.rectTransform.localScale = Vector3.one * 1.35f;
                StartCoroutine(Tween.Run(0.35f, Tween.EaseOutBack, t =>
                    _comboLabel.rectTransform.localScale =
                        Vector3.one * Mathf.Lerp(1.35f, 1f, Mathf.Clamp01(t))));
            }
            RefreshHud();
            yield return _board.MatchAnimation(a, b);
            _board.RefreshStates(null, _tiles);
            RefreshHud();
            _busy = false;

            if (BoardModel.Remaining(_tiles) == 0)
                WinFlow();
            else
                CheckNoMoves();
        }

        private void CheckNoMoves()
        {
            if (_finished) return;
            if (BoardModel.FindPair(_tiles) != null) return;
            if (BoardModel.Remaining(_tiles) == 0) return;
            ShowNoMoves();
        }

        private void OnHint()
        {
            if (_busy || _paused || _finished) return;
            if (_hintsUsed >= HintLimit)
            {
                AudioManager.Instance.Play("error", 0.7f);
                return;
            }
            TileData[] pair = BoardModel.FindPair(_tiles);
            if (pair == null)
            {
                ShowNoMoves();
                return;
            }
            _hintsUsed++;
            _score = Mathf.Max(0, _score - 30);
            AudioManager.Instance.Play("select", 0.9f, 1.3f);
            _board.PulseHint(pair[0], pair[1]);
            RefreshCounts();
            RefreshHud();
        }

        private void OnUndo()
        {
            if (_busy || _paused || _finished) return;
            if (_undoStack.Count == 0 || _undosUsed >= UndoLimit)
            {
                AudioManager.Instance.Play("error", 0.7f);
                return;
            }
            TileData[] pair = _undoStack.Pop();
            pair[0].Removed = false;
            pair[1].Removed = false;
            _undosUsed++;
            _selected = null;
            _combo = 0;
            _comboLabel.text = "";
            _score = Mathf.Max(0, _score - 50);
            AudioManager.Instance.Play("click", 0.9f, 0.8f);
            _board.RestoreTile(pair[0]);
            _board.RestoreTile(pair[1]);
            _board.RefreshStates(null, _tiles);
            RefreshCounts();
            RefreshHud();
        }

        private void OnShuffle()
        {
            if (_busy || _paused || _finished) return;
            if (_shufflesUsed >= ShuffleLimit)
            {
                AudioManager.Instance.Play("error", 0.7f);
                return;
            }
            StartCoroutine(ShuffleFlow());
        }

        private IEnumerator ShuffleFlow()
        {
            _busy = true;
            _selected = null;
            bool ok = LevelCatalog.RedealRemaining(_tiles, _rng);
            if (ok)
            {
                _shufflesUsed++;
                _score = Mathf.Max(0, _score - 80);
                AudioManager.Instance.Play("shuffle", 0.95f);
                yield return _board.ShuffleAnimation();
            }
            else
            {
                AudioManager.Instance.Play("error", 0.8f);
            }
            _board.RefreshStates(null, _tiles);
            RefreshCounts();
            RefreshHud();
            _busy = false;
            if (ok) CheckNoMoves();
        }

        // ---------- popups ----------

        private RectTransform MakePopup(string name, Vector2 size)
        {
            _paused = true;
            // The native banner draws above the canvas; suppress it
            // so popup taps can never land on the ad. The reserved
            // strip stays, so nothing jumps.
            if (AdsManager.Instance != null)
                AdsManager.Instance.SetBannerSuppressed(true);
            RectTransform dim = UiKit.Full(_app.PopupLayer, name + "Dim");
            var dimImage = dim.gameObject.AddComponent<Image>();
            dimImage.color = new Color(0.01f, 0.03f, 0.05f, 0f);
            StartCoroutine(Tween.Run(0.30f, Tween.EaseOutCubic,
                t => dimImage.color = new Color(0.01f, 0.03f, 0.05f, 0.62f * t)));

            RectTransform panel = UiKit.GlassPanel(dim, name, new Vector2(0.5f, 0.5f),
                Vector2.zero, size, 0.88f);
            panel.localScale = Vector3.one * 0.82f;
            var group = panel.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            StartCoroutine(Tween.Run(0.42f, Tween.EaseOutBack, t =>
            {
                panel.localScale = Vector3.one * Mathf.Lerp(0.82f, 1f, t);
                group.alpha = Mathf.Clamp01(t * 1.8f);
            }));
            return panel;
        }

        private void ClosePopup()
        {
            _app.ClearPopups(); // also unsuppresses the banner
            _paused = false;
        }

        private void ShowPause()
        {
            if (_finished) return;
            RectTransform panel = MakePopup("PausePopup", new Vector2(760f, 860f));
            Text title = UiKit.Label(panel, "Title", Loc.T("pause"), 68, UiKit.Cream);
            GameApp.PlaceCenter(title.rectTransform, new Vector2(0f, 320f),
                new Vector2(600f, 90f));
            Text info = UiKit.Label(panel, "Info",
                Loc.T("level_word") + " " + (_def.Index + 1) + "  ·  " + _def.Name +
                "\n" + Loc.F("score_time", _score, FormatTime(_elapsed)),
                36, new Color(1f, 0.97f, 0.90f, 0.85f), TextAnchor.MiddleCenter, false);
            GameApp.PlaceCenter(info.rectTransform, new Vector2(0f, 205f),
                new Vector2(640f, 110f));

            UiKit.PrimaryButton(panel, "Resume", Loc.T("resume"), new Vector2(0.5f, 0.5f),
                new Vector2(0f, 60f), new Vector2(520f, 116f), () =>
                {
                    AudioManager.Instance.Play("button");
                    ClosePopup();
                }, "icon_play", UiKit.Jade);
            UiKit.PrimaryButton(panel, "Restart", Loc.T("restart"), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -90f), new Vector2(520f, 116f), () =>
                {
                    AudioManager.Instance.Play("button");
                    _app.StartLevel(_def.Index);
                }, "icon_restart", new Color(0.16f, 0.34f, 0.48f, 1f));
            UiKit.PrimaryButton(panel, "Sound",
                SaveData.SoundOn ? Loc.T("sound_on") : Loc.T("sound_off"),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -240f), new Vector2(520f, 116f),
                () =>
                {
                    SaveData.SoundOn = !SaveData.SoundOn;
                    SaveData.MusicOn = SaveData.SoundOn;
                    AudioManager.Instance.RefreshMusicMute();
                    AudioManager.Instance.Play("button");
                    _app.ClearPopups();
                    ShowPause();
                }, SaveData.SoundOn ? "icon_sound_on" : "icon_sound_off",
                new Color(0.30f, 0.26f, 0.42f, 1f));
            UiKit.PrimaryButton(panel, "Home", Loc.T("home"), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -390f + 60f), new Vector2(520f, 116f), () =>
                {
                    AudioManager.Instance.Play("button");
                    _app.ShowMenu();
                }, "icon_home", new Color(0.42f, 0.30f, 0.20f, 1f));
        }

        private void ShowNoMoves()
        {
            if (_finished) return;
            AudioManager.Instance.Play("lose", 0.8f);
            RectTransform panel = MakePopup("NoMovesPopup", new Vector2(780f, 700f));
            Text title = UiKit.Label(panel, "Title", Loc.T("no_moves_title"), 64, UiKit.Cream);
            GameApp.PlaceCenter(title.rectTransform, new Vector2(0f, 245f),
                new Vector2(640f, 90f));
            Text info = UiKit.Label(panel, "Info",
                Loc.T("no_moves_text"),
                37, new Color(1f, 0.97f, 0.90f, 0.88f), TextAnchor.MiddleCenter, false);
            GameApp.PlaceCenter(info.rectTransform, new Vector2(0f, 120f),
                new Vector2(660f, 120f));

            bool canShuffle = _shufflesUsed < ShuffleLimit;
            UiKit.PrimaryButton(panel, "Shuffle",
                canShuffle ? Loc.T("shuffle_action") : Loc.T("shuffle_empty"),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(560f, 120f),
                () =>
                {
                    AudioManager.Instance.Play("button");
                    ClosePopup();
                    if (canShuffle) OnShuffle();
                    else _app.StartLevel(_def.Index);
                }, "icon_shuffle", UiKit.Jade);
            UiKit.PrimaryButton(panel, "Undo", Loc.T("undo_move"),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -195f), new Vector2(560f, 112f),
                () =>
                {
                    AudioManager.Instance.Play("button");
                    ClosePopup();
                    OnUndo();
                }, "icon_undo", new Color(0.16f, 0.34f, 0.48f, 1f));
        }

        private void WinFlow()
        {
            _finished = true;
            int timeBonus = Mathf.Max(0, Mathf.RoundToInt(_def.TileCount * 6f - _elapsed * 2f));
            _score += timeBonus;
            float par = _def.TileCount * 2.4f;
            int stars = 1;
            if (_elapsed < par * 1.7f && _hintsUsed <= 3) stars = 2;
            if (_elapsed < par && _hintsUsed <= 1 && _shufflesUsed == 0) stars = 3;
            SaveData.RecordWin(_def.Index, stars, _score, _elapsed, _bestCombo);
            CrashReporter.Instance.SetScreen("win", _def.Index);
            if (PlayGamesManager.Instance != null)
                PlayGamesManager.Instance.RequestSync();
            AudioManager.Instance.Play("win", 1f);
            _app.Fx.Confetti(80);
            StartCoroutine(WinPopupDelayed(stars, timeBonus));
        }

        private IEnumerator WinPopupDelayed(int stars, int timeBonus)
        {
            yield return new WaitForSecondsRealtime(0.85f);
            _app.Fx.Confetti(50);
            RectTransform panel = MakePopup("WinPopup", new Vector2(820f, 980f));

            RectTransform trophy = UiKit.Box(panel, "Trophy", new Vector2(0.5f, 0.5f),
                new Vector2(0f, 360f), new Vector2(170f, 170f));
            var trophyImage = trophy.gameObject.AddComponent<Image>();
            trophyImage.sprite = AssetBank.Sprite("icon_trophy");
            trophyImage.preserveAspect = true;
            trophyImage.raycastTarget = false;
            trophy.localScale = Vector3.zero;
            StartCoroutine(Tween.Run(0.6f, Tween.EaseOutBack,
                t => trophy.localScale = Vector3.one * Mathf.Max(0f, t), null, 0.15f));

            Text title = UiKit.Label(panel, "Title", Loc.T("win_title"), 62, UiKit.Cream);
            GameApp.PlaceCenter(title.rectTransform, new Vector2(0f, 225f),
                new Vector2(720f, 86f));

            // Stars pop in one by one.
            for (int s = 0; s < 3; s++)
            {
                float size = s == 1 ? 150f : 118f;
                RectTransform starRect = UiKit.Box(panel, "Star" + s, new Vector2(0.5f, 0.5f),
                    new Vector2((s - 1) * 165f, 95f + (s == 1 ? 22f : 0f)),
                    new Vector2(size, size));
                var star = starRect.gameObject.AddComponent<Image>();
                star.sprite = AssetBank.Sprite(s < stars ? "icon_star" : "icon_star_empty");
                star.preserveAspect = true;
                star.raycastTarget = false;
                starRect.localScale = Vector3.zero;
                int captured = s;
                StartCoroutine(Tween.Run(0.55f, Tween.EaseOutBounce,
                    t => starRect.localScale = Vector3.one * Mathf.Max(0f, t),
                    () =>
                    {
                        if (captured < stars)
                            AudioManager.Instance.Play("match", 0.7f, 1f + captured * 0.26f);
                    }, 0.35f + s * 0.28f));
            }

            Text info = UiKit.Label(panel, "Info",
                Loc.F("win_info", _score, timeBonus,
                    FormatTime(_elapsed), SaveData.BestScore(_def.Index)),
                37, new Color(1f, 0.97f, 0.90f, 0.90f), TextAnchor.MiddleCenter, false);
            GameApp.PlaceCenter(info.rectTransform, new Vector2(0f, -55f),
                new Vector2(720f, 120f));

            bool hasNext = _def.Index + 1 < LevelCatalog.Count;
            UiKit.PrimaryButton(panel, "Next",
                hasNext ? Loc.T("next_level") : Loc.T("all_done"),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -205f), new Vector2(580f, 124f),
                () =>
                {
                    AudioManager.Instance.Play("button");
                    if (hasNext) _app.StartLevel(_def.Index + 1);
                    else _app.ShowMap();
                }, "icon_play", UiKit.Jade);
            UiKit.PrimaryButton(panel, "Replay", Loc.T("replay"),
                new Vector2(0.5f, 0.5f), new Vector2(-180f, -355f), new Vector2(340f, 108f),
                () =>
                {
                    AudioManager.Instance.Play("button");
                    _app.StartLevel(_def.Index);
                }, "icon_restart", new Color(0.16f, 0.34f, 0.48f, 1f));
            UiKit.PrimaryButton(panel, "Map", Loc.T("levels_word"),
                new Vector2(0.5f, 0.5f), new Vector2(180f, -355f), new Vector2(340f, 108f),
                () =>
                {
                    AudioManager.Instance.Play("button");
                    _app.ShowMap();
                }, "icon_levels", new Color(0.30f, 0.26f, 0.42f, 1f));
        }
    }
}
