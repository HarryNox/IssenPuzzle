using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using LineBattle.Core;

static class Program
{
    const int Size = Board.DefaultSize;

    static int Main(string[] args)
    {
        var o = args.Select(a => a.Split('=', 2)).ToDictionary(a => a[0].TrimStart('-'), a => a.Length > 1 ? a[1] : "");
        int colors = int.Parse(o["colors"]);
        int games = int.Parse(o["games"]);
        int skilledGames = int.Parse(o["skilled-games"]);
        int scoreTurns = int.Parse(o["score-turns"]);
        var rule = new DamageRule(F(o["chain-base"]), F(o["chain-step"]));
        float thickness = F(o["thickness"]), tap = F(o["tap"]);
        float hpRate = F(o["hp-rate"]), attackRate = F(o["attack-rate"]);
        var enemies = o["enemies"].Split(',').Select(s => s.Split(':')).ToList();
        SpecialParams SpecialOf(SpecialKind kind, string gauge) => new SpecialParams
        {
            Kind = kind,
            GaugeMax = int.Parse(o[gauge]),
            SlashCells = int.Parse(o["sakura-cells"]),
            BanTurns = int.Parse(o["wakaba-turns"]),
            RecolorMakesChains = o["wakaba-chains"] == "1",
        };
        var kind = SpecialKind.None;
        BattleParams Params()
        {
            var p = new BattleParams
            {
                PlayerMaxHp = int.Parse(o["player-hp"]),
                ColorCount = colors,
                LineThickness = thickness,
                TapThreshold = tap,
                DamageRule = rule,
                Special = SpecialOf(kind, "battle-gauge"),
            };
            foreach (var e in enemies)
            {
                int hp = Math.Max(1, (int)Math.Round(int.Parse(e[1]) * hpRate));
                int attack = Math.Max(0, (int)Math.Round(int.Parse(e[2]) * attackRate));
                p.Enemies.Add(new EnemyParams(e[0], hp, attack, int.Parse(e[3])));
            }
            return p;
        }

        Console.WriteLine("enemies " + string.Join(" ", Params().Enemies.Select(e => $"{e.MaxHp}/{e.Attack}")));
        var kinds = o.TryGetValue("characters", out var cs) ? cs.Split(',') : new[] { "none", "sakura", "wakaba" };
        foreach (var character in kinds)
        {
            kind = character == "sakura" ? SpecialKind.MettaSlash : character == "wakaba" ? SpecialKind.ColorBan : SpecialKind.None;
            Console.WriteLine($"-- {character}");
            var chains = new ChainStats();
            foreach (var (name, n) in new[] { ("edge", games), ("short", games), ("skilled", skilledGames) })
            {
                var b = new BattleStats(enemies.Count);
                var power = new PowerStats();
                for (int g = 0; g < n; g++)
                    PlayBattle(new BattleSession(Params(), 1000 + g), new GameRandom(9000 + g), name, b, name == "edge" ? chains : null, power);
                b.Print(name);
                if (kind != SpecialKind.None) power.Print("battle", name, b.Games);
            }
            if (kind == SpecialKind.None) chains.Print();

            foreach (var name in new[] { "edge", "short", "skilled" })
            {
                var scores = new List<int>();
                var power = new PowerStats();
                int n = name == "skilled" ? skilledGames : games;
                for (int g = 0; g < n; g++)
                {
                    var s = new ScoreAttackSession(new ScoreAttackParams
                    {
                        TurnLimit = scoreTurns, ColorCount = colors, LineThickness = thickness, TapThreshold = tap, ScoreRule = rule,
                        Special = SpecialOf(kind, "gauge"),
                    }, 5000 + g);
                    var pick = new GameRandom(9000 + g);
                    while (!s.IsFinished)
                    {
                        var (a, z) = Choose(name, s.Board, pick, thickness, tap, rule);
                        var t = s.PlayLine(a, z);
                        if (t != null && t.SpecialReady)
                        {
                            power.Add(Counterfactual(s.Board, s.Random, pick, s.Special, s.Params.Special, name, thickness, tap, rule));
                            s.PlaySpecial();
                        }
                    }
                    scores.Add(s.Score);
                }
                scores.Sort();
                Console.WriteLine($"score {name} mean={scores.Average():F1} p10={scores[n / 10]} median={scores[n / 2]} p90={scores[n * 9 / 10]}");
                if (kind != SpecialKind.None) power.Print("score", name, n);
            }
        }
        return 0;
    }

