"""Original Eclipse score and foley. Run with Python 3.11+, numpy, scipy,
soundfile and imageio-ffmpeg. --check validates the actual decoded assets.
"""
import argparse
from concurrent.futures import ThreadPoolExecutor
from pathlib import Path
import re
import subprocess

import imageio_ffmpeg
import numpy as np
from scipy import ndimage, signal
import soundfile as sf

ROOT = Path(__file__).resolve().parents[1] / "mods"
SR = 44100
TAU = 2 * np.pi
FF = imageio_ffmpeg.get_ffmpeg_exe()
# score length in bars, tempo
SCORES = {"PantheonBossPhase1": (16, 180), "PantheonBossPhase2": (16, 180),
          "AnchorTrialTheme": (32, 128), "PantheonMenu": (24, 80), "BlackHoleMenu": (16, 48)}
BATTLE = ["TrialWaveStart", "TrialComplete", "TrialFailed", "PantheonBossRoar",
          "EclipseTelegraph", "PhaseFracture", "PantheonCollapse", "CodexUse",
          "EclipsePulse", "PantheonAwaken"]
UI = ["MenuHover", "MenuClick", "CodexOpen", "CodexClose", "TierUnlock",
      "ReportExported", "SafeBootAlert", "SnapshotSaved"]


def time(seconds):
    return np.arange(round(seconds * SR)) / SR


def hz(note):
    return 440 * 2 ** ((note - 69) / 12)


def sine(cycles):
    return np.sin(TAU * cycles)


def shape(t, attack, release):
    a = np.minimum(1, t / attack)
    r = np.minimum(1, (t[-1] - t) / release)
    return (.5 - .5 * np.cos(np.pi * a)) * (.5 - .5 * np.cos(np.pi * r))


def noise(rng, t, lo, hi):
    band = signal.butter(2, [lo, hi], btype="bandpass", fs=SR, output="sos")
    out = signal.sosfilt(band, rng.standard_normal(len(t)))
    return out / (out.std() + 1e-8)


def metal(t, f, decay, bite=.4):
    # Struck, slightly inharmonic glass with faster damping of upper modes.
    x = sum(g * sine(t * f * h) * np.exp(-t * decay * h ** .65)
            for h, g in [(1, 1), (2.006, bite), (3.98, bite * .48), (5.43, bite * .23)])
    return x * shape(t, .003, .04)


def sweep(t, start, end, rate):
    return end * t + (start - end) / rate * (1 - np.exp(-rate * t))


def drum(rng, kind):
    if kind == "kick":
        t = time(.45)
        wave = sine(sweep(t, 184, 48, 39)) + .15 * noise(rng, t, 950, 4100) * np.exp(-t * 180)
        return np.tanh(1.9 * wave) * np.exp(-t * 9) * shape(t, .001, .06)
    if kind == "snare":
        t = time(.39)
        wire = noise(rng, t, 1400, 9600) + .36 * noise(rng, t, 480, 1160)
        return (wire * .46 * np.exp(-t * 14) + sine(sweep(t, 325, 174, 42)) *
                np.exp(-t * 22)) * shape(t, .001, .05)
    if kind == "tom":
        t = time(.68)
        x = sweep(t, 153, 82, 19)
        return (sine(x) + .42 * sine(1.51 * x) + .2 * noise(rng, t, 600, 3200) *
                np.exp(-t * 50)) * np.exp(-t * 6.7) * shape(t, .002, .08)
    t = time(.115 if kind == "hat" else 1.94)
    wave = noise(rng, t, 6100, 15100) * .34 + noise(rng, t, 8500, 9900) * .15
    return wave * np.exp(-t * (46 if kind == "hat" else 2.4)) * shape(t, .002, .04)


