#!/usr/bin/env python3
# tako:run python3 make_se.py
"""
LineBattlePuzzle の効果音 18 種（オリジナル・NES 風チップチューン）を合成するスクリプト。

音源は BGM と同じ方式：矩形波（duty 12.5 / 25 / 50 %、polyBLEP）・4bit 階段の三角波・15bit LFSR ノイズ。
外部の音源・サンプルは使わない。乱数も使わないので、何度作っても同じ WAV になる。

音の高さは主に、BGM 3 曲（A: D メジャー、B: F メジャー、C: A メジャー）のどれとも合う D・E・A を使う。
ジングル（クリア・ゲームオーバー・終了・ハイスコア更新）は D / A メジャーの音だけ。

出力: 44.1kHz / 16bit / モノラル。
  python3 make_se.py                 → Assets/Audio/SE/SE_*.wav（リポジトリの Tools/ に置いた時）／ ./SE_*.wav
  python3 make_se.py --preview DIR   → DIR/01_ボタン.wav …（試聴用。番号＋日本語名）と 全部を順に並べた 1 本
依存: numpy, scipy
"""
import os, struct, sys
import numpy as np
from scipy.signal import butter, lfilter, resample_poly, sosfilt

SR = 44100
PAN = 0.5 ** 0.5        # Unity はモノラルの 2D 音を左右それぞれ 0.707 倍（-3dB）で出す（PlayMode で実測）

# ---------------------------------------------------------------- 音源（BGM と同じ方式）
NOTE = {"C": 0, "C#": 1, "D": 2, "D#": 3, "E": 4, "F": 5, "F#": 6, "G": 7, "G#": 8, "A": 9, "A#": 10, "B": 11}

def hz(name):
    return 440.0 * 2 ** ((NOTE[name[:-1]] + 12 * (int(name[-1]) + 1) - 69) / 12)

def polyblep(t, dt):
    y = np.zeros_like(t)
    a = t < dt
    x = t[a] / dt[a]; y[a] = x + x - x * x - 1.0
    b = t > 1.0 - dt
    x = (t[b] - 1.0) / dt[b]; y[b] = x * x + x + x + 1.0
    return y

def pulse(freq, duty):
    dt = freq / SR
    t = (np.cumsum(dt) - dt[0]) % 1.0
    y = np.where(t < duty, 1.0, -1.0) + polyblep(t, dt) - polyblep((t - duty) % 1.0, dt)
    return y - (2 * duty - 1)                        # 直流を抜く（頭と末尾の段差を作らない）

def tri(freq):
    dt = freq / SR
    t = (np.cumsum(dt) - dt[0] + 0.25) % 1.0         # 0 から始まる位相
    return np.round((2.0 - 4.0 * np.abs(t - 0.5)) * 7.5) / 7.5 - 1.0

def noise(rate, short=False, seed=1):
    """15bit LFSR ノイズ。rate（Hz）はサンプルごとの更新速度。short=True は金属的な短周期（93 段）。"""
    pos = np.cumsum(rate / SR)
    steps = int(pos[-1]) + 2
    reg, bits, tap = seed, np.empty(steps), (6 if short else 1)
    for i in range(steps):
        reg = (reg >> 1) | ((((reg ^ (reg >> tap)) & 1)) << 14)
        bits[i] = 1.0 if reg & 1 else -1.0
    return bits[pos.astype(np.int64)]

# ---------------------------------------------------------------- 部品
def tt(dur):
    return np.arange(int(round(dur * SR))) / SR

def curve(dur, *pts):
    """(秒, 周波数) の折れ線を対数でつなぐ。8bit らしく 1/120 秒ごとの階段にする。"""
    t = np.floor(tt(dur) * 120) / 120
    return np.exp(np.interp(t, [p[0] for p in pts], [np.log(p[1]) for p in pts]))

def decay(dur, tau, atk=0.0008, rel=0.006):
    """頭 atk 秒で立ち上がり、tau で減衰し、末尾 rel 秒で必ず 0 に落ちる。"""
    t = tt(dur)
    return np.minimum(t / atk, 1.0) * np.exp(-t / tau) * np.clip((dur - 1 / SR - t) / rel, 0, 1)

def flat(dur, atk=0.0015, rel=0.012, sag=0.0):
    t = tt(dur)
    return np.minimum(t / atk, 1.0) * (1 - sag * t / dur) * np.clip((dur - 1 / SR - t) / rel, 0, 1)

