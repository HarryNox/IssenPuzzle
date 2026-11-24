using System.Collections;
using System.Collections.Generic;
using LineBattle.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LineBattle.Game
{
    /// <summary>
    /// バトル画面。左 1/4 がバトルゾーン（上に敵・下に自機）、右がパズルゾーン（7x7。PuzzleScreen が持つ）。
    /// ルールは BattleSession（純C#）が決め、この画面は入力の受け渡しと結果の演出だけを行う。
    /// </summary>
    public sealed class BattleScreen : PuzzleScreen
    {
        private static readonly Vector2 EnemyPos = new Vector2(240f, 740f);
        private static readonly Vector2 PlayerPos = new Vector2(240f, 300f);

        /// <summary>Skin が空の時の敵・自機（位置がわかるだけの四角。Image の既定色のまま）。</summary>
        private static readonly Color FallbackCharacterColor = Color.white;

        /// <summary>Skin が空の時の HP の量（白い文字の数値が読める灰色の単色）。</summary>
        private static readonly Color FallbackHpColor = Color.gray;

        private Image _enemy;
        private Text _enemyName;
        private Text _countText;
        private HpBar _enemyHp;
        private Image _player;
        private HpBar _playerHp;
        private Image _projectile;
        private Image _hit;
        private Text _damageText;

        public BattleSession Session { get; private set; }
        public TurnOutcome LastOutcome { get; private set; }

        public string CountdownLabel => _countText.text;
        public string EnemyHpLabel => _enemyHp.Label;
        public string PlayerHpLabel => _playerHp.Label;
        public string EnemyNameLabel => _enemyName.text;

        public override Board PuzzleBoard => Session.Board;
        protected override float LineThickness => Session.Params.LineThickness;
        protected override bool IsPlayable => Session.State.Outcome == BattleOutcome.Ongoing;
        protected override List<Cell> ComputeCells(Vec2 start, Vec2 end) => Session.PreviewCells(start, end);
        protected override bool CanStartAt(Vec2 p) => Session.CanStartLineAt(p);

        public void Init(GameRoot root, UIFactory ui, GameConfig config, SkinConfig skin, Difficulty difficulty, int seed)
        {
            InitBase(root, ui, config, skin, difficulty);
            Session = new BattleSession(config.ToBattleParams(difficulty), seed);
            Build();
            ShowBoard(Session.Board.Snapshot());
            ShowEnemy(Session.State.EnemyIndex, 1f);
            RefreshHud();
        }

        // ---------------------------------------------------------------- 組み立て

        private void Build()
        {
            var t = transform;

            // 左：バトルゾーン
            // 背景・枠・札は Skin のスロットが空なら描かない。
            // 空の時に単色で残すのは遊ぶのに必要な物だけ（ブロックの色、敵／自機の位置、HP の量、消去予告、線）。
            UIFactory.CreateSkinImage("BattleBackground", t, Skin.battleBackground, BattleZoneWidth / 2, 540, BattleZoneWidth, 1080);
            _enemyName = UI.CreateText("EnemyName", t, "", 34, 240, 1040, 440, 50);
            var plate = UIFactory.CreateSkinImage("CountPlate", t, Skin.countPlate, 240, 975, 160, 64);
            _countText = UI.CreateText("CountText", plate.transform, "", 36, 80, 32, 160, 64);
            _enemy = UIFactory.CreateImage("Enemy", t, null, FallbackCharacterColor, EnemyPos.x, EnemyPos.y, 300, 300);
            _enemyHp = new HpBar(UI, t, "EnemyHpBar", Skin.hpBarFrame, Skin.hpBarFillEnemy, FallbackHpColor, 240, 545);

            _player = UIFactory.CreateImage("Player", t, Skin.player.idle, FallbackCharacterColor, PlayerPos.x, PlayerPos.y, 260, 260);
            UI.CreateText("PlayerName", t, "自機", 30, 240, 145, 440, 40);
            _playerHp = new HpBar(UI, t, "PlayerHpBar", Skin.hpBarFrame, Skin.hpBarFillPlayer, FallbackHpColor, 240, 100);

            // 右：パズルゾーン
            BuildPuzzleZone();

            // 攻撃演出（弾・ヒットの画像は Skin が空なら描かない。動きと時間はそのまま）
            _projectile = UIFactory.CreateSkinImage("Projectile", t, Skin.attackProjectile, 0, 0, 80, 80);
            _projectile.gameObject.SetActive(false);
            _hit = UIFactory.CreateSkinImage("Hit", t, Skin.attackHit, EnemyPos.x, EnemyPos.y, 256, 256);
            _hit.gameObject.SetActive(false);
            _damageText = UI.CreateText("DamageText", t, "", 64, 0, 0, 400, 100);
            _damageText.gameObject.SetActive(false);
        }

        private void ShowEnemy(int index, float alpha)
        {
            var sprites = Skin.Enemy(index);
            bool isBoss = index == Session.State.EnemyCount - 1;
            float size = isBoss ? 380f : 300f;
            _enemy.rectTransform.sizeDelta = new Vector2(size, size);
            _enemy.rectTransform.anchoredPosition = EnemyPos;
            SetEnemySprite(sprites.idle);
            var c = _enemy.color;
            c.a = alpha;
            _enemy.color = c;
        }

        private void SetEnemySprite(Sprite s) => UIFactory.SetSprite(_enemy, s, FallbackCharacterColor);
        private void SetPlayerSprite(Sprite s) => UIFactory.SetSprite(_player, s, FallbackCharacterColor);

        private void RefreshHud()
        {
            var st = Session.State;
            _enemyName.text = st.CurrentEnemy.Name;
            _countText.text = $"あと{st.Countdown}";
            _enemyHp.Set(st.EnemyHp, st.CurrentEnemy.MaxHp);
            _playerHp.Set(st.PlayerHp, st.PlayerMaxHp);
        }

        // ---------------------------------------------------------------- ターン

        protected override bool PlayLine(Vec2 start, Vec2 end)
        {
            var outcome = Session.PlayLine(start, end);
            if (outcome == null) return false;
            LastOutcome = outcome;
            Stats.Add(outcome.Puzzle);
            StartCoroutine(PlayTurn(outcome));
            return true;
        }

        private IEnumerator PlayTurn(TurnOutcome outcome)
        {
            IsBusy = true;
            yield return AnimatePuzzle(outcome.Puzzle);

            // 自機の攻撃
            var atk = outcome.PlayerAttack;
            var enemyMax = Session.Params.Enemies[atk.EnemyIndex].MaxHp;
            yield return PlayerAttackAnimation(atk, enemyMax);
            ShowChainText("");

            if (atk.EnemyDefeated)
            {
                yield return EnemyDefeatedAnimation(atk.EnemyIndex);
                if (outcome.OutcomeAfter == BattleOutcome.Victory)
                {
                    Root.Sound.PlaySe(SoundCue.Clear);
                    EndBattle(true);
                    yield break;
                }
                ShowEnemy(Session.State.EnemyIndex, 1f);
                RefreshHud();
            }
            else if (outcome.EnemyTurn != null)
            {
                var et = outcome.EnemyTurn;
                if (et.Attacked) yield return EnemyAttackAnimation(et);
                _countText.text = $"あと{et.CountdownAfter}";
                if (outcome.OutcomeAfter == BattleOutcome.Defeat)
                {
                    Root.Sound.PlaySe(SoundCue.GameOver);
                    EndBattle(false);
                    yield break;
                }
            }

            RefreshHud();
            FinishTurn();
        }

        /// <summary>勝ち負けが決まった。本編ならリザルトへ。チュートリアルではリザルトへ行かない。</summary>
        private void EndBattle(bool cleared)
        {
            if (IsTutorial)
            {
                RefreshHud();
                FinishTurn();
                return;
            }
            IsBusy = false;
            Root.ShowResult(cleared, Stats);
        }

        private IEnumerator PlayerAttackAnimation(PlayerAttackResult atk, int enemyMax)
        {
            float t = Config.playerAttackTime;
            var idle = Skin.player.idle;
            SetPlayerSprite(Skin.player.attack != null ? Skin.player.attack : idle);
            Root.Sound.PlaySe(SoundCue.PlayerAttack);
            _projectile.gameObject.SetActive(true);
            yield return Tween(t * 0.5f, k =>
                _projectile.rectTransform.anchoredPosition = Vector2.Lerp(PlayerPos + new Vector2(0, 120), EnemyPos, k));
            _projectile.gameObject.SetActive(false);

            var es = Skin.Enemy(atk.EnemyIndex);
            SetEnemySprite(es.damaged != null ? es.damaged : es.idle);
            _hit.gameObject.SetActive(true);
            Root.Sound.PlaySe(SoundCue.EnemyHit);
            _enemyHp.Set(atk.EnemyHpAfter, enemyMax);
            ShowDamage(atk.Damage, EnemyPos + new Vector2(110, 120));
            yield return Tween(t * 0.5f, k =>
            {
                _hit.rectTransform.localScale = Vector3.one * (0.6f + 0.6f * k);
                _enemy.rectTransform.anchoredPosition = EnemyPos + new Vector2(Mathf.Sin(k * Mathf.PI * 6f) * 12f * (1f - k), 0);
            });
            _hit.gameObject.SetActive(false);
            _damageText.gameObject.SetActive(false);
            _enemy.rectTransform.anchoredPosition = EnemyPos;
            SetPlayerSprite(idle);
            if (!atk.EnemyDefeated) SetEnemySprite(es.idle);
        }

        private IEnumerator EnemyDefeatedAnimation(int enemyIndex)
        {
            var es = Skin.Enemy(enemyIndex);
            SetEnemySprite(es.defeated != null ? es.defeated : es.idle);
            Root.Sound.PlaySe(SoundCue.EnemyDefeated);
            _countText.text = "";
            yield return Tween(Config.enemyChangeTime, k =>
            {
                var c = _enemy.color;
                c.a = 1f - k;
                _enemy.color = c;
            });
        }

        private IEnumerator EnemyAttackAnimation(EnemyTurnResult et)
        {
            float t = Config.enemyAttackTime;
            var es = Skin.Enemy(et.EnemyIndex);
            SetEnemySprite(es.attack != null ? es.attack : es.idle);
            _countText.text = "あと0";
            Root.Sound.PlaySe(SoundCue.EnemyAttack);
            yield return Tween(t * 0.4f, k =>
                _enemy.rectTransform.anchoredPosition = EnemyPos + new Vector2(0, -80f * k));

            SetPlayerSprite(Skin.player.damaged != null ? Skin.player.damaged : Skin.player.idle);
            Root.Sound.PlaySe(SoundCue.PlayerDamaged);
            int max = Session.State.PlayerMaxHp;
            int before = et.PlayerHpAfter + et.Damage;
            float low = max * Config.lowHpRatio;
            if (et.PlayerHpAfter > 0 && et.PlayerHpAfter <= low && before > low) Root.Sound.PlaySe(SoundCue.HpLow);
            _playerHp.Set(et.PlayerHpAfter, max);
            ShowDamage(et.Damage, PlayerPos + new Vector2(110, 110));
            yield return Tween(t * 0.6f, k =>
            {
                _enemy.rectTransform.anchoredPosition = EnemyPos + new Vector2(0, -80f * (1f - k));
                _player.rectTransform.anchoredPosition = PlayerPos + new Vector2(Mathf.Sin(k * Mathf.PI * 6f) * 12f * (1f - k), 0);
            });
            _enemy.rectTransform.anchoredPosition = EnemyPos;
            _player.rectTransform.anchoredPosition = PlayerPos;
            _damageText.gameObject.SetActive(false);
            SetEnemySprite(es.idle);
            SetPlayerSprite(Skin.player.idle);
        }

        private void ShowDamage(int amount, Vector2 pos)
        {
            _damageText.text = $"-{amount}";
            _damageText.rectTransform.anchoredPosition = pos;
            _damageText.gameObject.SetActive(true);
        }
    }
}
