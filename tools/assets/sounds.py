"""Synthesises every sound effect and the ambient loops as WAV. Usage: sounds.py OUT_DIR"""
import sys
from pathlib import Path

import numpy as np
from scipy.io import wavfile
from scipy.signal import butter, sosfilt

RATE = 44100
rng = np.random.default_rng(404)


def t(seconds):
    return np.arange(int(seconds * RATE)) / RATE


def band(x, low, high):
    return sosfilt(butter(2, [low, high], "band", fs=RATE, output="sos"), x)


def low(x, cut):
    return sosfilt(butter(2, cut, "low", fs=RATE, output="sos"), x)


def hit(seconds, decay):
    time = t(seconds)
    return np.minimum(time / 0.002, 1) * np.exp(-time / decay)


def white(seconds):
    return rng.normal(0, 1, int(seconds * RATE))


def unit(x):
    return x / (np.abs(x).max() or 1)


def tone(freq, seconds, decay, partials=((1, 1.0),)):
    time = t(seconds)
    return sum(a * np.sin(2 * np.pi * freq * k * time) * np.exp(-time * k ** 0.5 / decay) for k, a in partials)


def mix(seconds, *parts):
    out = np.zeros(int(seconds * RATE))
    for start, x in parts:
        i = int(start * RATE)
        x = x[:len(out) - i]
        out[i:i + len(x)] += x
    return out


def grains(seconds, count, low_hz, high_hz, bias=2.0):
    """Loose debris: many tiny filtered clicks, denser at the start."""
    parts = []
    for _ in range(count):
        start = seconds * 0.85 * rng.random() ** bias
        centre = rng.uniform(low_hz, high_hz)
        parts.append((start, rng.uniform(0.2, 1) * unit(band(white(0.05), centre * 0.7, centre * 1.4)) * hit(0.05, 0.012)))
    return mix(seconds, *parts)


def dig(kind):
    v = rng.uniform(0.92, 1.08)
    if kind == "soft":
        return unit(low(white(0.22), 700 * v)) * hit(0.22, 0.05) + 0.4 * grains(0.22, 9, 500, 1600)
    if kind == "wood":
        return 0.8 * tone(210 * v, 0.25, 0.05, ((1, 1), (2.4, 0.5), (4.1, 0.2))) + 0.3 * unit(band(white(0.25), 700, 2500)) * hit(0.25, 0.02)
    if kind == "crystal":
        return 0.5 * tone(1480 * v, 0.6, 0.18, ((1, 1), (1.51, 0.6), (2.76, 0.35))) + 0.3 * unit(band(white(0.6), 3000, 8000)) * hit(0.6, 0.015)
    return (unit(band(white(0.25), 900 * v, 3200 * v)) * hit(0.25, 0.025) + 0.6 * tone(150 * v, 0.25, 0.04)
            + 0.35 * grains(0.25, 7, 1500, 4000))


def footstep(kind):
    v = rng.uniform(0.9, 1.1)
    cut = 500 if kind == "soft" else 1400
    return unit(low(white(0.16), cut * v)) * hit(0.16, 0.03) + 0.25 * grains(0.16, 5, cut, cut * 2.5)


def creak():
    """Timber and rock under load: a slow stick-slip rattle that rises in pitch."""
    time = t(1.3)
    rate = 28 + 45 * time + 8 * np.sin(2 * np.pi * 1.7 * time)
    pulses = (np.diff(np.floor(np.cumsum(rate) / RATE), prepend=0) > 0) * rng.uniform(0.5, 1, len(time))
    body = band(pulses, 260, 900) + 0.6 * band(pulses, 1200, 1900)
    return unit(body) * np.sin(np.pi * time / 1.3) ** 0.6


def collapse():
    rumble = unit(low(white(2.4), 130)) * np.minimum(t(2.4) / 0.05, 1) * np.exp(-t(2.4) / 0.8)
    return rumble + 0.7 * grains(2.4, 90, 250, 2200, 1.6)


def loop(x, fade=1.0):
    """Crossfades the tail into the head so the clip repeats without a click."""
    n = int(fade * RATE)
    w = np.sqrt(np.linspace(0, 1, n))
    head = x[:n] * w + x[-n:] * w[::-1]
    return np.concatenate([head, x[n:-n]])


def ambience(root, wind, drip, chord):
    seconds = 25
    time = t(seconds)
    swell = 0.6 + 0.4 * np.sin(2 * np.pi * time / 12 + rng.random() * 6)
    x = 0.5 * unit(band(white(seconds), *wind)) * swell
    for k, ratio in enumerate(chord):
        drift = 0.5 + 0.5 * np.sin(2 * np.pi * time / (6 + 2 * k) + k)
        x += 0.16 * np.sin(2 * np.pi * root * ratio * time + 0.4 * np.sin(2 * np.pi * 0.2 * time)) * drift
    drops = [(rng.uniform(1.5, seconds - 2), rng.uniform(0.1, 0.25) * tone(rng.uniform(700, 1500), 0.5, 0.07)) for _ in range(drip)]
    return loop(x + mix(seconds, *drops))


def fire():
    x = 0.35 * unit(band(white(6), 120, 700)) + 0.8 * mix(6, *[(rng.uniform(0, 5.8), rng.uniform(0.1, 0.6) * unit(band(white(0.03), 1500, 6000)) * hit(0.03, 0.005)) for _ in range(60)])
    return loop(x, 0.5)


def melody(notes, step, decay):
    parts = [(i * step, tone(f, 1.8, decay, ((1, 1), (2, 0.4), (3, 0.15)))) for i, f in enumerate(notes)]
    return mix(len(notes) * step + 1.8, *parts)


def growl(freq, seconds, bend=0.75):
    """A rough voice that drops in pitch."""
    time = t(seconds)
    phase = np.cumsum(freq * (1 + (bend - 1) * time / seconds) * (1 + 0.12 * np.sin(2 * np.pi * 31 * time))) / RATE
    return unit(low(np.sign(np.sin(2 * np.pi * phase)) + 0.4 * white(seconds)[:len(time)], 900)) * np.sin(np.pi * np.minimum(1, time / seconds)) ** 0.7