def swell(dur, peak):
    """peak 秒まで膨らんで消える（頭は 0.25 から＝無音にしない）。"""
    t = tt(dur)
    up = 0.25 + 0.75 * t / peak
    down = np.clip((dur - 1 / SR - t) / (dur - peak), 0, 1) ** 1.5
    return np.minimum(t / 0.001, 1.0) * np.where(t < peak, up, down)

def mix(*layers):
    """(開始秒, 音量, 波形) を重ねる。"""
    n = max(int(round(s * SR)) + len(y) for s, _, y in layers)
    out = np.zeros(n)
    for s, g, y in layers:
        i = int(round(s * SR))
        out[i:i + len(y)] += g * y
    return out

def P(name, dur, duty=0.25, tau=None, vib=0.0, rel=0.012):
    """矩形波の 1 音。tau があれば減衰音、無ければ伸ばす音。"""
    f = np.full(len(tt(dur)), hz(name))
    if vib:
        t = tt(dur)
        f = f * 2 ** (vib * np.clip((t - 0.12) / 0.15, 0, 1) * np.sin(2 * np.pi * 6 * t) / 12)
    return pulse(f, duty) * (decay(dur, tau, rel=rel) if tau else flat(dur, rel=rel, sag=0.25))

def T(name, dur, rel=0.012):
    return tri(np.full(len(tt(dur)), hz(name))) * flat(dur, rel=rel)

def const(dur, v):
    return np.full(len(tt(dur)), float(v))

def taiko(f0=170.0, dur=0.26, tau=0.07):
    """三角波の急降下＋ごく短いノイズ（BGM のキックと同じ作り）。"""
    return mix((0, 1.0, tri(curve(dur, (0, f0 * 1.7), (0.03, f0), (dur, f0 * 0.6))) * decay(dur, tau)),
               (0, 0.35, noise(const(0.03, 8000), seed=3) * decay(0.03, 0.008)))

# ---------------------------------------------------------------- 18 種
def button():
    # 「ピッ」：E6 → A6 の短い 2 音
    return mix((0, 1.0, P("E6", 0.028, 0.25, rel=0.004)), (0.026, 0.9, P("A6", 0.055, 0.25, tau=0.022)))

def line_start():
    # 鯉口を切る「チャッ」：短いノイズ 2 つと、下から上がる三角波
    return mix((0, 0.55, noise(const(0.018, 22000), seed=5) * decay(0.018, 0.005)),
               (0.030, 0.40, noise(const(0.030, 34000), seed=9) * decay(0.030, 0.010)),
               (0, 1.0, tri(curve(0.09, (0, 330), (0.05, 659), (0.09, 880))) * decay(0.09, 0.04)))

def pause():
    # 下がる 3 音 A5 → E5 → D5（止まる）
    return mix((0, 1.0, P("A5", 0.075, 0.5)), (0.075, 1.0, P("E5", 0.075, 0.5)), (0.15, 1.0, P("D5", 0.17, 0.5, tau=0.07)))

def resume():
    # 上がる 3 音 D5 → E5 → A5（動き出す）
    return mix((0, 1.0, P("D5", 0.055, 0.5)), (0.055, 1.0, P("E5", 0.055, 0.5)), (0.11, 1.0, P("A5", 0.15, 0.25, tau=0.07)))

def line_clear():
    # 斬る：「シュッ」（LFSR の速さを上げて下げる）＋「キン」（整数倍でない高い矩形波 3 本と短周期ノイズ）
    sweep = noise(curve(0.13, (0, 9000), (0.045, 44000), (0.13, 12000)), seed=11) * swell(0.13, 0.035)
    ring = lambda f, d, tau, duty: pulse(const(d, f), duty) * decay(d, tau)
    return mix((0, 0.95, sweep),
               (0.040, 0.55, ring(2637.0, 0.26, 0.075, 0.5)),
               (0.040, 0.34, ring(2637.0 * 1.483, 0.24, 0.060, 0.5)),
               (0.040, 0.22, ring(2637.0 * 2.217, 0.20, 0.045, 0.5)),
               (0.040, 0.30, noise(const(0.10, 41000), short=True, seed=7) * decay(0.10, 0.022)))

