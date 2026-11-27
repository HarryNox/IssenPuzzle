#!/usr/bin/env python3
# tako:run python3 balance_sim.py
"""
敵の強さの測定：Assets/Scripts/Core の実際のルールのコードで自動で遊ばせて、勝率・倒すまでの本数・連鎖の数を出す。
  python3 Tools/balance_sim.py [--games 1000] [--core 別のCoreフォルダ] [--config 別のGameConfig.asset]
遊び方は 3 通り：
  edge    盤面を見ずに、端から別の端へ適当に線を引く
  short   盤面を見ずに、適当な所から 0.5〜3 マスの短い線を引く（小さい子が触った時の想定）
  skilled 端から端への線を 20 本考えて、一番ダメージが大きい線を引く（上手な人の目安）
むずかしいは GameConfig の hardEnemyHpRate・hardEnemyAttackRate を敵の HP・攻撃力に掛ける（ゲームと同じ丸め）。
キャラは 3 通り（--characters none,sakura,wakaba）：none は必殺技なし、sakura はメッタ斬り、wakaba は色を 1 色減らす。
必殺技 1 回あたりの得点・ダメージは、発動した時点の盤面から「発動して N 手（ワカバの手数）引く」と「発動せずに N 手引く」を
同じ線で比べた差の平均（gainPerSpecial）。最後にキャラごとの表を出す。
  --gauge / --battle-gauge / --sakura-cells / --wakaba-turns / --wakaba-chains（1 か 0）/ --hard-hp-rate / --hard-attack-rate で
  GameConfig の値の代わりに試せる。
依存: .NET SDK（dotnet）。一時フォルダに csproj を作って Core と Tools/balance_sim/Program.cs をビルドする。
"""
import argparse, os, re, subprocess, sys, tempfile
sys.dont_write_bytecode = True

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..")
DIFFICULTIES = [("かんたん", "easyColorCount", None), ("ふつう", "normalColorCount", None),
                ("むずかしい", "hardColorCount", ("hardEnemyHpRate", "hardEnemyAttackRate"))]
PREFIX = {"easyColorCount": "easy", "normalColorCount": "normal", "hardColorCount": "hard"}

CSPROJ = """<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net{ver}.0</TargetFramework>
    <Nullable>disable</Nullable>
    <EnableDefaultCompileItems>false</EnableDefaultCompileItems>
    <TreatWarningsAsErrors>false</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <Compile Include="{core}/*.cs" />
    <Compile Include="{program}" />
  </ItemGroup>
</Project>
"""

def read_config(path):
    text = open(path, encoding="utf-8").read()
    value = lambda key: re.search(rf"^  {key}: (.+)$", text, re.M).group(1).strip()
    tuning = lambda prefix, key: re.search(rf"^  {prefix}Special:\n(?:    .+\n)*?    {key}: (.+)$", text, re.M).group(1).strip()
    enemies = re.findall(r"- displayName: .+\n\s+maxHp: (\d+)\n\s+attack: (\d+)\n\s+attackInterval: (\d+)", text)
    return {
        "player-hp": value("playerMaxHp"),
        "enemies": ",".join(f"e{i}:{hp}:{atk}:{iv}" for i, (hp, atk, iv) in enumerate(enemies)),
        "chain-base": value("chainBaseMultiplier"),
        "chain-step": value("chainStepMultiplier"),
        "thickness": value("lineThickness"),
        "tap": value("tapThreshold"),
        "score-turns": value("scoreAttackTurns"),
        "gauge": value("specialGaugeMax"),
        "hard-battle-gauge-rate": value("hardBattleSpecialGaugeRate"),
        "sakura-cells": {key: tuning(PREFIX[key], "sakuraSlashCells") for _, key, _ in DIFFICULTIES},
        "wakaba-turns": {key: tuning(PREFIX[key], "wakabaBanTurns") for _, key, _ in DIFFICULTIES},
        "wakaba-chains": {key: tuning(PREFIX[key], "wakabaRecolorMakesChains") for _, key, _ in DIFFICULTIES},
        "colors": {key: value(key) for _, key, _ in DIFFICULTIES},
        "rates": {key: tuple(value(r) for r in rates) if rates else ("1", "1") for _, key, rates in DIFFICULTIES},
    }

STYLES = [("edge", "端から端"), ("short", "短い線"), ("skilled", "上手")]
NAMES = {"none": "必殺技なし", "sakura": "サクラ", "wakaba": "ワカバ"}

