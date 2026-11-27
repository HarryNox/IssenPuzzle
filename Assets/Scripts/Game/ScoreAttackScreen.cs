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

        public ScoreAttackSession Session { get; private set; }
        public ScoreTurnOutcome LastOutcome { get; private set; }
        public ScoreSpecialOutcome LastSpecial { get; private set; }

        /// <summary>始めた時点のハイスコア（未記録なら null）。</summary>
        public int? HighScoreAtStart { get; private set; }

        public string TurnsLabel => _turnsText.text;
        public string ScoreLabel => _scoreText.text;
        public string HighScoreLabel => _highScoreText.text;

        public override Board PuzzleBoard => Session.Board;
        public override SpecialState Special => Session.Special;
        protected override float LineThickness => Session.Params.LineThickness;
        protected override bool IsPlayable => !Session.IsFinished;
        public override bool IsFinale => Config.finaleBgmTurns > 0 && Session.TurnsLeft <= Config.finaleBgmTurns;
        protected override List<Cell> ComputeCells(Vec2 start, Vec2 end) => Session.PreviewCells(start, end);
        protected override bool CanStartAt(Vec2 p) => Session.CanStartLineAt(p);

        public void Init(GameRoot root, UIFactory ui, GameConfig config, SkinConfig skin, Difficulty difficulty, int seed, int? highScore)
        {
            InitBase(root, ui, config, skin, difficulty);
            HighScoreAtStart = highScore;
            var special = SelectedSpecial;
            SpecialName = special.displayName;
            Session = new ScoreAttackSession(config.ToScoreAttackParams(difficulty, special.kind), seed);
            Build();
            ShowBoard(Session.Board.Snapshot());
            RefreshHud();
        }

        private void Build()
        {
            var t = transform;
            // 左のゾーン：背景は Skin が空なら描かない。文字は遊ぶのに必要な数値だけ。
            UIFactory.CreateBackground("ScoreZoneBackground", t, Skin.scoreZoneBackground, BattleZoneWidth / 2, 540, BattleZoneWidth, 1080, extendRight: false);
            // チュートリアルでは上がキャラと吹き出しになるので、残りの本数を下げる。
            _turnsText = UI.CreateText("TurnsText", t, "", 44, 240, IsTutorial ? 700 : 860, 440, 60);
            _scoreText = UI.CreateText("ScoreText", t, "", 44, 240, IsTutorial ? 520 : 600, 440, 60);
            _gainText = UI.CreateText("GainText", t, "", 40, 240, IsTutorial ? 450 : 530, 440, 60);
            _highScoreText = UI.CreateText("HighScoreText", t, "", 36, 240, 340, 440, 60);

            // 選んだキャラ（ルールには関わらないので、画像が空なら何も描かない）
            _player = BuildPlayer(new Vector2(240f, 160f));

            BuildPuzzleZone();
        }

        private void RefreshHud()
        {
            _turnsText.text = $"残り {Session.TurnsLeft} 本";
            _scoreText.text = $"スコア {Session.Score}";
            _highScoreText.text = HighScoreAtStart.HasValue ? $"ハイスコア {HighScoreAtStart.Value}" : "ハイスコア ―";
            RefreshSpecialHud();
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
            if (IsFinale) Root.RefreshPlayBgm();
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
            if (outcome.SpecialReady)
            {
                var special = Session.PlaySpecial();
                if (special != null)
                {
                    LastSpecial = special;
                    yield return PlaySpecialTurn(special);
                }
            }
            FinishTurn();
        }

        private IEnumerator PlaySpecialTurn(ScoreSpecialOutcome special)
        {
            yield return PlaySpecialEffect(special.Special);
            if (special.Gained > 0)
            {
                Root.Sound.PlaySe(SoundCue.ScoreGain);
                _player.SetPose(CharacterPose.Attack);
                _gainText.text = $"+{special.Gained}";
                _scoreText.text = $"スコア {special.ScoreAfter}";
                yield return Wait(Config.playerAttackTime);
                _player.SetPose(CharacterPose.Idle);
                _gainText.text = "";
            }
            ShowChainText("");
            RefreshHud();
        }
    }
}