def chain():
    # 連鎖：A5 → E6 → A6 を 2 回なでる、きらっとした速いアルペジオ
    notes = ["A5", "D6", "E6", "A6", "E6", "A6"]
    return mix(*[(i * 0.033, 1.0 - 0.07 * i, P(n, 0.045 if i < 5 else 0.11, 0.125, tau=0.05)) for i, n in enumerate(notes)])

def player_attack():
    # ボールを放つ「ピュン」：高い所から一気に落ちる矩形波
    return mix((0, 1.0, pulse(curve(0.17, (0, 1900), (0.04, 1250), (0.17, 330)), 0.125) * decay(0.17, 0.09)),
               (0, 0.35, noise(const(0.05, 18000), seed=13) * decay(0.05, 0.015)))

def enemy_hit():
    # 当たった「ボコッ」：低い三角波の落下＋中くらいの粗いノイズ
    return mix((0, 1.0, tri(curve(0.20, (0, 420), (0.05, 170), (0.20, 85))) * decay(0.20, 0.075)),
               (0, 0.65, noise(curve(0.14, (0, 9000), (0.14, 2500)), seed=17) * decay(0.14, 0.040)),
               (0, 0.45, pulse(curve(0.07, (0, 620), (0.07, 190)), 0.5) * decay(0.07, 0.030)))

def enemy_attack():
    # 妖怪の「ヒュ〜ドロ」：揺れながらせり上がって襲いかかる 2 本の矩形波（少しずらしてうならせる）
    d = 0.34; t = tt(d)
    f = curve(d, (0, 185), (0.22, 415), (d, 233)) * 2 ** (1.3 * np.sign(np.sin(2 * np.pi * 17 * t)) / 12)
    return mix((0, 0.6, pulse(f, 0.5) * swell(d, 0.17)), (0, 0.45, pulse(f * 1.059, 0.25) * swell(d, 0.20)),
               (0, 0.35, noise(curve(d, (0, 1800), (0.2, 5200), (d, 1500)), seed=19) * swell(d, 0.18)))

def player_damaged():
    # 被弾「ガガッ」：粗いノイズを 2 度打ち＋段になって落ちる低い矩形波
    y = [(0.0, 0.8, noise(curve(0.07, (0, 6500), (0.07, 3000)), seed=23) * decay(0.07, 0.030)),
         (0.07, 0.65, noise(curve(0.18, (0, 4200), (0.18, 900)), seed=29) * decay(0.18, 0.060))]
    for i, f in enumerate((392, 294, 220, 165, 123)):
        y.append((i * 0.05, 0.75 - 0.08 * i, pulse(const(0.06, f), 0.5) * flat(0.06, rel=0.010)))
    return mix(*y)

def enemy_defeated():
    # 敵が消える「シュワ〜ン」：段々に下りた後、細かく震えながら上へ抜けて消える
    y = [(i * 0.045, 0.9, P(n, 0.055, 0.25, tau=0.06)) for i, n in enumerate(("A5", "F#5", "E5", "D5", "A4", "D4"))]
    d = 0.40; t = tt(d)
    f = curve(d, (0, 294), (d, 2349)) * 2 ** (0.8 * np.sign(np.sin(2 * np.pi * 24 * t)) / 12)
    y += [(0.25, 0.6, pulse(f, 0.125) * decay(d, 0.22, rel=0.10)),
          (0.0, 0.5, taiko(150, 0.22)),
          (0.23, 0.35, noise(curve(d, (0, 5000), (d, 40000)), seed=31) * decay(d, 0.16, rel=0.10))]
    return mix(*y)

def hp_low():
    # 警告「ピピッ・ピピッ」：鋭い矩形波（半音 2 つ下を薄く混ぜて濁らせる）の同じ音を 2 回ずつ
    y = []
    for s in (0.0, 0.075, 0.24, 0.315):
        y += [(s, 1.0, P("E6", 0.05, 0.25, rel=0.006)), (s, 0.2, P("D6", 0.05, 0.5, rel=0.006))]
    return mix(*y)

