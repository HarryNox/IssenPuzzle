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
        /// <summary>敵の画像を収める大きさ（120x120 の絵なら 3 倍の 360x360。画像のまわりの余白を含む）。</summary>
        public static readonly Vector2 EnemyBox = new Vector2(360f, 360f);

        // 位置（本編は上に敵・下に自機。チュートリアルは自機が左上で案内するので、敵はその下）
        private Vector2 EnemyPos => new Vector2(240f, IsTutorial ? 440f : 740f);
        private Vector2 PlayerPos => IsTutorial ? TutorialCharacterPos : new Vector2(240f, 320f);

        /// <summary>攻撃の時に相手の方へ動く・弾が出る向き（敵から見た自機の方向）。</summary>
        private Vector2 EnemyToPlayer => (PlayerPos - EnemyPos).normalized;

        /// <summary>Skin が空の時の敵・自機（位置がわかるだけの四角。Image の既定色のまま）。</summary>
        private static readonly Color FallbackCharacterColor = Color.white;

        /// <summary>Skin が空の時の HP の量（白い文字の数値が読める灰色の単色）。</summary>
        private static readonly Color FallbackHpColor = Color.gray;

        private Image _enemy;
        private int _shownEnemyIndex;
        private Text _enemyName;
        private Text _countText;
        private HpBar _enemyHp;
        private CharacterView _player;
        private Text _playerName;
        private HpBar _playerHp;
        private Image _projectile;
        private Image _hit;
        private Text _damageText;

        /// <summary>敵の表示（確認用）。</summary>
        public Image EnemyImage => _enemy;

        public BattleSession Session { get; private set; }
        public TurnOutcome LastOutcome { get; private set; }
        public SpecialOutcome LastSpecial { get; private set; }

        public string CountdownLabel => _countText.text;
        public string EnemyHpLabel => _enemyHp.Label;
        public string PlayerHpLabel => _playerHp.Label;
        public string PlayerNameLabel => _playerName.text;
        public string EnemyNameLabel => _enemyName.text;

        public override Board PuzzleBoard => Session.Board;
        public override SpecialState Special => Session.Special;
        protected override float LineThickness => Session.Params.LineThickness;
        protected override bool IsPlayable => Session.State.Outcome == BattleOutcome.Ongoing;
        /// <summary>一覧の最後の敵（ラスボス）が画面に出ている。ルール側は線を引いた時点で次の敵に進むので、表示した敵で決める。</summary>
        public override bool IsFinale => _shownEnemyIndex == Session.State.EnemyCount - 1;
        protected override List<Cell> ComputeCells(Vec2 start, Vec2 end) => Session.PreviewCells(start, end);
        protected override bool CanStartAt(Vec2 p) => Session.CanStartLineAt(p);

        public void Init(GameRoot root, UIFactory ui, GameConfig config, SkinConfig skin, Difficulty difficulty, int seed)
        {
            InitBase(root, ui, config, skin, difficulty);
            var special = SelectedSpecial;
            SpecialName = special.displayName;
            Session = new BattleSession(config.ToBattleParams(difficulty, special.kind), seed);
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
            UIFactory.CreateBackground("BattleBackground", t, Skin.battleBackground, BattleZoneWidth / 2, 540, BattleZoneWidth, 1080, extendRight: false);
            float enemyY = EnemyPos.y;
            _enemyName = UI.CreateText("EnemyName", t, "", 34, 240, enemyY + (IsTutorial ? 270 : 300), 440, 50);
            var plate = UIFactory.CreateSkinImage("CountPlate", t, Skin.countPlate, 240, enemyY + (IsTutorial ? 215 : 235), 160, 64);
            _countText = UI.CreateText("CountText", plate.transform, "", 36, 80, 32, 160, 64);
            _enemy = UIFactory.CreateImage("Enemy", t, null, FallbackCharacterColor, EnemyPos.x, EnemyPos.y, 300, 300);
            _enemyHp = new HpBar(UI, t, "EnemyHpBar", Skin.hpBarFrame, Skin.hpBarFillEnemy, FallbackHpColor, 240, enemyY - 195);

            _player = BuildPlayer(PlayerPos, FallbackCharacterColor, 260);
            string playerName = Root.SelectedCharacter.displayName;
            if (string.IsNullOrEmpty(playerName)) playerName = "自機";
            var nameAt = IsTutorial ? new Vector2(TutorialCharacterPos.x, 836f) : new Vector2(240f, 145f);
            _playerName = UI.CreateText("PlayerName", t, playerName, 30, nameAt.x, nameAt.y, IsTutorial ? 220 : 440, 40);
            _playerHp = new HpBar(UI, t, "PlayerHpBar", Skin.hpBarFrame, Skin.hpBarFillPlayer, FallbackHpColor,
                nameAt.x, nameAt.y - 45, IsTutorial ? 220 : 400);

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
            _shownEnemyIndex = index;
            var sprites = Skin.Enemy(index);
            _enemy.rectTransform.anchoredPosition = EnemyPos;
            ShowEnemySprite(sprites.idle);
            var c = _enemy.color;
            c.a = alpha;
            _enemy.color = c;
        }

        /// <summary>敵の画像を替える。ドット絵がにじまないよう整数倍で出す（画像が無ければ位置がわかるだけの四角）。</summary>
        public void ShowEnemySprite(Sprite s)
        {
            UIFactory.SetSprite(_enemy, s, FallbackCharacterColor);
            _enemy.rectTransform.sizeDelta = s != null
                ? CharacterView.PixelSize(s, EnemyBox, Skin.enemyPixelScale)
                : Vector2.one * 300f;
        }

        private void RefreshHud()
        {
            var st = Session.State;
            _enemyName.text = st.CurrentEnemy.Name;
            _countText.text = $"あと{st.Countdown}";
            _enemyHp.Set(st.EnemyHp, st.CurrentEnemy.MaxHp);
            _playerHp.Set(st.PlayerHp, st.PlayerMaxHp);
            RefreshSpecialHud();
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
                if (IsFinale) Root.RefreshPlayBgm();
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
            if (outcome.SpecialReady)
            {
                var special = Session.PlaySpecial();
                if (special != null)
                {
                    LastSpecial = special;
                    yield return PlaySpecialTurn(special);
                    if (special.OutcomeAfter != BattleOutcome.Ongoing) yield break;
                }
            }
            FinishTurn();
        }

        private IEnumerator PlaySpecialTurn(SpecialOutcome special)
        {
            yield return PlaySpecialEffect(special.Special);
            var atk = special.PlayerAttack;
            if (atk.Damage > 0 || atk.EnemyDefeated)
                yield return PlayerAttackAnimation(atk, Session.Params.Enemies[atk.EnemyIndex].MaxHp);
            ShowChainText("");
            if (atk.EnemyDefeated)
            {
                yield return EnemyDefeatedAnimation(atk.EnemyIndex);
                if (special.OutcomeAfter == BattleOutcome.Victory)
                {
                    Root.Sound.PlaySe(SoundCue.Clear);
                    EndBattle(true);
                    yield break;
                }
                ShowEnemy(Session.State.EnemyIndex, 1f);
                if (IsFinale) Root.RefreshPlayBgm();
            }
            RefreshHud();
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
            _player.SetPose(CharacterPose.Attack);
            Root.Sound.PlaySe(SoundCue.PlayerAttack);
            _projectile.gameObject.SetActive(true);
            yield return Tween(t * 0.5f, k =>
                _projectile.rectTransform.anchoredPosition = Vector2.Lerp(PlayerPos - EnemyToPlayer * 120f, EnemyPos, k));
            _projectile.gameObject.SetActive(false);

            var es = Skin.Enemy(atk.EnemyIndex);
            ShowEnemySprite(es.damaged != null ? es.damaged : es.idle);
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
            _player.SetPose(CharacterPose.Idle);
            if (!atk.EnemyDefeated) ShowEnemySprite(es.idle);
        }

        private IEnumerator EnemyDefeatedAnimation(int enemyIndex)
        {
            var es = Skin.Enemy(enemyIndex);
            ShowEnemySprite(es.defeated != null ? es.defeated : es.idle);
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
            ShowEnemySprite(es.attack != null ? es.attack : es.idle);
            _countText.text = "あと0";
            Root.Sound.PlaySe(SoundCue.EnemyAttack);
            yield return Tween(t * 0.4f, k =>
                _enemy.rectTransform.anchoredPosition = EnemyPos + EnemyToPlayer * (80f * k));

            _player.SetPose(CharacterPose.Damaged);
            Root.Sound.PlaySe(SoundCue.PlayerDamaged);
            int max = Session.State.PlayerMaxHp;
            int before = et.PlayerHpAfter + et.Damage;
            float low = max * Config.lowHpRatio;
            if (et.PlayerHpAfter > 0 && et.PlayerHpAfter <= low && before > low) Root.Sound.PlaySe(SoundCue.HpLow);
            _playerHp.Set(et.PlayerHpAfter, max);
            ShowDamage(et.Damage, PlayerPos + (IsTutorial ? new Vector2(0, -60) : new Vector2(110, 110)));
            yield return Tween(t * 0.6f, k =>
            {
                _enemy.rectTransform.anchoredPosition = EnemyPos + EnemyToPlayer * (80f * (1f - k));
                _player.SetOffset(new Vector2(Mathf.Sin(k * Mathf.PI * 6f) * 12f * (1f - k), 0));
            });
            _enemy.rectTransform.anchoredPosition = EnemyPos;
            _player.SetOffset(Vector2.zero);
            _damageText.gameObject.SetActive(false);
            ShowEnemySprite(es.idle);
            _player.SetPose(CharacterPose.Idle);
        }

        private void ShowDamage(int amount, Vector2 pos)
        {
            _damageText.text = $"-{amount}";
            _damageText.rectTransform.anchoredPosition = pos;
            _damageText.gameObject.SetActive(true);
        }
    }
}
