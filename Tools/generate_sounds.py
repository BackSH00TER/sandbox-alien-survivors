"""Generates the game's original sound effects and their s&box sound events.

Usage, from the repository root (standard library only):
    python Tools/generate_sounds.py

Overwrites the generated files in Assets/sounds, leaving recordings alone. Output is deterministic, so an unchanged
script leaves the files unchanged.
"""

import array
import argparse
import json
import math
import random
import sys
import wave
from pathlib import Path

RATE = 44100
OUTPUT = Path(__file__).resolve().parent.parent / "Assets" / "sounds"

# The camera, and so the listener, hovers about 1,400 units from the player.
FULL_VOLUME_DISTANCE = 1400
MAX_DISTANCE = 5000

# These were replaced by recordings or removed. They are still synthesized, because skipping them would shift
# the random sequence and change every other sound.
NOT_WRITTEN = {"enemy_attack", "enemy_shot", "weapon_pistol", "weapon_rifle", "weapon_shotgun", "enemy_death"}



def tone(seconds, start, end, decay, shape="sine", vibrato=0.0, vibrato_rate=30.0):
    """A pitch sweep with an exponential decay."""
    phase = 0.0
    output = []
    for i in range(int(seconds * RATE)):
        t = i / RATE
        frequency = start * (end / start) ** (t / seconds)
        frequency *= 1 + vibrato * math.sin(2 * math.pi * vibrato_rate * t)
        phase += frequency / RATE
        if shape == "square":
            # A few odd harmonics avoid the aliasing of a true square wave.
            value = sum(math.sin(2 * math.pi * phase * n) / n for n in (1, 3, 5))
        elif shape == "saw":
            value = sum(math.sin(2 * math.pi * phase * n) / n for n in range(1, 8)) * 0.6
        else:
            value = math.sin(2 * math.pi * phase)
        output.append(value * math.exp(-decay * t))
    return output


def noise(rng, seconds, decay, cutoff_start, cutoff_end, highpass=0.0):
    """Low-passed noise whose cutoff sweeps, optionally with the lows removed."""
    low = low2 = rumble = 0.0
    output = []
    for i in range(int(seconds * RATE)):
        t = i / RATE
        cutoff = cutoff_start * (cutoff_end / cutoff_start) ** (t / seconds)
        a = 1 - math.exp(-2 * math.pi * cutoff / RATE)
        low += a * (rng.uniform(-1, 1) - low)
        low2 += a * (low - low2)
        value = low2
        if highpass:
            rumble += (1 - math.exp(-2 * math.pi * highpass / RATE)) * (low2 - rumble)
            value = low2 - rumble
        output.append(value * math.exp(-decay * t))
    return normalize(output)


def normalize(samples, peak=1.0):
    loudest = max(abs(value) for value in samples) or 1.0
    return [value * peak / loudest for value in samples]


def mix(*layers):
    """Each layer is (samples, gain, start seconds)."""
    length = max(len(samples) + int(start * RATE) for samples, _, start in layers)
    output = [0.0] * length
    for samples, gain, start in layers:
        offset = int(start * RATE)
        for i, value in enumerate(samples):
            output[offset + i] += value * gain
    return output


def notes(frequencies, spacing, length, decay, shape="sine"):
    return mix(*[
        (tone(length, frequency, frequency, decay, shape), 1.0, i * spacing)
        for i, frequency in enumerate(frequencies)
    ])


def gunshot(rng, seconds, bright, body, decay):
    return mix(
        (noise(rng, seconds, decay, bright, 500), 1.0, 0),
        (tone(seconds, body, body * 0.3, decay * 1.1), 0.9, 0),
        (noise(rng, 0.012, 200, 14000, 9000, 1500), 0.6, 0),
    )


def crate_air_whoosh():
    seconds = 5.0
    samples = noise(random.Random(174), seconds, 0.0, 1800, 1800, 280)
    for i, value in enumerate(samples):
        t = i / RATE
        airflow = 0.92 + 0.045 * math.sin(2 * math.pi * 0.22 * t)
        airflow += 0.035 * math.sin(2 * math.pi * 0.61 * t)
        ramp = min(1.0, t / 0.15, (seconds - t) / 0.15)
        samples[i] = value * airflow * ramp
    return samples


