using System.Collections;
using System.Collections.Generic;
using LineBattle.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LineBattle.Game
{
    /// <summary>
    /// スコアアタック（ハイスコアを狙うモード）の画面。敵は出さず、決められた本数の線でスコアを稼ぐ。
    /// 左のゾーンに残りの本数・スコア・ハイスコア、右はバトルと同じパズルゾーン（PuzzleScreen）。
    /// </summary>
    public sealed class ScoreAttackScreen : PuzzleScreen
    {
        private Text _turnsText;
        private Text _scoreText;
        private Text _highScoreText;
        private Text _gainText;
        private CharacterView _player;

        /// <summary>自機のキャラの表示（確認用）。</summary>
        public CharacterView PlayerView => _player;

        public ScoreAttackSession Session { get; private set; }
        public ScoreTurnOutcome LastOutcome { get; private set; }

        /// <summary>始めた時点のハイスコア（未記録なら null）。</summary>
        public int? HighScoreAtStart { get; private set; }

        public string TurnsLabel => _turnsText.text;
        public string ScoreLabel => _scoreText.text;
        public string HighScoreLabel => _highScoreText.text;

        public override Board PuzzleBoard => Session.Board;
        protected override float LineThickness => Session.Params.LineThickness;
        protected override bool IsPlayable => !Session.IsFinished;
        protected override List<Cell> ComputeCells(Vec2 start, Vec2 end) => Session.PreviewCells(start, end);
        protected override bool CanStartAt(Vec2 p) => Session.CanStartLineAt(p);

        public void Init(GameRoot root, UIFactory ui, GameConfig config, SkinConfig skin, Difficulty difficulty, int seed, int? highScore)
        {
            InitBase(root, ui, config, skin, difficulty);
            HighScoreAtStart = highScore;
            Session = new ScoreAttackSession(config.ToScoreAttackParams(difficulty), seed);
            Build();
            ShowBoard(Session.Board.Snapshot());
            RefreshHud();
        }

        private void Build()
        {
            var t = transform;
            // 左のゾーン：背景は Skin が空なら描かない。文字は遊ぶのに必要な数値だけ。
            UIFactory.CreateSkinImage("ScoreZoneBackground", t, Skin.scoreZoneBackground, BattleZoneWidth / 2, 540, BattleZoneWidth, 1080);
            _turnsText = UI.CreateText("TurnsText", t, "", 44, 240, 860, 440, 60);
            _scoreText = UI.CreateText("ScoreText", t, "", 44, 240, 600, 440, 60);
            _gainText = UI.CreateText("GainText", t, "", 40, 240, 530, 440, 60);
            _highScoreText = UI.CreateText("HighScoreText", t, "", 36, 240, 340, 440, 60);

            // 選んだキャラ（ルールには関わらないので、画像が空なら何も描かない）
            _player = new CharacterView("Player", t, 240, 160, CharacterBox);
            _player.Show(Root.SelectedCharacter, CharacterPose.Idle);

            BuildPuzzleZone();
        }

        private void RefreshHud()
        {
            _turnsText.text = $"残り {Session.TurnsLeft} 本";
            _scoreText.text = $"スコア {Session.Score}";
            _highScoreText.text = HighScoreAtStart.HasValue ? $"ハイスコア {HighScoreAtStart.Value}" : "ハイスコア ―";
        }

        protected override bool PlayLine(Vec2 start, Vec2 end)
        {
            var outcome = Session.PlayLine(start, end);
            if (outcome == null) return false;
            LastOutcome = outcome;
            Stats.Add(outcome.Puzzle);
            StartCoroutine(PlayTurn(outcome));
            return true;
        }

        private IEnumerator PlayTurn(ScoreTurnOutcome outcome)
        {
            IsBusy = true;
            _turnsText.text = $"残り {outcome.TurnsLeftAfter} 本";
            if (outcome.TurnsLeftAfter > 0 && outcome.TurnsLeftAfter <= Config.fewTurnsWarning)
                Root.Sound.PlaySe(SoundCue.TurnsLow);
            yield return AnimatePuzzle(outcome.Puzzle);

            // スコアに足す（バトルの攻撃の代わり。時間は自機の攻撃と同じ）
            Root.Sound.PlaySe(SoundCue.ScoreGain);
            _player.SetPose(CharacterPose.Attack);
            _gainText.text = $"+{outcome.Gained}";
            _scoreText.text = $"スコア {outcome.ScoreAfter}";
            yield return Wait(Config.playerAttackTime);
            _player.SetPose(CharacterPose.Idle);
            _gainText.text = "";
            ShowChainText("");
            RefreshHud();

            if (outcome.Finished && !IsTutorial)
            {
                Root.Sound.PlaySe(SoundCue.ScoreFinish);
                IsBusy = false;
                Root.ShowScoreResult(outcome.ScoreAfter, Stats);
                yield break;
            }
            FinishTurn();
        }
    }
}
