using System;
using LineBattle.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LineBattle.Game
{
    /// <summary>
    /// チュートリアル。モードの画面（バトル／スコアアタック）をチュートリアルとして動かし、その上に案内文と
    /// 「次へ」「スキップ」を重ねる。案内文と進め方は TutorialConfig（Assets/Settings/Tutorial.asset）から取る。
    /// 最後まで進むかスキップすると onFinished を呼ぶ（GameRoot がそのモードの本編を始める）。
    /// </summary>
    public sealed class TutorialGuide : MonoBehaviour
    {
        private PuzzleScreen _screen;
        private TutorialStep[] _steps;
        private Action _onFinished;
        private Text _message;
        private Button _next;
        private Text _nextLabel;
        private bool _finished;

        public TutorialProgress Progress { get; private set; }
        public TutorialStep CurrentStep => Progress.IsDone ? null : _steps[Progress.Index];
        public string MessageLabel => _message.text;
        public bool NextButtonVisible => _next.gameObject.activeSelf;

        public void Init(PuzzleScreen screen, UIFactory ui, SkinConfig skin, TutorialStep[] steps, Action onFinished)
        {
            _screen = screen;
            _steps = steps ?? new TutorialStep[0];
            _onFinished = onFinished;
            Progress = new TutorialProgress(_steps.Length);

            // 盤面の上の帯に案内文（後ろのパネルは Skin が空なら描かない）。ボタンは盤面の右の空き。
            var t = transform;
            UIFactory.CreateSkinImage("TutorialMessagePanel", t, skin.tutorialMessagePanel, 1200, 1045, 1440, 70);
            _message = ui.CreateText("TutorialMessage", t, "", 26, 1200, 1043, 1420, 72);
            _message.horizontalOverflow = HorizontalWrapMode.Wrap;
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
            _message.text = step.message;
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