def voice(rng, kind, note, length):
    f = hz(note)
    t = time(length)
    x = f * t
    if kind == "glass":
        return metal(t, f, 2.45)
    if kind == "pluck":
        index = 1.6 * np.exp(-t * 19)
        return sine(x + index * sine(x * 2.005) / TAU) * shape(t, .002, .052) * np.exp(-t * 7.3)
    if kind == "bass":
        x = sweep(t, f * 1.16, f, 90)
        return np.tanh(1.6 * sine(x) + .54 * sine(2*x) + .41 * sine(3*x) *
                       np.exp(-t * 6)) * shape(t, .004, .036)
    if kind == "bow":
        x += .007 * sine(5.1*t) + .016 * sine(1.1*t)
        edge = sum(sine(x * i) / i for i in range(1, 10))
        return (edge + .46 * sine(1.004*x)) * np.exp(-t * 4.3) * shape(t, .011, .044)
    if kind == "horn":
        phase = sweep(t, .976 * f, f, 34) + .032 * sine(5.2*t) * np.minimum(1, 4*t)
        edge = .48 + .52 * np.exp(-t*3)
        brass = sine(phase) + edge * (.55*sine(2*phase) + .37*sine(3*phase) + .18*sine(5*phase))
        return (np.tanh(brass * 1.45) + .29 * sine(phase * 1.005)) * shape(t, .045, .12)
    if kind == "drive":
        # Palm-muted low fifths. Roll off the upper harmonics after saturation.
        phase = sweep(t, f * 1.039, f, 66)
        string = sum(sine(phase*i + .0007*i*i) / i for i in range(1, 15))
        amp = np.tanh((string + .74*sine(phase*1.498) + .41*sine(phase*2.99)) * 3.2)
        cab = signal.butter(2, [105, 2900], btype="bandpass", fs=SR, output="sos")
        return signal.sosfilt(cab, amp) * np.exp(-t*2.6) * shape(t, .003, .037)
    if kind == "reed":
        phase = x + .043 * sine(5.4*t) * np.minimum(1, 3*t)
        return (sine(phase) + .3 * sine(3*phase) + .12 * sine(5*phase)) * shape(t, .028, .077)
    # Detuned strings with an evolving formant, one independent bow per side.
    drift = rng.uniform(-.003, .003)
    x = x * (1 + drift) + .055 * sine(t * rng.uniform(.26, .53))
    breath = .45 + .22 * sine(.24*t + rng.random())
    pad = sine(x) + .44 * sine(1.995*x) + breath * (.49 * sine(3*x) + .26 * sine(5.01*x))
    return pad * shape(t, min(.65, length * .31), min(1.5, length * .43))


# Root, open voicing above the bass, including suspensions and ninths.
CHORDS = {
    "d": (38, 57, 62, 65, 76), "b": (34, 53, 62, 65, 69),
    "g": (31, 55, 62, 65, 70), "a": (33, 52, 61, 64, 70),
    "f": (29, 53, 60, 64, 69), "c": (36, 55, 60, 64, 74),
    "e": (39, 55, 62, 67, 70), "s": (33, 52, 59, 62, 69),
    "h": (37, 52, 58, 64, 69), "m": (33, 52, 60, 64, 71)
}


class Score:
    def __init__(self, rng, bars, tempo):
        self.rng = rng
        self.beat = 60 / tempo
        self.mix = np.zeros((round(bars*4*self.beat*SR), 2), dtype=np.float32)
        self.kit = {k: drum(rng, k) for k in ("kick", "hat", "snare", "tom", "wash")}

    def add(self, beat, samples, gain, pan=0):
        # Fold all releases past the downbeat back into the beginning.
        start = round(beat*self.beat*SR) % len(self.mix)
        size = min(len(samples), len(self.mix) - start)
        lr = np.sqrt([1-pan, 1+pan]) * gain
        self.mix[start:start+size] += samples[:size, None] * lr
        if size < len(samples):
            self.mix[:len(samples)-size] += samples[size:, None] * lr

    def note(self, at, kind, pitch, beats, gain, pan=0):
        self.add(at, voice(self.rng, kind, pitch, beats*self.beat), gain, pan)

    def air(self, at, beats, gain, low, high, reverse=False):
        t = time(beats * self.beat)
        for side in (-.87, .87):
            air = noise(self.rng, t, low, high) * shape(t, t[-1]*.58, t[-1]*.42)
            self.add(at, air[::-1] if reverse else air, gain, side)

    def harmony(self, at, chord, beats, level):
        for i, pitch in enumerate(chord[1:]):
            for side in (-.72, .72):
                self.note(at-.23+i*.033, "pad", pitch, beats+1.6, level * (1-i*.1), side)

    def finish(self, tail):
        # Same circular boundary condition for tempo echoes and diffuse stereo tails.
        dry = self.mix.copy()
        for channel in (0, 1):
            t = time(tail)
            ir = noise(self.rng, t, 320, 5700) * np.exp(-6*t/tail) * shape(t, .027, .1)
            ir = (ir / np.linalg.norm(ir)).astype("float32")
            wet = signal.oaconvolve(dry[:, channel], ir)
            n = len(dry)
            wet[:len(wet)-n] += wet[n:]
            self.mix[:, channel] += wet[:n] * .105
            self.mix[:, channel] += np.roll(dry[:, 1-channel], round(.75*self.beat*SR)) * .095
        return self.mix


