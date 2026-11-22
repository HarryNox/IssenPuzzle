using System;
using System.Collections;
using System.Collections.Generic;
using LineBattle.Core;
using UnityEngine;
using UnityEngine.UI;

namespace LineBattle.Game
{
    /// <summary>
    /// バトル画面。左 1/4 がバトルゾーン（上に敵・下に自機）、右がパズルゾーン（7x7）。
    /// ルールは BattleSession（純C#）が決め、この画面は入力の受け渡しと結果の演出だけを行う。
    /// </summary>
    public sealed class BattleScreen : MonoBehaviour
    {
        public const float BattleZoneWidth = 480f;
        public const float CellPitch = 134f;
        public const float CellSize = 128f;
        public static readonly Vector2 BoardCenter = new Vector2(1200f, 540f);

        private static readonly Vector2 EnemyPos = new Vector2(240f, 740f);
        private static readonly Vector2 PlayerPos = new Vector2(240f, 300f);

        private static readonly Color[] FallbackBlockColors =
        {
            new Color32(0xE9, 0x48, 0x3F, 0xFF), // 赤
            new Color32(0x5B, 0x72, 0xF2, 0xFF), // 青
            new Color32(0xF9, 0xDC, 0x6E, 0xFF), // 黄
            new Color32(0x4C, 0xBF, 0x6B, 0xFF), // 緑
            new Color32(0xA3, 0x66, 0xD9, 0xFF), // 紫
            new Color32(0x4F, 0xD0, 0xE8, 0xFF), // 水色
        };

        private GameRoot _root;
        private UIFactory _ui;
        private GameConfig _config;
        private SkinConfig _skin;

        private RectTransform _boardRoot;
        private Image[,] _cells;
        private Image[,] _previews;
        private Image[,] _effects;
        private Image _line;
        private Text _chainText;

        private Image _enemy;
        private Text _enemyName;
        private Text _countText;
        private HpBar _enemyHp;
        private Image _player;
        private HpBar _playerHp;
        private Image _projectile;
        private Image _hit;
        private Text _damageText;

        private bool _dragging;
        private Vec2 _dragStart;
        private float _previewPulse;

        public BattleSession Session { get; private set; }
        public Difficulty Difficulty { get; private set; }
        public bool IsBusy { get; private set; }
        public bool IsDragging => _dragging;
        public bool AcceptsInput => !IsBusy && Session.State.Outcome == BattleOutcome.Ongoing;
        public TurnOutcome LastOutcome { get; private set; }
        public int TurnsPlayed { get; private set; }

        public string CountdownLabel => _countText.text;
        public string EnemyHpLabel => _enemyHp.Label;
        public string PlayerHpLabel => _playerHp.Label;
        public string EnemyNameLabel => _enemyName.text;
        public RectTransform BoardRect => _boardRoot;

        /// <summary>予告で光っているマス。</summary>
        public List<Cell> PreviewedCells
        {
            get
            {
                var list = new List<Cell>();
                for (int r = 0; r < Session.Board.Height; r++)
                    for (int c = 0; c < Session.Board.Width; c++)
                        if (_previews[c, r].gameObject.activeSelf) list.Add(new Cell(c, r));
                return list;
            }
        }