def clear():
    # クリア：A メジャーのファンファーレ（A–A–A–C#–E–A）。最後は A の和音を伸ばし、太鼓で締める
    u = 0.095
    lead = [(0, "A5", u), (u, "A5", u), (2 * u, "A5", u), (3 * u, "C#6", 2 * u), (5 * u, "B5", u), (6 * u, "C#6", 2 * u), (8 * u, "E6", 2 * u)]
    y = [(s, 1.0, P(n, d * 0.92, 0.25)) for s, n, d in lead]
    harm = [(0, "E5", u), (u, "E5", u), (2 * u, "E5", u), (3 * u, "A5", 2 * u), (5 * u, "G#5", u), (6 * u, "A5", 2 * u), (8 * u, "B5", 2 * u)]
    y += [(s, 0.5, P(n, d * 0.92, 0.5)) for s, n, d in harm]
    bass = [(0, "A2", 3 * u), (3 * u, "F#2", 3 * u), (6 * u, "D3", 2 * u), (8 * u, "E3", 2 * u), (10 * u, "A2", 0.62)]
    y += [(s, 0.9, T(n, d * 0.95)) for s, n, d in bass]
    y += [(10 * u, 1.0, P("A6", 0.72, 0.25, tau=0.45, vib=0.25, rel=0.06)), (10 * u, 0.5, P("C#6", 0.72, 0.5, tau=0.40, rel=0.06)),
          (10 * u, 0.4, P("E6", 0.72, 0.5, tau=0.40, rel=0.06))]
    y += [(s, 0.6, taiko(160, 0.2)) for s in (0, 3 * u, 6 * u, 8 * u)] + [(10 * u, 0.9, taiko(150, 0.3))]
    y += [(10 * u, 0.22, noise(const(0.5, 30000), seed=37) * decay(0.5, 0.15, rel=0.06))]
    return mix(*y)

def game_over():
    # ゲームオーバー：ロ短調でゆっくり下りる（F#–E–D–C#–B）。最後は低く沈む
    seq = [("F#5", 0.22), ("E5", 0.22), ("D5", 0.22), ("C#5", 0.30)]
    y, s = [], 0.0
    for (n, d), h in zip(seq, ("D5", "B4", "B4", "F#4")):
        y += [(s, 0.9, P(n, d * 0.95, 0.5)), (s, 0.40, P(h, d * 0.95, 0.25))]
        s += d
    d = 0.75
    fall = curve(d, (0, hz("B4")), (0.30, hz("B4")), (d, hz("B4") * 2 ** (-5 / 12)))
    y += [(s, 0.9, pulse(fall, 0.5) * decay(d, 0.40, rel=0.10)), (s, 0.30, P("F#4", d, 0.25, tau=0.30, rel=0.08))]
    y += [(0, 0.8, T("B2", 0.42)), (0.44, 0.8, T("G2", 0.24)), (0.66, 0.8, T("F#2", 0.28)), (s, 0.9, T("B2", 0.60, rel=0.2))]
    y += [(0, 0.5, taiko(110, 0.3)), (s, 0.8, taiko(95, 0.4, 0.12))]
    return mix(*y)

def score_gain():
    # スコア「チャリッ」：D6 → E6 → A6 が小さな鈴のように重なる（斬る・連鎖より短く軽い）
    return mix((0, 0.8, tri(const(0.10, hz("D6"))) * decay(0.10, 0.04)), (0.032, 0.8, tri(const(0.10, hz("E6"))) * decay(0.10, 0.04)),
               (0.064, 1.0, tri(const(0.15, hz("A6"))) * decay(0.15, 0.055)), (0.064, 0.22, P("A6", 0.10, 0.5, tau=0.03)))

def turns_low():
    # 残りわずか：拍子木「カッ・カン」。木を打つような高めの三角波 2 打
    hit = lambda f, d, tau: mix((0, 1.0, tri(curve(d, (0, f * 1.25), (0.008, f), (d, f))) * decay(d, tau)),
                                (0, 0.45, pulse(const(d, f * 2.76), 0.5) * decay(d, tau * 0.45)),
                                (0, 0.4, noise(const(0.012, 20000), seed=41) * decay(0.012, 0.004)))
    return mix((0, 0.85, hit(hz("A5") * 1.12, 0.10, 0.030)), (0.13, 1.0, hit(hz("A5") * 1.12, 0.24, 0.060)))