    static (int with, int without) Counterfactual(Board board, GameRandom rng, GameRandom pick, SpecialState live, SpecialParams p,
        string model, float thickness, float tap, DamageRule rule)
    {
        int window = Math.Max(1, p.BanTurns);
        int Run(bool special)
        {
            var b = board.Clone();
            var r = rng.Clone();
            var k = pick.Clone();
            var st = new SpecialState(p);
            int gained = 0;
            if (special)
            {
                st.SetGauge(st.GaugeMax);
                gained += st.Activate(b, r, rule, thickness).Gained;
            }
            for (int i = 0; i < window; i++)
            {
                var (a, z) = Choose(model, b, k, thickness, tap, rule);
                var cells = LineHitTest.GetHitCells(a, z, Size, Size, thickness, tap);
                if (cells.Count == 0) { i--; continue; }
                var rep = TurnResolver.Resolve(b, cells, r, rule);
                st.AfterTurn(b, rep);
                gained += rep.Damage;
            }
            return gained;
        }
        return (Run(true), Run(false));
    }

    sealed class PowerStats
    {
        int _n;
        long _with, _without;

        public void Add((int with, int without) r)
        {
            _n++;
            _with += r.with;
            _without += r.without;
        }

        public void Print(string mode, string name, int games)
        {
            double per = _n == 0 ? 0 : (double)(_with - _without) / _n;
            Console.WriteLine($"special {mode} {name} activations={_n} perGame={(double)_n / games:F2} gainPerSpecial={per:F1} " +
                              $"window(with/without)={(_n == 0 ? 0 : (double)_with / _n):F1}/{(_n == 0 ? 0 : (double)_without / _n):F1}");
        }
    }

    static float F(string s) => float.Parse(s, CultureInfo.InvariantCulture);

    static void PlayBattle(BattleSession s, GameRandom pick, string model, BattleStats b, ChainStats chains, PowerStats power)
    {
        int lines = 0, linesThisEnemy = 0;
        while (s.State.Outcome == BattleOutcome.Ongoing)
        {
            var (a, z) = Choose(model, s.Board, pick, s.Params.LineThickness, s.Params.TapThreshold, s.Params.DamageRule);
            int enemy = s.State.EnemyIndex;
            var t = s.PlayLine(a, z);
            if (t == null) continue;
            lines++;
            linesThisEnemy++;
            chains?.Add(t.Puzzle);
            if (t.Puzzle.Damage >= s.Params.Enemies[enemy].MaxHp && linesThisEnemy == 1) b.OneShot[enemy]++;
            if (t.PlayerAttack.EnemyDefeated)
            {
                b.LinesPerEnemy[enemy].Add(linesThisEnemy);
                linesThisEnemy = 0;
            }
            if (t.SpecialReady)
            {
                power.Add(Counterfactual(s.Board, s.Random, pick, s.Special, s.Params.Special, model, s.Params.LineThickness, s.Params.TapThreshold, s.Params.DamageRule));
                int before = s.State.EnemyIndex;
                var sp = s.PlaySpecial();
                if (sp.PlayerAttack.EnemyDefeated)
                {
                    b.LinesPerEnemy[before].Add(linesThisEnemy);
                    linesThisEnemy = 0;
                }
            }
            if (lines > 2000) throw new Exception("battle did not end");
        }
        b.Games++;
        b.ReachedEnemy[s.State.EnemyIndex]++;
        if (s.State.Outcome == BattleOutcome.Victory)
        {
            b.Wins++;
            b.WinLines.Add(lines);
            b.WinHp.Add(s.State.PlayerHp);
        }
    }