        public void Init(GameRoot root, UIFactory ui, GameConfig config, SkinConfig skin, Difficulty difficulty, int seed)
        {
            _root = root;
            _ui = ui;
            _config = config;
            _skin = skin;
            Difficulty = difficulty;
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
            int w = Session.Board.Width, h = Session.Board.Height;

            // 左：バトルゾーン
            UIFactory.CreateImage("BattleBackground", t, _skin.battleBackground, new Color(0.93f, 0.91f, 0.87f),
                BattleZoneWidth / 2, 540, BattleZoneWidth, 1080);
            _enemyName = _ui.CreateText("EnemyName", t, "", 34, new Color(0.15f, 0.15f, 0.15f), 240, 1040, 440, 50);
            _enemyName.fontStyle = FontStyle.Bold;
            var plate = UIFactory.CreateImage("CountPlate", t, _skin.countPlate, new Color(0.9f, 0.28f, 0.25f), 240, 975, 160, 64);
            _countText = _ui.CreateText("CountText", plate.transform, "", 36, Color.white, 80, 32, 160, 64);
            _countText.fontStyle = FontStyle.Bold;
            _enemy = UIFactory.CreateImage("Enemy", t, null, Color.black, EnemyPos.x, EnemyPos.y, 300, 300);
            _enemyHp = new HpBar(_ui, t, "EnemyHpBar", _skin.hpBarFrame, _skin.hpBarFillEnemy, new Color(0.9f, 0.3f, 0.25f), 240, 545);

            _player = UIFactory.CreateImage("Player", t, _skin.player.idle, new Color(0.2f, 0.35f, 0.8f), PlayerPos.x, PlayerPos.y, 260, 260);
            _ui.CreateText("PlayerName", t, "自機", 30, new Color(0.15f, 0.15f, 0.15f), 240, 145, 440, 40).fontStyle = FontStyle.Bold;
            _playerHp = new HpBar(_ui, t, "PlayerHpBar", _skin.hpBarFrame, _skin.hpBarFillPlayer, new Color(0.3f, 0.75f, 0.4f), 240, 100);

            // 右：パズルゾーン
            UIFactory.CreateImage("PuzzleBackground", t, _skin.puzzleBackground, new Color(0.98f, 0.98f, 0.97f),
                BattleZoneWidth + (1920 - BattleZoneWidth) / 2, 540, 1920 - BattleZoneWidth, 1080);
            UIFactory.CreateImage("BoardFrame", t, _skin.boardFrame, new Color(0.2f, 0.2f, 0.2f), BoardCenter.x, BoardCenter.y, 940, 940);

            float boardSize = CellPitch * w;
            _boardRoot = UIFactory.CreateRect("Board", t);
            UIFactory.Place(_boardRoot, BoardCenter.x, BoardCenter.y, boardSize, CellPitch * h);
            _boardRoot.gameObject.AddComponent<RectMask2D>();

            _cells = new Image[w, h];
            _effects = new Image[w, h];
            _previews = new Image[w, h];
            var cellLayer = UIFactory.CreateRect("Cells", _boardRoot);
            UIFactory.Stretch(cellLayer);
            var effectLayer = UIFactory.CreateRect("Effects", _boardRoot);
            UIFactory.Stretch(effectLayer);
            var previewLayer = UIFactory.CreateRect("Previews", _boardRoot);
            UIFactory.Stretch(previewLayer);
            for (int r = 0; r < h; r++)
            {
                for (int c = 0; c < w; c++)
                {
                    var p = CellCenter(c, r);
                    _cells[c, r] = UIFactory.CreateImage($"Cell_{c}_{r}", cellLayer, null, Color.white, p.x, p.y, CellSize, CellSize);
                    _effects[c, r] = UIFactory.CreateImage($"Effect_{c}_{r}", effectLayer, _skin.clearEffect, new Color(1f, 1f, 1f, 0.8f), p.x, p.y, CellSize, CellSize);
                    _effects[c, r].gameObject.SetActive(false);
                    _previews[c, r] = UIFactory.CreateImage($"Preview_{c}_{r}", previewLayer, _skin.previewFrame, new Color(1f, 1f, 0.6f, 0.6f), p.x, p.y, CellSize, CellSize);
                    _previews[c, r].gameObject.SetActive(false);
                }
            }

            _line = UIFactory.CreateImage("Line", _boardRoot, _skin.line, new Color(0.1f, 0.1f, 0.1f, 0.85f), 0, 0, 1, 1);
            _line.rectTransform.pivot = new Vector2(0f, 0.5f);
            _line.gameObject.SetActive(false);

            // パズルゾーン全体で入力を受ける。盤面の外で押した場合は何も起きず、盤面の外で離した場合は端で線を切る。
            var input = UIFactory.CreateImage("BoardInput", t, null, Color.clear,
                BattleZoneWidth + (1920 - BattleZoneWidth) / 2, 540, 1920 - BattleZoneWidth, 1080, raycast: true);
            input.gameObject.AddComponent<BoardInput>().Owner = this;

            _chainText = _ui.CreateText("ChainText", t, "", 90, Color.white, BoardCenter.x, BoardCenter.y, 900, 200);
            _chainText.fontStyle = FontStyle.Bold;
            var chainOutline = _chainText.gameObject.AddComponent<Outline>();
            chainOutline.effectColor = new Color(0f, 0f, 0f, 0.9f);
            chainOutline.effectDistance = new Vector2(4f, -4f);

            // 攻撃演出
            _projectile = UIFactory.CreateImage("Projectile", t, _skin.attackProjectile, new Color(1f, 0.85f, 0.2f), 0, 0, 80, 80);
            _projectile.gameObject.SetActive(false);
            _hit = UIFactory.CreateImage("Hit", t, _skin.attackHit, new Color(1f, 1f, 1f, 0.8f), EnemyPos.x, EnemyPos.y, 256, 256);
            _hit.gameObject.SetActive(false);
            _damageText = _ui.CreateText("DamageText", t, "", 64, new Color(0.9f, 0.15f, 0.1f), 0, 0, 400, 100);
            _damageText.fontStyle = FontStyle.Bold;
            var dmgOutline = _damageText.gameObject.AddComponent<Outline>();
            dmgOutline.effectColor = Color.white;
            dmgOutline.effectDistance = new Vector2(3f, -3f);
            _damageText.gameObject.SetActive(false);
        }

