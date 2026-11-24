using System;
using LineBattle.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LineBattle.Game
{
    /// <summary>
    /// チュートリアル。モードの画面（バトル／スコアアタック）をチュートリアルとして動かし、その上に吹き出し（案内文）と
    /// 「次へ」「スキップ」を重ねる。選んだキャラは画面の左上（PuzzleScreen.TutorialCharacterPos）に出ていて、吹き出しはその右に置く。案内文と進め方は TutorialConfig（Assets/Settings/Tutorial.asset）から取る。
    /// 最後まで進むかスキップすると onFinished を呼ぶ（GameRoot がそのモードの本編を始める）。
    /// </summary>
    public sealed class TutorialGuide : MonoBehaviour
    {
        // 吹き出しの位置（1920x1080）。左はキャラの右、右は盤面の手前まで。下はバトルの敵の名前の手前まで伸びる。
        private const float BubbleLeft = 252f, BubbleTop = 1064f, BubbleWidth = 464f;
        private const float BubbleMinHeight = 192f, BubbleMaxHeight = 312f;

        private PuzzleScreen _screen;
        private TutorialStep[] _steps;
        private Action _onFinished;
        private SpeechBubbleView _bubble;
        private Button _next;
        private Text _nextLabel;
        private SkinConfig _skin;
        private bool _finished;

        public TutorialProgress Progress { get; private set; }
        public TutorialStep CurrentStep => Progress.IsDone ? null : _steps[Progress.Index];
        public string MessageLabel => _bubble.Message;
        public SpeechBubbleView Bubble => _bubble;
        public bool NextButtonVisible => _next.gameObject.activeSelf;

        public void Init(PuzzleScreen screen, UIFactory ui, SkinConfig skin, TutorialStep[] steps, Action onFinished)
        {
            _screen = screen;
            _skin = skin;
            _steps = steps ?? new TutorialStep[0];
            _onFinished = onFinished;
            Progress = new TutorialProgress(_steps.Length);

            // 左上のキャラと盤面の間に吹き出し。ボタンは盤面の右の空き。
            var t = transform;
            _bubble = SpeechBubbleView.Create(ui, t, skin, BubbleLeft, BubbleTop, BubbleWidth, BubbleMinHeight, BubbleMaxHeight,
                PuzzleScreen.TutorialCharacterPos.y);
            _next = ui.CreateButton("Button_TutorialNext", t, skin.tutorialNextButton, "次へ", 1795, 175, OnNext, 220, 90);
            _nextLabel = _next.GetComponentInChildren<Text>(true);
            ui.CreateButton("Button_TutorialSkip", t, skin.tutorialSkipButton, "スキップ", 1795, 65, Skip, 220, 90);

            _screen.TurnFinished += OnTurnFinished;
            ShowStep();
        }

        private void OnDestroy()
        {
            if (_screen != null) _screen.TurnFinished -= OnTurnFinished;
        }

        private void ShowStep()
        {
            if (Progress.IsDone)
            {
                Finish();
                return;
            }
            var step = CurrentStep;
            _bubble.Show(step.message);
            _screen.SetHint(null);
            _screen.LineFilter = null;
            switch (step.action)
            {
                case TutorialAction.DrawLine:
                    _screen.LoadBoard(TutorialBoards.Practice(_screen.PuzzleBoard.ColorCount));
                    _screen.InputLocked = false;
                    _next.gameObject.SetActive(false);
                    break;
                case TutorialAction.TapForChain:
                    _screen.LoadBoard(TutorialBoards.Chain(_screen.PuzzleBoard.ColorCount));
                    _screen.SetHint(new[] { TutorialBoards.ChainTarget });
                    _screen.LineFilter = cells => cells.Count == 1 && cells[0].Equals(TutorialBoards.ChainTarget);
                    _screen.InputLocked = false;
                    _next.gameObject.SetActive(false);
                    break;
                default:
                    _screen.InputLocked = true;
                    _next.gameObject.SetActive(true);
                    if (_nextLabel != null) _nextLabel.text = Progress.IsLastStep ? "はじめる" : "次へ";
                    if (Progress.IsLastStep) UIFactory.SetButtonSprites(_next, _skin.tutorialStartButton);
                    break;
            }
        }

        /// <summary>線を引く・連鎖を起こすステップは、その1ターンの演出が終わったら次へ。</summary>
        private void OnTurnFinished()
        {
            if (Progress.IsDone || CurrentStep.action == TutorialAction.Next) return;
            _screen.InputLocked = true;
            Progress.Advance();
            ShowStep();
        }

        private void OnNext()
        {
            if (Progress.IsDone || CurrentStep.action != TutorialAction.Next) return;
            Progress.Advance();
            ShowStep();
        }

        public void Skip()
        {
            Progress.Skip();
            Finish();
        }

        private void Finish()
        {
            if (_finished) return;
            _finished = true;
            _screen.SetHint(null);
            _screen.LineFilter = null;
            _screen.InputLocked = true;
            _onFinished?.Invoke();
        }
    }
}
