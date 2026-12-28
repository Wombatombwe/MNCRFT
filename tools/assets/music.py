"""Composes and plays the music into OGG files. Usage: music.py OUT_DIR

One theme goes through the whole game: a rising fifth and slow steps down. Every layer plays it in its own mode,
tempo and instruments. The music of a fight is a loop in two parts of equal length: the second one joins when
the fight gets hot, so both are rendered with the same clock and the same gain.
The keys agree with the hum of each layer in sounds.py, which goes on under the music.
"""
import subprocess
import sys
from concurrent.futures import ProcessPoolExecutor
from functools import lru_cache
from pathlib import Path

import numpy as np
from scipy.signal import butter, fftconvolve, sosfilt

RATE = 44100
MODES = {
    "aeolian": (0, 2, 3, 5, 7, 8, 10), "dorian": (0, 2, 3, 5, 7, 9, 10), "mixolydian": (0, 2, 4, 5, 7, 9, 10),
    "lydian": (0, 2, 4, 6, 7, 9, 11), "phrygian": (0, 1, 3, 5, 7, 8, 10),
}
# Four bars of chords that carry both tunes: the root degree of each half bar.
CHORDS = {
    "aeolian": ((0, 0), (4, 0), (5, 5), (6, 6)), "dorian": ((0, 0), (6, 0), (3, 3), (6, 6)), "mixolydian": ((0, 0), (6, 0), (5, 5), (6, 6)),
    "lydian": ((0, 0), (1, 0), (5, 5), (1, 1)), "phrygian": ((0, 0), (1, 0), (5, 5), (1, 1)),
}
# (degree, beats); None is a rest. Each line is a bar.
THEME = (((0, 1.5), (4, 0.5), (3, 1), (2, 1)), ((1, 1.5), (2, 0.5), (0, 2)), ((0, 1.5), (4, 0.5), (5, 1), (4, 1)), ((3, 1.5), (2, 0.5), (1, 2)))
CLOSE = (((0, 1.5), (4, 0.5), (3, 1), (2, 1)), ((1, 1), (2, 1), (0, 2)), ((5, 1), (4, 1), (2, 2)), ((1, 2), (0, 2)))
SECOND = (((4, 1.5), (2, 0.5), (4, 2)), ((3, 1), (1, 1), (2, 2)), ((5, 1), (4, 1), (7, 2)), ((8, 1.5), (6, 0.5), (8, 2)))