    static (Vec2, Vec2) Choose(string model, Board board, GameRandom pick, float thickness, float tap, DamageRule rule)
    {
        if (model == "edge") return EdgeLine(pick);
        if (model == "short") return ShortLine(pick);
        (Vec2, Vec2) best = default;
        int bestDamage = -1;
        for (int k = 0; k < 20; k++)
        {
            var line = EdgeLine(pick);
            var cells = LineHitTest.GetHitCells(line.Item1, line.Item2, Size, Size, thickness, tap);
            int d = TurnResolver.Resolve(board.Clone(), cells, new GameRandom((int)pick.NextUInt()), rule).Damage;
            if (d > bestDamage) { bestDamage = d; best = line; }
        }
        return best;
    }

    static float U(GameRandom r) => (r.NextUInt() & 0xffffff) / (float)0x1000000;

    static Vec2 EdgePoint(GameRandom r, int side)
    {
        const float In = 0.01f, Out = Size - 0.01f;
        float t = U(r) * Size * 0.999f;
        switch (side)
        {
            case 0: return new Vec2(In, t);
            case 1: return new Vec2(Out, t);
            case 2: return new Vec2(t, In);
            default: return new Vec2(t, Out);
        }
    }

    static (Vec2, Vec2) EdgeLine(GameRandom r)
    {
        int a = r.Next(4), b = (a + 1 + r.Next(3)) % 4;
        return (EdgePoint(r, a), EdgePoint(r, b));
    }

    static (Vec2, Vec2) ShortLine(GameRandom r)
    {
        var a = new Vec2(U(r) * Size * 0.999f, U(r) * Size * 0.999f);
        double ang = U(r) * Math.PI * 2;
        float len = 0.5f + U(r) * 2.5f;
        return (a, new Vec2(a.X + (float)Math.Cos(ang) * len, a.Y + (float)Math.Sin(ang) * len));
    }

    sealed class BattleStats
    {
        public int Games, Wins;
        public List<int> WinLines = new List<int>(), WinHp = new List<int>();
        public List<int>[] LinesPerEnemy;
        public int[] OneShot, ReachedEnemy;

        public BattleStats(int n)
        {
            LinesPerEnemy = Enumerable.Range(0, n).Select(_ => new List<int>()).ToArray();
            OneShot = new int[n];
            ReachedEnemy = new int[n];
        }

        public void Print(string name)
        {
            string M(List<int> l) => l.Count == 0 ? "-" : l.Average().ToString("F1", CultureInfo.InvariantCulture);
            Console.WriteLine($"battle {name} games={Games} win={100.0 * Wins / Games:F1}% lines={M(WinLines)} hp={M(WinHp)} " +
                              $"perEnemy={string.Join("/", LinesPerEnemy.Select(M))} oneShot={string.Join("/", OneShot)} " +
                              $"lostAt={string.Join("/", ReachedEnemy.Select((c, i) => i == ReachedEnemy.Length - 1 ? c - Wins : c))}");
        }
    }

    sealed class ChainStats
    {
        int _turns, _noChain, _sum, _max, _maxSteps;
        readonly int[] _hist = new int[6];

        public void Add(TurnReport r)
        {
            _turns++;
            if (r.ChainCount == 0) _noChain++;
            _sum += r.ChainCount;
            _max = Math.Max(_max, r.ChainCount);
            _maxSteps = Math.Max(_maxSteps, r.Steps.Count);
            _hist[Math.Min(r.ChainCount, 5)]++;
        }

        public void Print()
        {
            Console.WriteLine($"chain turns={_turns} none={100.0 * _noChain / _turns:F1}% mean={(double)_sum / _turns:F2} max={_max} maxSteps={_maxSteps} " +
                              $"hist0..5+={string.Join("/", _hist.Select(h => (100.0 * h / _turns).ToString("F1", CultureInfo.InvariantCulture)))}");
        }
    }
}