def horn(freq, seconds):
    time = t(seconds)
    swell = np.minimum(time / 0.35, 1) * np.minimum((seconds - time) / 0.5, 1)
    phase = 2 * np.pi * freq * (time + 0.0012 * np.sin(2 * np.pi * 5 * time) / 5)
    return unit(sum(np.sin(k * phase) * swell ** (0.6 + 0.4 * k) / k for k in range(1, 9)))


def chirp(start, end, seconds):
    time = t(seconds)
    freq = end + (start - end) * np.exp(-time * 9)
    phase = 2 * np.pi * np.cumsum(freq) / RATE
    return (np.sin(phase) + 0.4 * np.sin(2 * phase)) * hit(seconds, seconds / 4)


def skip_drums():
    """The drums of a fight are in music.py now. Uses up their share of chance, so that the sounds after them stay the same."""
    for _ in range(28):
        white(0.9)


def deep():
    """The deep turns over. Has its own chance, so that the other sounds stay as they are."""
    global rng
    before, rng = rng, np.random.default_rng(77)
    swell = np.sin(np.pi * np.minimum(t(6.0) / 6.0, 1)) ** 1.5
    stirs = ((0.8 * unit(low(white(6.0), 90)) + 0.5 * growl(41, 6.0, 1.12) + 0.35 * tone(55, 6.0, 9.0, ((1, 1), (1.06, 0.7), (1.5, 0.4)))) * swell
             + 0.3 * grains(6.0, 40, 200, 1200))
    opens = mix(3.0, (0, 0.6 * collapse()), (0.9, 0.5 * melody((330, 392, 587), 0.16, 0.7)))
    rng = before
    return stirs, opens


