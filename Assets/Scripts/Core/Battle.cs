using System;
using System.Collections.Generic;

namespace LineBattle.Core
{
    public sealed class EnemyParams
    {
        public string Name;
        public int MaxHp;
        public int Attack;
        /// <summary>何ターンごとに攻撃するか（「あと○」の初期値）。</summary>
        public int AttackInterval;

        public EnemyParams(string name, int maxHp, int attack, int attackInterval)
        {
            Name = name;
            MaxHp = Math.Max(1, maxHp);
            Attack = Math.Max(0, attack);
            AttackInterval = Math.Max(1, attackInterval);
        }
    }

    public sealed class BattleParams
    {
        public int PlayerMaxHp;
        public List<EnemyParams> Enemies = new List<EnemyParams>();
        public int BoardWidth = Board.DefaultSize;
        public int BoardHeight = Board.DefaultSize;
        public int ColorCount = 5;
        /// <summary>線の太さ（マス単位）。仕様は 1/3。</summary>
        public float LineThickness = 1f / 3f;
        /// <summary>始点と終点の距離がこれ以下なら「押してすぐ離した」とみなす（マス単位）。</summary>
        public float TapThreshold = 0.1f;
        public DamageRule DamageRule = new DamageRule();
        public SpecialParams Special = new SpecialParams();
    }

    public enum BattleOutcome
    {
        Ongoing,
        Victory,
        Defeat,
    }

    /// <summary>自機・敵の HP と敵の攻撃カウント。</summary>
    public sealed class BattleState
    {
        private readonly BattleParams _params;

        public int PlayerHp { get; private set; }
        public int PlayerMaxHp => _params.PlayerMaxHp;
        public int EnemyIndex { get; private set; }
        public int EnemyCount => _params.Enemies.Count;
        public EnemyParams CurrentEnemy => _params.Enemies[EnemyIndex];
        public int EnemyHp { get; private set; }
        /// <summary>敵の「あと○」。0 になった手番で攻撃し、攻撃後に間隔へ戻る。</summary>
        public int Countdown { get; private set; }
        public BattleOutcome Outcome { get; private set; }

        public BattleState(BattleParams p)
        {
            if (p.Enemies.Count == 0) throw new ArgumentException("enemies required");
            _params = p;
            PlayerHp = Math.Max(1, p.PlayerMaxHp);
            SetEnemy(0);
        }

        private void SetEnemy(int index)
        {
            EnemyIndex = index;
            EnemyHp = CurrentEnemy.MaxHp;
            Countdown = CurrentEnemy.AttackInterval;
        }

        /// <summary>自機の攻撃。敵を倒したら次の敵へ（最後ならクリア）。</summary>
        public PlayerAttackResult PlayerAttack(int damage)
        {
            if (Outcome != BattleOutcome.Ongoing) throw new InvalidOperationException("battle is over");
            var res = new PlayerAttackResult { EnemyIndex = EnemyIndex, Damage = Math.Max(0, damage) };
            EnemyHp = Math.Max(0, EnemyHp - res.Damage);
            res.EnemyHpAfter = EnemyHp;
            if (EnemyHp == 0)
            {
                res.EnemyDefeated = true;
                if (EnemyIndex + 1 < EnemyCount)
                {
                    SetEnemy(EnemyIndex + 1);
                    res.NextEnemyIndex = EnemyIndex;
                }
                else
                {
                    Outcome = BattleOutcome.Victory;
                }
            }
            return res;
        }

        /// <summary>敵の手番。カウントを1減らし、0 なら攻撃してカウントを戻す。</summary>
        public EnemyTurnResult EnemyTurn()
        {
            if (Outcome != BattleOutcome.Ongoing) throw new InvalidOperationException("battle is over");
            var res = new EnemyTurnResult { EnemyIndex = EnemyIndex };
            Countdown--;
            if (Countdown <= 0)
            {
                res.Attacked = true;
                res.Damage = CurrentEnemy.Attack;
                PlayerHp = Math.Max(0, PlayerHp - res.Damage);
                Countdown = CurrentEnemy.AttackInterval;
                if (PlayerHp == 0) Outcome = BattleOutcome.Defeat;
            }
            res.CountdownAfter = Countdown;
            res.PlayerHpAfter = PlayerHp;
            return res;
        }
    }

