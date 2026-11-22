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

        public SkinConfig Skin => skin;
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
            _ui = new UIFactory(skin);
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
            UIFactory.CreateImage("Background", t, skin.titleBackground, new Color(0.96f, 0.95f, 0.92f), 960, 540, 1920, 1080);
            if (skin.titleLogo != null)
                UIFactory.CreateImage("Logo", t, skin.titleLogo, Color.white, 960, 700, 1200, 400);
            else
                _ui.CreateText("Logo", t, "線引きパズル × バトル", 110, new Color(0.13f, 0.13f, 0.13f), 960, 700, 1200, 400).fontStyle = FontStyle.Bold;
            _ui.CreateButton("Button_Start", t, skin.startButton, "スタート", 960, 330, ShowDifficultySelect);
        }

        private void BuildDifficultySelect()
        {
            _difficulty = CreateScreen("DifficultySelectScreen");
            var t = _difficulty.transform;
            UIFactory.CreateImage("Background", t, skin.titleBackground, new Color(0.96f, 0.95f, 0.92f), 960, 540, 1920, 1080);
            _ui.CreateText("Heading", t, "難易度を選ぶ", 72, new Color(0.13f, 0.13f, 0.13f), 960, 880, 1200, 120).fontStyle = FontStyle.Bold;
            AddDifficultyButton(t, "Button_Easy", skin.easyButton, "かんたん", Difficulty.Easy, 660);
            AddDifficultyButton(t, "Button_Normal", skin.normalButton, "ふつう", Difficulty.Normal, 480);
            AddDifficultyButton(t, "Button_Hard", skin.hardButton, "むずかしい", Difficulty.Hard, 300);
        }

        private void AddDifficultyButton(Transform parent, string name, ButtonSprites sprites, string label, Difficulty d, float y)
        {
            _ui.CreateButton(name, parent, sprites, label, 960, y, () => StartBattle(d));
            _ui.CreateText(name + "_Colors", parent, $"{config.ColorCount(d)}色", 36, new Color(0.35f, 0.35f, 0.35f), 1300, y, 200, 60, TextAnchor.MiddleLeft);
        }

        private void BuildResult()
        {
            _result = CreateScreen("ResultScreen");
            var t = _result.transform;
            UIFactory.CreateImage("Background", t, skin.titleBackground, new Color(0.96f, 0.95f, 0.92f), 960, 540, 1920, 1080);
            _resultImage = UIFactory.CreateImage("ResultImage", t, null, Color.clear, 960, 700, 1000, 300);
            _resultText = _ui.CreateText("ResultText", t, "", 150, new Color(0.13f, 0.13f, 0.13f), 960, 700, 1000, 300);
            _resultText.fontStyle = FontStyle.Bold;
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
            UIFactory.SetSprite(_resultImage, sprite, Color.clear);
            _resultImage.enabled = sprite != null;
            _resultText.text = sprite != null ? "" : cleared ? "CLEAR" : "GAME OVER";
            _resultText.color = cleared ? new Color(0.85f, 0.55f, 0.05f) : new Color(0.75f, 0.15f, 0.15f);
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