def main(out):
    out.mkdir(parents=True, exist_ok=True)

    def save(name, x, peak):
        x = unit(x - x.mean()) * peak
        wavfile.write(out / f"{name}.wav", RATE, (x * 32767).astype(np.int16))

    stirs, opens = deep()
    save("deep_stirs", stirs, 0.85)
    save("cave_opens", opens, 0.8)

    for kind in ("soft", "stone", "wood", "crystal"):
        for n in range(1, 5):
            save(f"dig_{kind}_{n}", dig(kind), 0.7)
    for kind in ("soft", "stone"):
        for n in range(1, 5):
            save(f"step_{kind}_{n}", footstep(kind), 0.35)
    save("break", unit(band(white(0.35), 300, 2500)) * hit(0.35, 0.05) + 0.6 * grains(0.35, 16, 600, 3000), 0.75)
    save("place", 0.8 * tone(130, 0.2, 0.04) + 0.4 * unit(low(white(0.2), 1200)) * hit(0.2, 0.02), 0.6)
    save("deny", tone(110, 0.2, 0.06, ((1, 1), (1.06, 0.8))), 0.4)
    save("craft", mix(0.9, (0, tone(520, 0.6, 0.12, ((1, 1), (2.7, 0.5)))), (0.16, tone(780, 0.7, 0.16, ((1, 1), (2.7, 0.5))))), 0.5)
    save("hurt", unit(low(white(0.3), 500)) * hit(0.3, 0.05) + 0.7 * tone(90, 0.3, 0.09), 0.7)
    save("lamp_low", mix(0.8, (0, tone(440, 0.4, 0.12)), (0.25, tone(330, 0.5, 0.16))), 0.35)
    for n in range(1, 4):
        save(f"creak_{n}", creak(), 0.55)
    for n in range(1, 3):
        save(f"collapse_{n}", collapse(), 0.9)
    save("torch_loop", fire(), 0.3)
    save("ambience_surface", ambience(110, (300, 1200), 0, (1, 1.5, 2.25)), 0.3)
    save("ambience_roots", ambience(82.4, (100, 500), 6, (1, 1.5, 1.78)), 0.3)
    save("ambience_stone", ambience(65.4, (70, 350), 10, (1, 1.19, 1.5)), 0.3)
    save("ambience_crystal", ambience(98, (400, 1600), 14, (1, 1.5, 2.83, 4.5)), 0.3)
    save("ambience_ember", ambience(49, (40, 220), 0, (1, 1.06, 1.41)), 0.35)
    save("win", melody((261.6, 329.6, 392, 523.3, 659.3), 0.18, 0.6), 0.6)
    save("lose", melody((220, 196, 164.8, 110), 0.35, 0.6), 0.55)

    # Siege.
    for n in range(1, 4):
        save(f"swing_{n}", unit(band(white(0.28), 500, 2600)) * np.sin(np.pi * t(0.28) / 0.28) ** 3, 0.4)
        v = rng.uniform(0.85, 1.15)
        save(f"enemy_hurt_{n}", growl(150 * v, 0.28) + 0.6 * unit(low(white(0.28), 900)) * hit(0.28, 0.03), 0.65)
        save(f"enemy_die_{n}", growl(120 * v, 0.7, 0.45) + 0.4 * grains(0.7, 20, 400, 2000), 0.65)
    save("enemy_strike", unit(low(white(0.3), 900)) * hit(0.3, 0.04) + 0.5 * growl(190, 0.3), 0.7)
    save("spit", unit(band(white(0.35), 300, 1500)) * hit(0.35, 0.09) + 0.4 * growl(260, 0.35, 0.5), 0.5)
    save("hearth_hurt", 0.9 * tone(146, 1.2, 0.35, ((1, 1), (2.76, 0.6), (5.4, 0.25))) + 0.4 * unit(low(white(1.2), 1500)) * hit(1.2, 0.03), 0.7)
    save("slam", unit(low(white(1.1), 180)) * hit(1.1, 0.22) + 0.8 * tone(55, 1.1, 0.25) + 0.4 * grains(1.1, 40, 300, 2200), 0.9)
    save("horn", horn(196, 2.6), 0.6)
    save("recall", mix(1.4, (0, tone(392, 1.2, 0.35, ((1, 1), (2, 0.3)))), (0.12, tone(587, 1.2, 0.4, ((1, 1), (2, 0.3))))), 0.5)
    save("siege_begins", mix(4.2, (0, horn(98, 2.2)), (1.7, 1.2 * horn(116.5, 2.4))), 0.8)
    save("siege_ends", melody((196, 261.6, 329.6, 392), 0.2, 0.6), 0.55)
    skip_drums()

    # Bow and staff.
    for n in range(1, 3):
        v = rng.uniform(0.94, 1.06)
        save(f"bow_{n}", 0.7 * tone(170 * v, 0.35, 0.05, ((1, 1), (2.1, 0.5), (3.3, 0.3))) + 0.5 * unit(band(white(0.35), 900, 4000)) * hit(0.35, 0.05), 0.5)
        save(f"cast_{n}", chirp(900 * v, 320 * v, 0.4) + 0.25 * unit(band(white(0.4), 2500, 7000)) * hit(0.4, 0.08), 0.45)
        save(f"bolt_hit_{n}", chirp(420 * v, 120 * v, 0.4) + 0.5 * unit(band(white(0.4), 800, 5000)) * hit(0.4, 0.05), 0.5)
        save(f"arrow_hit_{n}", 0.8 * tone(240 * v, 0.2, 0.025) + 0.5 * unit(band(white(0.2), 1200, 4000)) * hit(0.2, 0.012), 0.45)
    save("blast", unit(low(white(1.2), 320)) * hit(1.2, 0.2) + 0.7 * tone(70, 1.2, 0.2) + 0.35 * grains(1.2, 40, 800, 4000), 0.85)
    save("frost", mix(1.6, *[(i * 0.05, 0.5 * tone(1200 + 260 * i, 1.2, 0.22, ((1, 1), (1.51, 0.5)))) for i in range(6)])
         + 0.35 * unit(band(white(1.6), 3000, 9000)) * hit(1.6, 0.3), 0.55)
    save("perk", melody((392, 523.3, 784), 0.1, 0.4), 0.5)

    # The Keeper.
    save("keeper_wakes", mix(3.6, (0, 0.8 * collapse()), (0.7, 1.1 * growl(62, 2.6, 0.7))), 0.9)
    save("keeper_roars", growl(78, 1.7, 0.6) + 0.4 * unit(low(white(1.7), 300)) * hit(1.7, 0.5), 0.85)
    for n in range(1, 3):
        save(f"keeper_warns_{n}", growl(rng.uniform(88, 104), 0.7, 1.35), 0.6)
    save("keeper_dies", mix(4.6, (0, growl(84, 2.4, 0.35)), (1.2, collapse()), (2.0, 0.6 * collapse())), 0.9)
    skip_drums()


    # The sapper and the shop between runs.
    for n in range(1, 3):
        save(f"bomb_{n}", unit(low(white(0.8), 420)) * hit(0.8, 0.12) + 0.6 * tone(rng.uniform(78, 92), 0.8, 0.13) + 0.3 * grains(0.8, 24, 800, 4000), 0.7)
    save("charge", mix(2.2, (0, unit(low(white(1.4), 260)) * hit(1.4, 0.26) + 0.8 * tone(48, 1.4, 0.3)), (0.15, 0.7 * collapse())), 0.95)
    save("unlock", mix(1.6, (0, tone(523, 1.2, 0.25, ((1, 1), (2.7, 0.4)))), (0.1, tone(784, 1.2, 0.3, ((1, 1), (2.7, 0.4)))), (0.2, tone(1047, 1.3, 0.35, ((1, 1), (2.7, 0.3))))), 0.5)


    # Meetings in the mine.
    save("site_gnome", mix(2.2, *[(at, tone(310, 0.3, 0.05, ((1, 1), (2.4, 0.6), (4.1, 0.3))) + 0.4 * unit(band(white(0.3), 800, 3000)) * hit(0.3, 0.015)) for at in (0, 0.3, 0.6, 1.3, 1.6, 1.9)]), 0.6)
    save("site_trader", mix(2.0, *[(at, level * tone(f, 1.2, 0.25, ((1, 1), (2.76, 0.5), (5.4, 0.2)))) for at, f, level in ((0, 1318, 1), (0.16, 1568, 0.8), (0.5, 1318, 0.7), (0.62, 1760, 0.6))]), 0.45)
    save("site_chest", unit(band(white(2.6), 500, 2200)) * np.sin(np.pi * t(2.6) / 2.6) ** 2 * (0.5 + 0.5 * np.sin(2 * np.pi * 3.1 * t(2.6))) + 0.4 * tone(73, 2.6, 0.9, ((1, 1), (1.06, 0.8))), 0.5)
    save("ambush", mix(2.0, (0, 0.8 * growl(70, 1.6, 0.6)), (0, 0.7 * tone(87, 2.0, 0.6, ((1, 1), (1.06, 0.8), (1.5, 0.5))))), 0.8)
    save("coins", mix(0.9, *[(i * 0.07, tone(rng.uniform(1900, 3100), 0.4, 0.06, ((1, 1), (1.6, 0.6)))) for i in range(6)]), 0.4)


    # Traps.
    for n in range(1, 3):
        save(f"spikes_{n}", tone(rng.uniform(1500, 1900), 0.3, 0.05, ((1, 1), (2.3, 0.6), (3.9, 0.3))) + 0.7 * unit(band(white(0.3), 600, 3500)) * hit(0.3, 0.02), 0.45)
    save("fuse", unit(band(white(0.6), 3000, 9000)) * np.minimum(1, t(0.6) / 0.05) * (0.7 + 0.3 * np.sin(2 * np.pi * 23 * t(0.6))), 0.45)


    # Flyers and blasters. Lower than a real bat, so it is heard over a fight without hurting the ears.
    for n in range(1, 3):
        v = rng.uniform(0.92, 1.08)
        save(f"flyer_{n}", chirp(1500 * v, 620 * v, 0.5) * (0.65 + 0.35 * np.sin(2 * np.pi * 34 * t(0.5))) + 0.35 * unit(band(white(0.5), 300, 1400)) * hit(0.5, 0.12), 0.5)
    save("blaster", unit(band(white(1.1), 2500, 8500)) * np.minimum(1, t(1.1) / 0.05) * (0.6 + 0.4 * t(1.1) / 1.1) + 0.3 * chirp(500, 1500, 1.1), 0.6)


    # Weather and night.
    save("rain_loop", loop(0.6 * unit(band(white(9), 700, 7000)) + 0.35 * unit(low(white(9), 380)) + 0.5 * mix(9, *[(rng.uniform(0, 8.8), rng.uniform(0.1, 0.5) * tone(rng.uniform(900, 2600), 0.08, 0.012)) for _ in range(260)]), 1.0), 0.4)
    save("douse", unit(band(white(0.9), 2000, 8000)) * hit(0.9, 0.22), 0.4)
    save("shade", mix(2.0, (0, 0.6 * growl(118, 1.7, 1.3)), (0, 0.5 * unit(band(white(2.0), 500, 1600)) * np.sin(np.pi * t(2.0) / 2.0) ** 2)), 0.55)
    save("shade_dies", mix(1.5, (0, unit(band(white(1.4), 900, 4500)) * hit(1.4, 0.35)), (0, 0.6 * chirp(520, 130, 1.0))), 0.5)


    # A pot on the fire.
    save("stew", mix(1.6, (0, 0.5 * unit(low(white(1.6), 500)) * np.sin(np.pi * t(1.6) / 1.6)), *[(rng.uniform(0, 1.3), chirp(rng.uniform(260, 420), rng.uniform(500, 800), 0.14)) for _ in range(12)]), 0.4)


    # Water and gas. A stream is a rush with many small drops in it.
    def gurgle(seconds, count, lo, hi, long=0.09):
        return mix(seconds, *[(rng.uniform(0, seconds - long * 1.5), rng.uniform(0.2, 1) * chirp(f := rng.uniform(lo, hi), f * rng.uniform(1.3, 2), long)) for _ in range(count)])

    save("water_loop", loop(0.55 * unit(band(white(7), 350, 3200)) + 0.35 * unit(low(white(7), 260)) + 0.45 * unit(gurgle(7, 170, 260, 900)), 1.0), 0.45)
    save("water_behind", unit(low(0.6 * unit(band(white(2.8), 120, 520)) + 0.7 * unit(gurgle(2.8, 42, 130, 380, 0.14)), 700)) * np.sin(np.pi * t(2.8) / 2.8) ** 0.7, 0.5)
    save("splash", unit(band(white(1.0), 400, 5200)) * hit(1.0, 0.16) + 0.6 * unit(low(white(1.0), 300)) * hit(1.0, 0.1) + 0.4 * unit(gurgle(1.0, 16, 300, 900)) * np.exp(-t(1.0) / 0.5), 0.55)
    for n in range(1, 4):
        swell = np.sin(np.pi * np.minimum(1, t(0.45) / 0.45)) ** 1.5
        save(f"wade_{n}", unit(band(white(0.45), 300 * rng.uniform(0.9, 1.2), 2600)) * swell + 0.4 * unit(gurgle(0.45, 6, 300, 800)) * swell, 0.4)
    save("gasp", mix(0.9, (0, unit(band(white(0.5), 700, 3800)) * np.sin(np.pi * t(0.5) / 0.5) ** 2), (0.05, 0.4 * unit(gurgle(0.6, 8, 500, 1200)))), 0.35)
    save("gas_hiss", unit(band(white(2.6), 2600, 7000)) * np.sin(np.pi * t(2.6) / 2.6) ** 0.8 * (0.75 + 0.25 * np.sin(2 * np.pi * 1.7 * t(2.6))), 0.22)
    save("lamp_blue", unit(low(white(1.4), 420)) * (0.5 + 0.5 * np.sin(2 * np.pi * (9 + 6 * t(1.4)) * t(1.4))) * np.sin(np.pi * t(1.4) / 1.4) + 0.35 * tone(196, 1.4, 0.6, ((1, 1), (1.06, 0.8))), 0.55)
    save("gas_burns", mix(2.6, (0, unit(low(white(2.4), 520)) * np.minimum(1, t(2.4) / 0.06) * hit(2.4, 0.55)), (0.05, 0.4 * unit(band(white(2.2), 700, 4200)) * hit(2.2, 0.35))), 0.85)
    beat = 4 / 6
    save("pump_loop", loop(mix(5, *[(k * beat, 0.8 * tone(64, 0.5, 0.09) + 0.35 * tone(410, 0.5, 0.03, ((1, 1), (2.7, 0.5)))) for k in range(7)],
        *[(k * beat + 0.2, 0.35 * unit(band(white(0.4), 500, 2600)) * np.sin(np.pi * t(0.4) / 0.4)) for k in range(7)], *[(k * beat + 0.25, 0.3 * unit(gurgle(0.4, 5, 240, 600))) for k in range(6)]), 1.0), 0.5)


    # The horde that learns: shields and scouts.
    for n in range(1, 4):
        v = rng.uniform(0.92, 1.1)
        save(f"shield_hit_{n}", 0.7 * tone(330 * v, 0.5, 0.07, ((1, 1), (2.76, 0.6), (5.4, 0.3))) + 0.8 * tone(150 * v, 0.5, 0.05, ((1, 1), (2.4, 0.5))) + 0.4 * unit(band(white(0.5), 1200, 5000)) * hit(0.5, 0.012), 0.6)
    save("shield_breaks", mix(0.9, (0, unit(band(white(0.5), 300, 3000)) * hit(0.5, 0.05)), (0, 0.7 * tone(120, 0.6, 0.08, ((1, 1), (2.4, 0.6)))), (0.05, 0.7 * grains(0.8, 26, 500, 3200)), (0.03, 0.4 * tone(700, 0.7, 0.12, ((1, 1), (2.76, 0.6))))), 0.7)
    save("scout", mix(1.5, *[(at, level * chirp(f, f * 1.5, 0.11) * hit(0.11, 0.06)) for at, f, level in ((0, 620, 1), (0.13, 760, 0.8), (0.26, 620, 0.9), (0.62, 700, 0.7), (0.75, 900, 0.8))]), 0.4)
    save("scout_flees", mix(1.0, *[(i * 0.09, chirp(900 - 50 * i, 1500 - 90 * i, 0.09) * hit(0.09, 0.05)) for i in range(7)]), 0.4)


    # Machines.
    def squeak(seconds, lo, hi, trill):
        x = t(seconds)
        return np.sin(2 * np.pi * np.cumsum(lo + (hi - lo) * x / seconds + 40 * np.sin(2 * np.pi * trill * x)) / RATE) * np.sin(np.pi * x / seconds) ** 1.5

    clunk = lambda f, seconds=0.4: 0.8 * tone(f, seconds, 0.05, ((1, 1), (2.3, 0.5), (3.9, 0.3))) + 0.4 * unit(band(white(seconds), 300, 2600)) * hit(seconds, 0.02)
    save("door_open", mix(0.9, (0, 0.5 * clunk(210)), (0.06, 0.22 * squeak(0.55, 340, 520, 23)), (0.5, clunk(120))), 0.55)
    save("door_close", mix(0.8, (0, 0.18 * squeak(0.3, 480, 330, 21)), (0.24, clunk(96, 0.5)), (0.3, 0.5 * clunk(230))), 0.6)
    save("hatch_open", mix(0.9, (0, 0.6 * clunk(260)), (0.18, clunk(105, 0.5)), (0.24, 0.6 * clunk(125))), 0.6)
    save("hatch_close", mix(0.6, (0, clunk(135)), (0.05, 0.6 * clunk(180))), 0.5)
    save("lever", mix(0.5, (0, 0.5 * clunk(420, 0.2)), (0.11, clunk(190)), (0.12, 0.4 * tone(1250, 0.3, 0.05, ((1, 1), (2.7, 0.5))))), 0.5)
    save("plate", mix(0.35, (0, clunk(150, 0.3)), (0.03, 0.35 * unit(band(white(0.2), 600, 2400)) * hit(0.2, 0.04))), 0.45)
    save("spikes_up", mix(0.6, (0, 0.8 * unit(band(white(0.3), 1800, 7000)) * hit(0.3, 0.04)), (0.02, 0.6 * tone(880, 0.5, 0.1, ((1, 1), (2.76, 0.7), (5.4, 0.4)))), (0, clunk(140))), 0.6)
    save("cart_put", mix(0.6, (0, clunk(170)), (0.05, 0.4 * tone(620, 0.5, 0.12, ((1, 1), (2.76, 0.6)))), (0.12, 0.6 * clunk(200))), 0.5)
    save("cart_stop", mix(0.6, (0, clunk(120, 0.5)), (0, 0.5 * tone(480, 0.5, 0.1, ((1, 1), (2.76, 0.7), (5.4, 0.3))))), 0.55)
    for n in range(1, 3):
        v = rng.uniform(0.92, 1.1)
        save(f"cart_hit_{n}", mix(0.7, (0, 1.1 * clunk(92 * v, 0.5)), (0.01, 0.5 * tone(390 * v, 0.6, 0.12, ((1, 1), (2.76, 0.6)))), (0, 0.7 * unit(low(white(0.5), 420)) * hit(0.5, 0.07))), 0.8)
    joints = [(k * 0.4 + shift, level * (0.7 * tone(150, 0.2, 0.03, ((1, 1), (2.4, 0.5))) + 0.4 * unit(band(white(0.2), 700, 3200)) * hit(0.2, 0.012))) for k in range(12) for shift, level in ((0, 0.8), (0.09, 0.55))]
    save("cart_loop", loop(0.5 * unit(band(white(5), 90, 520)) * (0.8 + 0.2 * np.sin(2 * np.pi * 5 * t(5))) + 0.14 * unit(band(white(5), 1800, 4200)) + mix(5, *joints), 0.6), 0.5)

    # Lands of the endless world: each has a voice of its own.
    def voices(name, root, wind, drip, chord, calls, peak=0.3):
        """calls: how many, and what makes one of them."""
        many, call = calls
        seconds = 25
        x = ambience(root, wind, drip, chord)
        here = mix(seconds, *[(rng.uniform(0.3, seconds - 4), rng.uniform(0.25, 0.7) * call()) for _ in range(many)])
        save(f"ambience_{name}", x + 0.55 * here[:len(x)], peak)

    def bird():
        v, notes = rng.uniform(1900, 3400), int(rng.integers(2, 6))
        return mix(1.4, *[(k * rng.uniform(0.1, 0.18), 0.5 * chirp(v * rng.uniform(1.1, 1.5), v * rng.uniform(0.85, 1.1), 0.13)) for k in range(notes)])

    def cricket():
        x = t(1.1)
        return 0.28 * np.sin(2 * np.pi * rng.uniform(3900, 4500) * x) * np.clip(np.sin(2 * np.pi * 27 * x), 0, 1) ** 2 * np.sin(np.pi * x / 1.1)

    def croak():
        x, v = t(0.5), rng.uniform(150, 230)
        return 0.6 * unit(band(np.sign(np.sin(2 * np.pi * v * x)), 300, 1500)) * np.clip(np.sin(2 * np.pi * 21 * x), 0, 1) * np.sin(np.pi * x / 0.5)

    def bell(low_hz, high_hz, decay):
        return lambda: 0.4 * tone(rng.uniform(low_hz, high_hz), 3, decay, ((1, 1), (2.01, 0.35), (2.76, 0.2)))

    def gust():
        x = t(3.5)
        return 0.9 * unit(band(white(3.5), 350, 1300)) * np.sin(np.pi * x / 3.5) ** 2

    def boil():
        return mix(1.2, *[(rng.uniform(0, 0.9), rng.uniform(0.3, 1) * chirp(rng.uniform(90, 150), rng.uniform(160, 300), 0.16)) for _ in range(5)])

    voices("meadow", 110, (300, 1200), 0, (1, 1.5, 2.25), (16, bird))
    voices("night", 98, (200, 900), 0, (1, 1.5, 1.78), (26, cricket), 0.26)
    voices("dunes", 82.4, (250, 1100), 0, (1, 1.5), (7, gust), 0.32)
    voices("swamp", 87.3, (150, 700), 9, (1, 1.19, 1.5), (18, croak))
    voices("garden", 98, (150, 700), 12, (1, 1.25, 1.5, 2), (12, cricket))
    voices("grotto", 73.4, (120, 600), 26, (1, 1.5, 2, 2.67), (6, bell(400, 900, 0.7)))
    voices("mushroom", 82.4, (90, 420), 5, (1, 1.33, 1.78, 2.67), (11, bell(260, 620, 0.9)))
    voices("geode", 110, (900, 2600), 3, (1, 1.5, 2.25, 3), (16, bell(1100, 2600, 0.9)))
    voices("ice", 92.5, (500, 2200), 6, (1, 1.5, 2.67), (9, bell(1700, 3300, 0.5)))
    voices("embers", 49, (40, 260), 0, (1, 1.06, 1.41), (14, boil), 0.36)
    for n in range(1, 4):
        v = rng.uniform(0.85, 1.25)
        save(f"animal_hurt_{n}", 0.7 * chirp(1500 * v, 620 * v, 0.24) + 0.5 * unit(low(white(0.24), 900)) * hit(0.24, 0.03), 0.5)

    # The enemies of the lands: what each says when it has noticed someone, and what their tricks sound like.
    def rattle(seconds, f, each):
        return mix(seconds, *[(i * each, (0.5 + 0.5 * rng.random()) * unit(band(white(0.03), f * 0.7, f * 1.5)) * hit(0.03, 0.008)) for i in range(int((seconds - 0.05) / each))])

    swell = lambda seconds: np.sin(np.pi * t(seconds) / seconds)
    save("wake_boar", mix(1.1, (0, growl(120, 0.5, 0.7)), (0.35, 0.8 * growl(165, 0.6, 0.9)), (0, 0.5 * unit(band(white(0.4), 200, 900)) * hit(0.4, 0.12))), 0.6)
    save("wake_stump", mix(1.4, (0, 0.8 * chirp(130, 70, 1.2) * (0.6 + 0.4 * np.sin(2 * np.pi * 21 * t(1.2)))), (0.1, 0.8 * rattle(1.1, 700, 0.06)), (0.3, 0.6 * tone(95, 0.9, 0.12, ((1, 1), (2.4, 0.6))))), 0.6)
    save("wake_hornet", chirp(190, 250, 0.9) * (0.6 + 0.4 * np.sin(2 * np.pi * 118 * t(0.9))) * swell(0.9) + 0.25 * unit(band(white(0.9), 1500, 5000)) * swell(0.9), 0.4)
    howl = np.concatenate([np.linspace(330, 560, int(0.5 * RATE)), np.full(int(0.7 * RATE), 560.0), np.linspace(560, 380, int(0.7 * RATE))])
    save("wake_wolf", sum(a * np.sin(2 * np.pi * np.cumsum(howl * k + 5 * np.sin(2 * np.pi * 5 * np.arange(len(howl)) / RATE)) / RATE) for k, a in ((1, 1), (2, 0.35), (3, 0.12))) * np.sin(np.pi * np.arange(len(howl)) / len(howl)) ** 0.7, 0.42)
    save("wake_golem", mix(1.6, (0, unit(low(white(1.5), 260)) * swell(1.5)), (0, 0.9 * grains(1.5, 50, 300, 2000, 1.0)), (0.2, 0.6 * growl(58, 1.3, 1.0))), 0.7)
    save("wake_scorpion", mix(1.0, (0, unit(band(white(0.6), 900, 4500)) * hit(0.6, 0.16)), (0.1, 0.9 * rattle(0.85, 3600, 0.035))), 0.5)
    save("wake_bogling", mix(1.0, (0, chirp(180, 105, 0.4) * (0.5 + 0.5 * np.sign(np.sin(2 * np.pi * 27 * t(0.4))))), (0.45, 1.1 * chirp(200, 95, 0.5) * (0.5 + 0.5 * np.sign(np.sin(2 * np.pi * 24 * t(0.5)))))), 0.45)
    save("wake_snapper", mix(0.9, (0, 0.6 * unit(band(white(0.6), 600, 3200)) * swell(0.6)), (0.5, 0.9 * tone(420, 0.35, 0.03, ((1, 1), (2.7, 0.6)))), (0.62, tone(360, 0.28, 0.03, ((1, 1), (2.7, 0.6))))), 0.5)
    save("wake_shellback", mix(0.9, *[(at, tone(f, 0.25, 0.03, ((1, 1), (2.4, 0.6), (4.3, 0.3)))) for at, f in ((0, 620), (0.1, 540), (0.32, 660), (0.42, 560), (0.52, 600))]), 0.45)
    save("wake_sporeling", mix(1.0, (0, chirp(260, 420, 0.35) * swell(0.35)), (0.4, chirp(330, 210, 0.5) * swell(0.5)), (0, 0.3 * unit(band(white(1.0), 800, 2500)) * swell(1.0))), 0.4)
    save("wake_shardling", mix(1.3, *[(i * 0.09, tone(f, 0.9, 0.22, ((1, 1), (1.51, 0.5), (2.76, 0.3)))) for i, f in enumerate((1180, 1420, 1330, 1770))]), 0.4)
    save("wake_frostling", mix(1.5, (0, 0.6 * unit(band(white(1.4), 1800, 7000)) * swell(1.4)), (0.1, 0.7 * chirp(900, 620, 1.1) * swell(1.1)), (0.3, 0.4 * tone(2100, 0.9, 0.2, ((1, 1), (1.4, 0.5))))), 0.4)
    save("wake_emberling", mix(1.0, (0, unit(low(white(0.8), 900)) * hit(0.8, 0.25)), (0, 0.6 * growl(150, 0.7, 0.8)), (0.1, 0.5 * grains(0.8, 30, 1500, 6000, 1.0))), 0.55)
    save("tongue", mix(0.6, (0, chirp(300, 1100, 0.16)), (0.13, 0.9 * unit(low(white(0.35), 900)) * hit(0.35, 0.05)), (0.14, 0.6 * chirp(700, 200, 0.3))), 0.5)
    save("spores", mix(1.1, (0, unit(band(white(1.0), 300, 2200)) * hit(1.0, 0.22)), (0, 0.7 * tone(90, 0.4, 0.06)), (0.1, 0.25 * tone(880, 0.9, 0.3, ((1, 1), (1.5, 0.5))))), 0.5)
    save("shards", mix(1.2, *[(rng.uniform(0, 0.5), rng.uniform(0.3, 1) * tone(rng.uniform(1300, 3600), 0.6, 0.12, ((1, 1), (1.51, 0.5)))) for _ in range(16)], (0, 0.8 * unit(band(white(0.5), 2500, 9000)) * hit(0.5, 0.06))), 0.5)
    for n in range(1, 4):
        v = rng.uniform(0.92, 1.1)
        save(f"shell_hit_{n}", 0.8 * tone(520 * v, 0.4, 0.05, ((1, 1), (2.6, 0.6), (4.9, 0.3))) + 0.5 * unit(band(white(0.4), 2000, 7000)) * hit(0.4, 0.01), 0.5)
    save("site_altar", sum(a * np.sin(2 * np.pi * f * t(2.8) + 0.5 * np.sin(2 * np.pi * 0.9 * t(2.8))) for f, a in ((196, 1), (293.7, 0.7), (392, 0.4), (587.3, 0.25))) * np.sin(np.pi * t(2.8) / 2.8) ** 2, 0.4)
    save("ruin", mix(2.6, *[(at, level * tone(f, 1.8, 0.45, ((1, 1), (2.0, 0.3), (3.0, 0.12)))) for at, f, level in ((0, 220, 1), (0.02, 330, 0.7), (0.45, 293.7, 0.8), (0.47, 440, 0.7))]), 0.42)
    save("map", mix(0.9, (0, 0.8 * grains(0.5, 60, 1800, 6000, 1.0)), (0.35, 0.7 * tone(784, 0.5, 0.12, ((1, 1), (2, 0.3)))), (0.45, 0.7 * tone(1175, 0.45, 0.14, ((1, 1), (2, 0.3))))), 0.45)
    save("relic", mix(3.0, *[(i * 0.11, (0.6 + 0.08 * i) * tone(f, 2.0, 0.4, ((1, 1), (2, 0.4), (3.01, 0.2)))) for i, f in enumerate((293.7, 440, 587.3, 740, 880, 1174.7))], (0, 0.5 * unit(band(white(1.4), 2500, 9000)) * np.sin(np.pi * t(1.4) / 1.4))), 0.5)

    for n in range(1, 5):
        v = rng.uniform(0.9, 1.12)
        save(f"dig_metal_{n}", 0.7 * tone(610 * v, 0.35, 0.06, ((1, 1), (2.76, 0.6), (5.4, 0.35))) + 0.6 * unit(band(white(0.35), 1500, 6500)) * hit(0.35, 0.012), 0.55)

    # What the player's own person says when hurt, when jumping, and to be friendly.
    def say(f, bend, vowels, seconds, throat=1.0, breath=0.06, rough=0.0):
        """Sings from one vowel to the other. The pitch is given by a few points along the way."""
        time = t(seconds)
        at = np.linspace(0, 1, len(time))
        pitch = f * np.interp(at, np.linspace(0, 1, len(bend)), bend) * (1 + 0.012 * np.sin(2 * np.pi * 6 * time) + rough * np.interp(time, np.arange(0, seconds + 0.02, 0.011), rng.normal(0, 1, len(np.arange(0, seconds + 0.02, 0.011)))))
        phase = np.cumsum(pitch) / RATE
        source = low(2 * (phase % 1) - 1, 5200) + breath * white(seconds)
        out = np.zeros(len(time))
        shapes = dict(a=(760, 1250, 2600), o=(480, 850, 2500), u=(320, 700, 2300), e=(520, 1850, 2550), i=(300, 2250, 3000), m=(260, 900, 2200))
        for n, vowel in enumerate(vowels):
            near = np.clip(1 - np.abs(at * (len(vowels) - 1) - n), 0, 1)
            for k, formant in enumerate(shapes[vowel]):
                centre = min(formant * throat, 9000)
                out += near * band(source, centre * 0.86, centre * 1.16) * (1, 0.7, 0.4)[k]
        return unit(out) * np.minimum(time / 0.018, 1) * np.minimum((seconds - time) / 0.07, 1)

    def person(number, f, throat, change=lambda x: x, breath=0.06, rough=0.0, slow=1.0):
        save(f"voice_{number}_hurt", change(say(f, (1.35, 1.2, 0.85), "ao", 0.27 * slow, throat, breath * 1.6, rough)), 0.5)
        save(f"voice_{number}_hop", change(say(f, (1.0, 1.3), "ua", 0.15 * slow, throat, breath, rough)), 0.4)
        save(f"voice_{number}_hi", change(say(f, (1.0, 1.4, 1.15), "eei", 0.36 * slow, throat, breath, rough)), 0.45)

    def tin(x):
        time = np.arange(len(x)) / RATE
        return unit(np.round(unit(x) * 7) / 7 * (0.55 + 0.45 * np.sign(np.sin(2 * np.pi * 62 * time))))

    def barrel(x):
        out = low(x, 900)
        for wait, much in ((0.011, 0.6), (0.023, 0.45), (0.041, 0.3)):
            late = np.zeros(len(x))
            late[int(wait * RATE):] = out[:len(x) - int(wait * RATE)]
            out = out + much * late
        return unit(out)

    person(0, 132, 1.0)
    person(1, 82, 0.86, rough=0.01)
    person(2, 215, 1.14)
    person(3, 390, 1.42)
    person(4, 120, 0.95, barrel)
    person(5, 110, 1.0, tin, breath=0.0)
    for what, bend, seconds in (("hurt", (1.5, 1.7, 0.9), 0.3), ("hop", (1.0, 1.4), 0.17), ("hi", (0.8, 1.35, 1.25, 0.75), 0.62)):
        save(f"voice_6_{what}", say(560, bend, "iaou" if what == "hi" else "ia", seconds, 1.5, 0.03), 0.42)
    person(7, 74, 0.9, breath=0.5, rough=0.06, slow=2.1)
    for what, notes in (("hurt", ((0, 2900, 1500, 0.12), (0.1, 2500, 1300, 0.12))), ("hop", ((0, 1900, 2900, 0.1),)), ("hi", ((0, 1800, 2600, 0.09), (0.12, 2700, 2100, 0.1), (0.25, 2000, 3100, 0.13)))):
        save(f"voice_8_{what}", mix(notes[-1][0] + notes[-1][3] + 0.02, *[(at, chirp(a, b, seconds)) for at, a, b, seconds in notes]), 0.35)
    person(9, 232, 1.08, breath=0.22)
    person(10, 104, 1.12, rough=0.045, breath=0.18, slow=1.25)

    # Armour is put on and taken off.
    for n in range(1, 3):
        v = rng.uniform(0.94, 1.08)
        save(f"wear_soft_{n}", mix(0.55, (0, 0.8 * unit(band(white(0.22), 500, 3200)) * hit(0.22, 0.07)), (0.17, unit(band(white(0.25), 250, 1900)) * hit(0.25, 0.05)), (0.3, 0.35 * grains(0.2, 90, 1500, 5000, 1.0))), 0.45)
        save(f"wear_metal_{n}", mix(0.9, (0, 0.5 * unit(band(white(0.2), 1200, 6000)) * hit(0.2, 0.05)), *[(at, much * tone(f * v, 0.6, 0.11, ((1, 1), (2.76, 0.5), (5.4, 0.3)))) for at, f, much in ((0.05, 430, 0.6), (0.16, 660, 0.5), (0.27, 345, 0.9))], (0.27, 0.8 * unit(band(white(0.15), 200, 1500)) * hit(0.15, 0.02))), 0.45)

    # Tools and weapons, each kind with a voice of its own.
    def whoosh(seconds, low_hz, high_hz, peak):
        time = t(seconds)
        return unit(band(white(seconds), low_hz, high_hz)) * np.exp(-((time - peak * seconds) / (0.2 * seconds)) ** 2)

    for n in range(1, 3):
        v = rng.uniform(0.93, 1.08)
        save(f"stab_{n}", mix(0.28, (0, whoosh(0.2, 1400 * v, 6500, 0.4)), (0.07, 0.25 * tone(1900 * v, 0.2, 0.05, ((1, 1), (2.4, 0.4))))), 0.4)
        save(f"heavy_{n}", mix(0.5, (0, whoosh(0.46, 130 * v, 1100, 0.45)), (0, 0.4 * whoosh(0.4, 900, 3000, 0.5))), 0.6)
        save(f"chain_{n}", mix(0.6, (0, 0.8 * whoosh(0.5, 200 * v, 1500, 0.5)), *[(0.03 + i * 0.045, rng.uniform(0.2, 0.5) * tone(rng.uniform(1500, 3400), 0.15, 0.03, ((1, 1), (2.7, 0.5)))) for i in range(9)]), 0.5)
        save(f"throw_{n}", whoosh(0.25, 500 * v, 3400, 0.35), 0.45)
        save(f"pistol_{n}", mix(0.8, (0, unit(band(white(0.5), 300, 7500)) * hit(0.5, 0.035)), (0, 0.9 * chirp(210 * v, 55, 0.18)), (0.02, 0.35 * unit(low(white(0.75), 900)) * hit(0.75, 0.16))), 0.75)
        save(f"ram_{n}", mix(0.6, *[(at, much * (unit(band(white(0.09), 700, 4200)) * hit(0.09, 0.012) + 0.5 * tone(f * v, 0.09, 0.02))) for at, f, much in ((0, 820, 0.6), (0.13, 540, 1), (0.34, 1150, 0.8))]), 0.4)
        save(f"ratchet_{n}", mix(0.55, *[(i * 0.045, (0.4 + 0.05 * i) * unit(band(white(0.05), 1200, 5200)) * hit(0.05, 0.006)) for i in range(8)], (0.4, 0.9 * tone(310 * v, 0.14, 0.03, ((1, 1), (2.3, 0.5))))), 0.42)
        save(f"twang_{n}", mix(0.4, (0, unit(band(white(0.1), 600, 4000)) * hit(0.1, 0.012)), (0, 0.8 * tone(118 * v, 0.38, 0.07, ((1, 1), (2.02, 0.6), (3.1, 0.4), (4.9, 0.2)))), (0.01, 0.5 * whoosh(0.2, 1500, 6000, 0.3))), 0.6)
    save("whip", mix(0.6, (0, 0.5 * whoosh(0.2, 700, 3000, 0.7)), (0.13, unit(band(white(0.3), 1800, 12000)) * hit(0.3, 0.014)), (0.135, 0.4 * unit(band(white(0.4), 500, 3000)) * hit(0.4, 0.06))), 0.6)
    save("longbow", mix(0.6, (0, 0.9 * tone(84, 0.5, 0.11, ((1, 1), (2.01, 0.6), (3.02, 0.35)))), (0, 0.6 * unit(band(white(0.12), 500, 3000)) * hit(0.12, 0.015)), (0.02, 0.7 * whoosh(0.3, 1000, 5500, 0.25))), 0.6)
    save("spin", mix(0.7, *[(i * 0.15, (0.5 + 0.15 * i) * whoosh(0.22, 350, 1700, 0.5)) for i in range(3)]), 0.4)
    save("catch", mix(0.3, (0, unit(band(white(0.12), 300, 2200)) * hit(0.12, 0.02)), (0.01, 0.4 * tone(420, 0.2, 0.04))), 0.5)
    save("musket", mix(1.5, (0, unit(band(white(0.7), 180, 6500)) * hit(0.7, 0.05)), (0, chirp(170, 38, 0.3)), (0.03, 0.55 * unit(low(white(1.4), 700)) * hit(1.4, 0.35))), 0.9)
    save("blunder", mix(1.4, (0, unit(band(white(0.8), 120, 4200)) * hit(0.8, 0.075)), (0, chirp(130, 32, 0.4)), (0.03, 0.7 * unit(low(white(1.3), 520)) * hit(1.3, 0.3)), (0.05, 0.3 * grains(0.4, 20, 1500, 6000, 1.0))), 0.95)
    save("thump", mix(0.8, (0, chirp(150, 46, 0.3)), (0, 0.5 * unit(band(white(0.3), 150, 1300)) * hit(0.3, 0.05)), (0.05, 0.4 * whoosh(0.4, 300, 1800, 0.4))), 0.8)
    save("flame", unit(low(white(0.5), 1600) + 0.5 * band(white(0.5), 400, 3200)) * np.sin(np.pi * t(0.5) / 0.5) ** 1.3 * (0.8 + 0.2 * np.sin(2 * np.pi * 23 * t(0.5))), 0.5)
    save("drill", unit(np.sign(np.sin(2 * np.pi * 96 * t(0.42))) * 0.35 + unit(band(white(0.42), 900, 4800)) * (0.6 + 0.4 * np.sin(2 * np.pi * 48 * t(0.42)))) * np.sin(np.pi * t(0.42) / 0.42) ** 0.6, 0.4)

if __name__ == "__main__":
    main(Path(sys.argv[1]))