def times(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def filtered(x, kind, cut, order=2):
    return sosfilt(butter(order, cut, kind, fs=RATE, output="sos"), x)


def noise(seed, n):
    return np.random.default_rng(seed).normal(0, 1, n)


def edges(t, length, rise, fall):
    """Fades in, holds for the length of the note, fades out."""
    return np.clip(t / rise, 0, 1) ** 1.5 * np.clip((length + fall - t) / fall, 0, 1) ** 2


def struck(freq, seconds, decay, partials):
    t = times(seconds)
    out = sum(a * np.sin(2 * np.pi * freq * k * t) * np.exp(-t * k ** 0.6 / decay) for k, a in partials if freq * k < 14000)
    return out * np.clip(t / 0.003, 0, 1) * np.clip((seconds - t) / 0.1, 0, 1)


def saws(freq, t, bright, seed, spread=0.0035, voices=3):
    """A few detuned strings. The harmonics above `bright` Hz fade out."""
    rng = np.random.default_rng(seed)
    out = np.zeros(len(t))
    for v in range(voices):
        f = freq * (1 + spread * (v - (voices - 1) / 2))
        phase = 2 * np.pi * (f * t + rng.random()) + 0.12 * np.sin(2 * np.pi * rng.uniform(4.2, 5.4) * t + 6 * rng.random())
        for k in range(1, 40):
            if f * k > min(3.5 * bright, 15000):
                break
            out += np.sin(k * phase) / k / (1 + (f * k / bright) ** 2)
    return out / voices


@lru_cache(maxsize=4000)
def note(kind, freq, length, side=0):
    """One mono note. `side` gives the left and the right ear different copies of the wide instruments."""
    seed = int(freq * 10) * 2 + side
    if kind == "harp":
        return struck(freq, 3.2, 1.1 * (220 / freq) ** 0.35, [(k * (1 + 0.0002 * k * k), k ** -1.15) for k in range(1, 9)])
    if kind == "wood":
        return struck(freq, 1.6, 0.42, ((1, 1), (2.01, 0.12), (5.4, 0.18), (9.2, 0.05)))
    if kind == "felt":
        a = struck(freq, 4.5, 1.7 * (220 / freq) ** 0.3, [(k * (1 + 0.0003 * k * k), k ** -1.9) for k in range(1, 8)])
        return a + 0.6 * struck(freq * 1.0012, 4.5, 1.5, ((1, 1), (2, 0.25)))
    if kind == "glass":
        return struck(freq, 5, 1.9 * (440 / freq) ** 0.3, ((1, 1), (1.003, 0.5), (2.76, 0.28), (5.4, 0.08)))
    if kind == "pad":
        t = times(length + 2.2)
        return saws(freq, t, 700, seed, 0.006, 3) * edges(t, length, 1.4, 2.2)
    if kind == "strings":
        t = times(length + 0.5)
        return saws(freq, t, 1500, seed, 0.005, 4) * edges(t, length, min(0.18, length / 3), 0.5)
    if kind == "short":
        t = times(0.4)
        return saws(freq, t, 1700, seed, 0.005, 3) * np.clip(t / 0.008, 0, 1) * np.exp(-t / 0.09)
    if kind == "flute":
        t = times(length + 0.25)
        shake = 0.02 * np.clip((t - 0.25) / 0.5, 0, 1) * np.sin(2 * np.pi * 4.9 * t) / 4.9
        phase = 2 * np.pi * freq * (t + shake * 0.35)
        air = filtered(noise(seed, len(t)), "band", (freq * 0.9, min(freq * 2.2, 15000))) * 0.05
        return (np.sin(phase) + 0.22 * np.sin(2 * phase) + 0.07 * np.sin(3 * phase) + air) * edges(t, length, 0.07, 0.25)
    if kind == "horn":
        t = times(length + 0.3)
        swell = edges(t, length, 0.09, 0.3)
        phase = 2 * np.pi * freq * (t + 0.0004 * np.clip((t - 0.3) / 0.4, 0, 1) * np.sin(2 * np.pi * 5 * t))
        return sum(np.sin(k * phase) * swell ** (0.7 + 0.35 * k) * k ** -1.05 for k in range(1, 11) if freq * k < 9000)
    if kind == "choir":
        t = times(length + 1.2)
        out = np.zeros(len(t))
        rng = np.random.default_rng(seed)
        for v in range(3):
            phase = 2 * np.pi * (freq * (1 + 0.004 * (v - 1)) * t + rng.random()) + 0.25 * np.sin(2 * np.pi * rng.uniform(4.5, 5.6) * t + 6 * rng.random())
            for k in range(1, 24):
                f = freq * k
                vowel = np.exp(-((f - 420) / 170) ** 2) + 0.7 * np.exp(-((f - 800) / 200) ** 2) + 0.12 * np.exp(-((f - 2600) / 400) ** 2) + 0.03
                out += np.sin(k * phase) * vowel
        return out / 3 * edges(t, length, 0.5, 1.2)
    if kind == "bass":
        t = times(length + 0.25)
        x = np.sin(2 * np.pi * freq * t) + 0.45 * np.sin(4 * np.pi * freq * t) + 0.18 * np.sin(6 * np.pi * freq * t)
        return x * edges(t, length, 0.02, 0.25) * (0.55 + 0.45 * np.exp(-t / 0.5))
    # Drums: the frequency is where the skin settles.
    if kind == "drum":
        t = times(1.3)
        phase = 2 * np.pi * np.cumsum(freq * (1 + 0.9 * np.exp(-t / 0.035))) / RATE
        skin = filtered(noise(seed, len(t)), "low", 900) * np.exp(-t / 0.025)
        return (np.sin(phase) * np.exp(-t / 0.28) + 0.35 * np.sin(1.59 * phase) * np.exp(-t / 0.12) + 0.5 * skin) * np.clip(t / 0.002, 0, 1)
    if kind == "rattle":
        t = times(0.18)
        return filtered(noise(seed, len(t)), "band", (3500, 9000)) * np.exp(-t / 0.035)
    if kind == "anvil":
        return struck(freq, 1.2, 0.22, ((1, 1), (1.51, 0.7), (2.32, 0.6), (3.7, 0.4), (5.2, 0.25)))
    raise ValueError(kind)


class Score:
    """Notes are written in beats and degrees of a mode."""

    def __init__(self, bpm, bars, tonic, mode, seed, tail=6.0, loop=False, home=(), end=None):
        self.beat, self.bars, self.tonic, self.mode, self.loop = 60 / bpm, bars, tonic, mode, loop
        self.length = round(bars * 4 * self.beat * RATE)
        self.size = self.length if loop else self.length + int(tail * RATE)
        # A closing tune comes to rest on the first chord, and so does the last bar.
        self.home, self.end = home, end
        self.parts = {}
        self.rng = np.random.default_rng(seed)

    def freq(self, degree, octave=0):
        turn, step = divmod(degree, 7)
        return round(self.tonic * 2 ** (octave + turn + MODES[self.mode][step] / 12), 3)

    def put(self, x, beat, gain, pan, wet, part):
        """`wet` is the share that goes to the reverb."""
        dry_bus, wet_bus = self.parts.setdefault(part, (np.zeros((self.size, 2)), np.zeros((self.size, 2))))
        at = int(round(beat * self.beat * RATE))
        if at < 0:
            at += self.length if self.loop else -at
        angle = (pan + 1) * np.pi / 4
        for ear, level in enumerate((np.cos(angle), np.sin(angle))):
            y = x[ear] if isinstance(x, tuple) else x
            y = y * gain * level
            if self.loop:
                index = (at + np.arange(len(y))) % self.length
                np.add.at(dry_bus[:, ear], index, y * (1 - wet))
                np.add.at(wet_bus[:, ear], index, y * wet)
            else:
                y = y[:self.size - at]
                dry_bus[at:at + len(y), ear] += y * (1 - wet)
                wet_bus[at:at + len(y), ear] += y * wet

    def play(self, kind, beat, degree, beats, gain, octave=0, pan=0.0, wet=0.35, part="low", human=0.012):
        f = self.freq(degree, octave)
        length = round(beats * self.beat, 3)
        wide = kind in ("pad", "strings", "choir")
        x = (note(kind, f, length, 0), note(kind, f, length, 1)) if wide else note(kind, f, length)
        late = 0 if self.loop else self.rng.normal(0, human) / self.beat
        self.put(x, max(0, beat + late), gain * self.rng.uniform(0.88, 1.0), pan, wet, part)

    def hit(self, kind, beat, freq, gain, pan=0.0, wet=0.2, part="low"):
        self.put(note(kind, freq, 0), beat, gain * self.rng.uniform(0.92, 1.0), pan, wet, part)

    def chord(self, bar, half=0):
        """Degrees of the chord of a half bar."""
        root = 0 if bar == self.end or (half and bar in self.home) else CHORDS[self.mode][bar % 4][half]
        return root, root + 2, root + 4

    def tune(self, kind, bar, lines, gain, **how):
        assert bar % 4 == 0, "the tunes are written over the four chords"
        for i, line in enumerate(lines):
            beat = (bar + i) * 4
            for degree, beats in line:
                if degree is not None:
                    self.play(kind, beat, degree, beats * 0.96, gain, **how)
                beat += beats

    def carpet(self, kind, first, last, gain, octave=-1, **how):
        """Held chords. A chord that goes on is not struck again."""
        halves = [(bar, half) for bar in range(first, last) for half in (0, 1)]
        i = 0
        while i < len(halves):
            j = i + 1
            while j < len(halves) and j - i < 2 and self.chord(*halves[j]) == self.chord(*halves[i]):
                j += 1
            for degree in self.chord(*halves[i]):
                # Close position: every voice stays within one octave.
                self.play(kind, halves[i][0] * 4 + halves[i][1] * 2, degree % 7, (j - i) * 2, gain, octave=octave, **how)
            i = j

    def ripple(self, kind, first, last, gain, shape, step=0.5, octave=0, rest=0.0, **how):
        """Broken chords. The shape indexes the notes of the chord, three to an octave."""
        n = 0
        for bar in range(first, last):
            for k in range(int(4 / step)):
                chord = self.chord(bar, int(k * step >= 2))
                turn, i = divmod(shape[n % len(shape)], 3)
                n += 1
                if self.rng.random() >= rest:
                    self.play(kind, bar * 4 + k * step, chord[i] + 7 * turn, 1, gain * (1.0 if k * step % 2 == 0 else 0.75), octave=octave,
                              pan=0.45 * np.sin(n * 1.7), **how)

    def ground(self, first, last, gain, octave=-2, kind="bass", **how):
        for bar in range(first, last):
            a, b = self.chord(bar)[0], self.chord(bar, 1)[0]
            spans = ((0, a, 4),) if a == b else ((0, a, 2), (2, b, 2))
            for at, root, beats in spans:
                self.play(kind, bar * 4 + at, root if root < 4 else root - 7, beats * 0.95, gain, octave=octave, wet=0.1, **how)

    def mixdown(self, room=2.4, wet=1.0, dark=3500):
        """The parts as stereo sound, all with the same gain."""
        n = int(room * 1.4 * RATE)
        t = np.arange(n) / RATE
        ears = []
        for ear in (0, 1):
            tail = filtered(noise(90 + ear, n), "band", (180, dark)) * np.exp(-6.9 * t / room) * np.clip(t / 0.02, 0, 1)
            ears.append(tail / np.sqrt((tail ** 2).sum()))
        out = {}
        for name, (dry_bus, wet_bus) in self.parts.items():
            sides = []
            for ear in (0, 1):
                echo = fftconvolve(wet_bus[:, ear], ears[ear])
                if self.loop:
                    # The tail of the end belongs to the start.
                    for start in range(self.length, len(echo), self.length):
                        piece = echo[start:start + self.length]
                        echo[:len(piece)] += piece
                sides.append(dry_bus[:, ear] + wet * echo[:self.size])
            out[name] = np.stack(sides, 1)
        return out


def surface(which):
    s = Score(80, 24, 146.83, "mixolydian", 10 + which, home=(11, 19) if which == 1 else (23,), end=23 if which == 1 else None)
    s.carpet("pad", 0, 24, 0.10, octave=0, wet=0.4)
    s.ground(2, 23, 0.16, octave=-1)
    if which == 1:
        s.ripple("harp", 0, 23, 0.16, (0, 1, 2, 3, 4, 3, 2, 1), octave=0)
        s.tune("flute", 4, THEME + CLOSE, 0.17, octave=1, pan=0.15, wet=0.45)
        s.tune("flute", 12, SECOND, 0.15, octave=1, pan=0.15, wet=0.45)
        s.tune("harp", 12, SECOND, 0.12, octave=2, pan=-0.3)
        s.tune("flute", 16, CLOSE, 0.17, octave=1, pan=0.15, wet=0.45)
    else:
        s.ripple("harp", 0, 24, 0.15, (0, 2, 3, 4, 5, 4, 3, 2), octave=0, rest=0.12)
        s.tune("strings", 4, SECOND + SECOND, 0.2, octave=1, wet=0.45)
        s.tune("flute", 12, THEME, 0.16, octave=1, pan=0.2, wet=0.45)
        s.tune("strings", 16, THEME, 0.2, octave=1, wet=0.45)
        s.tune("flute", 20, CLOSE, 0.16, octave=1, pan=0.2, wet=0.45)
    return s.mixdown(2.0, 0.8, 5000)


def roots(which):
    s = Score(72, 22, 110, "dorian", 20 + which, home=(11, 19) if which == 1 else (19,), end=20)
    s.carpet("strings", 2, 21, 0.055, octave=0, wet=0.4)
    s.ground(0, 21, 0.2, octave=0)
    if which == 1:
        s.ripple("wood", 0, 21, 0.2, (0, 2, 4, 3, 1, 3, 2, 4), octave=1, rest=0.22)
        s.tune("harp", 4, THEME + CLOSE, 0.24, octave=1, wet=0.4)
        s.tune("flute", 12, THEME, 0.13, octave=1, pan=-0.2, wet=0.5)
        s.tune("harp", 16, CLOSE, 0.22, octave=1, wet=0.4)
    else:
        s.ripple("wood", 0, 21, 0.19, (0, 3, 2, 4, 3, 5), step=1, octave=1, rest=0.1)
        s.ripple("harp", 6, 19, 0.09, (2, 4, 3, 5), octave=1, rest=0.3)
        s.tune("harp", 4, SECOND, 0.22, octave=1, wet=0.4)
        s.tune("flute", 8, SECOND, 0.13, octave=1, pan=-0.2, wet=0.5)
        s.tune("harp", 12, THEME + CLOSE, 0.22, octave=1, wet=0.4)
    for bar in range(2, 20, 2):
        s.hit("drum", bar * 4, 73, 0.16, wet=0.4)
    return s.mixdown(2.4, 0.9, 3500)


def stone(which):
    s = Score(58, 18, 87.31, "aeolian", 30 + which, tail=8, home=(11,) if which == 1 else (15,), end=16)
    s.carpet("pad", 0, 17, 0.13, octave=0, wet=0.5)
    s.ground(0, 17, 0.2, octave=0)
    if which == 1:
        s.tune("felt", 4, THEME + CLOSE, 0.3, octave=2, wet=0.55)
        s.ripple("felt", 2, 16, 0.12, (0, 2, 4, 2), step=1, octave=1, wet=0.5)
        s.tune("felt", 12, SECOND, 0.26, octave=2, wet=0.55)
        s.tune("choir", 12, THEME, 0.06, octave=1, wet=0.7)
    else:
        s.ripple("felt", 0, 16, 0.15, (3, 1, 2, 0), step=2, octave=1, wet=0.6)
        s.tune("strings", 4, THEME, 0.18, octave=1, wet=0.6)
        s.tune("felt", 8, SECOND, 0.28, octave=2, wet=0.6)
        s.tune("strings", 12, CLOSE, 0.18, octave=1, wet=0.6)
    return s.mixdown(4.2, 1.1, 2600)


def crystal(which):
    s = Score(66, 20, 98, "lydian", 40 + which, tail=8, end=18)
    s.carpet("pad", 0, 19, 0.10, octave=0, wet=0.5)
    s.carpet("choir", 8, 19, 0.03, octave=1, wet=0.7)
    s.ground(4, 19, 0.15, octave=0)
    if which == 1:
        s.ripple("glass", 0, 19, 0.085, (0, 2, 4, 5, 7, 5, 4, 2), octave=2, rest=0.15, wet=0.55)
        s.tune("harp", 4, THEME, 0.22, octave=2, wet=0.5)
        s.tune("glass", 8, THEME, 0.15, octave=3, wet=0.6)
        s.tune("harp", 12, SECOND, 0.2, octave=2, wet=0.5)
    else:
        s.ripple("glass", 0, 19, 0.1, (4, 3, 1, 5, 2, 0), step=1, octave=2, wet=0.6)
        s.ripple("harp", 4, 18, 0.09, (0, 1, 2, 3, 4, 3, 2, 1), step=0.5, octave=1, rest=0.1)
        s.tune("flute", 4, SECOND + SECOND, 0.14, octave=2, wet=0.6)
        s.tune("glass", 12, THEME, 0.15, octave=3, wet=0.6)
    return s.mixdown(4.5, 1.2, 6500)


def ember(which):
    s = Score(54, 16, 65.41, "phrygian", 50 + which, tail=8, home=(11,) if which == 1 else (), end=14)
    s.carpet("choir", 0, 15, 0.07, octave=1, wet=0.6)
    s.carpet("pad", 0, 15, 0.12, octave=0, wet=0.4)
    s.ground(0, 15, 0.26, octave=0)
    for bar in range(0, 15):
        # A slow heart.
        s.hit("drum", bar * 4, 49, 0.34, wet=0.35)
        s.hit("drum", bar * 4 + 0.6, 55, 0.2, wet=0.35)
        if bar % 4 == 3:
            s.hit("anvil", bar * 4 + 2, 415, 0.05, pan=0.5, wet=0.8)
    if which == 1:
        s.tune("strings", 4, THEME, 0.26, octave=1, wet=0.5)
        s.tune("horn", 8, CLOSE, 0.19, octave=1, wet=0.65)
    else:
        s.tune("felt", 0, SECOND, 0.36, octave=2, wet=0.6)
        s.tune("strings", 4, SECOND, 0.24, octave=1, wet=0.5)
        s.tune("horn", 8, THEME, 0.18, octave=1, wet=0.65)
    return s.mixdown(4.0, 1.1, 2600)


def menu():
    s = Score(74, 24, 110, "aeolian", 60, home=(11,), end=22)
    s.carpet("pad", 0, 23, 0.10, octave=0, wet=0.4)
    s.ripple("harp", 0, 23, 0.17, (0, 2, 3, 4, 5, 4, 3, 2), octave=0)
    s.ground(4, 23, 0.18, octave=0)
    s.tune("harp", 0, THEME[:2], 0.2, octave=2, wet=0.5)
    s.tune("horn", 4, THEME + CLOSE, 0.12, octave=1, wet=0.5)
    s.carpet("choir", 12, 20, 0.04, octave=1, wet=0.6)
    s.tune("flute", 12, SECOND, 0.14, octave=1, pan=0.2, wet=0.45)
    s.tune("horn", 16, THEME, 0.12, octave=1, wet=0.5)
    s.tune("strings", 16, THEME, 0.07, octave=2, wet=0.5)
    s.tune("flute", 20, THEME[:2], 0.12, octave=1, pan=0.2, wet=0.45)
    for bar in range(12, 20):
        s.hit("drum", bar * 4, 65, 0.22, wet=0.35)
    return s.mixdown(2.8, 0.9, 4200)


def siege():
    s = Score(120, 32, 73.42, "aeolian", 70, loop=True, home=(7, 15, 23))
    for bar in range(32):
        at = bar * 4
        for beat, freq, gain in ((0, 58, 0.5), (1.5, 78, 0.3), (3, 78, 0.36)):
            s.hit("drum", at + beat, freq, gain)
        if bar % 8 == 7:
            for k in range(4):
                s.hit("drum", at + 2 + k * 0.5, 92 - 8 * k, 0.3 + 0.08 * k, pan=0.3 - 0.2 * k)
        s.hit("anvil", at + 2, 523, 0.035 if bar % 2 else 0.05, pan=0.4, wet=0.5)
        for k in range(8):
            root, _, fifth = s.chord(bar, int(k >= 4))
            root, fifth = (root, fifth) if root < 5 else (root - 7, fifth - 7)
            s.play("short", at + k * 0.5, root if k % 4 != 3 else fifth, 0.5, 0.3 if k % 4 == 0 else 0.2, octave=0, pan=-0.25, wet=0.2)
        # The hot part: a driven rhythm, high strings and the theme on horns.
        for k in range(8):
            s.hit("rattle", at + k * 0.5, 100 + k, 0.09 if k % 2 else 0.05, pan=0.35, part="high")
        for beat in (0.5, 2, 2.5, 3.5):
            s.hit("drum", at + beat, 104, 0.24, pan=-0.35, part="high")
        for k in range(16):
            chord = s.chord(bar, int(k >= 8))
            s.play("short", at + k * 0.25, chord[(0, 1, 2, 1)[k % 4]] % 7, 0.25, 0.18 if k % 4 == 0 else 0.12, octave=2, pan=0.3, wet=0.25, part="high")
    s.ground(0, 32, 0.17, octave=0)
    s.carpet("strings", 0, 32, 0.05, octave=1, wet=0.35)
    for bar, lines in ((8, THEME), (12, CLOSE)):
        s.tune("strings", bar, lines, 0.18, octave=1, wet=0.35)
    for bar, lines in ((0, THEME), (4, CLOSE), (16, THEME), (20, CLOSE), (24, SECOND), (28, SECOND)):
        s.tune("horn", bar, lines, 0.13, octave=1, wet=0.4, part="high")
    s.carpet("choir", 16, 32, 0.045, octave=1, wet=0.5, part="high")
    return s.mixdown(1.7, 0.7, 4000)


def keeper():
    s = Score(150, 32, 65.41, "phrygian", 80, loop=True, home=(15, 31))
    for bar in range(32):
        at = bar * 4
        for beat, freq, gain in ((0, 52, 0.58), (1, 62, 0.33), (2.5, 62, 0.38), (3.5, 74, 0.3)):
            s.hit("drum", at + beat, freq, gain)
        for k in range(8):
            root = s.chord(bar, int(k >= 4))[0]
            root = root if root < 5 else root - 7
            s.play("short", at + k * 0.5, root + (1 if k == 6 else 0), 0.5, 0.32 if k in (0, 3, 6) else 0.2, octave=0, pan=-0.2, wet=0.2)
        s.hit("anvil", at, 392, 0.05, pan=0.45, wet=0.6)
        for k in range(8):
            s.hit("drum", at + k * 0.5, 118 if k % 2 else 96, 0.2 if k in (0, 3, 6) else 0.12, pan=0.4 - 0.1 * k, part="high")
            s.hit("rattle", at + k * 0.5, 120 + k, 0.08, pan=-0.35, part="high")
        for k in range(16):
            chord = s.chord(bar, int(k >= 8))
            s.play("short", at + k * 0.25, chord[(0, 2, 1, 2)[k % 4]] % 7, 0.25, 0.17 if k % 4 == 0 else 0.11, octave=2, pan=0.3, wet=0.25, part="high")
    s.ground(0, 32, 0.2, octave=0)
    s.carpet("choir", 0, 32, 0.055, octave=1, wet=0.5)
    for bar, lines in ((8, THEME), (12, CLOSE), (24, SECOND), (28, CLOSE)):
        s.tune("strings", bar, lines, 0.17, octave=1, wet=0.35)
    for bar, lines in ((0, THEME), (4, THEME), (8, THEME), (12, CLOSE), (16, SECOND), (20, SECOND), (24, THEME), (28, CLOSE)):
        s.tune("horn", bar, lines, 0.14, octave=1, wet=0.4, part="high")
        s.tune("horn", bar, lines, 0.09, octave=2, wet=0.4, part="high")
    return s.mixdown(2.0, 0.8, 3500)


def master(parts, loud, loop):
    """The same gain for all parts, set by all of them together, so that they still add up without clipping."""
    whole = sum(parts.values())
    if not loop:
        for x in parts.values():
            n = int(3 * RATE)
            x[-n:] *= (np.linspace(1, 0, n) ** 1.5)[:, None]
    gain = 10 ** (loud / 20) / np.sqrt((whole ** 2).mean())
    peak = np.abs(whole).max() * gain
    limit = 0.89
    for name, x in parts.items():
        x = x * gain
        if peak > limit:
            # Rounds off only what sticks out. The shape comes from the sum and is applied to every part alike.
            level = np.abs(whole * gain).max(1)
            soft = np.where(level > 0.6, 0.6 + (limit - 0.6) * np.tanh((level - 0.6) / (limit - 0.6)), level)
            x = x * (soft / np.maximum(level, 1e-9))[:, None]
        yield name, x


PIECES = {
    "menu": (menu, (), -21), "siege": (siege, (), -16), "keeper": (keeper, (), -15.5),
    **{f"{layer.__name__}_{n}": (layer, (n,), -23) for layer in (surface, roots, stone, crystal, ember) for n in (1, 2)},
}


def render(job):
    name, out = job
    make, which, loud = PIECES[name]
    loop = name in ("siege", "keeper")
    written = []
    for part, x in master(make(*which), loud, loop):
        path = out / f"{name}{'_high' if part == 'high' else ''}.ogg"
        # Without the switches every run would write another serial number into the file.
        subprocess.run(["ffmpeg", "-v", "error", "-y", "-f", "f32le", "-ar", str(RATE), "-ac", "2", "-i", "-", "-c:a", "libvorbis", "-q:a", "5",
                        "-fflags", "+bitexact", "-flags:a", "+bitexact", str(path)], input=x.astype("<f4").tobytes(), check=True)
        written.append(f"{path.name}: {len(x) / RATE:.1f} s, peak {np.abs(x).max():.2f}, level {20 * np.log10(np.sqrt((x ** 2).mean())):.1f} dB")
    return written


def main(out):
    out.mkdir(parents=True, exist_ok=True)
    with ProcessPoolExecutor(4) as pool:
        for lines in pool.map(render, [(name, out) for name in PIECES]):
            print("\n".join(lines))


if __name__ == "__main__":
    main(Path(sys.argv[1]))
