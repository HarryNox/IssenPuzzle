#!/usr/bin/env python3
# tako:run python3 check_se.py
"""
Assets/Audio/SE の 18 種を測る：長さ・ピーク・ラウドネス・頭の無音・末尾、音高の動き、BGM との混ぜ具合、同時発音のクリップ。
  python3 Tools/check_se.py [画像の保存先.png]   # スペクトログラム一覧も保存する
依存: numpy, scipy（画像は matplotlib）
"""
import os, sys
sys.dont_write_bytecode = True                        # Tools/ に __pycache__ を残さない
import numpy as np
from scipy.io import wavfile
from make_se import PAN, SR, TABLE, loudness, k_weight

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Audio")
VOL = 0.8                                             # 既定の音量（BGM 80 / SE 80。AudioSource.volume は振幅に掛かる）
BGM = {"A": "BGM_Play_A_Pop", "B": "BGM_Title_B_Shuffle", "C": "BGM_Finale_C_Drive"}
JA = {name: ja for _, name, ja, _, _, _ in TABLE}
db = lambda v: 20 * np.log10(max(v, 1e-9))

def load(path):
    sr, x = wavfile.read(path)
    assert sr == SR and x.dtype == np.int16, path
    return x / 32768.0

se = {name: load(os.path.join(ROOT, "SE", name + ".wav")) for _, name, _, _, _, _ in TABLE}
bgm = {k: load(os.path.join(ROOT, "BGM", f + ".wav")) for k, f in BGM.items()}

def pitch_track(x):
    """20ms ごとの一番強い周波数（音高の動き）と、パワーで重み付けしたスペクトル重心。"""
    n, hop = 2048, 882
    y = np.concatenate([x, np.zeros(n)])
    f = np.fft.rfftfreq(n, 1 / SR)
    tr, cw, pw = [], 0.0, 0.0
    for i in range(0, len(x), hop):
        s = np.abs(np.fft.rfft(y[i:i + n] * np.hanning(n))) ** 2
        tr.append((f[np.argmax(s * (f > 60))], s.sum())); cw += (f * s).sum(); pw += s.sum()
    top = max(p for _, p in tr)
    return [a for a, p in tr if p > top * 1e-3], cw / pw

def flatness(x):
    s = np.abs(np.fft.rfft(x)) ** 2
    s = s[(np.fft.rfftfreq(len(x), 1 / SR) > 100) & (np.fft.rfftfreq(len(x), 1 / SR) < 14000)] + 1e-12
    return np.exp(np.mean(np.log(s))) / np.mean(s)

