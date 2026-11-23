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
        Battle,
        Result,
    }

    /// <summary>
    /// 画面遷移（タイトル → 難易度選択 → バトル → リザルト → タイトル）と UI の土台を作る。
    /// 画面はすべてコードで組み立て、見た目は SkinConfig、数値は GameConfig から取る。
    /// </summary>
    public sealed class GameRoot : MonoBehaviour
    {
        public const float StageWidth = 1920f;
        public const float StageHeight = 1080f;

        [SerializeField] private GameConfig config;
        [SerializeField] private SkinConfig skin;
        [SerializeField] private Camera uiCamera;
        [Tooltip("Unity 標準 UI のボタン画像（UISprite）。ProjectSetup がつなぐ。Skin にボタン画像が無い時に使う")]
        [SerializeField] private Sprite defaultUISprite;

        private UIFactory _ui;
        private RectTransform _stage;
        private GameObject _title;
        private GameObject _difficulty;
        private GameObject _result;
        private Text _resultText;
        private Image _resultImage;

        public GameConfig Config
        {
            get => config;
            set => config = value;
        }

        /// <summary>素材。差し替えると、次に作る画面（バトル）から反映される。</summary>
        public SkinConfig Skin
        {
            get => skin;
            set
            {
                skin = value;
                _ui = new UIFactory(skin, defaultUISprite);
            }
        }

        public Sprite DefaultUISprite => defaultUISprite;
        public Camera UICamera => uiCamera;
        public Canvas Canvas { get; private set; }
        public ScreenId Current { get; private set; }
        public Difficulty LastDifficulty { get; private set; } = Difficulty.Normal;
        public BattleScreen Battle { get; private set; }
        public bool LastResultWasClear { get; private set; }
        public event Action<ScreenId> ScreenChanged;

        private void Awake()
        {
            if (config == null) config = ScriptableObject.CreateInstance<GameConfig>();
            if (skin == null) skin = ScriptableObject.CreateInstance<SkinConfig>();
            if (uiCamera == null) uiCamera = Camera.main;
            _ui = new UIFactory(skin, defaultUISprite);
            BuildCanvas();
            BuildTitle();
            BuildDifficultySelect();
            BuildResult();
            ShowTitle();
        }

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

        private void BuildTitle()
        {
            _title = CreateScreen("TitleScreen");
            var t = _title.transform;
            UIFactory.CreateSkinImage("Background", t, skin.titleBackground, 960, 540, 1920, 1080);
            UIFactory.CreateSkinImage("Logo", t, skin.titleLogo, 960, 700, 1200, 400);
            _ui.CreateButton("Button_Start", t, skin.startButton, "スタート", 960, 330, ShowDifficultySelect);
        }

        private void BuildDifficultySelect()
        {
            _difficulty = CreateScreen("DifficultySelectScreen");
            var t = _difficulty.transform;
            UIFactory.CreateSkinImage("Background", t, skin.titleBackground, 960, 540, 1920, 1080);
            _ui.CreateButton("Button_Easy", t, skin.easyButton, "かんたん", 960, 660, () => StartBattle(Difficulty.Easy));
            _ui.CreateButton("Button_Normal", t, skin.normalButton, "ふつう", 960, 480, () => StartBattle(Difficulty.Normal));
            _ui.CreateButton("Button_Hard", t, skin.hardButton, "むずかしい", 960, 300, () => StartBattle(Difficulty.Hard));
        }

        private void BuildResult()
        {
            _result = CreateScreen("ResultScreen");
            var t = _result.transform;
            UIFactory.CreateSkinImage("Background", t, skin.titleBackground, 960, 540, 1920, 1080);
            _resultImage = UIFactory.CreateSkinImage("ResultImage", t, null, 960, 700, 1000, 300);
            // 結果の区別は遊ぶのに必要なので、画像が無い時だけ標準の文字で出す
            _resultText = _ui.CreateText("ResultText", t, "", 64, 960, 700, 1000, 300);
            _ui.CreateButton("Button_Retry", t, skin.retryButton, "リトライ", 960, 400, () => StartBattle(LastDifficulty));
            _ui.CreateButton("Button_Title", t, skin.titleButton, "タイトルへ", 960, 240, ShowTitle);
        }

        private void SetScreen(ScreenId id)
        {
            Current = id;
            _title.SetActive(id == ScreenId.Title);
            _difficulty.SetActive(id == ScreenId.DifficultySelect);
            _result.SetActive(id == ScreenId.Result);
            if (Battle != null) Battle.gameObject.SetActive(id == ScreenId.Battle);
            ScreenChanged?.Invoke(id);
        }

        public void ShowTitle()
        {
            DestroyBattle();
            SetScreen(ScreenId.Title);
        }

        public void ShowDifficultySelect() => SetScreen(ScreenId.DifficultySelect);

        public void StartBattle(Difficulty difficulty)
        {
            DestroyBattle();
            LastDifficulty = difficulty;
            int seed = config.randomSeed != 0 ? config.randomSeed : Environment.TickCount;
            var rt = UIFactory.CreateRect("BattleScreen", _stage);
            UIFactory.Stretch(rt);
            Battle = rt.gameObject.AddComponent<BattleScreen>();
            Battle.Init(this, _ui, config, skin, difficulty, seed);
            SetScreen(ScreenId.Battle);
        }

        public void ShowResult(bool cleared)
        {
            LastResultWasClear = cleared;
            var sprite = cleared ? skin.resultClear : skin.resultGameOver;
            _resultImage.sprite = sprite;
            _resultImage.enabled = sprite != null;
            _resultText.text = sprite != null ? "" : cleared ? "CLEAR" : "GAME OVER";
            DestroyBattle();
            SetScreen(ScreenId.Result);
        }

        private void DestroyBattle()
        {
            if (Battle == null) return;
            Destroy(Battle.gameObject);
            Battle = null;
        }

        public Button FindButton(string name)
        {
            foreach (var b in GetComponentsInChildren<Button>(true))
                if (b.name == name) return b;
            return null;
        }
    }
}