def print_table(rows):
    print("\n| 難易度 | 遊び方 | キャラ | バトル勝率 | 発動/戦 | 1回のダメージ | スコア平均 | 発動/回 | 1回の得点 |")
    print("| --- | --- | --- | --- | --- | --- | --- | --- | --- |")
    for difficulty, out in rows:
        found = {}
        character = None
        for line in out.splitlines():
            if line.startswith("-- "):
                character = line[3:].strip()
                continue
            f = line.split()
            kv = dict(x.split("=", 1) for x in f[2:] if "=" in x)
            if f and f[0] == "battle":
                found.setdefault((character, f[1]), {})["win"] = kv["win"]
            elif f and f[0] == "score":
                found.setdefault((character, f[1]), {})["score"] = kv["mean"]
            elif f and f[0] == "special":
                found.setdefault((character, f[2]), {})["special-" + f[1]] = (kv["perGame"], kv["gainPerSpecial"])
        for style, label in STYLES:
            for character in NAMES:
                d = found.get((character, style))
                if not d:
                    continue
                b = d.get("special-battle", ("-", "-"))
                sc = d.get("special-score", ("-", "-"))
                print(f"| {difficulty} | {label} | {NAMES[character]} | {d.get('win', '-')} | {b[0]} | {b[1]} | {d.get('score', '-')} | {sc[0]} | {sc[1]} |")

def rates_key(key):
    return next(rates for _, k, rates in DIFFICULTIES if k == key) is not None

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--games", type=int, default=1000)
    ap.add_argument("--skilled-games", type=int, default=200)
    ap.add_argument("--core", default=os.path.join(ROOT, "Assets", "Scripts", "Core"))
    ap.add_argument("--config", default=os.path.join(ROOT, "Assets", "Settings", "GameConfig.asset"))
    ap.add_argument("--characters", default="none,sakura,wakaba")
    ap.add_argument("--difficulties", default="かんたん,ふつう,むずかしい")
    for key in ("gauge", "battle-gauge", "sakura-cells", "wakaba-turns", "wakaba-chains", "hard-hp-rate", "hard-attack-rate"):
        ap.add_argument(f"--{key}")
    a = ap.parse_args()

    cfg = read_config(a.config)
    hp, atk = cfg["rates"]["hardColorCount"]
    cfg["rates"]["hardColorCount"] = (a.hard_hp_rate or hp, a.hard_attack_rate or atk)
    for key in ("gauge", "battle-gauge", "sakura-cells", "wakaba-turns", "wakaba-chains"):
        given = getattr(a, key.replace("-", "_"))
        if given is not None:
            cfg[key] = given if key in ("gauge", "battle-gauge") else {k: given for _, k, _ in DIFFICULTIES}
    ver = subprocess.run(["dotnet", "--version"], capture_output=True, text=True, check=True).stdout.split(".")[0]
    with tempfile.TemporaryDirectory() as tmp:
        with open(os.path.join(tmp, "BalanceSim.csproj"), "w") as f:
            f.write(CSPROJ.format(ver=ver, core=os.path.abspath(a.core), program=os.path.join(HERE, "balance_sim", "Program.cs")))
        build = subprocess.run(["dotnet", "build", "-c", "Release", "-v", "q", "-nologo", "-o", os.path.join(tmp, "out")], cwd=tmp,
                               capture_output=True, text=True)
        if build.returncode:
            sys.exit(build.stdout + build.stderr)
        rows = []
        print(f"自機 HP {cfg['player-hp']}  敵 {cfg['enemies']}  バトル {a.games} 戦（skilled {a.skilled_games} 戦）", flush=True)
        for name, key, _ in DIFFICULTIES:
            if name not in a.difficulties.split(","):
                continue
            hp_rate, attack_rate = cfg["rates"][key]
            print(f"\n== {name}（{cfg['colors'][key]} 色・敵の HP ×{hp_rate}・攻撃力 ×{attack_rate}）", flush=True)
            args = {k: v for k, v in cfg.items() if k not in ("colors", "rates", "hard-battle-gauge-rate", "battle-gauge")}
            battle_gauge = cfg.get("battle-gauge") or (round(int(cfg["gauge"]) * float(cfg["hard-battle-gauge-rate"])) if rates_key(key) else cfg["gauge"])
            args.update({"sakura-cells": cfg["sakura-cells"][key], "wakaba-turns": cfg["wakaba-turns"][key],
                         "wakaba-chains": cfg["wakaba-chains"][key], "battle-gauge": battle_gauge})
            chains = "色を変えた所で連鎖する" if args["wakaba-chains"] == "1" else "色を変えた所はそろえない"
            print(f"必殺技：ゲージ {cfg['gauge']}（バトル {battle_gauge}）・サクラ {args['sakura-cells']} マス・ワカバ {args['wakaba-turns']} 手（{chains}）", flush=True)
            args.update({"colors": cfg["colors"][key], "hp-rate": hp_rate, "attack-rate": attack_rate,
                         "games": a.games, "skilled-games": a.skilled_games, "characters": a.characters})
            run = subprocess.run(["dotnet", os.path.join(tmp, "out", "BalanceSim.dll")] + [f"--{k}={v}" for k, v in args.items()],
                                 check=True, capture_output=True, text=True)
            print(run.stdout, end="", flush=True)
            rows.append((name, run.stdout))
        print_table(rows)

if __name__ == "__main__":
    main()
