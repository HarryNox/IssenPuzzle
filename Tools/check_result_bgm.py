#!/usr/bin/env python3
# tako:run python3 check_result_bgm.py
import hashlib, os, struct, sys
sys.dont_write_bytecode = True
import numpy as np
from scipy.io import wavfile
from scipy.signal import fftconvolve
from make_se import PAN, SR, k_weight
from make_result_bgm import TPB, integrated_lufs, songs

ROOT = os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "Assets", "Audio")
VOL, FADE = 0.8, 0.5
OLD = {"BGM_Play_A_Pop": ("A_ポップ", "D メジャー", 150, 40, "D A Bm G D A G A …"),
       "BGM_Title_B_Shuffle": ("B_シャッフル", "F メジャー", 120, 32, "F Dm Gm C7 F D7 Gm:2 C7:2 F …"),
       "BGM_Finale_C_Drive": ("C_疾走", "A メジャー", 170, 48, "A E F#m D A E D E …")}
NEW = songs()
CASES = {"BGM_Result_Clear": [("SE_Clear",)], "BGM_Result_GameOver": [("SE_GameOver",), ("SE_PlayerDamaged", "SE_GameOver")],
         "BGM_Result_Score": [("SE_ScoreFinish",), ("SE_ScoreFinish", "SE_NewRecord")]}
BEFORE = ("BGM_Play_A_Pop", "BGM_Finale_C_Drive")
db = lambda v: 20 * np.log10(max(v, 1e-9))
errors = []

def expect(ok, what):
    if not ok:
        errors.append(what)
    return "○" if ok else "×"

def load(folder, name):
    path = os.path.join(ROOT, folder, name + ".wav")
    with open(path, "rb") as f:
        h = f.read(44)
    ch, sr = struct.unpack("<HI", h[22:28])
    bits = struct.unpack("<H", h[34:36])[0]
    rate, x = wavfile.read(path)
    return x / 32768.0, (sr, bits, ch)

bgm, fmt = {}, {}
for n in list(OLD) + [s.name for s in NEW]:
    bgm[n], fmt[n] = load("BGM", n)
se = {n: load("SE", n)[0] for n in {c for v in CASES.values() for t in v for c in t}}

print("# 1. 形式・長さ・ループの継ぎ目")
print("| 曲 | 形式 | サンプル数 | 小節長 × 小節数 | 秒 | 継ぎ目の段差 L / R | 曲中の隣接差 p99 L / R | 最大 L / R | 継ぎ目の順位 % | 判定 |")
print("|---|---|---|---|---|---|---|---|---|---|")
for s in NEW:
    x = bgm[s.name]
    d = np.abs(np.diff(x, axis=0))
    step, p99, mx = np.abs(x[0] - x[-1]), np.percentile(d, 99, axis=0), d.max(axis=0)
    rank = [(d[:, c] < step[c]).mean() * 100 for c in (0, 1)]
    ok = fmt[s.name] == (44100, 16, 2) and len(x) == s.bars * s.bar_samples and 16 <= len(x) / SR <= 32 and bool((step < p99).all())
    print(f"| {s.name} | {fmt[s.name]} | {len(x)} | {s.bar_samples} × {s.bars} | {len(x)/SR:.3f} | {step[0]:.5f} / {step[1]:.5f} "
          f"| {p99[0]:.4f} / {p99[1]:.4f} | {mx[0]:.4f} / {mx[1]:.4f} | {rank[0]:.1f} / {rank[1]:.1f} | {expect(ok, s.name + ' 形式・継ぎ目')} |")

print("\n# 2. 音量")
print("| 曲 | ピーク | ピーク dBFS | RMS dBFS | LUFS | 頭の 1.7 秒 RMS dBFS | クリップ |\n|---|---|---|---|---|---|---|")
rms = {}
for n, x in bgm.items():
    pk, rms[n] = np.abs(x).max(), db(np.sqrt((x ** 2).mean()))
    print(f"| {n} | {pk:.3f} | {db(pk):.1f} | {rms[n]:.1f} | {integrated_lufs(x):.1f} | {db(np.sqrt((x[:int(1.7*SR)] ** 2).mean())):.1f} "
          f"| {int((np.abs(x) >= 0.999).sum())} |")
    expect(pk < 1.0, n + " ピーク")