def battle_mix(name, source_dir):
    """Import the same 48 kHz PCM generated by tests/BattleAudio and the live mod."""
    raw = np.fromfile(source_dir / (name + ".pcm"), dtype="<i2").reshape(-1, 2)
    x = signal.resample_poly(raw.astype("float32") / 32768, 147, 160, axis=0)
    if name not in SCORES:
        t = np.arange(len(x)) / SR
        return x.mean(axis=1) * shape(t, .002, .055)
    bars, tempo = SCORES[name]
    start = round(SR*240/tempo)
    size = round(SR*bars*240/tempo)
    loop = x[start:start+size].copy()
    if len(loop) != size:
        raise ValueError(f"{name}: missing end of render")
    tail = start // 2
    fade = (.5 - .5*np.cos(np.linspace(0, np.pi, tail)))[:, None]
    loop[-tail:] += fade * (x[start-tail:start] - loop[-tail:])
    return loop


def menu(song, space):
    if space:
        # Long moving bands of air above a pedal tone. Very little energy at
        # speech frequencies. The sub oscillator finishes an integer cycle.
        t = np.arange(len(song.mix)) / SR
        arc = t / (len(t) / SR)
        for side in (0, 1):
            wave = sine(36.7*t + .13*sine(arc*4)) * (.32 + .09*sine(arc*7))
            wave += sine(73.4*t + .12*sine(arc*9 + side*.2)) * .2
            wave += sine(110*t + .37*sine(arc*5 + side*.28)) * (.083 + .047*sine(arc*3))
            song.mix[:, side] += wave
        for i, symbol in enumerate("dbeghgbs"):
            at = i*8
            chord = CHORDS[symbol]
            song.air(at-3, 14, .048, 110, 560)
            song.air(at+2, 8, .013, 1300, 4100)
            for k, note in enumerate(chord[1:]):
                song.note(at+k*.54-2, "pad", note-12, 12, .13-k*.015, (-1)**k*.59)
                song.note(at+k*.36, "pad", note, 8.7, .049, (-1)**(k+1)*.86)
            for j, b in enumerate((.5, 3.25, 4.5) if i%2 else (1.25, 5.75)):
                song.note(at+b, "glass", chord[4-j], 6, .085, .7*sine(i*.41+j*.3))
            if i in (0, 3, 5, 7):
                t = time(7.5)
                for side in (-.72, .72):
                    x = sweep(t, 213+side, 71, .37)
                    song.add(at-4, sine(x + .35*sine(.39*t)) * shape(t, 2.7, 4.7), .095, side)
        return song.finish(6.7)

    for i, symbol in enumerate("dbgmfdcsbgca"):
        at = i*8
        chord = CHORDS[symbol]
        song.harmony(at, chord, 8, .082)
        song.note(at-.25, "pad", chord[0], 9.5, .38)
        song.air(at-1, 10, .016, 570, 3600)
        for j, idx in enumerate((1, 3, 2, 4, 3, 2, 1, 3, 2, 1, 3, 4, 2, 3, 1, 2)):
            if i in (0, 1, 11) and j%2: continue
            song.note(at+j*.5, "pluck", chord[idx], 1.3, .128 if not j%3 else .092, (-1)**j*.47)
        for j, start in enumerate((.25, 2.5, 3.5, 5.75)):
            n = chord[(2, 4, 3, 1)[j]]
            song.note(at+start, "glass", n, 3.9, .164 if j == 0 else .109, .26)
        if i in (2, 3, 5, 6, 8, 9, 10):
            for j, idx in enumerate((1, 3, 2, 1)):
                song.note(at+2*j, "reed", chord[idx], (1.85, 1.45, 1.9, 1.82)[j], .135, -.31)
        if 4 <= i < 10:
            for beat in (0, 3.5, 4.5, 6):
                song.add(at+beat, song.kit["tom"], .175)
    return song.finish(4.5)