        private static Vector2 CellCenter(float col, float row) =>
            new Vector2((col + 0.5f) * CellPitch, (row + 0.5f) * CellPitch);

        private void SetCellColor(Image img, int color)
        {
            if (color == Board.Empty)
            {
                img.enabled = false;
                return;
            }
            img.enabled = true;
            UIFactory.SetSprite(img, _skin.Block(color), FallbackBlockColors[color % FallbackBlockColors.Length]);
        }

        private void ShowBoard(int[] snapshot)
        {
            int w = Session.Board.Width, h = Session.Board.Height;
            for (int r = 0; r < h; r++)
            {
                for (int c = 0; c < w; c++)
                {
                    var img = _cells[c, r];
                    SetCellColor(img, snapshot[r * w + c]);
                    img.rectTransform.anchoredPosition = CellCenter(c, r);
                    img.rectTransform.localScale = Vector3.one;
                }
            }
        }

        /// <summary>盤面の表示を今のロジック盤面に合わせる。</summary>
        public void RefreshBoardView() => ShowBoard(Session.Board.Snapshot());

        private void ShowEnemy(int index, float alpha)
        {
            var sprites = _skin.Enemy(index);
            bool isBoss = index == Session.State.EnemyCount - 1;
            float size = isBoss ? 380f : 300f;
            _enemy.rectTransform.sizeDelta = new Vector2(size, size);
            _enemy.rectTransform.anchoredPosition = EnemyPos;
            SetEnemySprite(sprites.idle);
            var c = _enemy.color;
            c.a = alpha;
            _enemy.color = c;
        }

        private void SetEnemySprite(Sprite s) => UIFactory.SetSprite(_enemy, s, new Color(0.1f, 0.1f, 0.1f));
        private void SetPlayerSprite(Sprite s) => UIFactory.SetSprite(_player, s, new Color(0.2f, 0.35f, 0.8f));

        private void RefreshHud()
        {
            var st = Session.State;
            _enemyName.text = st.CurrentEnemy.Name;
            _countText.text = $"あと{st.Countdown}";
            _enemyHp.Set(st.EnemyHp, st.CurrentEnemy.MaxHp);
            _playerHp.Set(st.PlayerHp, st.PlayerMaxHp);
        }

        // ---------------------------------------------------------------- 入力

        public Vec2 ScreenToBoard(Vector2 screenPos)
        {
            RectTransformUtility.ScreenPointToLocalPointInRectangle(_boardRoot, screenPos, CanvasCamera, out var local);
            var size = _boardRoot.rect.size;
            return new Vec2((local.x + size.x / 2) / CellPitch, (local.y + size.y / 2) / CellPitch);
        }