lo, hi = min(rms[n] for n in OLD), max(rms[n] for n in OLD)
for s in NEW:
    expect(lo - 2 <= rms[s.name] <= hi + 2, s.name + " RMS")
print(f"A/B/C の RMS は {lo:.1f} 〜 {hi:.1f} dBFS")

print("\n# 3. リザルトの頭（前の曲から 0.5 秒のクロスフェード＋SE、BGM 80 / SE 80、前の曲は最悪の位置）")
print("| 曲 | SE | SE だけ | SE＋新しい曲（曲の頭から） | ＋前の曲のフェード A / C | 曲のどの位置でも（最悪） | 判定 |\n|---|---|---|---|---|---|---|")
for s in NEW:
    x = bgm[s.name]
    for case in CASES[s.name]:
        y = np.zeros((int(2.5 * SR), 2))
        for n in case:
            y[:len(se[n])] += se[n][:, None] * PAN * VOL
        u = np.clip(np.arange(len(y)) / SR / FADE, 0, 1) * np.pi / 2
        new = x[:len(y)] * VOL
        plain = np.abs(y + new * np.sin(u)[:, None]).max()
        cross = [np.abs(np.abs(y + new * np.sin(u)[:, None]) + (np.abs(bgm[b]).max() * VOL * np.cos(u))[:, None]).max() for b in BEFORE]
        worst = np.abs(y).max() + np.abs(x).max() * VOL
        print(f"| {s.name} | {'＋'.join(case)} | {np.abs(y).max():.3f} | {plain:.3f} | {cross[0]:.3f} / {cross[1]:.3f} | {worst:.3f} "
              f"| {expect(max([plain, worst] + cross) < 1.0, s.name + ' 重ねたピーク')} |")

print("\n# 4. SE が鳴っている間の曲の静かさ（K 特性ラウドネス、音量を掛けた後）")
print("| 曲 | SE | SE の長さ s | 主旋律の最初の音 s | SE の LUFS | 同じ区間の曲の LUFS | 差 dB |\n|---|---|---|---|---|---|---|")
loud = lambda v: -0.691 + 10 * np.log10((k_weight(v) ** 2).sum(axis=1).mean())
for s in NEW:
    for case in CASES[s.name]:
        n = case[-1]
        y = se[n][:, None] * PAN * VOL * np.ones((1, 2))
        first = min(b for b, *_ in s.parts["lead"]) * 60 / s.bpm
        a, b = loud(y), loud(bgm[s.name][:len(y)] * VOL)
        print(f"| {s.name} | {n} | {len(y)/SR:.2f} | {first:.2f} | {a:.1f} | {b:.1f} | {a-b:+.1f} |")
        expect(first >= len(y) / SR, s.name + " 主旋律は SE の後")

print("\n# 5. 曲の違い")
print("| 曲 | 調 | BPM | 小節 | 秒 | 進行 |\n|---|---|---|---|---|---|")
for n, (_, key, bpm, bars, prog) in OLD.items():
    print(f"| {n} | {key} | {bpm} | {bars} | {len(bgm[n])/SR:.2f} | {prog} |")
for s in NEW:
    print(f"| {s.name} | {s.key} | {s.bpm} | {s.bars} | {len(bgm[s.name])/SR:.2f} | {s.prog} |")
expect(len({v[2] for v in OLD.values()} | {s.bpm for s in NEW}) == 6, "テンポが全部違う")
expect(len({v[1].split()[0] for v in OLD.values()} | {s.key.split()[0] for s in NEW}) == 6, "調が全部違う")
print("波形の重なり（4 秒ずつ切り出して相手の曲のどこかと一致する度合いの最大。同じ波形なら 1.0）")
mono = {n: x.mean(axis=1) for n, x in bgm.items()}
for s in NEW:
    out = []
    for o in [n for n in bgm if n != s.name]:
        best = 0.0
        e = np.concatenate([[0.0], np.cumsum(mono[o] ** 2)])
        w = 4 * SR
        for i in range(0, len(mono[s.name]) - w + 1, w):
            t = mono[s.name][i:i + w]
            c = fftconvolve(mono[o], t[::-1], mode="valid")
            best = max(best, float((np.abs(c) / np.sqrt((e[w:] - e[:-w]) * (t ** 2).sum())).max()))
        out.append(f"{o} {best:.2f}")
        expect(best < 0.5, f"{s.name} と {o} の波形")
    print(f"  {s.name}: " + "、".join(out))