def effect(rng, name):
    chimes = {
        # durations, successive intervals in seconds and pitches
        "TrialWaveStart": (1.06, .105, [50, 57, 74]),
        "TrialComplete": (2.12, .147, [62, 69, 74, 77, 81]),
        "TrialFailed": (1.73, .19, [62, 61, 55, 50]),
        "CodexUse": (.46, .067, [62, 76]),
        "MenuHover": (.096, .01, [80]),
        "MenuClick": (.158, .024, [68, 61]),
        "CodexOpen": (.58, .062, [57, 64, 69]),
        "CodexClose": (.43, .052, [65, 57]),
        "TierUnlock": (1.38, .135, [62, 69, 76, 77]),
        "ReportExported": (.66, .112, [69, 76]),
        "SnapshotSaved": (.56, .074, [74, 69, 74]),
        "SafeBootAlert": (.81, .226, [64, 62]),
    }
    if name in chimes:
        length, spacing, notes = chimes[name]
        t = time(length)
        out = np.zeros_like(t)
        for i, note in enumerate(notes):
            start = round(SR*spacing*i)
            x = t[:len(t)-start]
            out[start:] += metal(x, hz(note), 5/length, .13 if name in UI else .52)
        if name.startswith("Codex"):
            for i in range(4):
                x = t-i*.032
                out += noise(rng, t, 1550, 7300) * np.exp(-((x-.058)/.027)**2) * .145
        if name.startswith("Menu") or name in ("SnapshotSaved", "ReportExported"):
            out += noise(rng, t, 1000, 5200) * np.exp(-t*139) * .76
            out += sine(sweep(t, 236, 119, 105)) * np.exp(-76*t)
        if name.startswith("Trial"):
            out += 1.45 * drum_layer(t, 167, 61 if name != "TrialFailed" else 38)
            out += .185 * noise(rng, t, 360, 5400) * np.exp(-t*5)
    elif name == "EclipsePulse":
        t = time(.235)
        x = sweep(t, 1040, 136, 28)
        out = (sine(x + .14*sine(1.502*x)) + .29*noise(rng, t, 280, 2900)) * np.exp(-t*16)
    else:
        raise ValueError(name)
    return out * shape(t, .002, min(.12, t[-1]*.24))


def drum_layer(t, onset, base):
    return np.tanh(2*sine(sweep(t, onset, base, 24))) * np.exp(-t*6.3)


def render(name):
    rng = np.random.default_rng(8850 + SEEDS.index(name))
    if name not in SCORES:
        return effect(rng, name)
    song = Score(rng, *SCORES[name])
    return menu(song, name == "BlackHoleMenu")


def process(samples, *flags):
    data = np.asarray(samples, dtype="<f4")
    channels = 1 if data.ndim == 1 else data.shape[1]
    result = subprocess.run([FF, "-hide_banner", "-nostats", "-nostdin", "-f", "f32le",
                             "-ar", str(SR), "-ac", str(channels), "-i", "-", *flags],
                            input=data.tobytes(), capture_output=True)
    if result.returncode:
        raise RuntimeError(result.stderr.decode(errors="replace")[-1200:])
    return result


def loudness(samples):
    log = process(samples, "-af", "ebur128=peak=true", "-f", "null", "-").stderr.decode()
    summary = log.rsplit("Summary:", 1)[-1]
    return tuple(float(re.search(field + r":\s*([-\d.]+)", summary)[1]) for field in ("I", "Peak"))


def encode(samples):
    return process(samples, "-fflags", "+bitexact", "-flags:a", "+bitexact", "-c:a", "libvorbis",
                   "-q:a", "6", "-f", "ogg", "-").stdout


def amplitude(db):
    return 10 ** (db/20)


def master(samples, music):
    # Circular high pass and lookahead avoid filter startup and release seams.
    cut = signal.butter(2, 29 if music else 38, "highpass", fs=SR, output="sos")
    lead = samples[-SR:] if music else samples[:0]
    x = signal.sosfilt(cut, np.concatenate([lead, samples]), axis=0)[len(lead):]
    if not music:
        return x * amplitude(-3.5) / np.max(np.abs(x))
    x *= amplitude(-14 - loudness(x)[0])
    # Link stereo channels. Smooth within a wider peak hold so peaks stay under the ceiling.
    peak = ndimage.maximum_filter1d(np.max(np.abs(x), axis=1), 2301, mode="wrap")
    envelope = ndimage.uniform_filter1d(peak, 891, mode="wrap")
    return x / np.maximum(1, envelope[:, None] / amplitude(-2.45))