        public Vector2 BoardToScreen(Vec2 boardPos)
        {
            var size = _boardRoot.rect.size;
            var local = new Vector3(boardPos.X * CellPitch - size.x / 2, boardPos.Y * CellPitch - size.y / 2, 0f);
            return RectTransformUtility.WorldToScreenPoint(CanvasCamera, _boardRoot.TransformPoint(local));
        }

        private Camera CanvasCamera =>
            _root.Canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : _root.Canvas.worldCamera;

        public void BeginLine(Vector2 screenPos)
        {
            if (!AcceptsInput) return;
            var p = ScreenToBoard(screenPos);
            if (!Session.CanStartLineAt(p)) return;
            _dragging = true;
            _dragStart = p;
            UpdatePreview(p);
        }

        public void UpdateLine(Vector2 screenPos)
        {
            if (!_dragging) return;
            UpdatePreview(ScreenToBoard(screenPos));
        }

        public void EndLine(Vector2 screenPos)
        {
            if (!_dragging) return;
            _dragging = false;
            HidePreview();
            var outcome = Session.PlayLine(_dragStart, ScreenToBoard(screenPos));
            if (outcome == null) return;
            LastOutcome = outcome;
            TurnsPlayed++;
            StartCoroutine(PlayTurn(outcome));
        }

        private void UpdatePreview(Vec2 end)
        {
            var cells = Session.PreviewCells(_dragStart, end);
            var set = new HashSet<Cell>(cells);
            for (int r = 0; r < Session.Board.Height; r++)
                for (int c = 0; c < Session.Board.Width; c++)
                    _previews[c, r].gameObject.SetActive(set.Contains(new Cell(c, r)));

            var clipped = LineHitTest.ClipEndToBoard(_dragStart, end, Session.Board.Width, Session.Board.Height);
            var a = new Vector2(_dragStart.X * CellPitch, _dragStart.Y * CellPitch);
            var b = new Vector2(clipped.X * CellPitch, clipped.Y * CellPitch);
            var d = b - a;
            var rt = _line.rectTransform;
            rt.anchoredPosition = a;
            rt.sizeDelta = new Vector2(Mathf.Max(d.magnitude, 1f), Session.Params.LineThickness * CellPitch);
            rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg);
            _line.gameObject.SetActive(d.magnitude > 1f);
        }

        private void HidePreview()
        {
            foreach (var p in _previews) p.gameObject.SetActive(false);
            _line.gameObject.SetActive(false);
        }

        private void Update()
        {
            if (!_dragging) return;
            // 予告枠をゆっくり明滅させる
            _previewPulse += Time.unscaledDeltaTime * 6f;
            float a = 0.65f + 0.35f * Mathf.Sin(_previewPulse);
            foreach (var p in _previews)
            {
                var c = p.color;
                c.a = a;
                p.color = c;
            }
        }

        // ---------------------------------------------------------------- 演出

