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
SCORES = {"PantheonBossPhase1": (32, 120), "PantheonBossPhase2": (32, 144),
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


# Each two-bar phrase is written as (beat, pitch, duration). The same short
# ascending gesture returns with different answers in the three encounters.
PHRASES = [
    [(0, 62, 1.45), (1.5, 69, .48), (2, 70, .85), (3, 76, .9), (4, 74, 2.4), (7, 65, .82)],
    [(.5, 67, .7), (1.25, 70, .71), (2, 74, 1.6), (4, 73, .9), (5, 69, 1.35), (6.5, 64, 1.1)],
    [(0, 77, 1), (1, 76, .48), (1.5, 74, 1.25), (3, 69, .85), (4, 70, 2.5), (6.5, 74, 1)],
    [(0, 67, 1.4), (1.5, 64, .48), (2, 72, 1.75), (4, 69, .8), (5, 70, .8), (6, 73, 1.88)],
    [(.25, 74, .44), (.75, 69, .66), (1.5, 65, .45), (2, 62, 1.7), (4.5, 67, .9), (5.5, 70, 2.2)],
    [(0, 75, 1.85), (2, 74, .8), (3, 67, .95), (4, 69, 1.3), (5.5, 73, .45), (6, 76, 1.8)],
    [(0, 65, .9), (1, 72, 1.1), (2.25, 69, .68), (3, 76, .92), (4, 77, 1.9), (6, 74, 1.46)],
    [(.5, 72, .95), (1.5, 67, .5), (2, 64, 1.36), (4, 61, 1.45), (5.5, 64, .88), (6.5, 69, 1.25)]
]


def encounter(song, name):
    movement = int(name[-1])
    if movement == 4:
        # 60 ticks to open, then a 120-tick tidal pulse. At 180 BPM this is
        # a three-beat pickup followed by 28 groups of six, wrapped at 56 s.
        progression = "debgdcha" "degbfhca" "gdhs" "bgehdgsa"
        calls = [
            (74, 77, 76, 69), (70, 67, 74, 79), (77, 74, 65, 69), (70, 74, 77, 79),
            (81, 76, 77, 74), (76, 72, 67, 64), (73, 70, 64, 69), (70, 69, 64, 61),
        ]
        for group, symbol in enumerate(progression):
            at = 3 + group * 6
            chord = CHORDS[symbol]
            rest = 16 <= group < 20
            side = (-1)**group
            song.harmony(at, chord, 6, .072)
            song.air(at-2.85, 3, .037 if rest else .068, 110, 3400, True)
            song.add(at, song.kit["kick"], .74)
            song.add(at+.03, song.kit["tom"], .58)
            song.note(at, "bass", chord[0], 2.8, .37)
            if group % 4 == 0:
                song.add(at, song.kit["wash"], .32)
            # A distant answer crosses the stereo field as the outer ring contracts.
            for i, index in enumerate((4, 3, 2, 1, 2, 1)):
                song.note(at+i+.5, "glass" if rest else "pluck", chord[index]+12,
                          2.4, .105, side*(.8-.32*i))
            if rest:
                song.note(at+.5, "reed", chord[3], 4.8, .14, .16*side)
                continue
            for i, pitch in enumerate(calls[group % 8]):
                start = at + (0, 2.5, 3, 4.75)[i]
                span = (2.36, .51, 1.64, 1.18)[i]
                song.note(start, "horn", pitch, span, .19, -.19)
                song.note(start+.035, "pad", pitch-12, span+.7, .18, .34)
            for i in range(12):
                index = (1, 2, 3, 2, 4, 3)[i % 6]
                song.note(at+i*.5, "bow", chord[index]-12, .48, .16 if i%3 == 0 else .094, -.46)
                song.add(at+i*.5, song.kit["hat"], .065 if i%2 else .103, .34)
            for beat in (3, 4.5, 5.25):
                song.add(at+beat, song.kit["snare" if beat == 3 else "tom"], .38)
                song.note(at+beat, "bass", chord[0], 1.4 if beat == 3 else .68, .32)
            if group >= 8:
                for beat in (0, 1.5, 2.25, 3, 4.5, 5.25):
                    song.note(at+beat, "drive", chord[0], .72, .175, .58*side)
        return song.finish(2.6)
    fury = movement >= 3
    if movement == 5:
        changes = "dehgbcahdd"
        phrases = [5, 6, 3, 0, 2]
    elif movement == 3:
        changes = "dhebggca" "eghadbhc" "edbgahcd" "dggeahca"
        phrases = [7, 1, 4, 1, 7, 0, 5, 6, 3, 1, 4, 5, 6, 3, 2, 0]
    elif movement == 2:
        changes = "gcabdfgh" "dbgedhca" "dfbcaegh" "gheacbda"
        phrases = [3, 2, 0, 1, 5, 6, 1, 2, 4, 5, 0, 2, 3, 7, 5, 1]
    else:
        changes = "dbgafbca" "degaehca" "bgfcdgsa" "dbgafbca"
        phrases = [0, 1, 6, 3, 4, 1, 5, 7, 2, 6, 4, 1, 0, 1, 6, 3]
    for bar, symbol in enumerate(changes):
        at = 4*bar
        chord = CHORDS[symbol]
        root = chord[0]
        thin = 16 <= bar < 20 or bar == len(changes)-1
        if movement == 1:
            song.note(at+2, "glass", chord[3]+12, 3.2, .084, -.55)
            song.note(at+3.5, "reed", chord[2]+12, 1.2, .065, .54)
        elif movement == 2:
            for i in range(3):
                song.note(at+i+.25, "glass", chord[i+1]+12, 2.8, .105, (i-1)*.7)
        elif movement == 3:
            for i in range(8):
                song.note(at+.5*i, "pluck", chord[1+i%4]+12, .29, .101, (-1)**i*.69)
        elif movement >= 4:
            for i in range(4):
                song.add(at+i, song.kit["tom"], .28, (-1)**i*.44)
                song.note(at+i, "horn", chord[(bar+i)%4+1], .85, .087, .4)
            if movement == 5:
                song.air(at, 4, .024+.006*bar, 160, 5400, True)
                song.note(at, "pad", root+24, 4.5, .28)
        song.harmony(at, chord, 4, .078 if thin else .057)
        if bar % 8 == 0:
            song.add(at, song.kit["wash"], .32)
            song.air(at-3.5, 4, .052, 360, 6400, True)
        if bar % 2 == 0:
            for beat, note, duration in PHRASES[phrases[bar//2]]:
                kind = "reed" if thin else "horn"
                song.note(at+beat, kind, note, duration, .153, -.1)
                song.note(at+beat-.06, "pad", note, duration+.42, .09, .56)
                song.note(at+beat+.04, "pad", note-12, duration+.32, .102, -.63)
                if bar >= 24 or fury and bar >= 8:
                    song.note(at+beat+.018, "horn", note-12, duration, .12, .22)
                if bar % 8 == 0:
                    song.note(at+beat, "glass", note+12, 2.7, .093, .39)
        if thin:
            song.note(at, "pad", root, 5, .37)
            for i in range(4):
                song.note(at+i+.48, "glass", chord[4-i], 3.4, .12, (-1)**i * .53)
        else:
            bass = (0, .75, 1.5, 2, 2.75, 3.5) if fury else (0, 1.5, 2, 3)
            for i, beat in enumerate(bass):
                span = (bass+(4,))[i+1] - beat
                song.note(at+beat, "bass", root+(12 if i == 2 and bar%2 else 0), span*.94, .36)
                song.add(at+beat, song.kit["kick"], .57 if i == 0 else .44)
                if fury:
                    for side in (-1, 1):
                        song.note(at+beat+side*.014, "drive", root+side*.056, span*.83, .152, side*.8)
                elif i in (0, 2):
                    song.add(at+beat+.027, song.kit["tom"], .37, .33 if i else -.35)
            for i in range(8):
                idx = (1, 2, 1, 3, 2, 1, 4, 2)[i]
                song.note(at+i*.5, "bow", chord[idx]-12, .48, .16 if i%3 == 0 else .117, -.49)
                if fury or bar >= 8:
                    song.note(at+i*.5+.24, "pluck", chord[5-idx], .76, .105, .52)
                song.add(at+i*.5+.008, song.kit["hat"], .14 if i%2 else .074, -.28)
            for beat in ((1, 3) if fury or bar >= 8 else (2,)):
                song.add(at+beat+.013, song.kit["snare"], .34 if not fury else .39)
        if bar % 4 == 3:
            for j, beat in enumerate((2.5, 3, 3.5, 3.75) if bar%8 == 7 else (3.25, 3.5)):
                song.add(at+beat, song.kit["tom"], .25+j*.048, .44-.25*j)
    return song.finish(2.35)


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
        "PantheonAwaken": (1.69, .125, [38, 50, 57, 70, 76])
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
        if name.startswith("Trial") or name == "PantheonAwaken":
            out += 1.45 * drum_layer(t, 167, 61 if name != "TrialFailed" else 38)
            out += .185 * noise(rng, t, 360, 5400) * np.exp(-t*5)
    elif name == "EclipseTelegraph":
        t = time(.54)
        out = metal(t, 881, 8, .51) + .52*metal(t, 1320, 8, .32)
        strike = round(.132*SR)
        out[strike:] += .92*metal(t[:-strike], 1174.66, 7, .33)
        out += .21*noise(rng, t, 1440, 4900)*np.exp(-t*16)
        out += .35*sine(sweep(t, 248, 294, 14)) * shape(t, .14, .33)
        out *= shape(t, .004, .18)
    elif name == "EclipsePulse":
        t = time(.235)
        x = sweep(t, 1040, 136, 28)
        out = (sine(x + .14*sine(1.502*x)) + .29*noise(rng, t, 280, 2900)) * np.exp(-t*16)
    elif name == "PantheonBossRoar":
        t = time(1.96)
        x = sweep(t, 89, 39, 1.32) + .15*sine(17*t) + .29*sine(3*t)
        throat = sum(sine(x*h)/h**.62 for h in range(1, 21))
        out = np.tanh(throat * 1.8) + .41*noise(rng, t, 130, 780) * (.75+.25*sine(31*t))
        out += .23*noise(rng, t, 1150, 2100)
        out *= shape(t, .105, 1.43)
    elif name == "PhaseFracture":
        t = time(1.47)
        out = drum_layer(t, 190, 53) * 1.7
        out += noise(rng, t, 330, 9500) * np.exp(-t*12)
        for i in range(26):
            start = round(rng.exponential(.092)*SR)
            if start < len(t)-100:
                out[start:] += .22 * metal(t[:len(t)-start], rng.uniform(760, 2980), rng.uniform(5, 19))
    elif name == "DimensionSlash":
        t = time(.71)
        out = noise(rng, t, 770, 11300)*shape(t, .14, .57)
        out += .47*metal(t, 1370, 7) + .6*sine(sweep(t, 2040, 68, 13))*np.exp(-t*7)
    elif name == "LaserCharge":
        t = time(.70)
        x = 119*t + 521*t**2
        out = (sine(x) + .55*sine(2.02*x) + .38*noise(rng, t, 1250, 5200))*shape(t, .61, .09)
    elif name == "GravityWell":
        t = time(1.95)
        out = (sine(sweep(t, 223, 43, 2.3)) + .66*noise(rng, t, 60, 580))*shape(t, .41, 1.54)
        out *= .72 + .28*sine(3*t + 4*t*t)
    elif name == "Supernova":
        t = time(3.35)
        out = 1.3*drum_layer(t, 275, 46) + .65*noise(rng, t, 62, 2700)*np.exp(-1.6*t)
        for f in (196, 293.66, 392, 659.25):
            out += .25*metal(t, f, 1.41)
    elif name == "PantheonCollapse":
        t = time(3.76)
        out = noise(rng, t, 140, 4700)*.24*shape(t, .39, 3.36)
        out += .52*sine(sweep(t, 721, 39, 5))*np.exp(-t*1.1)
        start = round(.44*SR)
        x = t[:len(t)-start]
        out[start:] += (1.6*drum_layer(x, 183, 41) + noise(rng, x, 35, 155)*.58 *
                        np.exp(-x*1.12) + .4*metal(x, 293.66, 1.63)) * shape(x, .004, .63)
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
    return menu(song, name == "BlackHoleMenu") if name.endswith("Menu") else encounter(song, name)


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


def build(name, check):
    path = ASSETS[name]
    # These two mastered cues are recorded assets, kept verbatim on regeneration.
    if not check and name not in ("GravityWell", "PantheonAwaken"):
        music = name in SCORES
        x = master(render(name), music)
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
SCORES.update(PantheonBossPhase3=(32, 180), PantheonBossPhase4=(42, 180), PantheonBossPhase5=(10, 120))
BATTLE.extend(["DimensionSlash", "LaserCharge", "GravityWell", "Supernova"])
SEEDS.extend(name for name in [*SCORES, *BATTLE] if name not in SEEDS)
# Retain the old seed positions without shipping the retired encounter.
del SCORES["AnchorTrialTheme"]
BATTLE = [name for name in BATTLE if not name.startswith("Trial")]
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
    args = parser.parse_args()
    with ThreadPoolExecutor(max_workers=2) as pool:
        for report in pool.map(lambda name: build(name, args.check), [args.only] if args.only else ASSETS):
            print(report, flush=True)
    if not args.only:
        validate_paths()
        print(f"Verified all {len(ASSETS)} paths and extensions")
