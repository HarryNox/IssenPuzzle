#!/usr/bin/env python3
# tako:run python3 make_result_bgm.py
import os, re, shutil, struct, sys
sys.dont_write_bytecode = True
import numpy as np
from make_se import SR, k_weight, polyblep

HERE = os.path.dirname(os.path.abspath(__file__))
OUT = os.path.join(HERE, "..", "Assets", "Audio", "BGM")
TARGET_LUFS = -17.0
TPB = 480

NOTE_BASE = {"C": 0, "D": 2, "E": 4, "F": 5, "G": 7, "A": 9, "B": 11}
CHORD_INTERVALS = {"": (0, 4, 7), "m": (0, 3, 7), "7": (0, 4, 7, 10), "m7": (0, 3, 7, 10)}
GM_DRUM = {"kick": 36, "snare": 38, "hat": 42, "ohat": 46, "crash": 49, "tom": 45}

def midi_of(name):
    m = re.fullmatch(r"([A-G])(#|b)?(-?\d)", name)
    return 12 * (int(m.group(3)) + 1) + NOTE_BASE[m.group(1)] + {"#": 1, "b": -1, None: 0}[m.group(2)]

def midi_hz(m):
    return 440.0 * 2 ** ((m - 69) / 12.0)

def chord_tones(sym):
    m = re.fullmatch(r"([A-G])(#|b)?(.*)", sym)
    return (NOTE_BASE[m.group(1)] + {"#": 1, "b": -1, None: 0}[m.group(2)]) % 12, CHORD_INTERVALS[m.group(3)]