def score_finish():
    # 最後の線：太鼓のロールから「ドン・ドドン」、A → E → A の和音で止める（直後のハイスコア更新と同じ A メジャー）
    u = 0.088
    y = [(0, 0.9, taiko(150, 0.2)), (2 * u, 0.6, taiko(150, 0.16)), (3 * u, 0.75, taiko(150, 0.16)), (4 * u, 1.0, taiko(140, 0.34, 0.10))]
    for s, d, (a, b, c) in ((0, 1.8 * u, ("A4", "E5", "A2")), (2 * u, 0.9 * u, ("B4", "E5", "E3")), (3 * u, 0.9 * u, ("B4", "E5", "E3"))):
        y += [(s, 0.55, P(a, d, 0.5)), (s, 0.5, P(b, d, 0.25)), (s, 0.7, T(c, d))]
    d = 0.60
    y += [(4 * u, 0.6, P("C#5", d, 0.5, tau=0.3, rel=0.08)), (4 * u, 0.55, P("E5", d, 0.25, tau=0.3, rel=0.08)),
          (4 * u, 0.45, P("A5", d, 0.25, tau=0.3, rel=0.08)), (4 * u, 0.8, T("A2", 0.45, rel=0.15))]
    return mix(*y)

def new_record():
    # ハイスコア更新：高い音域を A の分散和音で駆け上がり、E7 / A6 の鈴が交互にきらめく（終了の音と重なっても上に抜ける）
    u = 0.088
    up = ["A5", "C#6", "E6", "A6", "E6", "A6", "C#7", "E7"]
    y = [(i * u / 1, 0.75 + 0.035 * i, P(n, u * 1.5, 0.125, tau=0.10)) for i, n in enumerate(up)]
    s = len(up) * u
    tr = ["A6", "E7", "A6", "E7", "C#7", "E7", "A6", "E7", "A6"]
    y += [(s + i * u / 2, 1.0 - 0.07 * i, P(n, u * (0.9 if i < 8 else 5.5), 0.25, tau=0.09 if i < 8 else 0.2, rel=0.03)) for i, n in enumerate(tr)]
    y += [(s, 0.45, P("C#6", 0.75, 0.5, tau=0.35, rel=0.08)), (s, 0.45, P("E6", 0.75, 0.5, tau=0.35, rel=0.08)),
          (s, 0.8, T("A3", 0.6, rel=0.15))]
    return mix(*y)

# スロット名, ファイル名, 試聴用の日本語名, 音量の目標（100ms 窓の最大ラウドネス LUFS）, 左右それぞれに出る時のピークの上限, 関数
TABLE = [
    ("buttonSe",        "SE_Button",        "ボタン",           -17.5, 0.16, button),
    ("lineStartSe",     "SE_LineStart",     "線の引き始め",     -18.5, 0.17, line_start),
    ("pauseSe",         "SE_Pause",         "一時停止",         -16.0, 0.20, pause),
    ("resumeSe",        "SE_Resume",        "再開",             -16.0, 0.20, resume),
    ("lineClearSe",     "SE_LineClear",     "斬る",             -16.0, 0.18, line_clear),
    ("chainSe",         "SE_Chain",         "連鎖",             -16.5, 0.165, chain),
    ("playerAttackSe",  "SE_PlayerAttack",  "自機の攻撃",       -17.0, 0.15, player_attack),
    ("enemyHitSe",      "SE_EnemyHit",      "敵にヒット",       -17.5, 0.15, enemy_hit),
    ("enemyAttackSe",   "SE_EnemyAttack",   "敵の攻撃",         -16.0, 0.19, enemy_attack),
    ("playerDamagedSe", "SE_PlayerDamaged", "被ダメージ",       -15.0, 0.22, player_damaged),
    ("enemyDefeatedSe", "SE_EnemyDefeated", "敵を倒した",       -15.0, 0.28, enemy_defeated),
    ("hpLowSe",         "SE_HpLow",         "HPわずか",         -17.0, 0.17, hp_low),
    ("clearSe",         "SE_Clear",         "クリア",           -13.5, 0.35, clear),
    ("gameOverSe",      "SE_GameOver",      "ゲームオーバー",   -14.0, 0.35, game_over),
    ("scoreGainSe",     "SE_ScoreGain",     "スコア加算",       -17.0, 0.15, score_gain),
    ("turnsLowSe",      "SE_TurnsLow",      "残りわずか",       -16.5, 0.22, turns_low),
    ("scoreFinishSe",   "SE_ScoreFinish",   "最後の線",         -14.5, 0.28, score_finish),
    ("newRecordSe",     "SE_NewRecord",     "ハイスコア更新",   -15.5, 0.26, new_record),
]