def build(rng):
    """Returns name -> (samples, volume, pitch range, is 2D)."""
    vary = "0.92 1.08"
    grenade_rng = random.Random(155)
    explosion = mix(
        (noise(rng, 1.3, 3.8, 4500, 120), 1.0, 0),
        (tone(1.0, 95, 28, 4), 1.0, 0),
        (noise(rng, 0.05, 60, 12000, 4000), 0.5, 0),
    )
    return {
        "weapon_pistol": (gunshot(rng, 0.22, 7000, 240, 24), 0.40, vary, False),
        "weapon_rifle": (gunshot(rng, 0.15, 9000, 190, 34), 0.32, vary, False),
        "weapon_shotgun": (gunshot(rng, 0.45, 5500, 130, 11), 0.55, vary, False),
        "enemy_hit": (mix(
            (noise(rng, 0.09, 45, 2600, 500), 1.0, 0),
            (tone(0.09, 210, 90, 35), 0.8, 0),
        ), 0.28, "0.85 1.15", False),
        "enemy_death": (mix(
            (tone(0.38, 520, 85, 8, "saw", 0.16, 34), 0.7, 0),
            (noise(rng, 0.3, 14, 2200, 250), 0.9, 0.04),
        ), 0.34, "0.8 1.2", False),
        "enemy_attack": (mix(
            (noise(rng, 0.2, 14, 900, 4200, 400), 0.7, 0),
            (tone(0.22, 170, 110, 12, "saw", 0.12, 45), 0.8, 0),
        ), 0.32, "0.85 1.15", False),
        "enemy_shot": (mix(
            (tone(0.28, 1500, 240, 12, "square", 0.05, 60), 0.8, 0),
            (tone(0.28, 760, 120, 12), 0.6, 0),
        ), 0.26, "0.9 1.1", False),
        "boss_arrive": (mix(
            (tone(1.9, 95, 42, 1.4, "saw", 0.10, 21), 1.0, 0),
            (tone(1.9, 142, 60, 1.6, "saw", 0.14, 17), 0.6, 0),
            (noise(rng, 1.8, 2.0, 900, 180), 0.8, 0),
        ), 0.65, "1", True),
        "boss_slam": (mix(
            (tone(0.8, 120, 30, 5), 1.0, 0),
            (noise(rng, 0.7, 7, 2400, 120), 0.8, 0),
        ), 0.65, vary, False),
        "player_hurt": (mix(
            (tone(0.2, 330, 150, 14, "square"), 0.6, 0),
            (noise(rng, 0.12, 30, 1800, 400), 0.9, 0),
        ), 0.45, vary, False),
        "player_death": (mix(
            (tone(1.1, 440, 70, 2.8, "square", 0.03, 9), 0.7, 0),
            (tone(1.1, 220, 35, 2.8), 0.8, 0),
        ), 0.55, "1", False),
        "player_revive": (notes((392, 523.25, 659.25, 783.99), 0.09, 0.6, 6), 0.50, "1", False),
        "explosion": (explosion, 0.65, vary, False),
        "crate_break": (mix(
            (noise(rng, 0.10, 35, 5000, 900), 1.0, 0),
            (tone(0.12, 260, 120, 28), 0.7, 0),
            (noise(rng, 0.09, 40, 3800, 700), 0.7, 0.06),
            (noise(rng, 0.12, 32, 3000, 600), 0.5, 0.13),
        ), 0.50, vary, False),
        "loot_pickup": (notes((587.33, 880), 0.07, 0.28, 13), 0.42, "1", False),
        "xp_pickup": (tone(0.09, 1046.5, 1568, 28), 0.16, "0.95 1.1", True),
        "level_up": (notes((523.25, 659.25, 783.99, 1046.5), 0.08, 0.55, 7), 0.42, "1", True),
        "round_won": (mix(
            (notes((392, 523.25, 659.25, 783.99, 1046.5), 0.14, 1.1, 3), 1.0, 0),
            (notes((196, 261.63), 0.42, 1.4, 2), 0.7, 0),
        ), 0.55, "1", True),
        "round_lost": (notes((392, 349.23, 311.13, 196), 0.28, 1.1, 3), 0.55, "1", True),
        "ui_click": (tone(0.05, 900, 620, 60), 0.35, "1", True),
        # New sounds go last so the random sequence of the ones above does not shift.
        "weapon_bat": (mix(
            (noise(rng, 0.24, 9, 500, 3200, 250), 0.7, 0),
            (noise(rng, 0.16, 16, 3200, 700, 250), 1.0, 0.07),
        ), 0.38, vary, False),
        # These have their own random sequence, so they never shift the sounds above.
        "grenade_throw": (noise(grenade_rng, 0.18, 14, 700, 2600, 250), 0.30, vary, False),
        "grenade_bounce": (mix(
            (tone(0.09, 1250, 900, 45), 0.6, 0),
            (tone(0.07, 420, 260, 50), 0.8, 0),
            (noise(grenade_rng, 0.03, 90, 6000, 2500, 600), 0.5, 0),
        ), 0.30, vary, False),
        "grenade_stick": (mix(
            (noise(grenade_rng, 0.08, 40, 1600, 400), 0.8, 0),
            (tone(1.0, 700, 2600, 1.2, "saw", 0.08, 28), 0.35, 0.04),
            (noise(grenade_rng, 0.9, 1.5, 7000, 9000, 2500), 0.35, 0.04),
        ), 0.40, "0.97 1.03", False),
        "crate_fall": (crate_air_whoosh(), 0.10, "1", False),
    }