def tone(sym, octave_base, idx):
    root, iv = chord_tones(sym)
    return octave_base + root + iv[idx % len(iv)] + 12 * (idx // len(iv))

def seq(text, start, unit):
    out, t = [], start
    for tok in text.split():
        name, ln = tok.split(":")
        d = float(ln) * unit
        if name != "r":
            out.append((t, d, midi_of(name)))
        t += d
    return out, t

def place(prog):
    t, out = 0.0, []
    for tok in prog.split():
        sym, _, b = tok.partition(":")
        beats = float(b) if b else 4.0
        out.append((t, beats, sym))
        t += beats
    return out

def osc(kind, freq, duty=0.5):
    dt = freq / SR
    t = (np.cumsum(dt) - dt[0]) % 1.0
    if kind == "pulse":
        y = np.where(t < duty, 1.0, -1.0)
        return y + polyblep(t, dt) - polyblep((t - duty) % 1.0, dt)
    tri = 1.0 - 4.0 * np.abs(t - 0.5)
    return np.round((tri + 1.0) * 7.5) / 7.5 - 1.0

def note_env(n, gate_n, atk, dec, sus, rel):
    t = np.arange(n) / SR
    env = np.where(t < atk, t / atk, sus + (1 - sus) * np.exp(-(t - atk) / dec))
    gt = gate_n / SR
    env = env * np.where(t < gt, 1.0, np.clip(1.0 - (t - gt) / rel, 0.0, 1.0))
    env[0] = 0.0
    return env

def lfsr_noise(n, rate, short=False, seed=1):
    steps = int(np.ceil(n * rate / SR)) + 2
    reg, bits, tap = seed, np.empty(steps, np.float64), (6 if short else 1)
    for i in range(steps):
        fb = (reg ^ (reg >> tap)) & 1
        reg = (reg >> 1) | (fb << 14)
        bits[i] = 1.0 if (reg & 1) else -1.0
    return bits[(np.arange(n) * rate / SR).astype(np.int64)]

DRUM_CACHE = {}
def drum_sample(kind):
    if kind in DRUM_CACHE:
        return DRUM_CACHE[kind]
    n = int({"kick": 0.16, "snare": 0.22, "hat": 0.05, "ohat": 0.22, "crash": 1.2, "tom": 0.18}[kind] * SR)
    t = np.arange(n) / SR
    if kind == "kick":
        y = osc("tri", 55 + 140 * np.exp(-t / 0.025)) * np.exp(-t / 0.06) * 1.0
        y += lfsr_noise(n, 8000, seed=3) * np.exp(-t / 0.006) * 0.35
    elif kind == "snare":
        y = lfsr_noise(n, 13000, seed=5) * np.exp(-t / 0.07) * 0.75
        y += osc("tri", 190 + 60 * np.exp(-t / 0.01)) * np.exp(-t / 0.03) * 0.35
    elif kind == "hat":
        y = lfsr_noise(n, 44100, seed=7) * np.exp(-t / 0.012) * 0.32
    elif kind == "ohat":
        y = lfsr_noise(n, 44100, short=True, seed=9) * np.exp(-t / 0.07) * 0.26
    elif kind == "crash":
        y = lfsr_noise(n, 30000, seed=11) * np.exp(-t / 0.35) * 0.30
    else:
        y = osc("tri", 150 * np.exp(-t / 0.15)) * np.exp(-t / 0.08) * 0.8
    atk, ramp = int(0.0015 * SR), int(0.004 * SR)
    y[:atk] *= np.linspace(0, 1, atk, endpoint=False)
    y[-ramp:] *= np.linspace(1, 0, ramp)
    DRUM_CACHE[kind] = y
    return y

class Song:
    def __init__(self, name, ja, title_en, key, bpm, bars, prog):
        self.name, self.ja, self.title_en, self.key, self.bpm, self.bars, self.prog = name, ja, title_en, key, bpm, bars, prog
        self.beats = bars * 4
        self.parts = {"lead": [], "harm": [], "bass": [], "drums": []}
        self.chords = place(prog)
        assert sum(b for _, b, _ in self.chords) == self.beats, name

    def add(self, part, notes, vel=1.0, gate=0.9, **opts):
        for b, d, m in notes:
            self.parts[part].append((b, d * gate, m, vel, opts))

    def melody(self, bars, **opts):
        assert len(bars) == self.bars, self.name
        t = 0.0
        for bar in bars:
            notes, t2 = seq(bar, t, 0.25)
            assert abs(t2 - t - 4) < 1e-9, bar
            self.add("lead", notes, **opts)
            t = t2

    def hit(self, beat, kind, vel=1.0):
        self.parts["drums"].append((beat, kind, vel))

    @property
    def bar_samples(self):
        n, r = divmod(240 * SR, self.bpm)
        assert r == 0, self.name
        return n

    @property
    def length_samples(self):
        return self.bars * self.bar_samples

def song_clear():
    s = Song("BGM_Result_Clear", "リザルト_クリア", "Result - Clear", "E メジャー", 140, 16,
             "A E A B C#m A F#m:2 B:2 E A B G#m C#m A F#m B B")
    s.melody(["r:16", "r:8 B4:2 E5:2 F#5:2 G#5:2",
              "A5:4 G#5:2 E5:2 C#5:4 E5:4", "F#5:6 D#5:2 B4:4 r:2 B4:2",
              "E5:4 G#5:4 C#6:6 B5:2", "C#6:2 E6:4 C#6:2 A5:4 E5:4",
              "A5:4 F#5:4 B5:4 D#6:4", "E6:6 B5:2 G#5:4 r:4",
              "C#6:2 C#6:2 r:2 C#6:2 E6:4 C#6:4", "D#6:2 D#6:2 r:2 B5:2 F#5:4 B5:4",
              "B5:6 G#5:2 D#6:4 B5:4", "C#6:8 G#5:4 E5:4",
              "A5:2 C#6:2 E6:2 C#6:2 A5:4 B5:4", "C#6:4 A5:4 F#5:4 A5:4",
              "B5:6 C#6:2 D#6:4 F#6:4", "F#6:4 D#6:4 B5:4 r:4"], vel=1.0, gate=0.9, duty=0.25, vib=True)
    for b0, nb, sym in s.chords:
        bar = int(b0 // 4)
        for k in range(int(nb * 2)):
            s.add("harm", [(b0 + 0.5 * k, 0.5, tone(sym, 60, (0, 1, 2, 3, 2, 1, 2, 3)[k]))],
                  vel=0.28 if bar == 0 else 0.5, gate=0.7, duty=0.125)
        if bar == 0:
            s.add("bass", [(b0, 4.0, tone(sym, 36, 0))], vel=0.8, gate=0.95)
            continue
        for p, d, i in ((0, 1.5, 0), (1.5, 0.5, 0), (2, 1, 2), (3, 1, 0)):
            if p < nb:
                s.add("bass", [(b0 + p, min(d, nb - p), tone(sym, 36, i))], vel=1.0, gate=0.88)
    for bar in range(16):
        b0 = bar * 4.0
        if bar in (2, 8):
            s.hit(b0, "crash", 0.6)
        for k in range(8):
            s.hit(b0 + 0.5 * k, "hat", (0.3 if bar == 0 else 0.6) * (1.0 if k % 2 == 0 else 0.65))
        if bar == 0:
            continue
        s.hit(b0, "kick", 0.85)
        s.hit(b0 + 2, "kick", 0.85)
        s.hit(b0 + 1.5, "kick", 0.5)
        s.hit(b0 + 1, "snare", 0.6)
        if bar in (7, 15):
            for k, v in enumerate((0.4, 0.5, 0.65, 0.5)):
                s.hit(b0 + 3 + 0.25 * k, "snare", v)
        else:
            s.hit(b0 + 3, "snare", 0.6)
    s.echo = (0.75, 0.25)
    s.mix = {"lead": 0.28, "harm": 0.18, "bass": 0.42, "drums": 0.45}
    s.pan = {"lead": -0.10, "harm": 0.28, "bass": 0.0, "drums": 0.0}
    return s

def song_game_over():
    s = Song("BGM_Result_GameOver", "リザルト_ゲームオーバー", "Result - Game Over", "G メジャー（Em 始まり）", 96, 12,
             "Em C G D Em Am C D C D Bm:2 Em:2 D")
    s.melody(["r:16", "r:4 G4:4 E5:6 D5:2", "D5:4 B4:4 G4:4 r:4", "F#4:4 A4:4 D5:4 E5:4",
              "G5:8 F#5:2 E5:2 B4:4", "C5:4 E5:4 A5:8", "G5:4 E5:4 C5:4 E5:4", "F#5:10 r:2 D5:2 E5:2",
              "G5:6 E5:2 G5:4 C6:4", "A5:6 F#5:2 A5:4 D6:4", "B5:6 A5:2 G5:4 B5:4", "A5:8 F#5:4 r:4"],
             vel=0.9, gate=0.94, duty=0.5, vib=True)
    for b0, nb, sym in s.chords:
        bar = int(b0 // 4)
        for k in range(int(nb * 2)):
            s.add("harm", [(b0 + 0.5 * k, 0.5, tone(sym, 60, (0, 2, 1, 2, 3, 2, 1, 2)[k]))],
                  vel=0.35 if bar == 0 else 0.5, gate=0.95, duty=0.25)
        if nb == 4:
            s.add("bass", [(b0, 3.0, tone(sym, 36, 0)), (b0 + 3, 1.0, tone(sym, 36, 2))], vel=0.7 if bar == 0 else 0.95, gate=0.95)
        else:
            s.add("bass", [(b0, 2.0, tone(sym, 36, 0))], vel=0.95, gate=0.95)
    for bar in range(12):
        b0 = bar * 4.0
        for k in range(4):
            s.hit(b0 + k + 0.5, "hat", 0.25 if bar == 0 else 0.45)
        if bar == 0:
            continue
        s.hit(b0, "kick", 0.7)
        s.hit(b0 + 2, "snare", 0.38)
        if bar >= 8:
            s.hit(b0 + 2.5, "kick", 0.5)
        if bar in (7, 11):
            s.hit(b0 + 3, "tom", 0.45)
            s.hit(b0 + 3.5, "tom", 0.6)
    s.echo = (1.5, 0.28)
    s.mix = {"lead": 0.26, "harm": 0.17, "bass": 0.42, "drums": 0.42}
    s.pan = {"lead": 0.08, "harm": -0.25, "bass": 0.0, "drums": 0.0}
    return s

def song_score():
    s = Song("BGM_Result_Score", "リザルト_スコア", "Result - Score Attack", "C メジャー（頭だけ A）", 112, 12,
             "A Dm7 G7 C F G Em7 Am7 Dm7 G7 C:2 F:2 Em7")
    s.melody(["r:16", "r:4 A5:2 F5:4 G5:2 A5:4", "D5:2 r:2 F5:2 G5:4 B5:2 r:4", "C6:4 B5:2 G5:4 E5:2 r:4",
              "A5:2 r:2 A5:2 C6:4 A5:2 F5:4", "G5:2 r:2 G5:2 B5:4 G5:2 D5:4", "E5:2 G5:2 B5:4 D6:4 B5:4", "C6:6 A5:2 G5:4 r:4",
              "F5:2 r:2 F5:2 A5:4 F5:2 D5:4", "B5:6 A5:2 G5:4 F5:4", "E5:4 G5:4 A5:4 C6:4", "B5:6 G5:2 E5:4 r:4"],
             vel=0.9, gate=0.75, duty=0.5)
    for b0, nb, sym in s.chords:
        bar = int(b0 // 4)
        for k, p in enumerate((0.5, 1.5, 2.75, 3.5)):
            if p < nb:
                s.add("harm", [(b0 + p, 0.5, tone(sym, 60, (1, 2, 1, 3)[k]))], vel=0.35 if bar == 0 else 0.6, gate=0.6, duty=0.25)
        for p, d, i in ((0, 1.5, 0), (1.5, 0.5, 2), (2, 1.5, 0), (3.5, 0.5, 2)):
            if p < nb:
                s.add("bass", [(b0 + p, d, tone(sym, 36, i))], vel=0.75 if bar == 0 else 1.0, gate=0.88)
    for bar in range(12):
        b0 = bar * 4.0
        for k in range(8):
            s.hit(b0 + 0.5 * k, "hat", (0.25 if bar == 0 else 0.5) * (1.0 if k % 2 else 0.7))
        if bar == 0:
            continue
        s.hit(b0, "kick", 0.75)
        s.hit(b0 + 1.5, "kick", 0.45)
        s.hit(b0 + 2, "kick", 0.65)
        s.hit(b0 + 1, "snare", 0.32)
        s.hit(b0 + 3, "snare", 0.32)
        if bar % 4 == 3:
            s.hit(b0 + 3.5, "ohat", 0.6)
    s.echo = None
    s.mix = {"lead": 0.27, "harm": 0.18, "bass": 0.42, "drums": 0.45}
    s.pan = {"lead": 0.10, "harm": -0.30, "bass": 0.0, "drums": 0.0}
    return s

def songs():
    return [song_clear(), song_game_over(), song_score()]

def render(song):
    n_loop, tail = song.length_samples, int(2.0 * SR)
    bus = {p: np.zeros((n_loop + tail, 2)) for p in song.parts}
    sec = lambda beat: beat * 60.0 / song.bpm

    def put(part, start, y, pan):
        bus[part][start:start + len(y), 0] += y * (np.sqrt((1 - pan) / 2) * np.sqrt(2))
        bus[part][start:start + len(y), 1] += y * (np.sqrt((1 + pan) / 2) * np.sqrt(2))

    for part in ("lead", "harm", "bass"):
        for b, d, m, vel, o in song.parts[part]:
            t0, t1 = sec(b), sec(b + d)
            gate = max(int(round((t1 - t0) * SR)), int(0.02 * SR))
            rel = 0.012 if part == "bass" else 0.03
            n = gate + int(rel * SR)
            f = np.full(n, midi_hz(m))
            if part == "bass":
                y = osc("tri", f) * note_env(n, gate, 0.002, 10.0, 1.0, rel)
            else:
                lead = part == "lead"
                if o.get("vib") and gate / SR > 0.3:
                    tt = np.arange(n) / SR
                    depth = np.clip((tt - 0.18) / 0.2, 0, 1) * 0.0025 * 12
                    f *= 2 ** (depth * np.sin(2 * np.pi * 5.5 * tt) / 12)
                y = osc("pulse", f, o["duty"]) * note_env(n, gate, 0.003, 0.10 if lead else 0.06, 0.7 if lead else 0.45, rel)
            put(part, int(round(t0 * SR)), y * vel, song.pan[part])
    for b, kind, vel in song.parts["drums"]:
        put("drums", int(round(sec(b) * SR)), drum_sample(kind) * vel, {"hat": 0.25, "ohat": -0.2, "crash": -0.15}.get(kind, 0.0))

    loop = {}
    for p, x in bus.items():
        loop[p] = x[:n_loop].copy()
        loop[p][:tail] += x[n_loop:]
    if song.echo:
        beats, fb = song.echo
        d = int(round(beats * 60 / song.bpm * SR))
        dry = loop["lead"]
        wet = np.zeros_like(dry)
        for k, g in enumerate((fb, fb * fb, fb ** 3), start=1):
            sh = np.roll(dry, d * k, axis=0)
            wet += g * (sh[:, ::-1] if k % 2 else sh)
        loop["lead"] = dry + wet
    mix = sum(loop[p] * song.mix[p] for p in loop)
    fr = np.fft.rfftfreq(n_loop, 1 / SR)
    h = (fr / np.sqrt(fr ** 2 + 30.0 ** 2)) / np.sqrt(1 + (fr / 14000.0) ** 4)
    h[0] = 0.0
    return np.fft.irfft(np.fft.rfft(mix, axis=0) * h[:, None], n=n_loop, axis=0)

def integrated_lufs(x):
    y = (k_weight(np.vstack([x, x])) ** 2).sum(axis=1)
    win, hop = int(0.4 * SR), int(0.1 * SR)
    c = np.concatenate([[0.0], np.cumsum(y)])
    starts = np.arange(0, len(y) - win + 1, hop)
    e = (c[starts + win] - c[starts]) / win
    lk = lambda v: -0.691 + 10 * np.log10(np.maximum(v, 1e-12))
    e = e[lk(e) > -70]
    return float(lk(e[lk(e) > lk(e.mean()) - 10].mean()))

def finish(song):
    x = render(song)
    return x * 10 ** ((TARGET_LUFS - integrated_lufs(x)) / 20)

def write_wav(path, x):
    assert np.max(np.abs(x)) < 1.0, path
    data = np.round(x * 32767.0).astype("<i2").tobytes()
    with open(path, "wb") as f:
        f.write(b"RIFF" + struct.pack("<I", 36 + len(data)) + b"WAVE")
        f.write(b"fmt " + struct.pack("<IHHIIHH", 16, 1, 2, SR, SR * 4, 4, 16))
        f.write(b"data" + struct.pack("<I", len(data)) + data)

def vlq(n):
    out = [n & 0x7F]
    n >>= 7
    while n:
        out.append(0x80 | (n & 0x7F))
        n >>= 7
    return bytes(reversed(out))

def track_chunk(events, end_tick):
    data, last = bytearray(), 0
    for tick, _, msg in sorted(events, key=lambda e: (e[0], e[1])):
        data += vlq(tick - last) + msg
        last = tick
    data += vlq(end_tick - last) + b"\xFF\x2F\x00"
    return b"MTrk" + struct.pack(">I", len(data)) + bytes(data)

def meta_text(text):
    return b"\xFF\x03" + vlq(len(text)) + text.encode("ascii")

def write_midi(song, path):
    end = song.beats * TPB
    tk = lambda beat: int(round(beat * TPB))
    tempo = int(round(60_000_000 / song.bpm))
    tracks = [track_chunk([(0, 0, meta_text(song.title_en)), (0, 1, b"\xFF\x51\x03" + tempo.to_bytes(3, "big")),
                           (0, 2, b"\xFF\x58\x04\x04\x02\x18\x08")], end)]
    for part, ch, prog, name in (("lead", 0, 80, "Pulse 1 - Lead"), ("harm", 1, 80, "Pulse 2 - Harmony/Arp"),
                                 ("bass", 2, 38, "Triangle - Bass")):
        ev = [(0, 0, meta_text(name)), (0, 1, bytes([0xC0 | ch, prog]))]
        for b, d, m, vel, _ in song.parts[part]:
            on, off = tk(b), min(tk(b + d), end)
            ev.append((on, 3, bytes([0x90 | ch, m, max(1, min(127, int(round(vel * 100))))])))
            ev.append((max(off, on + 1), 2, bytes([0x80 | ch, m, 0])))
        tracks.append(track_chunk(ev, end))
    ev = [(0, 0, meta_text("Noise - Drums"))]
    for b, kind, vel in song.parts["drums"]:
        on, n = tk(b), GM_DRUM[kind]
        ev.append((on, 3, bytes([0x99, n, max(1, min(127, int(round(vel * 110))))])))
        ev.append((min(on + TPB // 8, end), 2, bytes([0x89, n, 0])))
    tracks.append(track_chunk(ev, end))
    with open(path, "wb") as f:
        f.write(b"MThd" + struct.pack(">IHHH", 6, 1, len(tracks), TPB) + b"".join(tracks))

def main():
    if len(sys.argv) == 3 and sys.argv[1] == "--export":
        os.makedirs(sys.argv[2], exist_ok=True)
        for s in songs():
            shutil.copyfile(os.path.join(OUT, s.name + ".wav"), os.path.join(sys.argv[2], s.ja + ".wav"))
            write_midi(s, os.path.join(sys.argv[2], s.ja + ".mid"))
            print(s.ja)
        return
    for s in songs():
        x = finish(s)
        write_wav(os.path.join(OUT, s.name + ".wav"), x)
        print(f"{s.name}.wav  {len(x)} samples  {len(x) / SR:.3f} s")

if __name__ == "__main__":
    main()