def inspect(path, name):
    info = sf.info(path)
    music = name in SCORES
    if (info.format, info.subtype, info.samplerate, info.channels) != ("OGG", "VORBIS", SR, 2 if music else 1):
        raise ValueError(f"{name} invalid stream {info}")
    x, _ = sf.read(path, dtype="float32")
    peak = 20 * np.log10(np.max(np.abs(x)))
    if not np.isfinite(peak) or peak > -1 or peak < -24:
        raise ValueError(f"{name} peak {peak:.3f} dBFS")
    report = f"{name:22s} {len(x)/SR:6.2f}s  {peak:6.2f} dBFS"
    if music:
        bars, tempo = SCORES[name]
        if len(x) != round(SR*bars*240/tempo):
            raise ValueError(f"{name} loop length changed")
        jump = np.abs(x[0]-x[-1]).max()
        around = np.concatenate([x[-2205:], x[:2205]])
        bound = np.quantile(np.abs(np.diff(around, axis=0)), .999)
        if jump > max(.017, bound*1.35):
            raise ValueError(f"{name} seam {jump:.5f} above local steps {bound:.5f}")
        if np.std(x[:, 0]-x[:, 1]) < .008:
            raise ValueError(f"{name} lost stereo field")
        level, true_peak = loudness(x)
        if abs(level+14) > .15 or true_peak > -1:
            raise ValueError(f"{name} {level} LUFS, {true_peak} dBTP")
        report += f"  {level:5.1f} LUFS  {true_peak:5.1f} dBTP  seam {jump:.5f}"
    return report


def build(name, check, source_dir=None):
    path = ASSETS[name]
    # Battle masters are exported by the native C# sequencer.
    battle = name in BATTLE_MIX
    if not check and (not battle or source_dir):
        music = name in SCORES
        x = master(battle_mix(name, source_dir) if battle else render(name), music)
        path.parent.mkdir(parents=True, exist_ok=True)
        for _ in range(4):
            path.write_bytes(encode(x))
            if not music:
                break
            decoded, _ = sf.read(path, dtype="float32")
            level, peak = loudness(decoded)
            if level == -14 and peak <= -1.1:
                break
            x *= amplitude(-14-level)
            if peak > -1.1:
                x = master(x, True)
    return inspect(path, name)


# Preserve the seeds of existing unrelated cues when extending the score.
SEEDS = [*SCORES, *BATTLE, *UI]
SCORES.update(PantheonBossPhase3=(16, 180), PantheonBossPhase4=(16, 180), PantheonBossPhase5=(15, 180))
BATTLE.extend(["DimensionSlash", "LaserCharge", "GravityWell", "Supernova"])
BATTLE.extend(["SolarBurst", "RiftCut", "PhotonLance", "PortalSnap"])
SEEDS.extend(name for name in [*SCORES, *BATTLE] if name not in SEEDS)
# Retain the old seed positions without shipping the retired encounter.
del SCORES["AnchorTrialTheme"]
BATTLE = [name for name in BATTLE if not name.startswith("Trial")]
BATTLE_MIX = {name for name in SCORES if name.startswith("PantheonBossPhase")} | (
    set(BATTLE) - {"CodexUse", "EclipsePulse"})
ASSETS = {name: ROOT / ("IEoL" if name in UI or name == "BlackHoleMenu" else "IEoRP") /
          "Assets" / ("Music" if name in SCORES else "Sounds") / (name+".ogg")
          for name in [*SCORES, *BATTLE, *UI]}


def validate_paths():
    # Compare strings even on case-insensitive file systems.
    expected = {p.relative_to(ROOT).as_posix() for p in ASSETS.values()}
    actual = {p.relative_to(ROOT).as_posix() for mod in ("IEoRP", "IEoL")
              for p in (ROOT / mod / "Assets").rglob("*") if p.suffix.lower() == ".ogg"}
    refs = {s for mod in ("IEoRP", "IEoL") for p in (ROOT / mod).rglob("*.cs")
            for s in re.findall(r'"(IEo\w+/Assets/(?:Music|Sounds)/[^"]+)"', p.read_text(encoding="utf-8-sig"), re.I)}
    mismatch = (expected ^ actual) | ({p[:-4] for p in expected} ^ refs)
    if mismatch:
        raise ValueError(f"Audio path/case mismatch: {sorted(mismatch)}")


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--check", action="store_true", help="Verify existing assets without writing")
    parser.add_argument("--only", choices=ASSETS, help="Render or check one cue")
    parser.add_argument("--source-dir", type=Path, help="Import native PCM from tests/BattleAudio")
    args = parser.parse_args()
    names = [args.only] if args.only else sorted(BATTLE_MIX) if args.source_dir and not args.check else ASSETS
    with ThreadPoolExecutor(max_workers=2) as pool:
        for report in pool.map(lambda name: build(name, args.check, args.source_dir), names):
            print(report, flush=True)
    if not args.only:
        validate_paths()
        print(f"Verified all {len(ASSETS)} paths and extensions")