def write_wave(path, samples):
    # Short ramps stop clicks where a clip starts and ends away from zero.
    samples = normalize(samples, 0.9)
    fade_in, fade_out = int(0.001 * RATE), int(0.015 * RATE)
    for i in range(min(fade_in, len(samples))):
        samples[i] *= i / fade_in
    for i in range(min(fade_out, len(samples))):
        samples[-1 - i] *= i / fade_out
    pcm = array.array("h", (round(value * 32767) for value in samples))
    if sys.byteorder == "big":
        pcm.byteswap()
    with wave.open(str(path), "wb") as output:
        output.setnchannels(1)
        output.setsampwidth(2)
        output.setframerate(RATE)
        output.writeframes(pcm.tobytes())


def write_event(name, volume, pitch, is_2d):
    event = {
        "UI": is_2d,
        "Volume": str(volume),
        "Pitch": pitch,
        "Decibels": 70,
        "SelectionMode": "Random",
        "Sounds": [f"sounds/{name}.vsnd"],
        "OcclusionEnabled": False,
        "ReverbEnabled": False,
        "AirAbsorption": False,
        "Doppler": False,
        "DistanceAttenuation": not is_2d,
        "Distance": MAX_DISTANCE,
        "FalloffMode": "Physical",
        "MinDistance": FULL_VOLUME_DISTANCE,
        "__references": [],
        "__version": 2,
    }
    (OUTPUT / f"{name}.sound").write_text(json.dumps(event, indent=2), encoding="utf-8", newline="\n")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--only", nargs="+", help="Generate only the named events, without touching existing audio.")
    args = parser.parse_args()
    sounds = build(random.Random(149))
    sounds.update(build_audit_sounds())
    if args.only:
        unknown = set(args.only) - sounds.keys()
        if unknown:
            parser.error(f"Unknown sound events: {', '.join(sorted(unknown))}")
    OUTPUT.mkdir(parents=True, exist_ok=True)
    for name, (samples, volume, pitch, is_2d) in sounds.items():
        if args.only and name not in args.only:
            continue
        if name in NOT_WRITTEN:
            continue
        write_wave(OUTPUT / f"{name}.wav", samples)
        write_event(name, volume, pitch, is_2d)


def build_audit_sounds():
    """Original additions use an independent seed, preserving every existing sound."""
    rng = random.Random(173)
    vary = "0.95 1.05"
    return {
        "crate_hit": (mix(
            (noise(rng, 0.08, 50, 2800, 600), 0.6, 0),
            (tone(0.16, 180, 100, 22), 1.0, 0),
        ), 0.28, vary, False),
        "flare_launch": (mix(
            (tone(0.2, 120, 55, 18), 1.0, 0),
            (noise(rng, 0.35, 10, 600, 4000, 250), 0.6, 0),
        ), 0.38, vary, False),
        "flare_sizzle": (noise(rng, 2.0, 0, 6500, 6500, 1800), 0.12, "1", False),
        "fire_ignite": (noise(rng, 0.35, 10, 800, 4500, 200), 0.22, vary, False),
        "electric_shock": (mix(
            (tone(0.16, 1800, 350, 22, "square", 0.12, 90), 0.8, 0),
            (noise(rng, 0.1, 35, 11000, 2500, 1200), 0.5, 0),
        ), 0.22, vary, False),
        "rifle_report": (gunshot(rng, 0.13, 10000, 210, 38), 0.22, "0.92 1.08", False),
        "shotgun_report": (gunshot(rng, 0.45, 4800, 100, 10), 0.45, "0.95 1.05", False),
    }


if __name__ == "__main__":
    main()
