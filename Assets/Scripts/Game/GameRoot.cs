using System;
using LineBattle.Core;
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
        /// <summary>キャラ選択（1 人しかいない時は出ない）</summary>
        CharacterSelect,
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
    /// タイトル（スコアアタック／バトル／クレジット／設定）→ 難易度選択 → キャラ選択（1 人なら飛ばす）→「チュートリアルをプレイする？」
    /// →（チュートリアル →）各モード → リザルト。モードを始める時は、リトライも含めて毎回確認を出す。
    /// 画面はすべてコードで組み立て、見た目は SkinConfig、数値は GameConfig、音は SoundConfig、文章は CreditsConfig / TutorialConfig から取る。
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
    {
        public const float StageWidth = 1920f;
        public const float StageHeight = 1080f;

        /// <summary>テスト用：null 以外なら PlayerPrefs の代わりにこれへ保存する（シーンを読む前に入れる）。</summary>
        public static IKeyValueStore StoreOverride;

        /// <summary>テスト用：null 以外なら Skin.asset の代わりにこれで画面を組み立てる（シーンを読む前に入れる）。</summary>
        public static SkinConfig SkinOverride;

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
        private GameObject _characterSelect;
        private RectTransform _characterRow;
        private Toggle[] _characterToggles = new Toggle[0];
        private CharacterView[] _characterViews = new CharacterView[0];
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
        private Toggle[] _cursorStyleToggles = new Toggle[0];
        private Toggle[] _cursorColorToggles = new Toggle[0];
        private Slider _cursorSizeSlider;
        private Text _cursorSizeValue;
        private bool _syncingSettingsWidgets;
        private Toggle _fullscreenToggle;
        private Text _resultStatsText;
        private CharacterView _resultCharacter;
        private GameObject _pause;
        private GameObject _returnTitleConfirm;
        private readonly Text[] _difficultyHighScores = new Text[3];
        private readonly Image[] _difficultyHighScorePlates = new Image[3];
        private bool _settingsFromPause;

        public GameConfig Config
        {
            get => config;
            set
            {
                config = value;
                if (GameCursor != null) GameCursor.SetConfig(config);
            }
        }

        /// <summary>素材。差し替えると、次に作る画面（バトル・スコアアタック）から反映される。</summary>
        public SkinConfig Skin
        {
            get => skin;
            set
            {
                skin = value;
                _ui = CreateFactory();
                if (GameCursor != null) GameCursor.SetSkin(skin);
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

        /// <summary>音源。差し替えるとすぐ反映される（次に鳴らす SE・次に切り替える BGM から）。</summary>
        public SoundConfig SoundConfig
        {
            get => sound;
            set
            {
                sound = value;
                if (Sound != null) Sound.Init(sound, Settings);
            }
        }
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
        public DisplayModeController DisplayMode { get; private set; }

        /// <summary>プレイ中（バトル・スコアアタック・チュートリアル）に一時停止している。</summary>
        public bool IsPaused { get; private set; }

        /// <summary>一時停止から設定を開いている（「戻る」で一時停止に戻る）。</summary>
        public bool IsPauseSettingsOpen => IsPaused && _settingsFromPause;

        public bool IsReturnTitleConfirmOpen { get; private set; }

        public bool IsPlayStopped => IsPaused || IsReturnTitleConfirmOpen;

        /// <summary>一時停止のキー（P）。テストで差し替える。</summary>
        public Func<bool> PauseKeyPressed = () => Input.GetKeyDown(KeyCode.P);

        public Func<bool> EscapeKeyPressed = () => Input.GetKeyDown(KeyCode.Escape);

        public Action QuitGame = GameQuitHandler.QuitGame;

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
        /// <summary>最後のリザルトに出した記録（最大連鎖・消したブロック数）。</summary>
        public PlayStats LastStats { get; private set; }
        public event Action<ScreenId> ScreenChanged;

        /// <summary>今選んでいるキャラ（最後に選んだ物を保存。一覧の範囲外なら先頭）。</summary>
        public CharacterSprites SelectedCharacter => skin.Character(Settings.CharacterIndex);

        public SpecialConfig SelectedSpecial => config.Special(Settings.CharacterIndex < skin.CharacterCount ? Settings.CharacterIndex : 0);

        /// <summary>キャラ選択の画面の選択肢（SkinConfig.characters の順。画面を開くたびに作り直す）。</summary>
        public Toggle[] CharacterToggles => _characterToggles;
        public CharacterView[] CharacterViews => _characterViews;
        /// <summary>リザルトのキャラの表示（確認用）。</summary>
        public CharacterView ResultCharacter => _resultCharacter;

        public string CreditsLabel => _creditsText.text;
        public Slider BgmSlider => _bgmSlider;
        public Slider SeSlider => _seSlider;
        public Toggle CursorToggle => _cursorToggle;
        /// <summary>設定画面の「カーソルの種類」（SkinConfig.cursorStyles の順）。</summary>
        public Toggle[] CursorStyleToggles => _cursorStyleToggles;
        /// <summary>設定画面の「カーソルの色」の色見本（GameConfig.cursorColors の順）。</summary>
        public Toggle[] CursorColorToggles => _cursorColorToggles;
        /// <summary>設定画面の「カーソルの大きさ」（1 ドットの倍率。範囲は GameConfig）。</summary>
        public Slider CursorSizeSlider => _cursorSizeSlider;
        public string CursorSizeLabel => _cursorSizeValue.text;
        public Toggle FullscreenToggle => _fullscreenToggle;
        public string ResultStatsLabel => _resultStatsText.text;
        public string DifficultyHighScoreLabel(Difficulty d) => _difficultyHighScores[(int)d].text;
        public bool DifficultyHighScoreVisible(Difficulty d) => _difficultyHighScores[(int)d].gameObject.activeInHierarchy;

        private void Awake()
        {
            if (config == null) config = ScriptableObject.CreateInstance<GameConfig>();
            if (SkinOverride != null) skin = SkinOverride;
            if (skin == null) skin = ScriptableObject.CreateInstance<SkinConfig>();
            if (sound == null) sound = ScriptableObject.CreateInstance<SoundConfig>();
            if (credits == null) credits = ScriptableObject.CreateInstance<CreditsConfig>();
            if (tutorial == null) tutorial = ScriptableObject.CreateInstance<TutorialConfig>();
            if (uiCamera == null) uiCamera = Camera.main;
            Time.timeScale = 1f;

            Store = StoreOverride ?? new PlayerPrefsStore();
            Settings = new GameSettings(Store, config.defaultBgmVolume, config.defaultSeVolume);
            HighScores = new HighScoreStore(Store);
            Sound = gameObject.AddComponent<SoundPlayer>();
            Sound.Init(sound, Settings);
            GameCursor = gameObject.AddComponent<GameCursor>();
            GameCursor.Init(Settings, skin, config);
            DisplayMode = gameObject.AddComponent<DisplayModeController>();
            DisplayMode.Init(Settings);

            _ui = CreateFactory();
            BuildCanvas();
            BuildTitle();
            BuildDifficultySelect();
            BuildCharacterSelect();
            BuildTutorialConfirm();
            BuildResult();
            BuildCredits();
            BuildSettings();
            BuildPause();
            BuildReturnTitleConfirm();
            ShowTitle();
            if (SmokeRunner.Requested()) gameObject.AddComponent<SmokeRunner>().Init(this);
        }

        private void OnDestroy()
        {
            // 一時停止のまま破棄されても時間を止めたままにしない
            Time.timeScale = 1f;
            GameQuitHandler.SetIsEnabled(true);
        }

        private void Update()
        {
            GameQuitHandler.SetIsEnabled(false);
            if (EscapeKeyPressed != null && EscapeKeyPressed()) HandleEscape();
            else if (PauseKeyPressed != null && PauseKeyPressed()) TogglePause();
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
            UIFactory.CreateBackground("Background", t, skin.titleBackground, 960, 540, 1920, 1080);
            UIFactory.CreateSkinImage("Logo", t, skin.titleLogo, 960, 760, 1200, 400);
            _ui.CreateButton("Button_ScoreAttack", t, skin.scoreAttackButton, "スコアアタック", 960, 450, () => ShowDifficultySelect(GameMode.ScoreAttack), 400, 100);
            _ui.CreateButton("Button_Battle", t, skin.battleButton, "バトル", 960, 330, () => ShowDifficultySelect(GameMode.Battle), 400, 100);
            _ui.CreateButton("Button_Credits", t, skin.creditsButton, "クレジット", 960, 210, ShowCredits, 400, 100);
            _ui.CreateButton("Button_Settings", t, skin.settingsButton, "設定", 960, 90, ShowSettings, 400, 100);
            _ui.CreateText("EscQuitHint", t, "ESCでゲーム終了", 32, 1680, 48, 400, 48, TextAnchor.LowerRight);
        }

        private void BuildDifficultySelect()
        {
            _difficulty = CreateScreen("DifficultySelectScreen");
            var t = _difficulty.transform;
            UIFactory.CreateBackground("Background", t, skin.titleBackground, 960, 540, 1920, 1080);
            _ui.CreateButton("Button_Easy", t, skin.easyButton, "かんたん", 960, 700, () => ShowCharacterSelect(SelectedMode, Difficulty.Easy));
            _ui.CreateButton("Button_Normal", t, skin.normalButton, "ふつう", 960, 540, () => ShowCharacterSelect(SelectedMode, Difficulty.Normal));
            _ui.CreateButton("Button_Hard", t, skin.hardButton, "むずかしい", 960, 380, () => ShowCharacterSelect(SelectedMode, Difficulty.Hard));
            _ui.CreateButton("Button_DifficultyBack", t, skin.backButton, "戻る", 960, 160, ShowTitle);

            // スコアアタックの時だけ、難易度ごとのハイスコアをボタンの右に出す
            float[] ys = { 700, 540, 380 };
            for (int i = 0; i < ys.Length; i++)
            {
                var d = (Difficulty)i;
                _difficultyHighScorePlates[i] = UIFactory.CreateSkinImage("HighScorePlate_" + d, t, skin.highScorePlate, 1360, ys[i], 360, 80);
                _difficultyHighScores[i] = _ui.CreateText("HighScore_" + d, t, "", 36, 1360, ys[i], 360, 80);
            }
        }

        private void RefreshDifficultyHighScores()
        {
            bool show = SelectedMode == GameMode.ScoreAttack;
            for (int i = 0; i < _difficultyHighScores.Length; i++)
            {
                var best = HighScores.Get((Difficulty)i);
                _difficultyHighScores[i].text = best.HasValue ? $"ハイスコア {best.Value}" : "ハイスコア ―";
                _difficultyHighScores[i].gameObject.SetActive(show);
                _difficultyHighScorePlates[i].gameObject.SetActive(show);
            }
        }

        private void BuildCharacterSelect()
        {
            _characterSelect = CreateScreen("CharacterSelectScreen");
            var t = _characterSelect.transform;
            UIFactory.CreateBackground("Background", t, skin.characterSelectBackground, 960, 540, 1920, 1080);
            _ui.CreateText("CharacterSelectText", t, "キャラクターを選ぶ", 56, 960, 900, 1100, 120);
            _characterRow = UIFactory.CreateRect("Characters", t);
            UIFactory.Stretch(_characterRow);
            _ui.CreateButton("Button_CharacterDecide", t, skin.characterDecideButton, "決定", 960, 300, DecideCharacter);
            _ui.CreateButton("Button_CharacterBack", t, skin.backButton, "戻る", 960, 160, () => ShowDifficultySelect(SelectedMode));
        }

        /// <summary>選択肢（待機の画像＋名前のトグル。1 つだけ選べる。画像を押しても選べる）を、今の Skin の一覧から作り直す。</summary>
        private void RebuildCharacterRow()
        {
            foreach (var old in _characterToggles)
            {
                if (old == null) continue;
                old.gameObject.SetActive(false); // Destroy は次のフレームまで残るので先に隠す
                old.name += " (destroyed)";
                Destroy(old.gameObject);
            }
            int n = skin.CharacterCount;
            _characterToggles = new Toggle[n];
            _characterViews = new CharacterView[n];
            var group = _characterRow.gameObject.GetComponent<ToggleGroup>();
            if (group == null) group = _characterRow.gameObject.AddComponent<ToggleGroup>();
            group.allowSwitchOff = false;

            const float toggleWidth = 220f, toggleHeight = 48f, toggleY = 450f;
            float pitch = n > 0 ? Mathf.Min(420f, 1800f / n) : 0f;
            var box = new Vector2(Mathf.Min(PuzzleScreen.CharacterBox.x, pitch), PuzzleScreen.CharacterBox.y);
            int selected = Settings.CharacterIndex < n ? Settings.CharacterIndex : 0;
            for (int i = 0; i < n; i++)
            {
                var c = skin.Character(i);
                float x = Mathf.Round(960f + (i - (n - 1) / 2f) * pitch);
                string label = string.IsNullOrEmpty(c.displayName) ? $"キャラ{i + 1}" : c.displayName;
                var toggle = _ui.CreateToggle($"Toggle_Character_{i}", _characterRow, label, x, toggleY, toggleWidth, toggleHeight);
                // 画像はトグルの子にして、押すとトグルが反応するようにする（トグルの左下が原点）
                var view = new CharacterView($"Character_{i}", toggle.transform, toggleWidth / 2, 220f, box, raycast: true);
                view.Show(c, CharacterPose.Idle);
                toggle.SetIsOnWithoutNotify(i == selected);
                _characterToggles[i] = toggle;
                _characterViews[i] = view;
            }
            // 全部の ON / OFF を決めてから 1 つだけ選べるようにする
            foreach (var toggle in _characterToggles) toggle.group = group;
        }

        private void DecideCharacter()
        {
            int index = Array.FindIndex(_characterToggles, x => x.isOn);
            Settings.SetCharacterIndex(Mathf.Max(0, index));
            ShowTutorialConfirm(SelectedMode, LastDifficulty);
        }

        private void BuildTutorialConfirm()
        {
            _confirm = CreateScreen("TutorialConfirmScreen");
            var t = _confirm.transform;
            UIFactory.CreateBackground("Background", t, skin.tutorialConfirmBackground, 960, 540, 1920, 1080);
            UIFactory.CreateSkinImage("TutorialConfirmPanel", t, skin.tutorialConfirmPanel, 960, 540, 1200, 600);
            _ui.CreateText("TutorialConfirmText", t, "チュートリアルをプレイする？", 56, 960, 640, 1100, 120);
            _ui.CreateButton("Button_TutorialYes", t, skin.tutorialYesButton, "する", 740, 420, StartTutorial);
            _ui.CreateButton("Button_TutorialNo", t, skin.tutorialNoButton, "しない", 1180, 420, () => StartMode(SelectedMode, LastDifficulty));
        }

        private void BuildResult()
        {
            _result = CreateScreen("ResultScreen");
            var t = _result.transform;
            UIFactory.CreateBackground("Background", t, skin.titleBackground, 960, 540, 1920, 1080);
            UIFactory.CreateSkinImage("ResultPanel", t, skin.resultPanel, 960, 660, 1200, 560);
            _resultImage = UIFactory.CreateSkinImage("ResultImage", t, null, 960, 800, 1000, 300);
            // 結果の区別は遊ぶのに必要なので、画像が無い時だけ標準の文字で出す
            _resultText = _ui.CreateText("ResultText", t, "", 64, 960, 800, 1000, 300);
            _resultSubImage = UIFactory.CreateSkinImage("ResultSubImage", t, null, 960, 630, 1000, 150);
            _resultSubText = _ui.CreateText("ResultSubText", t, "", 48, 960, 630, 1000, 150);
            _resultStatsText = _ui.CreateText("ResultStatsText", t, "", 40, 960, 490, 1200, 60);
            _resultCharacter = new CharacterView("ResultCharacter", t, 200, 540, PuzzleScreen.CharacterBox);
            _ui.CreateButton("Button_Retry", t, skin.retryButton, "リトライ", 960, 360, () => ShowTutorialConfirm(LastResultMode, LastDifficulty));
            _ui.CreateButton("Button_Title", t, skin.titleButton, "タイトルへ", 960, 210, ShowTitle);
        }

        private void BuildCredits()
        {
            _credits = CreateScreen("CreditsScreen");
            var t = _credits.transform;
            UIFactory.CreateBackground("Background", t, skin.creditsBackground, 960, 540, 1920, 1080);
            _creditsText = _ui.CreateScrollText("CreditsScroll", t, skin.creditsPanel, 36, 960, 600, 1400, 700, out _creditsScroll);
            _ui.CreateButton("Button_CreditsBack", t, skin.backButton, "戻る", 960, 140, ShowTitle);
        }

        private void BuildSettings()
        {
            _settings = CreateScreen("SettingsScreen");
            var t = _settings.transform;
            UIFactory.CreateBackground("Background", t, skin.settingsBackground, 960, 540, 1920, 1080);

            _ui.CreateText("BgmLabel", t, "BGM", 40, 530, 880, 300, 60, TextAnchor.MiddleRight);
            _bgmSlider = _ui.CreateSlider("Slider_Bgm", t, 1010, 880);
            _bgmValue = _ui.CreateText("BgmValue", t, "", 40, 1420, 880, 160, 60, TextAnchor.MiddleLeft);
            _bgmSlider.onValueChanged.AddListener(v =>
            {
                Settings.SetBgmVolume(v);
                RefreshSettingsLabels();
            });

            _ui.CreateText("SeLabel", t, "SE", 40, 530, 760, 300, 60, TextAnchor.MiddleRight);
            _seSlider = _ui.CreateSlider("Slider_Se", t, 1010, 760);
            _seValue = _ui.CreateText("SeValue", t, "", 40, 1420, 760, 160, 60, TextAnchor.MiddleLeft);
            _seSlider.onValueChanged.AddListener(v =>
            {
                Settings.SetSeVolume(v);
                RefreshSettingsLabels();
            });

            _cursorToggle = _ui.CreateToggle("Toggle_GameCursor", t, "ゲーム内カーソルの適用", 1010, 640);
            _cursorToggle.onValueChanged.AddListener(on => Settings.SetUseGameCursor(on));

            BuildCursorStyleToggles(t, 560);
            BuildCursorColorSwatches(t, 480);
            _ui.CreateText("CursorSizeLabel", t, "カーソルの大きさ", 40, 430, 400, 500, 60, TextAnchor.MiddleRight);
            _cursorSizeSlider = _ui.CreateSlider("Slider_CursorSize", t, 1010, 400);
            _cursorSizeSlider.wholeNumbers = true;
            _cursorSizeValue = _ui.CreateText("CursorSizeValue", t, "", 40, 1420, 400, 160, 60, TextAnchor.MiddleLeft);
            _cursorSizeSlider.onValueChanged.AddListener(v =>
            {
                if (_syncingSettingsWidgets) return;
                Settings.SetCursorScale(Mathf.RoundToInt(v));
                RefreshSettingsLabels();
            });

            _fullscreenToggle = _ui.CreateToggle("Toggle_Fullscreen", t, "フルスクリーン", 1010, 320);
            _fullscreenToggle.onValueChanged.AddListener(on => Settings.SetFullscreen(on));

            _ui.CreateButton("Button_SettingsBack", t, skin.backButton, "戻る", 960, 200, SettingsBack);
        }

        /// <summary>
        /// 「カーソルの種類」を SkinConfig.cursorStyles の順に 1 列に並べる（Unity 標準のトグル。1 つだけ選べる）。
        /// 選ぶとすぐ保存し、ゲーム内カーソルに反映される。
        /// </summary>
        private void BuildCursorStyleToggles(Transform t, float y)
        {
            const float w = 200f, gap = 20f, left = 710f; // 左端をトグル（中心 1010・幅 600）にそろえる
            _ui.CreateText("CursorStyleLabel", t, "カーソルの種類", 40, 430, y, 500, 60, TextAnchor.MiddleRight);
            var row = UIFactory.CreateRect("CursorStyles", t);
            UIFactory.Stretch(row);
            var group = row.gameObject.AddComponent<ToggleGroup>();
            group.allowSwitchOff = false;
            var styles = skin.cursorStyles ?? new CursorStyle[0];
            _cursorStyleToggles = new Toggle[styles.Length];
            for (int i = 0; i < styles.Length; i++)
            {
                int index = i;
                var toggle = _ui.CreateToggle($"Toggle_CursorStyle_{i}", row, CursorStyleName(i), left + w / 2 + i * (w + gap), y, w);
                toggle.isOn = false;
                toggle.group = group;
                toggle.onValueChanged.AddListener(on =>
                {
                    if (on) Settings.SetCursorStyleIndex(index);
                });
                _cursorStyleToggles[i] = toggle;
            }
        }

        private string CursorStyleName(int i)
        {
            var style = skin != null && skin.cursorStyles != null && i < skin.cursorStyles.Length ? skin.cursorStyles[i] : null;
            return style != null && !string.IsNullOrEmpty(style.displayName) ? style.displayName : $"種類{i + 1}";
        }

        /// <summary>
        /// 「カーソルの色」の色見本を GameConfig.cursorColors の順に 1 列に並べる（Unity 標準のトグル。1 つだけ選べる）。
        /// 選ぶとすぐ保存し、ゲーム内カーソルの塗りに反映される。
        /// </summary>
        private void BuildCursorColorSwatches(Transform t, float y)
        {
            const float size = 56f, gap = 24f, left = 710f; // 左端をトグル（中心 1010・幅 600）にそろえる
            _ui.CreateText("CursorColorLabel", t, "カーソルの色", 40, 430, y, 500, 60, TextAnchor.MiddleRight);
            var row = UIFactory.CreateRect("CursorColors", t);
            UIFactory.Stretch(row);
            var group = row.gameObject.AddComponent<ToggleGroup>();
            group.allowSwitchOff = false;
            var colors = config.cursorColors ?? new Color[0];
            _cursorColorToggles = new Toggle[colors.Length];
            for (int i = 0; i < colors.Length; i++)
            {
                int index = i;
                var toggle = _ui.CreateColorSwatch($"Toggle_CursorColor_{i}", row, colors[i], left + size / 2 + i * (size + gap), y, size, group);
                toggle.onValueChanged.AddListener(on =>
                {
                    if (on) Settings.SetCursorColorIndex(index);
                });
                _cursorColorToggles[i] = toggle;
            }
        }

        /// <summary>設定の「戻る」。一時停止から開いた時は一時停止に戻り、それ以外はタイトルへ。</summary>
        private void SettingsBack()
        {
            if (IsPauseSettingsOpen)
            {
                _settingsFromPause = false;
                _settings.SetActive(false);
                _pause.SetActive(true);
                _pause.transform.SetAsLastSibling();
                return;
            }
            ShowTitle();
        }

        /// <summary>
        /// 一時停止の画面。プレイ中の画面は消さずに透明にして（演出の途中もそのまま止める）、その上にボタンを出す。
        /// 背景・パネルは Skin が空なら描かない。後ろの盤面には触れない（透明の受け止め板で入力を止める）。
        /// </summary>
        private void BuildPause()
        {
            _pause = CreateScreen("PauseScreen");
            var t = _pause.transform;
            UIFactory.CreateBackground("PauseBackground", t, skin.pauseBackground, 960, 540, 1920, 1080);
            UIFactory.CreateImage("PauseBlocker", t, null, Color.clear, 960, 540, 1920, 1080, raycast: true);
            UIFactory.CreateSkinImage("PausePanel", t, skin.pausePanel, 960, 500, 700, 760);
            _ui.CreateText("PauseText", t, "一時停止", 56, 960, 800, 700, 100);
            _ui.CreateButton("Button_PauseResume", t, skin.pauseResumeButton, "再開", 960, 650, Resume);
            _ui.CreateButton("Button_PauseRetry", t, skin.pauseRetryButton, "リトライ", 960, 510, PauseRetry);
            _ui.CreateButton("Button_PauseSettings", t, skin.pauseSettingsButton, "設定", 960, 370, PauseSettings);
            _ui.CreateButton("Button_PauseTitle", t, skin.pauseTitleButton, "タイトルへ", 960, 230, ShowTitle);
        }

        private void BuildReturnTitleConfirm()
        {
            _returnTitleConfirm = CreateScreen("ReturnTitleConfirmScreen");
            var t = _returnTitleConfirm.transform;
            UIFactory.CreateImage("ReturnTitleConfirmShade", t, null, new Color(0f, 0f, 0f, 0.6f), 960, 540, 1920, 1080, raycast: true);
            UIFactory.CreateSkinImage("ReturnTitleConfirmPanel", t, skin.tutorialConfirmPanel, 960, 540, 1200, 600);
            _ui.CreateText("ReturnTitleConfirmText", t, "タイトル画面に戻りますか？", 56, 960, 660, 1100, 100);
            _ui.CreateText("ReturnTitleConfirmNote", t, "いまのプレイは記録されません", 36, 960, 570, 1100, 60);
            _ui.CreateButton("Button_ReturnTitleYes", t, null, "はい", 740, 420, ShowTitle);
            _ui.CreateButton("Button_ReturnTitleNo", t, null, "いいえ", 1180, 420, CloseReturnTitleConfirm);
        }

        /// <summary>設定画面の部品を、保存されている値に合わせる（保存はしない）。</summary>
        private void RefreshSettingsWidgets()
        {
            _bgmSlider.SetValueWithoutNotify(Settings.BgmVolume);
            _seSlider.SetValueWithoutNotify(Settings.SeVolume);
            _cursorToggle.SetIsOnWithoutNotify(Settings.UseGameCursor);
            int selectedStyle = Settings.CursorStyleIndex < _cursorStyleToggles.Length ? Settings.CursorStyleIndex : 0;
            for (int i = 0; i < _cursorStyleToggles.Length; i++)
            {
                _cursorStyleToggles[i].GetComponentInChildren<Text>().text = CursorStyleName(i);
                _cursorStyleToggles[i].SetIsOnWithoutNotify(i == selectedStyle);
            }
            int selected = Settings.CursorColorIndex < _cursorColorToggles.Length ? Settings.CursorColorIndex : 0;
            for (int i = 0; i < _cursorColorToggles.Length; i++)
            {
                UIFactory.SetSwatchColor(_cursorColorToggles[i], config.CursorColor(i));
                _cursorColorToggles[i].SetIsOnWithoutNotify(i == selected);
            }
            _syncingSettingsWidgets = true;
            _cursorSizeSlider.minValue = config.CursorMinPixelScale;
            _cursorSizeSlider.maxValue = config.CursorMaxPixelScale;
            _syncingSettingsWidgets = false;
            _cursorSizeSlider.SetValueWithoutNotify(config.CursorPixelScale(Settings.CursorScale));
            _fullscreenToggle.SetIsOnWithoutNotify(Settings.Fullscreen);
            RefreshSettingsLabels();
        }

        private void RefreshSettingsLabels()
        {
            _bgmValue.text = Mathf.RoundToInt(Settings.BgmVolume * 100f).ToString();
            _seValue.text = Mathf.RoundToInt(Settings.SeVolume * 100f).ToString();
            _cursorSizeValue.text = $"{config.CursorPixelScale(Settings.CursorScale)}倍";
        }

        // ---------------------------------------------------------------- 遷移

        private void SetScreen(ScreenId id)
        {
            HideReturnTitleConfirm();
            ClosePause();
            Current = id;
            _title.SetActive(id == ScreenId.Title);
            _difficulty.SetActive(id == ScreenId.DifficultySelect);
            _characterSelect.SetActive(id == ScreenId.CharacterSelect);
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
                case ScreenId.Battle: return IsFinale ? BgmCue.BattleBoss : BgmCue.Battle;
                case ScreenId.ScoreAttack: return IsFinale ? BgmCue.ScoreAttackFinale : BgmCue.ScoreAttack;
                case ScreenId.Tutorial:
                    if (sound != null && sound.tutorialBgm != null) return BgmCue.Tutorial;
                    return SelectedMode == GameMode.Battle ? BgmCue.Battle : BgmCue.ScoreAttack;
                case ScreenId.Result:
                    if (LastResultMode == GameMode.ScoreAttack) return BgmCue.ScoreResult;
                    return LastResultWasClear ? BgmCue.ResultClear : BgmCue.ResultGameOver;
                case ScreenId.Credits: return BgmCue.Credits;
                default: return BgmCue.Title;
            }
        }

        private bool IsFinale => Play != null && Play.IsFinale;

        /// <summary>プレイ中に場面が終盤（ラスボス・残りわずか）へ進んだ時に、画面はそのままで BGM だけ合わせる。</summary>
        public void RefreshPlayBgm()
        {
            if (Play != null && IsPlayScreen(Current)) Sound.PlayBgm(BgmFor(Current));
        }

        public void ShowTitle()
        {
            DestroyPlay();
            SetScreen(ScreenId.Title);
        }

        public void ShowDifficultySelect(GameMode mode)
        {
            SelectedMode = mode;
            RefreshDifficultyHighScores();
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

        /// <summary>難易度を選んだ後のキャラ選択。キャラが 1 人以下なら、この画面は出さずに確認へ進む。</summary>
        public void ShowCharacterSelect(GameMode mode, Difficulty difficulty)
        {
            DestroyPlay();
            SelectedMode = mode;
            LastDifficulty = difficulty;
            if (skin.CharacterCount <= 1)
            {
                ShowTutorialConfirm(mode, difficulty);
                return;
            }
            RebuildCharacterRow();
            SetScreen(ScreenId.CharacterSelect);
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
            rt.gameObject.AddComponent<CanvasGroup>();
            // 一時停止（画面のボタンと P キー）
            _ui.CreateButton("Button_Pause", rt, skin.pauseButton, "ポーズ", 1795, 940, Pause, 220, 90);
            return screen;
        }

        public void ShowResult(bool cleared, PlayStats stats = null)
        {
            LastResultMode = GameMode.Battle;
            LastResultWasClear = cleared;
            LastStats = stats ?? (Play != null ? Play.Stats : null) ?? new PlayStats();
            var sprite = cleared ? skin.resultClear : skin.resultGameOver;
            SetResultLine(_resultImage, _resultText, sprite, cleared ? "CLEAR" : "GAME OVER");
            SetResultLine(_resultSubImage, _resultSubText, null, "");
            _resultStatsText.text = StatsLine(LastStats);
            _resultCharacter.Show(SelectedCharacter, cleared ? CharacterPose.Clear : CharacterPose.GameOver);
            DestroyPlay();
            SetScreen(ScreenId.Result);
        }

        /// <summary>スコアアタックの終了。ハイスコアを難易度ごとに保存し、スコアと更新したかを出す。</summary>
        public void ShowScoreResult(int score, PlayStats stats = null)
        {
            LastResultMode = GameMode.ScoreAttack;
            LastResultWasClear = false;
            LastStats = stats ?? (Play != null ? Play.Stats : null) ?? new PlayStats();
            LastScoreResult = HighScores.Submit(LastDifficulty, score);
            _resultStatsText.text = StatsLine(LastStats);
            _resultCharacter.Show(SelectedCharacter, CharacterPose.Clear);
            SetResultLine(_resultImage, _resultText, null, $"スコア {score}");
            if (LastScoreResult.IsNewRecord)
                SetResultLine(_resultSubImage, _resultSubText, skin.resultNewRecord, "ハイスコア更新");
            else
                SetResultLine(_resultSubImage, _resultSubText, null, $"ハイスコア {LastScoreResult.Best}");
            DestroyPlay();
            SetScreen(ScreenId.Result);
            if (LastScoreResult.IsNewRecord) Sound.PlaySe(SoundCue.NewRecord);
        }

        private static string StatsLine(PlayStats st) => $"最大連鎖 {st.MaxChain}　消したブロック {st.TotalCleared}";

        // ---------------------------------------------------------------- 一時停止

        private bool IsPlayScreen(ScreenId id) => id == ScreenId.Battle || id == ScreenId.ScoreAttack || id == ScreenId.Tutorial;

        public void TogglePause()
        {
            if (IsReturnTitleConfirmOpen) return;
            if (IsPauseSettingsOpen) return; // 設定を開いている間は「戻る」で一時停止に戻る
            if (IsPaused) Resume();
            else Pause();
        }

        /// <summary>プレイ中なら一時停止する（演出の途中でも時間ごと止める）。</summary>
        public void Pause()
        {
            if (IsPaused || IsReturnTitleConfirmOpen || Play == null || !IsPlayScreen(Current)) return;
            IsPaused = true;
            _settingsFromPause = false;
            Time.timeScale = 0f;
            Play.CancelLine();
            SetPlayVisible(false);
            _pause.SetActive(true);
            _pause.transform.SetAsLastSibling();
            Sound.PlaySe(SoundCue.Pause);
        }

        public void Resume()
        {
            if (!IsPaused) return;
            ClosePause();
            Sound.PlaySe(SoundCue.Resume);
        }

        /// <summary>一時停止からリトライ（同じモード・同じ難易度で、チュートリアルの確認から）。</summary>
        public void PauseRetry()
        {
            if (!IsPaused) return;
            ShowTutorialConfirm(SelectedMode, LastDifficulty);
        }

        /// <summary>一時停止から設定を開く（「戻る」で一時停止に戻る）。</summary>
        public void PauseSettings()
        {
            if (!IsPaused) return;
            RefreshSettingsWidgets();
            _settingsFromPause = true;
            _pause.SetActive(false);
            _settings.SetActive(true);
            _settings.transform.SetAsLastSibling();
        }

        private void ClosePause()
        {
            if (_pause != null) _pause.SetActive(false);
            if (_settingsFromPause && _settings != null) _settings.SetActive(false);
            _settingsFromPause = false;
            if (!IsPaused) return;
            IsPaused = false;
            Time.timeScale = 1f;
            SetPlayVisible(true);
        }

        private void SetPlayVisible(bool visible)
        {
            if (Play == null) return;
            var group = Play.GetComponent<CanvasGroup>();
            if (group == null) return;
            group.alpha = visible ? 1f : 0f;
            group.blocksRaycasts = visible;
            group.interactable = visible;
        }

        // ---------------------------------------------------------------- Esc

        public void HandleEscape()
        {
            if (IsReturnTitleConfirmOpen)
            {
                CloseReturnTitleConfirm();
                return;
            }
            if (IsPauseSettingsOpen)
            {
                SettingsBack();
                return;
            }
            switch (Current)
            {
                case ScreenId.Title:
                    QuitGame?.Invoke();
                    break;
                case ScreenId.Tutorial:
                case ScreenId.Battle:
                case ScreenId.ScoreAttack:
                    OpenReturnTitleConfirm();
                    break;
                case ScreenId.DifficultySelect:
                case ScreenId.Result:
                case ScreenId.Credits:
                    ShowTitle();
                    break;
                case ScreenId.CharacterSelect:
                    ShowDifficultySelect(SelectedMode);
                    break;
                case ScreenId.TutorialConfirm:
                    if (skin.CharacterCount <= 1) ShowDifficultySelect(SelectedMode);
                    else ShowCharacterSelect(SelectedMode, LastDifficulty);
                    break;
                case ScreenId.Settings:
                    SettingsBack();
                    break;
            }
        }

        public void OpenReturnTitleConfirm()
        {
            if (IsReturnTitleConfirmOpen || Play == null || !IsPlayScreen(Current)) return;
            IsReturnTitleConfirmOpen = true;
            Time.timeScale = 0f;
            Play.CancelLine();
            _returnTitleConfirm.SetActive(true);
            _returnTitleConfirm.transform.SetAsLastSibling();
            Sound.PlaySe(SoundCue.Pause);
        }

        public void CloseReturnTitleConfirm()
        {
            if (!IsReturnTitleConfirmOpen) return;
            HideReturnTitleConfirm();
            Sound.PlaySe(SoundCue.Resume);
        }

        private void HideReturnTitleConfirm()
        {
            if (_returnTitleConfirm != null) _returnTitleConfirm.SetActive(false);
            if (!IsReturnTitleConfirmOpen) return;
            IsReturnTitleConfirmOpen = false;
            if (!IsPaused) Time.timeScale = 1f;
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
            Button inactive = null;
            foreach (var b in GetComponentsInChildren<Button>(true))
            {
                if (b.name != name) continue;
                if (b.gameObject.activeInHierarchy) return b; // 表示中の物を優先（破棄待ちの画面にも同じ名前がある）
                if (inactive == null) inactive = b;
            }
            return inactive;
        }
    }
}