        private IEnumerator PlayTurn(TurnOutcome outcome)
        {
            IsBusy = true;
            var puzzle = outcome.Puzzle;

            foreach (var step in puzzle.Steps)
            {
                if (step.ChainIndex > 0) ShowChainText($"{step.ChainIndex}連鎖！");
                yield return AnimateStep(step);
                yield return Wait(_config.chainPause);
            }
            ShowChainText($"{puzzle.TotalCleared}個 × {puzzle.Multiplier:0.0#}");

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
                    IsBusy = false;
                    _root.ShowResult(true);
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
                    IsBusy = false;
                    _root.ShowResult(false);
                    yield break;
                }
            }

            RefreshHud();
            IsBusy = false;
        }

        private IEnumerator AnimateStep(ResolveStep step)
        {
            ShowBoard(step.BoardBefore);

            // 消える
            foreach (var cell in step.Cleared) _effects[cell.Col, cell.Row].gameObject.SetActive(true);
            yield return Tween(_config.clearTime, k =>
            {
                foreach (var cell in step.Cleared)
                {
                    _cells[cell.Col, cell.Row].rectTransform.localScale = Vector3.one * (1f - k);
                    _effects[cell.Col, cell.Row].rectTransform.localScale = Vector3.one * (1f + 0.6f * k);
                }
            });
            foreach (var cell in step.Cleared) _effects[cell.Col, cell.Row].gameObject.SetActive(false);

            // 落下・補充：落下後の盤面を、元の高さから落とす
            var fromRow = new Dictionary<Cell, int>();
            foreach (var m in step.Moves) fromRow[new Cell(m.Col, m.ToRow)] = m.FromRow;
            foreach (var s in step.Spawns) fromRow[new Cell(s.Col, s.ToRow)] = s.FromRow;

            ShowBoard(step.BoardAfter);
            var falling = new List<(Image img, Vector2 from, Vector2 to)>();
            foreach (var kv in fromRow)
            {
                var img = _cells[kv.Key.Col, kv.Key.Row];
                falling.Add((img, CellCenter(kv.Key.Col, kv.Value), CellCenter(kv.Key.Col, kv.Key.Row)));
            }
            yield return Tween(_config.fallTime, k =>
            {
                float e = k * k;
                foreach (var f in falling) f.img.rectTransform.anchoredPosition = Vector2.LerpUnclamped(f.from, f.to, e);
            });
            ShowBoard(step.BoardAfter);
        }

        private IEnumerator PlayerAttackAnimation(PlayerAttackResult atk, int enemyMax)
        {
            float t = _config.playerAttackTime;
            var idle = _skin.player.idle;
            SetPlayerSprite(_skin.player.attack != null ? _skin.player.attack : idle);
            _projectile.gameObject.SetActive(true);
            yield return Tween(t * 0.5f, k =>
                _projectile.rectTransform.anchoredPosition = Vector2.Lerp(PlayerPos + new Vector2(0, 120), EnemyPos, k));
            _projectile.gameObject.SetActive(false);

            var es = _skin.Enemy(atk.EnemyIndex);
            SetEnemySprite(es.damaged != null ? es.damaged : es.idle);
            _hit.gameObject.SetActive(true);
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
            var es = _skin.Enemy(enemyIndex);
            SetEnemySprite(es.defeated != null ? es.defeated : es.idle);
            _countText.text = "";
            yield return Tween(_config.enemyChangeTime, k =>
            {
                var c = _enemy.color;
                c.a = 1f - k;
                _enemy.color = c;
            });
        }

        private IEnumerator EnemyAttackAnimation(EnemyTurnResult et)
        {
            float t = _config.enemyAttackTime;
            var es = _skin.Enemy(et.EnemyIndex);
            SetEnemySprite(es.attack != null ? es.attack : es.idle);
            _countText.text = "あと0";
            yield return Tween(t * 0.4f, k =>
                _enemy.rectTransform.anchoredPosition = EnemyPos + new Vector2(0, -80f * k));

            SetPlayerSprite(_skin.player.damaged != null ? _skin.player.damaged : _skin.player.idle);
            _playerHp.Set(et.PlayerHpAfter, Session.State.PlayerMaxHp);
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
            SetPlayerSprite(_skin.player.idle);
        }

        private void ShowDamage(int amount, Vector2 pos)
        {
            _damageText.text = $"-{amount}";
            _damageText.rectTransform.anchoredPosition = pos;
            _damageText.gameObject.SetActive(true);
        }

        private void ShowChainText(string text) => _chainText.text = text;

        private static IEnumerator Wait(float seconds)
        {
            if (seconds <= 0f)
            {
                yield return null;
                yield break;
            }
            for (float e = 0f; e < seconds; e += Time.deltaTime) yield return null;
        }

        private static IEnumerator Tween(float seconds, Action<float> apply)
        {
            if (seconds > 0f)
            {
                for (float e = 0f; e < seconds; e += Time.deltaTime)
                {
                    apply(Mathf.Clamp01(e / seconds));
                    yield return null;
                }
            }
            apply(1f);
            yield return null;
        }
    }
}