    public sealed class PlayerAttackResult
    {
        public int EnemyIndex;
        public int Damage;
        public int EnemyHpAfter;
        public bool EnemyDefeated;
        /// <summary>次の敵が出たときの番号。出ないとき -1。</summary>
        public int NextEnemyIndex = -1;
    }

    public sealed class EnemyTurnResult
    {
        public int EnemyIndex;
        public bool Attacked;
        public int Damage;
        public int CountdownAfter;
        public int PlayerHpAfter;
    }

    /// <summary>1ターン分の結果（自分の手番→攻撃→敵の手番）。</summary>
    public sealed class TurnOutcome
    {
        public TurnReport Puzzle;
        public PlayerAttackResult PlayerAttack;
        /// <summary>敵を倒した・クリアしたターンは敵の手番が無いので null。</summary>
        public EnemyTurnResult EnemyTurn;
        public BattleOutcome OutcomeAfter;
        public bool SpecialReady;
    }

    public sealed class SpecialOutcome
    {
        public SpecialReport Special;
        public PlayerAttackResult PlayerAttack;
        public BattleOutcome OutcomeAfter;
    }

    /// <summary>盤面とバトルをまとめた1戦分のロジック。表示側はこの結果を演出するだけ。</summary>
    public sealed class BattleSession
    {
        public BattleParams Params { get; }
        public Board Board { get; }
        public BattleState State { get; }
        public GameRandom Random { get; }
        public SpecialState Special { get; }

        public BattleSession(BattleParams p, int seed)
        {
            Params = p;
            Random = new GameRandom(seed);
            Board = BoardFiller.CreateInitial(p.BoardWidth, p.BoardHeight, p.ColorCount, Random);
            State = new BattleState(p);
            Special = new SpecialState(p.Special);
        }

        public List<Cell> PreviewCells(Vec2 start, Vec2 end) =>
            LineHitTest.GetHitCells(start, end, Board.Width, Board.Height, Params.LineThickness, Params.TapThreshold);

        public bool CanStartLineAt(Vec2 p) => LineHitTest.IsInsideBoard(p, Board.Width, Board.Height);

        /// <summary>線を1本引いてターンを進める。始点が盤面外なら何もせず null。</summary>
        public TurnOutcome PlayLine(Vec2 start, Vec2 end)
        {
            if (State.Outcome != BattleOutcome.Ongoing) return null;
            var cells = PreviewCells(start, end);
            if (cells.Count == 0) return null;

            var outcome = new TurnOutcome();
            outcome.Puzzle = TurnResolver.Resolve(Board, cells, Random, Params.DamageRule);
            Special.AfterTurn(Board, outcome.Puzzle);
            outcome.PlayerAttack = State.PlayerAttack(outcome.Puzzle.Damage);
            if (State.Outcome == BattleOutcome.Ongoing && !outcome.PlayerAttack.EnemyDefeated)
                outcome.EnemyTurn = State.EnemyTurn();
            outcome.OutcomeAfter = State.Outcome;
            outcome.SpecialReady = State.Outcome == BattleOutcome.Ongoing && Special.IsReady;
            return outcome;
        }

        public SpecialOutcome PlaySpecial()
        {
            if (State.Outcome != BattleOutcome.Ongoing || !Special.IsReady) return null;
            var outcome = new SpecialOutcome();
            outcome.Special = Special.Activate(Board, Random, Params.DamageRule, Params.LineThickness);
            outcome.PlayerAttack = State.PlayerAttack(outcome.Special.Gained);
            outcome.OutcomeAfter = State.Outcome;
            return outcome;
        }
    }
}