# ---------------------------------------------------------------- 仕上げ
def k_weight(x):
    """ITU-R BS.1770 の K 特性（48kHz 用の係数を 44.1kHz に作り直した物）。"""
    for f0, g, q, shelf in ((1681.974450955533, 3.999843853973347, 0.7071752369554196, True),
                            (38.13547087602444, 0.0, 0.5003270373238773, False)):
        k = np.tan(np.pi * f0 / SR)
        a0 = 1 + k / q + k * k
        if shelf:
            vh = 10 ** (g / 20); vb = vh ** 0.4996667741545416
            b = [(vh + vb * k / q + k * k) / a0, 2 * (k * k - vh) / a0, (vh - vb * k / q + k * k) / a0]
        else:
            b = [1.0, -2.0, 1.0]
        x = lfilter(b, [1.0, 2 * (k * k - 1) / a0, (1 - k / q + k * k) / a0], x, axis=0)
    return x

def loudness(x, win):
    """win 秒の窓の最大ラウドネス（LUFS 相当）。モノラルは Unity と同じく左右に 0.707 倍ずつ出る物として測る。"""
    if x.ndim == 1:
        x = np.stack([x, x], axis=1) * PAN
    n = int(win * SR)
    y = (k_weight(np.vstack([x, np.zeros((n, x.shape[1]))])) ** 2).sum(axis=1)
    c = np.concatenate([[0.0], np.cumsum(y)])
    m = np.max(c[n:] - c[:-n]) / n
    return -0.691 + 10 * np.log10(max(m, 1e-12))

def squash(y, ceiling):
    """ピークだけを丸めて ceiling に収める（4 倍オーバーサンプリング）。同時に鳴ってもクリップしない余裕を作る。"""
    up = resample_poly(y, 4, 1)
    knee = 0.5 * ceiling
    m = np.abs(up)
    over = m > knee
    up[over] = np.sign(up[over]) * (knee + (ceiling - knee) * np.tanh((m[over] - knee) / (ceiling - knee)))
    return resample_poly(up, 1, 4)

def finish(y, target, ceiling):
    """BGM と同じ出力段（30Hz ローカット・14kHz のなだらかなハイカット）→ ピークを丸めて音量合わせ → 頭と末尾を 0 に。"""
    y = np.concatenate([y, np.zeros(int(0.004 * SR))])
    y = sosfilt(butter(1, 30, "high", fs=SR, output="sos"), y)
    y = sosfilt(butter(2, 14000, "low", fs=SR, output="sos"), y)
    g, r = 1.0, int(0.008 * SR)
    fade = np.linspace(1, 0, r) ** 2
    low_cut = butter(2, 45, "high", fs=SR, output="sos")
    for _ in range(40):                              # 丸めた後の大きさが目標になるまで寄せる
        out = sosfilt(low_cut, squash(y * g, ceiling / PAN))   # 左右非対称な波形を丸めると出る超低域を切る
        out[-r:] *= fade
        d = target - loudness(out, 0.1)
        if abs(d) < 0.02:
            break
        g *= 10 ** (d / 20)
    out[0] = out[-1] = 0.0
    return out

def render_all():
    return [(slot, name, ja, finish(f(), target, ceiling)) for slot, name, ja, target, ceiling, f in TABLE]

def write_wav(path, x):
    assert np.max(np.abs(x)) < 1.0, path
    data = np.round(x * 32767.0).astype("<i2").tobytes()
    with open(path, "wb") as f:
        f.write(b"RIFF" + struct.pack("<I", 36 + len(data)) + b"WAVE")
        f.write(b"fmt " + struct.pack("<IHHIIHH", 16, 1, 1, SR, SR * 2, 2, 16))
        f.write(b"data" + struct.pack("<I", len(data)) + data)

def main():
    ses = render_all()
    if len(sys.argv) == 3 and sys.argv[1] == "--preview":
        out = sys.argv[2]
        os.makedirs(out, exist_ok=True)
        line = []
        for i, (_, _, ja, y) in enumerate(ses, 1):
            write_wav(os.path.join(out, f"{i:02d}_{ja}.wav"), y)
            line += [y, np.zeros(int(0.7 * SR))]
        write_wav(os.path.join(out, "00_全部を順に.wav"), np.concatenate(line))
        print(out)
        return
    here = os.path.dirname(os.path.abspath(__file__))
    out = os.path.join(here, "..", "Assets", "Audio", "SE")
    if not os.path.isdir(out):
        out = here
    for _, name, _, y in ses:
        write_wav(os.path.join(out, name + ".wav"), y)
    print(os.path.normpath(out), len(ses))

if __name__ == "__main__":
    main()