# 1 オクターブ帯域・50ms ごとのレベル（BGM に埋もれないかを見る）
CENTERS = 125 * 2.0 ** np.arange(7)
def bands(x, vol):
    x = x if x.ndim == 2 else np.stack([x, x], 1) * PAN
    n = int(0.05 * SR); x = np.vstack([x, np.zeros((n, 2))]) * vol
    f = np.fft.rfftfreq(n, 1 / SR)
    m = np.stack([(f >= c * 2 ** -0.5) & (f < c * 2 ** 0.5) for c in CENTERS]).astype(float)
    out = []
    for i in range(0, len(x) - n + 1, n // 2):
        s = (np.abs(np.fft.rfft(x[i:i + n] * np.hanning(n)[:, None], axis=0)) ** 2).sum(1)
        out.append(m @ s + 1e-9)
    return 10 * np.log10(np.array(out))
bgm_band = {k: np.percentile(bands(v, VOL), 75, axis=0) for k, v in bgm.items()}

print("| 番号 | 音 | ファイル | 長さ s | ピーク dBFS | 100ms最大 LUFS | 400ms最大 LUFS | 頭の無音 ms | 末尾 1ms 最大 dBFS | 最後のサンプル | クリップしたサンプル数 |")
print("|---|---|---|---|---|---|---|---|---|---|---|")
for i, (name, x) in enumerate(se.items(), 1):
    head = np.argmax(np.abs(x) > 10 ** (-50 / 20)) / SR * 1000
    print(f"| {i:02d} | {JA[name]} | {name} | {len(x)/SR:.3f} | {db(np.abs(x).max()):.1f} | {loudness(x,0.1):.1f} | {loudness(x,0.4):.1f} "
          f"| {head:.2f} | {db(np.abs(x[-44:]).max()):.1f} | {int(x[-1]*32768)} | {int((np.abs(x)>=0.999).sum())} |")

print("\n# 特徴（音高の動き = 20ms ごとの最強周波数の 始め→中→終わり）と、BGM に対する抜け（50ms・1 オクターブで一番抜けている帯域の差 dB）")
print("| 音 | 長さ | 重心 Hz | ノイズらしさ | 音高の動き Hz | vs A | vs B | vs C |\n|---|---|---|---|---|---|---|---|")
feats = {}
for name, x in se.items():
    tr, cen = pitch_track(x)
    flat = flatness(x)
    sb = bands(x, VOL).max(0)
    smr = [np.max(sb - bgm_band[k]) for k in "ABC"]
    mv = [np.median(p) for p in np.array_split(np.array(tr), min(3, len(tr)))]
    print(f"| {JA[name]} | {len(x)/SR:.2f} | {cen:.0f} | {flat:.3f} | {' → '.join(f'{v:.0f}' for v in mv)} | " + " | ".join(f"{v:+.1f}" for v in smr) + " |")
    # 区別用の特徴：長さ・重心・ノイズらしさ（対数）、音高の始め/終わり（対数）、音量の形
    env = np.sqrt([np.mean(c ** 2) for c in np.array_split(x, 6)]); env = env / env.max()
    feats[name] = np.concatenate([[np.log2(len(x) / SR), np.log2(cen), 0.5 * np.log2(flat), np.log2(mv[0]), np.log2(mv[-1])], env])

names = list(feats)
F = np.array([feats[n] for n in names])
D = np.sqrt(((F[:, None] - F[None]) ** 2).sum(-1)); D[np.diag_indices(len(D))] = np.inf
print("\n# 一番似ている組（特徴量の距離。長さ・重心・ノイズらしさ・音高は 2 倍違うと 1.0（ノイズらしさは 0.5））")
iu = [(D[i, j], names[i], names[j]) for i in range(len(D)) for j in range(i)]
for d, a, b in sorted(iu)[:6]:
    print(f"  {d:.2f}  {JA[a]} - {JA[b]}")

print("\n# BGM の 100ms 窓ラウドネス（中央値 / 95% / 最大。音量 80 を掛ける前）")
for k, v in bgm.items():
    n = int(0.1 * SR); y = (k_weight(v) ** 2).sum(1)[:len(v) // n * n].reshape(-1, n).mean(1)
    l = -0.691 + 10 * np.log10(y); print(f"  {k}: {np.median(l):.1f} / {np.percentile(l,95):.1f} / {l.max():.1f}")
common = ["SE_Button", "SE_LineStart", "SE_LineClear", "SE_Chain", "SE_PlayerAttack", "SE_EnemyHit", "SE_ScoreGain"]
cl = [loudness(se[n], 0.1) for n in common]
print(f"  よく鳴る 7 音: {min(cl):.1f} 〜 {max(cl):.1f} LUFS（差 {max(cl)-min(cl):.1f} dB）")

def seq(*ev):
    n = max(int(t * SR) + len(se[s]) for t, s in ev); y = np.zeros(n)
    for t, s in ev:
        i = int(t * SR); y[i:i + len(se[s])] += se[s] * PAN
    return y

def worst(y, song):
    """左右それぞれに出る SE のまとまり y を BGM のどの位置に重ねてもよい時の最大ピーク（正どうし・負どうしの最大が重なる位置が必ずある）。"""
    b = bgm[song]
    return max(y.max() + b.max(), -y.min() - b.min()) * VOL

S, C, AT, H, SG, TL = "SE_LineClear", "SE_Chain", "SE_PlayerAttack", "SE_EnemyHit", "SE_ScoreGain", "SE_TurnsLow"
cases = {
    "斬る＋攻撃＋ヒット＋スコア（4 つ同時）": seq((0, S), (0, AT), (0, H), (0, SG)),
    "実際の流れ：斬る→連鎖×6（0.7 秒おき）→攻撃→ヒット": seq((0, S), *[(0.7 * k, C) for k in range(1, 7)], (4.9, AT), (5.13, H)),
    "連鎖が 0.05 秒おきに 10 回": seq(*[(0.05 * k, C) for k in range(10)]),
    "残りわずか＋斬る": seq((0, TL), (0, S)),
    "ヒット→撃破→クリア": seq((0, H), (0.225, "SE_EnemyDefeated"), (0.925, "SE_Clear")),
    "敵の攻撃→被弾＋HPわずか": seq((0, "SE_EnemyAttack"), (0.18, "SE_PlayerDamaged"), (0.18, "SE_HpLow")),
    "敵の攻撃→被弾→ゲームオーバー": seq((0, "SE_EnemyAttack"), (0.18, "SE_PlayerDamaged"), (0.45, "SE_GameOver")),
    "最後の線＋ハイスコア更新": seq((0, "SE_ScoreFinish"), (0, "SE_NewRecord")),
    "ボタン＋一時停止": seq((0, "SE_Button"), (0, "SE_Pause")),
    "ボタンを 0.06 秒おきに 10 連打": seq(*[(0.06 * k, "SE_Button") for k in range(10)]),
}
print("\n# 同時発音（BGM 80 / SE 80 を掛けた後の最大ピーク。1.0 未満ならクリップなし）")
print("| 場面 | SE だけ | +BGM A の最悪の位置 | +BGM C の最悪の位置 |\n|---|---|---|---|")
for k, y in cases.items():
    print(f"| {k} | {np.abs(y).max()*VOL:.3f} | {worst(y, 'A'):.3f} | {worst(y, 'C'):.3f} |")

if len(sys.argv) > 1:
    import matplotlib; matplotlib.use("Agg")
    import matplotlib.pyplot as plt
    plt.rcParams["font.family"] = ["Hiragino Sans"]
    fig, ax = plt.subplots(3, 6, figsize=(22, 10), constrained_layout=True)
    for i, (a, (name, x)) in enumerate(zip(ax.flat, se.items()), 1):
        y = np.concatenate([x, np.zeros(1024)])
        n = 1024 if len(x) > SR * 0.5 else 512
        st = [20 * np.log10(np.abs(np.fft.rfft(y[j:j + n] * np.hanning(n), 4096)) / n * 4 + 1e-6) for j in range(0, max(1, len(y) - n), 64)]
        a.imshow(np.array(st).T, origin="lower", aspect="auto", extent=[0, len(y) / SR, 0, SR / 2], cmap="magma", vmin=-85, vmax=-15)
        a.set_yscale("function", functions=(lambda v: np.log2(1 + np.maximum(v, 0) / 200), lambda v: 200 * (2 ** v - 1)))
        a.set_ylim(0, 18000); a.set_yticks([200, 500, 1000, 2000, 4000, 8000, 16000]); a.tick_params(labelsize=8)
        a.set_title(f"{i:02d} {JA[name]}  {len(x)/SR:.2f}s", fontsize=12)
    for a in ax[:, 0]: a.set_ylabel("Hz")
    for a in ax[-1]: a.set_xlabel("秒（横軸は音ごとに違う）")
    fig.savefig(sys.argv[1], dpi=80)
