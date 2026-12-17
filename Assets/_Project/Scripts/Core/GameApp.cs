using System.Collections;
using Mahjong.Ads;
using Mahjong.Audio;
using Mahjong.Effects;
using Mahjong.Crash;
using Mahjong.Levels;
using Mahjong.PlayGames;
using Mahjong.UI;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace Mahjong.Core
{
    /// <summary>
    /// Entry point. A RuntimeInitializeOnLoadMethod builds the whole game
    /// from code, so pressing Play in any scene (including the empty
    /// scene Unity opens for a fresh project) starts Mahjong. The editor
    /// setup additionally creates Assets/Scenes/Main.unity for builds.
    /// </summary>
    public sealed class GameApp : MonoBehaviour
    {
        public static GameApp Instance { get; private set; }

        // Visible build stamp in the main menu, so it is obvious
        // at a glance which update actually reached this copy.
        public const string BuildStamp = "Version 1.5.2 · 18.12.2026";

        private RectTransform _bgLayer;
        private RectTransform _screenLayer;
        private RectTransform _fxLayer;
        private RectTransform _adsLayer;
        private RectTransform _popupLayer;
        private Button _privacyButton;
        private Text _googleLabel;
        private string _googleText;
        private int _stampTaps;
        private float _stampTapAt;
        private Image _background;
        private GameObject _currentScreen;
        private AmbientFx _fx;
        private bool _loaded;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (Instance != null) return;
            var go = new GameObject("MahjongGame");
            DontDestroyOnLoad(go);
            go.AddComponent<GameApp>();
        }

        private void Awake()
        {
            Instance = this;
            // 60 fps is smooth for this game and far kinder to weak
            // phones and batteries than chasing 120.
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = 60;
            Screen.sleepTimeout = SleepTimeout.SystemSetting;

            if (Camera.main == null)
            {
                var camGo = new GameObject("Main Camera");
                camGo.tag = "MainCamera";
                Camera cam = camGo.AddComponent<Camera>();
                cam.clearFlags = CameraClearFlags.SolidColor;
                cam.backgroundColor = new Color(0.04f, 0.09f, 0.11f);
                camGo.AddComponent<AudioListener>();
                DontDestroyOnLoad(camGo);
            }

            var canvasGo = new GameObject("MahjongCanvas");
            DontDestroyOnLoad(canvasGo);
            Canvas canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1080f, 1920f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<ResponsiveScaler>();
            canvasGo.AddComponent<GraphicRaycaster>();

            // uGUI pointer input on the Input System package:
            // InputSystemUIInputModule is the drop-in replacement
            // for StandaloneInputModule, preconfigured with the
            // default UI actions for mouse and touch. Buttons and
            // tile taps arrive as the same pointer events.
            EventSystem eventSystem = FindFirstObjectByType<EventSystem>();
            if (eventSystem == null)
            {
                var eventGo = new GameObject("EventSystem");
                DontDestroyOnLoad(eventGo);
                eventSystem = eventGo.AddComponent<EventSystem>();
            }
            foreach (StandaloneInputModule legacy in
                     eventSystem.GetComponents<StandaloneInputModule>())
            {
                Destroy(legacy);
            }
            if (eventSystem.GetComponent<InputSystemUIInputModule>() == null)
            {
                eventSystem.gameObject
                    .AddComponent<InputSystemUIInputModule>();
            }

            RectTransform root = (RectTransform)canvasGo.transform;
            _bgLayer = UiKit.Full(root, "BackgroundLayer");
            _screenLayer = UiKit.Full(root, "ScreenLayer");
            _screenLayer.gameObject.AddComponent<SafeAreaFitter>();
            _fxLayer = UiKit.Full(root, "FxLayer");
            _adsLayer = UiKit.Full(root, "AdsLayer");
            _popupLayer = UiKit.Full(root, "PopupLayer");
            _popupLayer.gameObject.AddComponent<SafeAreaFitter>();

            RectTransform bgRect = UiKit.Full(_bgLayer, "Background");
            _background = bgRect.gameObject.AddComponent<Image>();
            _background.color = new Color(0.05f, 0.11f, 0.13f);
            _background.raycastTarget = false;
            bgRect.gameObject.AddComponent<AspectFill>();

            // Soft dark veil so UI stays readable over the painting.
            RectTransform veil = UiKit.Full(_bgLayer, "Veil");
            var veilImage = veil.gameObject.AddComponent<Image>();
            veilImage.color = new Color(0.02f, 0.05f, 0.07f, 0.30f);
            veilImage.raycastTarget = false;

            var crash = gameObject.AddComponent<CrashReporter>();
            crash.Init();
            var playGames = gameObject.AddComponent<PlayGamesManager>();
            playGames.Init();
            playGames.ProgressMerged += () =>
            {
                if (_currentScreen != null &&
                    _currentScreen.name == "MenuScreen") ShowMenu();
            };
            _fx = gameObject.AddComponent<AmbientFx>();
            _fx.Init(_fxLayer);
            gameObject.AddComponent<AudioManager>();
            var ads = gameObject.AddComponent<AdsManager>();
            ads.Init(_adsLayer);
            ads.SetBannerVisible(false);

            StartCoroutine(LoadingFlow());
        }

        public AmbientFx Fx
        {
            get { return _fx; }
        }

        public RectTransform PopupLayer
        {
            get { return _popupLayer; }
        }

        private void SetBackground(string spriteName, float veilAlpha)
        {
            Sprite sprite = AssetBank.Sprite(spriteName);
            if (sprite != null)
            {
                _background.sprite = sprite;
                _background.color = Color.white;
            }
            Transform veil = _bgLayer.Find("Veil");
            if (veil != null)
                veil.GetComponent<Image>().color = new Color(0.02f, 0.05f, 0.07f, veilAlpha);
        }

        private void ReplaceScreen(GameObject screen)
        {
            if (_currentScreen != null) Destroy(_currentScreen);
            _currentScreen = screen;
        }

        // ---------- loading ----------

        private IEnumerator LoadingFlow()
        {
            RectTransform screen = UiKit.Full(_screenLayer, "LoadingScreen");
            ReplaceScreen(screen.gameObject);

            Text title = UiKit.Label(screen, "Title", "MAHJONG", 104, UiKit.Cream);
            title.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            title.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            title.rectTransform.anchoredPosition = new Vector2(0f, 260f);
            title.rectTransform.sizeDelta = new Vector2(880f, 140f);
            title.fontStyle = FontStyle.Bold;

            Text subtitle = UiKit.Label(screen, "Subtitle", Loc.T("subtitle"), 44, UiKit.Gold);
            subtitle.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            subtitle.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            subtitle.rectTransform.anchoredPosition = new Vector2(0f, 165f);
            subtitle.rectTransform.sizeDelta = new Vector2(700f, 70f);

            RectTransform barBack = UiKit.Box(screen, "BarBack", new Vector2(0.5f, 0.5f),
                new Vector2(0f, -60f), new Vector2(720f, 34f));
            var barBackImage = barBack.gameObject.AddComponent<Image>();
            barBackImage.sprite = UiKit.Rounded;
            barBackImage.type = Image.Type.Sliced;
            barBackImage.color = new Color(0f, 0f, 0f, 0.45f);

            RectTransform barFill = UiKit.Rect(barBack, "BarFill",
                new Vector2(0f, 0.12f), new Vector2(0f, 0.88f),
                new Vector2(6f, 0f), new Vector2(6f, 0f));
            var barFillImage = barFill.gameObject.AddComponent<Image>();
            barFillImage.sprite = UiKit.Rounded;
            barFillImage.type = Image.Type.Sliced;
            barFillImage.color = UiKit.Gold;
            barFillImage.raycastTarget = false;

            Text stage = UiKit.Label(screen, "Stage", Loc.T("loading_stage1"), 34, UiKit.Cream);
            stage.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            stage.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            stage.rectTransform.anchoredPosition = new Vector2(0f, -135f);
            stage.rectTransform.sizeDelta = new Vector2(880f, 55f);

            string[] tips =
            {
                Loc.T("tip1"), Loc.T("tip2"), Loc.T("tip3"), Loc.T("tip4")
            };
            Text tip = UiKit.Label(screen, "Tip", tips[0], 31,
                new Color(1f, 0.97f, 0.90f, 0.75f), TextAnchor.MiddleCenter, false);
            tip.rectTransform.anchorMin = new Vector2(0.5f, 0.5f);
            tip.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
            tip.rectTransform.anchoredPosition = new Vector2(0f, -330f);
            tip.rectTransform.sizeDelta = new Vector2(840f, 120f);

            string[] stages =
            {
                Loc.T("loading_stage1"), Loc.T("loading_stage2"),
                Loc.T("loading_stage3"), Loc.T("loading_stage4")
            };

            // Decode art and audio in slices so the bar really moves.
            int tipIndex = 0;
            float tipTimer = 0f;
            foreach (float progress in AssetBank.LoadAll())
            {
                barFill.anchorMax = new Vector2(progress, 0.88f);
                int stageIndex = Mathf.Min(stages.Length - 1,
                    Mathf.FloorToInt(progress * stages.Length));
                stage.text = stages[stageIndex];
                tipTimer += Time.deltaTime;
                if (tipTimer > 1.6f)
                {
                    tipTimer = 0f;
                    tipIndex = (tipIndex + 1) % tips.Length;
                    tip.text = tips[tipIndex];
                }
                yield return null;
            }

            barFill.anchorMax = new Vector2(1f, 0.88f);
            stage.text = Loc.T("loading_done");
            _loaded = true;
            AudioManager.Instance.StartMusic();
            yield return new WaitForSecondsRealtime(0.35f);
            ShowMenu();
        }

        // ---------- menu ----------

        public void ShowMenu()
        {
            if (!_loaded) return;
            SetBackground("bg_menu", 0.22f);
            _fx.SetPetals(true);
            ClearPopups();
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            AdsManager.Instance.SetBannerVisible(true);

            RectTransform screen = UiKit.Full(_screenLayer, "MenuScreen");
            ReplaceScreen(screen.gameObject);
            var group = screen.gameObject.AddComponent<CanvasGroup>();
            group.alpha = 0f;
            StartCoroutine(Tween.Run(0.55f, Tween.EaseOutCubic, t => group.alpha = t));

            // Short working areas (16:9 phones, tablets, landscape
            // fallback) compress the menu stack vertically so the
            // last button never reaches the privacy button or the
            // banner strip. Mirrored in tools/check_screens.py.
            float workH = _screenLayer.rect.height;
            float k = workH > 100f
                ? Mathf.Clamp(workH / 1750f, 0.82f, 1f) : 1f;

            // Ornament lines around the title.
            MakeOrnament(screen, 430f * k);
            Text title = UiKit.Label(screen, "Title", "MAHJONG", 132, UiKit.Cream);
            PlaceCenter(title.rectTransform, new Vector2(0f, 335f * k), new Vector2(920f, 170f));
            title.gameObject.AddComponent<Shadow>().effectColor = new Color(0f, 0f, 0f, 0.55f);

            Text subtitle = UiKit.Label(screen, "Subtitle", Loc.T("subtitle"), 52, UiKit.Gold);
            PlaceCenter(subtitle.rectTransform, new Vector2(0f, 225f * k), new Vector2(700f, 80f));
            MakeOrnament(screen, 150f * k);

            int nextLevel = SaveData.Unlocked;
            LevelDef def = LevelCatalog.Get(nextLevel);
            Text progress = UiKit.Label(screen, "Progress",
                Loc.F("menu_progress", nextLevel + 1, def.ChapterName,
                    SaveData.TotalStars),
                36, new Color(1f, 0.97f, 0.90f, 0.92f));
            PlaceCenter(progress.rectTransform, new Vector2(0f, 55f * k), new Vector2(920f, 60f));

            var buttons = new System.Collections.Generic.List<RectTransform>();
            Button play = UiKit.PrimaryButton(screen, "Play",
                Loc.F("play", nextLevel + 1), new Vector2(0.5f, 0.5f),
                new Vector2(0f, -55f * k), new Vector2(560f, 120f),
                () =>
                {
                    AudioManager.Instance.Play("button");
                    StartLevel(nextLevel);
                }, "icon_play", UiKit.Jade);
            buttons.Add((RectTransform)play.transform);

            Button levels = UiKit.PrimaryButton(screen, "Levels", Loc.T("all_levels"),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -185f * k), new Vector2(560f, 104f),
                () =>
                {
                    AudioManager.Instance.Play("button");
                    ShowMap();
                }, "icon_levels", new Color(0.16f, 0.34f, 0.48f, 1f));
            buttons.Add((RectTransform)levels.transform);

            Button sound = UiKit.PrimaryButton(screen, "Sound",
                SaveData.SoundOn ? Loc.T("sound_on") : Loc.T("sound_off"),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -545f * k), new Vector2(560f, 104f),
                null, SaveData.SoundOn ? "icon_sound_on" : "icon_sound_off",
                new Color(0.30f, 0.26f, 0.42f, 1f));
            sound.onClick.AddListener(() =>
            {
                SaveData.SoundOn = !SaveData.SoundOn;
                SaveData.MusicOn = SaveData.SoundOn;
                AudioManager.Instance.RefreshMusicMute();
                AudioManager.Instance.Play("button");
                ShowMenu();
            });
            Button records = UiKit.PrimaryButton(screen, "Records", Loc.T("records"),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -305f * k), new Vector2(560f, 104f),
                () =>
                {
                    AudioManager.Instance.Play("button");
                    ShowRecords();
                }, "icon_trophy", new Color(0.48f, 0.34f, 0.14f, 1f));
            buttons.Add((RectTransform)records.transform);

            Button language = UiKit.PrimaryButton(screen, "Language", Loc.T("language"),
                new Vector2(0.5f, 0.5f), new Vector2(0f, -425f * k), new Vector2(560f, 104f),
                () =>
                {
                    AudioManager.Instance.Play("button");
                    ShowLanguage();
                }, null, new Color(0.14f, 0.42f, 0.40f, 1f));
            buttons.Add((RectTransform)language.transform);

            buttons.Add((RectTransform)sound.transform);

            // Cascade entrance.
            for (int i = 0; i < buttons.Count; i++)
            {
                RectTransform rect = buttons[i];
                Vector2 home = rect.anchoredPosition;
                rect.anchoredPosition = home + new Vector2(0f, -90f);
                var buttonGroup = rect.gameObject.AddComponent<CanvasGroup>();
                buttonGroup.alpha = 0f;
                int delayIndex = i;
                StartCoroutine(Tween.Run(0.55f, Tween.EaseOutBack, t =>
                {
                    rect.anchoredPosition = Vector2.Lerp(
                        home + new Vector2(0f, -90f), home, Mathf.Clamp01(t));
                    buttonGroup.alpha = Mathf.Clamp01(t * 1.6f);
                }, null, 0.12f + delayIndex * 0.11f));
            }

            _privacyButton = UiKit.PrimaryButton(screen, "Privacy",
                Loc.T("privacy_settings"), new Vector2(0.5f, 0f),
                new Vector2(0f, 132f), new Vector2(470f, 74f),
                () =>
                {
                    AudioManager.Instance.Play("button");
                    if (!AdsManager.Instance.ShowPrivacyOptions())
                        ShowToast(Loc.T("privacy_unavailable"));
                }, null, new Color(0.16f, 0.30f, 0.34f, 0.92f), 12f);
            _privacyButton.gameObject.SetActive(
                AdsManager.PrivacyOptionsRequired);

            // Small Google sign in pill, top right, clear of the
            // title stack and the banner strip. Automatic sign in
            // runs at launch on Android; this is the manual retry
            // and the signed in status. In the editor it is visible
            // for layout checks and explains itself on tap.
            Button google = UiKit.GoogleButton(screen, "GoogleSignIn",
                GoogleButtonText(), new Vector2(1f, 1f),
                new Vector2(-292f, -64f), new Vector2(540f, 84f),
                OnGoogleButton);
            _googleLabel = google.transform.Find("Label")
                .GetComponent<Text>();
            _googleText = _googleLabel.text;

            Text footer = UiKit.Label(screen, "Footer",
                Loc.T("footer"), 30,
                new Color(1f, 0.97f, 0.90f, 0.65f), TextAnchor.MiddleCenter, false);
            footer.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            footer.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            footer.rectTransform.anchoredPosition = new Vector2(0f, 62f);
            footer.rectTransform.sizeDelta = new Vector2(880f, 40f);

            Text version = UiKit.Label(screen, "BuildStamp", BuildStamp, 25,
                new Color(1f, 0.97f, 0.90f, 0.55f),
                TextAnchor.MiddleCenter, false);
            version.rectTransform.anchorMin = new Vector2(0.5f, 0f);
            version.rectTransform.anchorMax = new Vector2(0.5f, 0f);
            version.rectTransform.anchoredPosition = new Vector2(0f, 26f);
            version.rectTransform.sizeDelta = new Vector2(700f, 32f);
            // Hidden crash delivery test: five taps on the version
            // stamp. Invisible in normal play.
            version.raycastTarget = true;
            var stampButton = version.gameObject.AddComponent<Button>();
            stampButton.targetGraphic = version;
            stampButton.onClick.AddListener(OnVersionStampTap);
            CrashReporter.Instance.SetScreen("menu");
        }

        private string GoogleButtonText()
        {
            PlayGamesManager manager = PlayGamesManager.Instance;
#if UNITY_EDITOR
            return Loc.T("google_sign_in");
#else
            if (manager == null ||
                manager.State == PlayGamesManager.AuthState.Unavailable ||
                manager.State == PlayGamesManager.AuthState.Error)
                return Loc.T("google_unavailable");
            if (manager.State == PlayGamesManager.AuthState.SignedIn)
                return string.IsNullOrEmpty(manager.PlayerName)
                    ? Loc.T("google_signed_in_plain")
                    : Loc.F("google_signed_in", manager.PlayerName);
            if (manager.State == PlayGamesManager.AuthState.SigningIn ||
                manager.State == PlayGamesManager.AuthState.Checking)
                return Loc.T("google_signing_in");
            return Loc.T("google_sign_in");
#endif
        }

        private void OnGoogleButton()
        {
            AudioManager.Instance.Play("button");
#if UNITY_EDITOR
            ShowToast(Loc.T("google_android_only"));
#else
            PlayGamesManager manager = PlayGamesManager.Instance;
            if (manager == null) return;
            if (manager.State == PlayGamesManager.AuthState.SignedIn)
            {
                // No sign out in Play Games v2, account management
                // lives in the OS settings. Show the status and
                // sync progress now.
                manager.RequestSync();
                ShowToast(string.IsNullOrEmpty(manager.PlayerName)
                    ? Loc.T("google_status_plain")
                    : Loc.F("google_status", manager.PlayerName));
            }
            else if (manager.State ==
                     PlayGamesManager.AuthState.Unavailable ||
                     manager.State == PlayGamesManager.AuthState.Error)
            {
                ShowToast(Loc.T("google_unavailable"));
            }
            else
            {
                manager.SignIn();
            }
#endif
        }

        private void OnVersionStampTap()
        {
            float now = Time.realtimeSinceStartup;
            if (now - _stampTapAt > 3f) _stampTaps = 0;
            _stampTapAt = now;
            _stampTaps++;
            if (_stampTaps < 5) return;
            _stampTaps = 0;
            if (CrashReporter.Instance != null &&
                CrashReporter.Instance.IsActive)
            {
                ShowToast(Loc.T("google_test_crash"));
                CrashReporter.Instance.TestCrash();
            }
            else
            {
                ShowToast(Loc.T("google_crash_off"));
            }
        }

        private void MakeOrnament(RectTransform parent, float y)
        {
            foreach (float side in new[] { -1f, 1f })
            {
                RectTransform line = UiKit.Box(parent, "Ornament", new Vector2(0.5f, 0.5f),
                    new Vector2(side * 300f, y), new Vector2(300f, 5f));
                var image = line.gameObject.AddComponent<Image>();
                image.sprite = UiKit.Rounded;
                image.type = Image.Type.Sliced;
                image.color = new Color(UiKit.Gold.r, UiKit.Gold.g, UiKit.Gold.b, 0.85f);
                image.raycastTarget = false;
            }
            RectTransform diamond = UiKit.Box(parent, "Diamond", new Vector2(0.5f, 0.5f),
                new Vector2(0f, y), new Vector2(26f, 26f));
            diamond.localRotation = Quaternion.Euler(0f, 0f, 45f);
            var diamondImage = diamond.gameObject.AddComponent<Image>();
            diamondImage.sprite = UiKit.Rounded;
            diamondImage.type = Image.Type.Sliced;
            diamondImage.color = UiKit.Gold;
            diamondImage.raycastTarget = false;
        }

        public static void PlaceCenter(RectTransform rect, Vector2 position, Vector2 size)
        {
            rect.anchorMin = new Vector2(0.5f, 0.5f);
            rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.pivot = new Vector2(0.5f, 0.5f);
            rect.anchoredPosition = position;
            rect.sizeDelta = size;
        }

        // ---------- navigation ----------

        public void ShowMap()
        {
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            AdsManager.Instance.SetBannerVisible(true);
            SetBackground("bg_menu", 0.38f);
            _fx.SetPetals(true);
            ClearPopups();
            RectTransform screen = UiKit.Full(_screenLayer, "MapScreen");
            ReplaceScreen(screen.gameObject);
            CrashReporter.Instance.SetScreen("map");
            var map = screen.gameObject.AddComponent<LevelMapView>();
            map.Init(this);
        }

        public void ShowRecords()
        {
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            AdsManager.Instance.SetBannerVisible(true);
            SetBackground("bg_menu", 0.38f);
            _fx.SetPetals(true);
            ClearPopups();
            RectTransform screen = UiKit.Full(_screenLayer, "RecordsScreen");
            ReplaceScreen(screen.gameObject);
            CrashReporter.Instance.SetScreen("records");
            var records = screen.gameObject.AddComponent<RecordsView>();
            records.Init(this);
        }

        public void ShowLanguage()
        {
            Screen.sleepTimeout = SleepTimeout.SystemSetting;
            AdsManager.Instance.SetBannerVisible(true);
            SetBackground("bg_menu", 0.38f);
            _fx.SetPetals(true);
            ClearPopups();
            RectTransform screen = UiKit.Full(_screenLayer, "LanguageScreen");
            ReplaceScreen(screen.gameObject);
            var language = screen.gameObject.AddComponent<LanguageView>();
            language.Init(this);
        }

        public void StartLevel(int level)
        {
            // Thinking over a board must not dim the screen.
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
            AdsManager.Instance.SetBannerVisible(true);
            SetBackground("bg_game", 0.30f);
            _fx.SetPetals(false);
            ClearPopups();
            RectTransform screen = UiKit.Full(_screenLayer, "GameScreen");
            ReplaceScreen(screen.gameObject);
            CrashReporter.Instance.SetScreen("level", level);
            var game = screen.gameObject.AddComponent<GameScreen>();
            game.Init(this, level);
        }

        private void Update()
        {
            if (_googleLabel != null)
            {
                string text = GoogleButtonText();
                if (text != _googleText)
                {
                    _googleText = text;
                    _googleLabel.text = text;
                }
            }
            if (_privacyButton != null)
            {
                bool show = AdsManager.PrivacyOptionsRequired;
                if (_privacyButton.gameObject.activeSelf != show)
                    _privacyButton.gameObject.SetActive(show);
            }
        }

        /// <summary>Small transient message above the banner strip.</summary>
        public void ShowToast(string text)
        {
            RectTransform panel = UiKit.GlassPanel(_popupLayer, "Toast",
                new Vector2(0.5f, 0f), new Vector2(0f, 120f),
                new Vector2(880f, 96f), 0.85f);
            // The toast eats taps instead of letting them fall
            // through to the privacy button underneath.
            panel.GetComponent<Image>().raycastTarget = true;
            Text toastText = UiKit.Label(panel, "ToastText", text, 32, UiKit.Cream,
                TextAnchor.MiddleCenter, false);
            toastText.rectTransform.offsetMin = new Vector2(24f, 0f);
            toastText.rectTransform.offsetMax = new Vector2(-24f, 0f);
            StartCoroutine(Tween.Run(2.4f, Tween.EaseOutCubic, t =>
            {
                var group = panel.gameObject.GetComponent<CanvasGroup>();
                if (group == null) group = panel.gameObject.AddComponent<CanvasGroup>();
                group.alpha = t < 0.75f ? 1f : 1f - (t - 0.75f) / 0.25f;
            }, () =>
            {
                if (panel != null) Destroy(panel.gameObject);
            }));
        }

        public void ClearPopups()
        {
            for (int i = _popupLayer.childCount - 1; i >= 0; i--)
                Destroy(_popupLayer.GetChild(i).gameObject);
            if (AdsManager.Instance != null)
                AdsManager.Instance.SetBannerSuppressed(false);
        }
    }

    /// <summary>Cover-fit background for portrait and landscape.</summary>
    public sealed class AspectFill : MonoBehaviour
    {
        private RectTransform _rect;
        private Image _image;
        private Vector2 _lastParentSize;
        private Sprite _lastSprite;

        private void Awake()
        {
            _rect = (RectTransform)transform;
            _image = GetComponent<Image>();
        }

        private void Update()
        {
            if (_rect.parent == null) return;
            var parent = (RectTransform)_rect.parent;
            Vector2 size = parent.rect.size;
            if (size == _lastParentSize && _image.sprite == _lastSprite) return;
            _lastParentSize = size;
            _lastSprite = _image.sprite;
            if (size.x < 10f || size.y < 10f) return;

            float aspect = 0.5625f;
            if (_image.sprite != null && _image.sprite.texture.height > 0)
                aspect = _image.sprite.texture.width / (float)_image.sprite.texture.height;
            float parentAspect = size.x / size.y;
            float w, h;
            if (parentAspect > aspect)
            {
                w = size.x;
                h = size.x / aspect;
            }
            else
            {
                h = size.y;
                w = size.y * aspect;
            }
            _rect.anchorMin = new Vector2(0.5f, 0.5f);
            _rect.anchorMax = new Vector2(0.5f, 0.5f);
            _rect.pivot = new Vector2(0.5f, 0.5f);
            _rect.anchoredPosition = Vector2.zero;
            _rect.sizeDelta = new Vector2(w * 1.04f, h * 1.04f);
        }
    }
}