def read_midi(path):
    b = open(path, "rb").read()
    n_tracks, tpb = struct.unpack(">HH", b[10:14])
    p, tempo, notes, ends, leads = 14, 500000, 0, [], []
    for tr in range(n_tracks):
        size = struct.unpack(">I", b[p + 4:p + 8])[0]
        p, stop, t, status = p + 8, p + 8 + size, 0, 0
        def var():
            nonlocal p
            v = 0
            while True:
                c = b[p]
                p += 1
                v = v << 7 | c & 0x7F
                if c < 0x80:
                    return v
        while p < stop:
            t += var()
            if b[p] & 0x80:
                status = b[p]
                p += 1
            if status == 0xFF:
                kind, p = b[p], p + 1
                n = var()
                if kind == 0x51:
                    tempo = int.from_bytes(b[p:p + 3], "big")
                p += n
            elif status & 0xF0 in (0xC0, 0xD0):
                p += 1
            else:
                if status & 0xF0 == 0x90 and b[p + 1] > 0:
                    notes += 1
                    if tr == 1:
                        leads.append((t / tpb, b[p]))
                p += 2
        ends.append(t)
    return dict(tracks=n_tracks, tpb=tpb, notes=notes, end=max(ends), sec=max(ends) / tpb * tempo / 1e6, lead=leads)

if len(sys.argv) > 1:
    folder = sys.argv[1]
    md5 = lambda path: hashlib.md5(open(path, "rb").read()).hexdigest()
    print(f"\n# 6. {folder} の WAV と MIDI")
    print("| ファイル | WAV md5 一致 | MIDI の音符 | 譜面の音符 | MIDI 秒 | WAV 秒 | 差 ms | 判定 |\n|---|---|---|---|---|---|---|---|")
    leads = {}
    for s in NEW:
        a, b = md5(os.path.join(ROOT, "BGM", s.name + ".wav")), md5(os.path.join(folder, s.ja + ".wav"))
        m = read_midi(os.path.join(folder, s.ja + ".mid"))
        score, sec = sum(len(v) for v in s.parts.values()), len(bgm[s.name]) / SR
        ok = a == b and m["notes"] == score and m["end"] == s.beats * TPB and abs(m["sec"] - sec) < 0.001
        print(f"| {s.ja} | {a == b} {a} | {m['notes']} | {score} | {m['sec']:.5f} | {sec:.5f} | {(m['sec']-sec)*1000:+.3f} | {expect(ok, s.ja)} |")
        leads[s.ja] = m["lead"]
    for ja, *_ in OLD.values():
        path = os.path.join(folder, ja + ".mid")
        if os.path.exists(path):
            leads[ja] = read_midi(path)["lead"]
    print("主旋律で音程の動きと間隔が続けて一致する最大の音数（移調しても同じ曲なら長くなる）")
    moves = {k: [(v[i + 1][1] - v[i][1], round(v[i + 1][0] - v[i][0], 2)) for i in range(len(v) - 1)] for k, v in leads.items()}
    for i, a in enumerate(NEW):
        out = []
        for o in [k for k in moves if k not in [s.ja for s in NEW[:i + 1]]]:
            best = 0
            for p in range(len(moves[a.ja])):
                for q in range(len(moves[o])):
                    k = 0
                    while p + k < len(moves[a.ja]) and q + k < len(moves[o]) and moves[a.ja][p + k] == moves[o][q + k]:
                        k += 1
                    best = max(best, k + 1)
            out.append(f"{o} {best}")
            expect(best < 5, f"{a.ja} と {o} の主旋律")
        print(f"  {a.ja}（{len(leads[a.ja])} 音）: " + "、".join(out))

print("\n結果: " + ("すべて○" if not errors else "×: " + "、".join(errors)))
sys.exit(1 if errors else 0)
