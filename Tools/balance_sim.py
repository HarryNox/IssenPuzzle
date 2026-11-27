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
依存: .NET SDK（dotnet）。一時フォルダに csproj を作って Core と Tools/balance_sim/Program.cs をビルドする。
"""
import argparse, os, re, subprocess, sys, tempfile
sys.dont_write_bytecode = True

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.join(HERE, "..")
DIFFICULTIES = [("かんたん", "easyColorCount", None), ("ふつう", "normalColorCount", None),
                ("むずかしい", "hardColorCount", ("hardEnemyHpRate", "hardEnemyAttackRate"))]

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
    enemies = re.findall(r"- displayName: .+\n\s+maxHp: (\d+)\n\s+attack: (\d+)\n\s+attackInterval: (\d+)", text)
    return {
        "player-hp": value("playerMaxHp"),
        "enemies": ",".join(f"e{i}:{hp}:{atk}:{iv}" for i, (hp, atk, iv) in enumerate(enemies)),
        "chain-base": value("chainBaseMultiplier"),
        "chain-step": value("chainStepMultiplier"),
        "thickness": value("lineThickness"),
        "tap": value("tapThreshold"),
        "score-turns": value("scoreAttackTurns"),
        "colors": {key: value(key) for _, key, _ in DIFFICULTIES},
        "rates": {key: tuple(value(r) for r in rates) if rates else ("1", "1") for _, key, rates in DIFFICULTIES},
    }

def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--games", type=int, default=1000)
    ap.add_argument("--skilled-games", type=int, default=200)
    ap.add_argument("--core", default=os.path.join(ROOT, "Assets", "Scripts", "Core"))
    ap.add_argument("--config", default=os.path.join(ROOT, "Assets", "Settings", "GameConfig.asset"))
    a = ap.parse_args()

    cfg = read_config(a.config)
    ver = subprocess.run(["dotnet", "--version"], capture_output=True, text=True, check=True).stdout.split(".")[0]
    with tempfile.TemporaryDirectory() as tmp:
        with open(os.path.join(tmp, "BalanceSim.csproj"), "w") as f:
            f.write(CSPROJ.format(ver=ver, core=os.path.abspath(a.core), program=os.path.join(HERE, "balance_sim", "Program.cs")))
        build = subprocess.run(["dotnet", "build", "-c", "Release", "-v", "q", "-nologo", "-o", os.path.join(tmp, "out")], cwd=tmp,
                               capture_output=True, text=True)
        if build.returncode:
            sys.exit(build.stdout + build.stderr)
        print(f"自機 HP {cfg['player-hp']}  敵 {cfg['enemies']}  バトル {a.games} 戦（skilled {a.skilled_games} 戦）", flush=True)
        for name, key, _ in DIFFICULTIES:
            hp_rate, attack_rate = cfg["rates"][key]
            print(f"\n== {name}（{cfg['colors'][key]} 色・敵の HP ×{hp_rate}・攻撃力 ×{attack_rate}）", flush=True)
            args = {k: v for k, v in cfg.items() if k not in ("colors", "rates")}
            args.update({"colors": cfg["colors"][key], "hp-rate": hp_rate, "attack-rate": attack_rate,
                         "games": a.games, "skilled-games": a.skilled_games})
            subprocess.run(["dotnet", os.path.join(tmp, "out", "BalanceSim.dll")] + [f"--{k}={v}" for k, v in args.items()], check=True)

if __name__ == "__main__":
    main()
