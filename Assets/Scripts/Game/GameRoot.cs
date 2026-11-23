using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace LineBattle.Game
{
    public enum ScreenId
    {
        None,
        Title,
        DifficultySelect,
        /// <summary>「チュートリアルをプレイする？」</summary>
        TutorialConfirm,
        Tutorial,
        Battle,
        ScoreAttack,
        Result,
        Credits,
        Settings,
    }

    /// <summary>
    /// 画面遷移と UI の土台を作る。
    /// タイトル（スコアアタック／バトル／クレジット／設定）→ 難易度選択 →「チュートリアルをプレイする？」
    /// →（チュートリアル →）各モード → リザルト。モードを始める時は、リトライも含めて毎回確認を出す。
    /// 画面はすべてコードで組み立て、見た目は SkinConfig、数値は GameConfig、音は SoundConfig、文章は CreditsConfig / TutorialConfig から取る。
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
    {
        public const float StageWidth = 1920f;
        public const float StageHeight = 1080f;

        /// <summary>テスト用：null 以外なら PlayerPrefs の代わりにこれへ保存する（シーンを読む前に入れる）。</summary>
        public static IKeyValueStore StoreOverride;

        [SerializeField] private GameConfig config;
        [SerializeField] private SkinConfig skin;
        [SerializeField] private SoundConfig sound;
        [SerializeField] private CreditsConfig credits;
        [SerializeField] private TutorialConfig tutorial;
        [SerializeField] private Camera uiCamera;
        [Tooltip("Unity 標準 UI のボタン画像（UISprite）。ProjectSetup がつなぐ。Skin にボタン画像が無い時に使う")]
        [SerializeField] private Sprite defaultUISprite;
        [Tooltip("Unity 標準 UI の Background（スライダーの溝・トグルの枠・スクロールバー）。ProjectSetup がつなぐ")]
        [SerializeField] private Sprite defaultBackgroundSprite;
        [Tooltip("Unity 標準 UI の Knob（スライダーのつまみ）。ProjectSetup がつなぐ")]
        [SerializeField] private Sprite defaultKnobSprite;
        [Tooltip("Unity 標準 UI の Checkmark（トグルのチェック）。ProjectSetup がつなぐ")]
        [SerializeField] private Sprite defaultCheckmarkSprite;
        [Tooltip("Unity 標準 UI の UIMask（スクロールの表示範囲）。ProjectSetup がつなぐ")]
        [SerializeField] private Sprite defaultMaskSprite;

        private UIFactory _ui;
        private RectTransform _stage;
        private GameObject _title;
        private GameObject _difficulty;
        private GameObject _confirm;
        private GameObject _result;
        private GameObject _credits;
        private GameObject _settings;
        private Text _resultText;
        private Image _resultImage;
        private Text _resultSubText;
        private Image _resultSubImage;
        private Text _creditsText;
        private ScrollRect _creditsScroll;
        private Slider _bgmSlider;
        private Slider _seSlider;
        private Text _bgmValue;
        private Text _seValue;
        private Toggle _cursorToggle;

        public GameConfig Config
        {
            get => config;
            set => config = value;
        }

        /// <summary>素材。差し替えると、次に作る画面（バトル・スコアアタック）から反映される。</summary>
        public SkinConfig Skin
        {
            get => skin;
            set
            {
                skin = value;
                _ui = CreateFactory();
            }
        }

        /// <summary>クレジットの文章。差し替え・書き換えは、次にクレジットを開いた時に反映される。</summary>
        public CreditsConfig Credits
        {
            get => credits;
            set => credits = value;
        }

        /// <summary>チュートリアルの案内文。差し替え・書き換えは、次にチュートリアルを始めた時に反映される。</summary>
        public TutorialConfig Tutorial
        {
            get => tutorial;
            set => tutorial = value;
        }

        public SoundConfig SoundConfig => sound;
        public Sprite DefaultUISprite => defaultUISprite;
        public StandardUISprites StandardSprites => new StandardUISprites
        {
            UISprite = defaultUISprite,
            Background = defaultBackgroundSprite,
            Knob = defaultKnobSprite,
            Checkmark = defaultCheckmarkSprite,
            Mask = defaultMaskSprite,
        };
        public Camera UICamera => uiCamera;
        public Canvas Canvas { get; private set; }
        public ScreenId Current { get; private set; }

        public IKeyValueStore Store { get; private set; }
        public GameSettings Settings { get; private set; }
        public HighScoreStore HighScores { get; private set; }
        public SoundPlayer Sound { get; private set; }
        public GameCursor GameCursor { get; private set; }

        /// <summary>タイトルで選んだモード（難易度選択・確認・リトライで使う）。</summary>
        public GameMode SelectedMode { get; private set; } = GameMode.ScoreAttack;
        public Difficulty LastDifficulty { get; private set; } = Difficulty.Normal;

        /// <summary>今動いているモードの画面（チュートリアル中はチュートリアルとして動いている画面）。</summary>
        public PuzzleScreen Play { get; private set; }
        public BattleScreen Battle => Play as BattleScreen;
        public ScoreAttackScreen ScoreAttack => Play as ScoreAttackScreen;
        public TutorialGuide TutorialGuide { get; private set; }

        public bool LastResultWasClear { get; private set; }
        public GameMode LastResultMode { get; private set; }
        public HighScoreResult LastScoreResult { get; private set; }
        public event Action<ScreenId> ScreenChanged;

        public string CreditsLabel => _creditsText.text;
        public Slider BgmSlider => _bgmSlider;
        public Slider SeSlider => _seSlider;
        public Toggle CursorToggle => _cursorToggle;

        private void Awake()
        {
            if (config == null) config = ScriptableObject.CreateInstance<GameConfig>();
            if (skin == null) skin = ScriptableObject.CreateInstance<SkinConfig>();
            if (sound == null) sound = ScriptableObject.CreateInstance<SoundConfig>();
            if (credits == null) credits = ScriptableObject.CreateInstance<CreditsConfig>();
            if (tutorial == null) tutorial = ScriptableObject.CreateInstance<TutorialConfig>();
            if (uiCamera == null) uiCamera = Camera.main;

            Store = StoreOverride ?? new PlayerPrefsStore();
            Settings = new GameSettings(Store, config.defaultBgmVolume, config.defaultSeVolume);
            HighScores = new HighScoreStore(Store);
            Sound = gameObject.AddComponent<SoundPlayer>();
            Sound.Init(sound, Settings);
            GameCursor = gameObject.AddComponent<GameCursor>();
            GameCursor.Init(Settings, skin);

            _ui = CreateFactory();
            BuildCanvas();
            BuildTitle();
            BuildDifficultySelect();
            BuildTutorialConfirm();
            BuildResult();
            BuildCredits();
            BuildSettings();
            ShowTitle();
        }

        private UIFactory CreateFactory() =>
            new UIFactory(skin, defaultUISprite, StandardSprites) { ButtonClicked = () => Sound?.PlaySe(SoundCue.Button) };

        private void BuildCanvas()
        {
            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.layer = 5;
            canvasGo.transform.SetParent(transform, false);
            Canvas = canvasGo.GetComponent<Canvas>();
            if (uiCamera != null)
            {
                Canvas.renderMode = RenderMode.ScreenSpaceCamera;
                Canvas.worldCamera = uiCamera;
                Canvas.planeDistance = 10f;
            }
            else
            {
                Canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            }
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(StageWidth, StageHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

            // 1920x1080 固定のステージを画面中央に置き、すべてこの上に配置する。
            _stage = UIFactory.CreateRect("Stage", canvasGo.transform);
            _stage.anchorMin = _stage.anchorMax = new Vector2(0.5f, 0.5f);
            _stage.pivot = new Vector2(0.5f, 0.5f);
            _stage.sizeDelta = new Vector2(StageWidth, StageHeight);
            _stage.anchoredPosition = Vector2.zero;

            if (EventSystem.current == null && FindAnyObjectByType<EventSystem>() == null)
            {
                var es = new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));
                es.transform.SetParent(transform, false);
            }
        }

        private GameObject CreateScreen(string name)
        {
            var rt = UIFactory.CreateRect(name, _stage);
            UIFactory.Stretch(rt);
            rt.gameObject.SetActive(false);
            return rt.gameObject;
        }

        // ---------------------------------------------------------------- 画面の組み立て

        private void BuildTitle()
        {
            _title = CreateScreen("TitleScreen");
            var t = _title.transform;
            UIFactory.CreateSkinImage("Background", t, skin.titleBackground, 960, 540, 1920, 1080);
            UIFactory.CreateSkinImage("Logo", t, skin.titleLogo, 960, 760, 1200, 400);
            _ui.CreateButton("Button_ScoreAttack", t, skin.scoreAttackButton, "スコアアタック", 960, 450, () => ShowDifficultySelect(GameMode.ScoreAttack), 400, 100);
            _ui.CreateButton("Button_Battle", t, skin.battleButton, "バトル", 960, 330, () => ShowDifficultySelect(GameMode.Battle), 400, 100);
            _ui.CreateButton("Button_Credits", t, skin.creditsButton, "クレジット", 960, 210, ShowCredits, 400, 100);
            _ui.CreateButton("Button_Settings", t, skin.settingsButton, "設定", 960, 90, ShowSettings, 400, 100);
        }

        private void BuildDifficultySelect()
        {
            _difficulty = CreateScreen("DifficultySelectScreen");
            var t = _difficulty.transform;
            UIFactory.CreateSkinImage("Background", t, skin.titleBackground, 960, 540, 1920, 1080);
            _ui.CreateButton("Button_Easy", t, skin.easyButton, "かんたん", 960, 700, () => ShowTutorialConfirm(SelectedMode, Difficulty.Easy));
            _ui.CreateButton("Button_Normal", t, skin.normalButton, "ふつう", 960, 540, () => ShowTutorialConfirm(SelectedMode, Difficulty.Normal));
            _ui.CreateButton("Button_Hard", t, skin.hardButton, "むずかしい", 960, 380, () => ShowTutorialConfirm(SelectedMode, Difficulty.Hard));
            _ui.CreateButton("Button_DifficultyBack", t, skin.backButton, "戻る", 960, 160, ShowTitle);
        }

        private void BuildTutorialConfirm()
        {
            _confirm = CreateScreen("TutorialConfirmScreen");
            var t = _confirm.transform;
            UIFactory.CreateSkinImage("Background", t, skin.tutorialConfirmBackground, 960, 540, 1920, 1080);
            UIFactory.CreateSkinImage("TutorialConfirmPanel", t, skin.tutorialConfirmPanel, 960, 540, 1200, 600);
            _ui.CreateText("TutorialConfirmText", t, "チュートリアルをプレイする？", 56, 960, 640, 1100, 120);
            _ui.CreateButton("Button_TutorialYes", t, skin.tutorialYesButton, "する", 740, 420, StartTutorial);
            _ui.CreateButton("Button_TutorialNo", t, skin.tutorialNoButton, "しない", 1180, 420, () => StartMode(SelectedMode, LastDifficulty));
        }

        private void BuildResult()
        {
            _result = CreateScreen("ResultScreen");
            var t = _result.transform;
            UIFactory.CreateSkinImage("Background", t, skin.titleBackground, 960, 540, 1920, 1080);
            _resultImage = UIFactory.CreateSkinImage("ResultImage", t, null, 960, 720, 1000, 300);
            // 結果の区別は遊ぶのに必要なので、画像が無い時だけ標準の文字で出す
            _resultText = _ui.CreateText("ResultText", t, "", 64, 960, 720, 1000, 300);
            _resultSubImage = UIFactory.CreateSkinImage("ResultSubImage", t, null, 960, 560, 1000, 150);
            _resultSubText = _ui.CreateText("ResultSubText", t, "", 48, 960, 560, 1000, 150);
            _ui.CreateButton("Button_Retry", t, skin.retryButton, "リトライ", 960, 380, () => ShowTutorialConfirm(LastResultMode, LastDifficulty));
            _ui.CreateButton("Button_Title", t, skin.titleButton, "タイトルへ", 960, 220, ShowTitle);
        }

        private void BuildCredits()
        {
            _credits = CreateScreen("CreditsScreen");
            var t = _credits.transform;
            UIFactory.CreateSkinImage("Background", t, skin.creditsBackground, 960, 540, 1920, 1080);
            _creditsText = _ui.CreateScrollText("CreditsScroll", t, skin.creditsPanel, 36, 960, 600, 1400, 700, out _creditsScroll);
            _ui.CreateButton("Button_CreditsBack", t, skin.backButton, "戻る", 960, 140, ShowTitle);
        }

        private void BuildSettings()
        {
            _settings = CreateScreen("SettingsScreen");
            var t = _settings.transform;
            UIFactory.CreateSkinImage("Background", t, skin.settingsBackground, 960, 540, 1920, 1080);

            _ui.CreateText("BgmLabel", t, "BGM", 40, 530, 760, 300, 60, TextAnchor.MiddleRight);
            _bgmSlider = _ui.CreateSlider("Slider_Bgm", t, 1010, 760);
            _bgmValue = _ui.CreateText("BgmValue", t, "", 40, 1420, 760, 160, 60, TextAnchor.MiddleLeft);
            _bgmSlider.onValueChanged.AddListener(v =>
            {
                Settings.SetBgmVolume(v);
                RefreshSettingsLabels();
            });

            _ui.CreateText("SeLabel", t, "SE", 40, 530, 620, 300, 60, TextAnchor.MiddleRight);
            _seSlider = _ui.CreateSlider("Slider_Se", t, 1010, 620);
            _seValue = _ui.CreateText("SeValue", t, "", 40, 1420, 620, 160, 60, TextAnchor.MiddleLeft);
            _seSlider.onValueChanged.AddListener(v =>
            {
                Settings.SetSeVolume(v);
                RefreshSettingsLabels();
            });

            _cursorToggle = _ui.CreateToggle("Toggle_GameCursor", t, "ゲーム内カーソルの適用", 1010, 480);
            _cursorToggle.onValueChanged.AddListener(on => Settings.SetUseGameCursor(on));

            _ui.CreateButton("Button_SettingsBack", t, skin.backButton, "戻る", 960, 200, ShowTitle);
        }

        /// <summary>設定画面の部品を、保存されている値に合わせる（保存はしない）。</summary>
        private void RefreshSettingsWidgets()
        {
            _bgmSlider.SetValueWithoutNotify(Settings.BgmVolume);
            _seSlider.SetValueWithoutNotify(Settings.SeVolume);
            _cursorToggle.SetIsOnWithoutNotify(Settings.UseGameCursor);
            RefreshSettingsLabels();
        }

        private void RefreshSettingsLabels()
        {
            _bgmValue.text = Mathf.RoundToInt(Settings.BgmVolume * 100f).ToString();
            _seValue.text = Mathf.RoundToInt(Settings.SeVolume * 100f).ToString();
        }

        // ---------------------------------------------------------------- 遷移

        private void SetScreen(ScreenId id)
        {
            Current = id;
            _title.SetActive(id == ScreenId.Title);
            _difficulty.SetActive(id == ScreenId.DifficultySelect);
            _confirm.SetActive(id == ScreenId.TutorialConfirm);
            _result.SetActive(id == ScreenId.Result);
            _credits.SetActive(id == ScreenId.Credits);
            _settings.SetActive(id == ScreenId.Settings);
            if (Play != null) Play.gameObject.SetActive(id == ScreenId.Battle || id == ScreenId.ScoreAttack || id == ScreenId.Tutorial);
            Sound.PlayBgm(BgmFor(id));
            ScreenChanged?.Invoke(id);
        }

        private BgmCue BgmFor(ScreenId id)
        {
            switch (id)
            {
                case ScreenId.Battle: return BgmCue.Battle;
                case ScreenId.ScoreAttack: return BgmCue.ScoreAttack;
                case ScreenId.Tutorial: return SelectedMode == GameMode.Battle ? BgmCue.Battle : BgmCue.ScoreAttack;
                case ScreenId.Result: return BgmCue.Result;
                default: return BgmCue.Title;
            }
        }

        public void ShowTitle()
        {
            DestroyPlay();
            SetScreen(ScreenId.Title);
        }

        public void ShowDifficultySelect(GameMode mode)
        {
            SelectedMode = mode;
            SetScreen(ScreenId.DifficultySelect);
        }

        public void ShowCredits()
        {
            _creditsText.text = credits != null ? credits.text : "";
            _creditsScroll.verticalNormalizedPosition = 1f;
            SetScreen(ScreenId.Credits);
        }

        public void ShowSettings()
        {
            RefreshSettingsWidgets();
            SetScreen(ScreenId.Settings);
        }

        /// <summary>モードを始める前の「チュートリアルをプレイする？」。毎回出す。</summary>
        public void ShowTutorialConfirm(GameMode mode, Difficulty difficulty)
        {
            DestroyPlay();
            SelectedMode = mode;
            LastDifficulty = difficulty;
            SetScreen(ScreenId.TutorialConfirm);
        }

        /// <summary>選んだモードのチュートリアル。最後まで進むかスキップで本編へ。</summary>
        public void StartTutorial()
        {
            var mode = SelectedMode;
            var difficulty = LastDifficulty;
            DestroyPlay();
            Play = CreatePlayScreen(mode, difficulty, tutorialMode: true);
            var overlay = UIFactory.CreateRect("TutorialOverlay", Play.transform);
            UIFactory.Stretch(overlay);
            TutorialGuide = overlay.gameObject.AddComponent<TutorialGuide>();
            var steps = tutorial != null ? tutorial.Steps(mode) : null;
            TutorialGuide.Init(Play, _ui, skin, steps, () => StartMode(mode, difficulty));
            SetScreen(ScreenId.Tutorial);
        }

        /// <summary>モードの本編を始める（確認・チュートリアルは通らない）。</summary>
        public void StartMode(GameMode mode, Difficulty difficulty)
        {
            DestroyPlay();
            SelectedMode = mode;
            LastDifficulty = difficulty;
            Play = CreatePlayScreen(mode, difficulty, tutorialMode: false);
            SetScreen(mode == GameMode.Battle ? ScreenId.Battle : ScreenId.ScoreAttack);
        }

        /// <summary>バトルの本編を始める。</summary>
        public void StartBattle(Difficulty difficulty) => StartMode(GameMode.Battle, difficulty);

        private PuzzleScreen CreatePlayScreen(GameMode mode, Difficulty difficulty, bool tutorialMode)
        {
            int seed = config.randomSeed != 0 ? config.randomSeed : Environment.TickCount;
            var rt = UIFactory.CreateRect(tutorialMode ? "TutorialScreen" : mode == GameMode.Battle ? "BattleScreen" : "ScoreAttackScreen", _stage);
            UIFactory.Stretch(rt);
            PuzzleScreen screen;
            if (mode == GameMode.Battle)
            {
                var battle = rt.gameObject.AddComponent<BattleScreen>();
                battle.IsTutorial = tutorialMode;
                battle.Init(this, _ui, config, skin, difficulty, seed);
                screen = battle;
            }
            else
            {
                var score = rt.gameObject.AddComponent<ScoreAttackScreen>();
                score.IsTutorial = tutorialMode;
                score.Init(this, _ui, config, skin, difficulty, seed, HighScores.Get(difficulty));
                screen = score;
            }
            return screen;
        }

        public void ShowResult(bool cleared)
        {
            LastResultMode = GameMode.Battle;
            LastResultWasClear = cleared;
            var sprite = cleared ? skin.resultClear : skin.resultGameOver;
            SetResultLine(_resultImage, _resultText, sprite, cleared ? "CLEAR" : "GAME OVER");
            SetResultLine(_resultSubImage, _resultSubText, null, "");
            DestroyPlay();
            SetScreen(ScreenId.Result);
        }

        /// <summary>スコアアタックの終了。ハイスコアを難易度ごとに保存し、スコアと更新したかを出す。</summary>
        public void ShowScoreResult(int score)
        {
            LastResultMode = GameMode.ScoreAttack;
            LastResultWasClear = false;
            LastScoreResult = HighScores.Submit(LastDifficulty, score);
            SetResultLine(_resultImage, _resultText, null, $"スコア {score}");
            if (LastScoreResult.IsNewRecord)
                SetResultLine(_resultSubImage, _resultSubText, skin.resultNewRecord, "ハイスコア更新");
            else
                SetResultLine(_resultSubImage, _resultSubText, null, $"ハイスコア {LastScoreResult.Best}");
            DestroyPlay();
            SetScreen(ScreenId.Result);
        }

        /// <summary>画像があれば画像だけ、無ければ標準の文字で出す。</summary>
        private static void SetResultLine(Image image, Text text, Sprite sprite, string fallback)
        {
            image.sprite = sprite;
            image.enabled = sprite != null;
            text.text = sprite != null ? "" : fallback;
        }

        private void DestroyPlay()
        {
            TutorialGuide = null;
            if (Play == null) return;
            // Destroy は次のフレームまで残るので、先に隠して入力・検索の対象から外す
            Play.gameObject.SetActive(false);
            Play.name += " (destroyed)";
            Destroy(Play.gameObject);
            Play = null;
        }

        public Button FindButton(string name)
        {
            foreach (var b in GetComponentsInChildren<Button>(true))
                if (b.name == name) return b;
            return null;
        }
    }
}
