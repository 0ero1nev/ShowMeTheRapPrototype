#!/usr/bin/env python3
"""Build five authored Feya beats from one-shots and instrument samples."""

from __future__ import annotations

import argparse
import subprocess
import wave
from pathlib import Path

import numpy as np


RATE = 44100
ROOT = Path(__file__).resolve().parents[1]
AUDIO = ROOT / "Assets/Resources/Audio"
SOURCE = ROOT / "Assets/SourceAudio/Feya"


def decode(path: Path) -> np.ndarray:
    command = [
        "ffmpeg", "-v", "error", "-i", str(path), "-f", "f32le",
        "-acodec", "pcm_f32le", "-ar", str(RATE), "-ac", "2", "pipe:1",
    ]
    result = subprocess.run(command, check=True, capture_output=True)
    return np.frombuffer(result.stdout, dtype="<f4").reshape(-1, 2).copy()


def seconds(value: float) -> int:
    return max(0, int(round(value * RATE)))


def track(bpm: float, bars: int) -> tuple[np.ndarray, float, float]:
    beat = 60.0 / bpm
    duration = beat * 4.0 * bars
    return np.zeros((seconds(duration), 2), dtype=np.float32), beat, duration


def trim(sample: np.ndarray, threshold: float = 0.006,
         tail: float = 0.08) -> np.ndarray:
    active = np.flatnonzero(np.max(np.abs(sample), axis=1) > threshold)
    if len(active) == 0:
        return sample
    end = min(len(sample), int(active[-1]) + seconds(tail))
    return sample[int(active[0]):end].copy()


def crop(sample: np.ndarray, start: float = 0.0,
         duration: float | None = None) -> np.ndarray:
    first = min(len(sample), seconds(start))
    last = len(sample) if duration is None else min(
        len(sample), first + seconds(duration))
    return sample[first:last].copy()


def fade(sample: np.ndarray, fade_in: float = 0.004,
         fade_out: float = 0.035) -> np.ndarray:
    result = sample.copy()
    count_in = min(len(result), seconds(fade_in))
    count_out = min(len(result), seconds(fade_out))
    if count_in:
        result[:count_in] *= np.linspace(0.0, 1.0, count_in)[:, None]
    if count_out:
        result[-count_out:] *= np.linspace(1.0, 0.0, count_out)[:, None]
    return result


def pitch(sample: np.ndarray, semitones: float) -> np.ndarray:
    ratio = 2.0 ** (semitones / 12.0)
    target_length = max(1, int(round(len(sample) / ratio)))
    source_positions = np.arange(target_length, dtype=np.float64) * ratio
    source_positions = np.minimum(source_positions, len(sample) - 1)
    base = np.arange(len(sample), dtype=np.float64)
    result = np.empty((target_length, 2), dtype=np.float32)
    for channel in range(2):
        result[:, channel] = np.interp(
            source_positions, base, sample[:, channel]).astype(np.float32)
    return result


def filter_fft(sample: np.ndarray, low: float = 0.0,
               high: float = RATE / 2) -> np.ndarray:
    if len(sample) == 0:
        return sample
    spectrum = np.fft.rfft(sample, axis=0)
    frequencies = np.fft.rfftfreq(len(sample), 1.0 / RATE)
    response = np.ones_like(frequencies)
    if low > 0:
        response *= 1.0 - 1.0 / (1.0 + (frequencies / low) ** 8)
    if high < RATE / 2:
        response *= 1.0 / (1.0 + (frequencies / high) ** 8)
    return np.fft.irfft(spectrum * response[:, None], n=len(sample),
                        axis=0).astype(np.float32)


def bitcrush(sample: np.ndarray, target_rate: int = 9000,
             bits: int = 7) -> np.ndarray:
    hold = max(1, RATE // target_rate)
    result = np.repeat(sample[::hold], hold, axis=0)[:len(sample)]
    levels = float(2 ** (bits - 1))
    return (np.round(result * levels) / levels).astype(np.float32)


def echo(sample: np.ndarray, delay: float, decay: float,
         repeats: int = 3) -> np.ndarray:
    spacing = seconds(delay)
    result = np.zeros((len(sample) + spacing * repeats, 2), dtype=np.float32)
    for repeat in range(repeats + 1):
        start = spacing * repeat
        result[start:start + len(sample)] += sample * (decay ** repeat)
    return result


def combine(*layers: tuple[np.ndarray, float]) -> np.ndarray:
    length = max(len(sample) for sample, _ in layers)
    result = np.zeros((length, 2), dtype=np.float32)
    for sample, gain in layers:
        result[:len(sample)] += sample * gain
    return result


def add(destination: np.ndarray, sample: np.ndarray, at: float,
        gain: float = 1.0, pan: float = 0.0) -> None:
    start = seconds(at)
    if start >= len(destination) or len(sample) == 0:
        return
    source_start = 0
    if start < 0:
        source_start = -start
        start = 0
    length = min(len(sample) - source_start, len(destination) - start)
    if length <= 0:
        return
    left = gain * np.sqrt((1.0 - np.clip(pan, -1.0, 1.0)) * 0.5)
    right = gain * np.sqrt((1.0 + np.clip(pan, -1.0, 1.0)) * 0.5)
    destination[start:start + length, 0] += \
        sample[source_start:source_start + length, 0] * left
    destination[start:start + length, 1] += \
        sample[source_start:source_start + length, 1] * right


def tone(duration: float, frequency: float, gain: float = 1.0,
         wobble: float = 0.0, seed: int = 1) -> np.ndarray:
    count = seconds(duration)
    time = np.arange(count, dtype=np.float64) / RATE
    modulation = 1.0 + wobble * np.sin(2.0 * np.pi * 0.23 * time)
    phase = 2.0 * np.pi * frequency * np.cumsum(modulation) / RATE
    signal = np.sin(phase) + 0.22 * np.sin(phase * 2.0)
    rng = np.random.default_rng(seed)
    signal += rng.normal(0.0, 0.035, count)
    stereo = np.column_stack((signal, np.roll(signal, 13)))
    return (stereo * gain).astype(np.float32)


def hiss(duration: float, gain: float, seed: int) -> np.ndarray:
    rng = np.random.default_rng(seed)
    noise = rng.normal(0.0, gain, (seconds(duration), 2)).astype(np.float32)
    return filter_fft(noise, low=1800.0, high=9000.0)


def write(path: Path, audio: np.ndarray) -> None:
    audio = filter_fft(audio, low=24.0)
    audio = np.tanh(audio * 1.22).astype(np.float32)
    rms = float(np.sqrt(np.mean(audio ** 2)))
    if rms > 0:
        audio *= min(2.4, 0.145 / rms)
    peak = float(np.max(np.abs(audio)))
    if peak > 0.96:
        audio *= 0.96 / peak
    edge = min(len(audio), seconds(0.025))
    if edge:
        audio[:edge] *= np.linspace(0.0, 1.0, edge)[:, None]
        audio[-edge:] *= np.linspace(1.0, 0.0, edge)[:, None]
    pcm = np.clip(audio, -1.0, 1.0)
    pcm = np.round(pcm * 32767.0).astype("<i2")
    path.parent.mkdir(parents=True, exist_ok=True)
    with wave.open(str(path), "wb") as output:
        output.setnchannels(2)
        output.setsampwidth(2)
        output.setframerate(RATE)
        output.writeframes(pcm.tobytes())


def samples() -> dict[str, np.ndarray]:
    paths = {
        "kick": AUDIO / "Kits/CC0Indigo/Kick.wav",
        "hat": AUDIO / "Kits/CC0Indigo/Hat.wav",
        "snare": AUDIO / "Kits/CC0Indigo/Snare.wav",
        "808f": AUDIO / "StoreBeats/UserImports/RARE_2S_NHW_RP_808_F_1.wav",
        "bass": AUDIO / "Kits/CC0Indigo/Bass.wav",
        "boom": AUDIO / "Kits/SamplePi/bd_boom.wav",
        "hard_snare": AUDIO / "Kits/SamplePi/drum_snare_hard.wav",
        "chime": AUDIO / "Kits/SamplePi/elec_chime.wav",
        "glitch_perc": AUDIO / "Kits/SamplePi/glitch_perc3.wav",
        "glitch_robot": AUDIO / "Kits/SamplePi/glitch_robot1.wav",
        "door_a": SOURCE / "DoorClose_BW.61261.wav",
        "door_b": SOURCE / "BRS_Door_Wood_Solid_Cl_Hard.wav",
        "dusty_piano": SOURCE / "MB_Dm_80bpm_Dusty_Piano_08.wav",
        "steel_ring": SOURCE / "steel_bar_ring_050.wav",
        "crackle": SOURCE / "ESM_GV_FX_crackle_one_shot_glitch_static_scatter_crisp_noise_11.wav",
        "impact": AUDIO / "Viral/Splice/FF_CRT_sfx_punch_knockout_low.wav",
        "click": AUDIO / "Viral/Splice/ESM_FG_FX_one_shot_user_interface_collect_item_2_click_pop_fun_cartoon.wav",
        "cash": AUDIO / "Viral/Splice/ESM_SPG_fx_action_transaction_cash_register_ding_coins_02.wav",
        "vinyl": AUDIO / "Freestyle/Reactions/fail_vinyl_drop.wav",
        "zap": AUDIO / "AlteredExclusiveSfx/brain_zap.wav",
        "crack": AUDIO / "AlteredExclusiveSfx/reality_crack.wav",
        "ear_ring": AUDIO / "AlteredExclusiveSfx/ear_ring.wav",
        "wrong_room": AUDIO / "AlteredExclusiveSfx/wrong_room.wav",
        "reverse_breath": AUDIO / "AlteredExclusiveSfx/reverse_breath.wav",
        "camera_shutter": AUDIO / "RecordStoreSigning/BRS_Camera_Canon_T2i_Shutter_30_Very_Close_3.wav",
        "sub_impact": AUDIO / "Diss/Impacts/FXT_fx_sub_impact_dry.wav",
        "neon0": AUDIO / "Kits/UserAI/NeonDustPitch0.wav",
        "neon1": AUDIO / "Kits/UserAI/NeonDustPitch1.wav",
        "neon2": AUDIO / "Kits/UserAI/NeonDustPitch2.wav",
        "neon3": AUDIO / "Kits/UserAI/NeonDustPitch3.wav",
        "neon_hit": AUDIO / "Kits/UserAI/NeonDustOneShot.wav",
        "guitar_ab": AUDIO / "Instruments/KaroryferGreenGuitar/Ab3.wav",
        "guitar_e": AUDIO / "Instruments/KaroryferGreenGuitar/E3.wav",
        "guitar_f": AUDIO / "Instruments/KaroryferGreenGuitar/F3.wav",
        "guitar_g": AUDIO / "Instruments/KaroryferGreenGuitar/G3.wav",
        "guitar_gb": AUDIO / "Instruments/KaroryferGreenGuitar/Gb3.wav",
        "piano_a": AUDIO / "Instruments/VCSLKnightPiano/A3.wav",
        "piano_cs": AUDIO / "Instruments/VCSLKnightPiano/Cs3.wav",
        "piano_ds": AUDIO / "Instruments/VCSLKnightPiano/Ds3.wav",
        "piano_f": AUDIO / "Instruments/VCSLKnightPiano/F3.wav",
        "piano_g": AUDIO / "Instruments/VCSLKnightPiano/G3.wav",
        "epiano": AUDIO / "Instruments/IrisKeys/ElectricPianoEbmaj.wav",
        "bell": AUDIO / "Instruments/MOTinyBellC.wav",
        "fah": AUDIO / "Instruments/Fah.mp3",
    }
    return {name: decode(path) for name, path in paths.items()}


def build_fridge(s: dict[str, np.ndarray]) -> np.ndarray:
    output, beat, duration = track(92.0, 8)
    output += tone(duration, 87.31, 0.11, 0.008, 92)
    compressor_whine = echo(
        filter_fft(pitch(trim(s["ear_ring"]), -12), low=180, high=3600),
        beat * 0.75, 0.26, 2)
    relay_noise = bitcrush(
        filter_fft(crop(trim(s["crackle"]), 0.02, 0.48),
                   low=650, high=8500), 7200, 6)
    appliance_beep = echo(
        filter_fft(pitch(crop(trim(s["chime"]), 0, 0.48), 7),
                   low=900, high=8000), beat * 0.5, 0.34, 3)
    add(output, echo(filter_fft(pitch(trim(s["fah"]), -12), high=520),
                     0.34, 0.38, 4), 0.05, 0.31)
    add(output, compressor_whine, 0.08, 0.38, -0.28)
    kick = combine((s["kick"], 0.95), (crop(s["boom"], 0, 0.45), 0.22))
    click = fade(filter_fft(crop(s["glitch_perc"], 0, 0.16),
                            low=900, high=6500), 0.002, 0.02)
    bass = filter_fft(trim(s["808f"]), high=230)
    for bar in range(8):
        start = bar * 4 * beat
        if bar not in (0, 5):
            for step in (0.0, 2.0, 2.75):
                add(output, kick, start + step * beat, 0.78)
            for step in (1.0, 3.0):
                add(output, s["snare"], start + step * beat, 0.47)
            for eighth in range(8):
                add(output, s["hat"], start + eighth * beat * 0.5,
                    0.22 if eighth % 2 == 0 else 0.13,
                    -0.35 if eighth % 2 == 0 else 0.35)
            add(output, bass, start, 0.54)
            add(output, pitch(bass, -5 if bar % 2 else 0),
                start + 2 * beat, 0.38)
        for step in (0.75, 1.75, 2.75, 3.75):
            add(output, click, start + step * beat, 0.38,
                -0.55 if int(step) % 2 == 0 else 0.55)
        if bar in (1, 4, 7):
            add(output, relay_noise, start + 3.45 * beat, 0.58,
                -0.62 if bar % 2 else 0.62)
        if bar in (2, 6):
            add(output, appliance_beep, start + 1.5 * beat, 0.52,
                0.46 if bar == 2 else -0.46)
        if bar == 4:
            add(output, compressor_whine, start, 0.44, 0.32)
    stutter = bitcrush(crop(s["fah"], 0.12, 0.18), 6000, 6)
    for index in range(8):
        add(output, pitch(stutter, index % 3 * 3),
            5 * 4 * beat + index * beat * 0.5, 0.32)
    return output


def build_door(s: dict[str, np.ndarray]) -> np.ndarray:
    output, beat, _ = track(95.0, 8)
    door_a = fade(filter_fft(crop(trim(s["door_a"]), 0, 0.92),
                             low=55, high=7200), 0.001, 0.08)
    door_b = fade(filter_fft(crop(trim(s["door_b"]), 0, 0.82),
                             low=65, high=5200), 0.001, 0.10)
    latch = fade(filter_fft(crop(trim(s["camera_shutter"]), 0, 0.34),
                            low=450, high=10500), 0.001, 0.045)
    sub_slam = fade(filter_fft(crop(trim(s["sub_impact"]), 0, 0.78),
                               high=620), 0.001, 0.14)
    door_hit = combine((door_a, 0.82), (pitch(door_b, -3), 0.48),
                       (s["snare"], 0.22), (sub_slam, 0.35))
    door_hit = np.tanh(door_hit * 1.8).astype(np.float32)
    add(output, latch, 0.03, 0.72, -0.42)
    add(output, door_a, 0.16, 0.92)
    add(output, echo(door_b, 0.19, 0.30, 3), beat * 2.0, 0.62)
    room_tail = echo(
        filter_fft(crop(trim(s["wrong_room"]), 0, 1.45),
                   low=180, high=3800), beat * 0.75, 0.33, 2)
    add(output, room_tail, beat * 2.15, 0.20, 0.24)
    bass = filter_fft(trim(s["bass"]), high=310)
    piano = [s["piano_cs"], s["piano_f"], s["piano_g"], s["piano_ds"]]
    for bar in range(1, 8):
        start = bar * 4 * beat
        add(output, pitch(bass, (-5, -2, 0, -7)[bar % 4]), start, 0.28)
        add(output, filter_fft(piano[bar % 4], high=2400), start, 0.13,
            -0.25 if bar % 2 else 0.25)
        for step in (0.0, 2.0, 2.5 if bar % 2 else 3.25):
            add(output, s["kick"], start + step * beat, 0.72)
        for step in (1.0, 3.0):
            add(output, pitch(latch, 2 if step == 1 else -2),
                start + step * beat - 0.09, 0.46,
                -0.48 if step == 1 else 0.48)
            add(output, door_hit, start + step * beat, 0.72,
                -0.10 if step == 1 else 0.10)
        for eighth in range(8):
            if eighth in (2, 6):
                continue
            add(output, s["hat"], start + eighth * beat * 0.5,
                0.16, -0.5 if eighth % 2 else 0.5)
    riser = fade(door_b[::-1].copy(), 0.04, 0.004)
    add(output, riser, 4 * 4 * beat - len(riser) / RATE, 0.58)
    suction = fade(filter_fft(trim(s["reverse_breath"]),
                              low=220, high=5200), 0.10, 0.035)
    add(output, suction, 6 * 4 * beat - len(suction) / RATE, 0.24)
    add(output, room_tail, 6 * 4 * beat + 0.12, 0.17, -0.30)
    return output


def build_untitled(s: dict[str, np.ndarray]) -> np.ndarray:
    output, beat, duration = track(140.0, 12)
    loops = [s["neon0"], s["neon1"], s["neon2"], s["neon3"]]
    crackle = fade(filter_fft(trim(s["crackle"]), low=700, high=10500),
                   0.001, 0.08)
    crackle_dry = bitcrush(crop(crackle, 0.0, 0.38), 11000, 8)
    crackle_tail = bitcrush(crop(crackle, 0.28, 0.58), 6500, 6)
    output += hiss(duration, 0.009, 47)
    for bar in range(12):
        start = bar * 4 * beat
        if bar in (0, 7):
            add(output, echo(bitcrush(crop(loops[bar % 4], 0.3, beat * 2),
                                      6500, 6), beat * 0.5, 0.42, 3),
                start, 0.58)
        else:
            for step in range(8):
                source = loops[(bar + step) % len(loops)]
                grain = crop(source, ((bar * 3 + step) % 12) * 0.19,
                             beat * (0.42 if step % 3 else 0.8))
                if (bar + step) % 4 == 0:
                    grain = grain[::-1].copy()
                grain = bitcrush(pitch(grain, (-5, 0, 3, 7)[step % 4]),
                                 8000, 7)
                add(output, grain, start + step * beat * 0.5,
                    0.42, -0.65 + (step % 4) * 0.43)
        if bar not in (0, 7):
            for step in (0.0, 1.75, 2.0, 3.25):
                add(output, s["kick"], start + step * beat, 0.62)
            for step in (1.0, 3.0):
                add(output, s["hard_snare"], start + step * beat, 0.40)
            for sixteenth in range(16):
                gain = 0.10 + (0.09 if sixteenth % 4 == 3 else 0.0)
                add(output, s["hat"], start + sixteenth * beat * 0.25,
                    gain, -0.7 if sixteenth % 2 else 0.7)
        if bar in (3, 6, 10):
            add(output, echo(s["glitch_robot"], 0.09, 0.48, 4),
                start + 3.35 * beat, 0.34)
            add(output, pitch(crackle_tail[::-1].copy(), -4),
                start + 3.05 * beat, 0.56,
                -0.45 if bar % 2 else 0.45)
        if bar in (5, 11):
            add(output, s["zap"], start + 3.5 * beat, 0.62)
        if bar not in (0, 7):
            for step, semitones in ((0.0, 0), (1.75, 5), (3.5, -5)):
                grain = crop(crackle_dry,
                             0.035 * ((bar + int(step * 4)) % 5),
                             0.13 if step else 0.22)
                add(output, pitch(grain, semitones), start + step * beat,
                    0.48 if step else 0.38,
                    -0.58 if int(step * 4) % 2 else 0.58)
    add(output, pitch(s["crack"], -4), 7 * 4 * beat - 0.2, 0.52)
    return output


def build_ashline(s: dict[str, np.ndarray]) -> np.ndarray:
    output, beat, duration = track(86.0, 8)
    output += hiss(duration, 0.0045, 86)
    guitars = [s["guitar_f"], s["guitar_ab"], s["guitar_g"],
               s["guitar_e"], s["guitar_gb"]]
    steel = fade(filter_fft(crop(trim(s["steel_ring"]), 0, 1.34),
                            low=180, high=10500), 0.001, 0.24)
    steel_low = pitch(steel, -5)
    steel_high = pitch(crop(steel, 0, 0.72), 7)
    metallic = combine(
        (steel, 0.92),
        (filter_fft(crop(s["cash"], 0, 0.36), low=1250, high=9500), 0.34),
        (pitch(filter_fft(crop(s["click"], 0, 0.12), low=900), 7), 0.26),
    )
    bass = filter_fft(trim(s["bass"]), high=420)
    for bar in range(8):
        start = bar * 4 * beat
        if bar == 0:
            for step, note in zip((0.0, 1.5, 2.5, 3.25), guitars[:4]):
                add(output, echo(filter_fft(note, high=1700), beat * 0.5,
                                 0.30, 2), start + step * beat, 0.30)
            continue
        sequence = (0, 2, 1, 4, 0, 3, 2, 1)
        for eighth, note_index in enumerate(sequence):
            swing = beat * 0.08 if eighth % 2 else 0.0
            note = guitars[note_index]
            add(output, note, start + eighth * beat * 0.5 + swing,
                0.30, -0.36 if eighth % 2 else 0.28)
        add(output, pitch(bass, (-5, -2, 0, -7)[bar % 4]), start, 0.26)
        for step in (0.0, 2.0, 2.75 if bar % 2 else 3.25):
            add(output, s["kick"], start + step * beat, 0.70)
        for step in (1.0, 3.0):
            add(output, s["snare"], start + step * beat, 0.34)
            add(output, metallic, start + step * beat + beat * 0.05,
                0.64, -0.25 if step == 1 else 0.25)
        if bar in (2, 4, 6):
            add(output, steel_low, start + 2.5 * beat, 0.46, -0.52)
            add(output, steel_high, start + 3.5 * beat, 0.38, 0.52)
        for eighth in range(8):
            add(output, s["hat"], start + eighth * beat * 0.5,
                0.13 if eighth % 2 else 0.20,
                -0.45 if eighth % 2 else 0.45)
    add(output, s["vinyl"], 4 * 4 * beat - 0.08, 0.48)
    steel_riser = fade(steel[::-1].copy(), 0.10, 0.003)
    add(output, steel_riser, 4 * 4 * beat - len(steel_riser) / RATE,
        0.52)
    return output


def build_after_three(s: dict[str, np.ndarray]) -> np.ndarray:
    output, beat, duration = track(80.0, 8)
    output += hiss(duration, 0.007, 303)
    dusty = s["dusty_piano"]
    pianos = [s["piano_a"], s["piano_f"], s["piano_cs"],
              s["piano_g"], s["piano_ds"]]
    pad = echo(filter_fft(s["epiano"], high=3200), beat * 0.75, 0.32, 3)
    bass = filter_fft(trim(s["bass"]), high=280)
    add(output, s["vinyl"], 0.02, 0.62)
    source_bars = (0, 2, 1, 4, 3, 6, 5, 7)
    beat_orders = (
        (0, 2, 1, 3), (2, 0, 3, 1), (1, 3, 0, 2), (3, 1, 2, 0),
    )
    for bar in range(8):
        start = bar * 4 * beat
        source_start = source_bars[bar] * 4 * beat
        order = beat_orders[bar % len(beat_orders)]
        for destination_beat, source_beat in enumerate(order):
            grain = crop(dusty, source_start + source_beat * beat,
                         beat * (0.94 if destination_beat != 3 else 1.18))
            grain = filter_fft(grain, low=45,
                               high=2200 if bar == 0 else 6800)
            if (bar, destination_beat) in ((3, 3), (7, 2)):
                grain = grain[::-1].copy()
            grain = fade(grain, 0.006, 0.055)
            add(output, grain, start + destination_beat * beat,
                0.56 if bar >= 2 else 0.43,
                -0.18 if destination_beat % 2 else 0.18)
        add(output, pad, start, 0.10, -0.18 if bar % 2 else 0.18)
        notes = (0, 2, 1, 3, 0, 4, 1, 2)
        for eighth, note_index in enumerate(notes):
            note = filter_fft(pianos[note_index], high=2100 if bar < 2 else 5200)
            note = echo(crop(note, 0, beat * 0.72), beat * 0.5, 0.24, 2)
            add(output, note, start + eighth * beat * 0.5,
                0.09 if bar < 2 else 0.13,
                -0.38 if eighth % 2 else 0.30)
        if bar >= 2 and bar != 5:
            for step in (0.0, 2.5):
                add(output, s["kick"], start + step * beat, 0.60)
            for step in (1.0, 3.0):
                add(output, filter_fft(s["snare"], high=4200),
                    start + step * beat, 0.31)
            for eighth in (1, 3, 5, 7):
                add(output, s["hat"], start + eighth * beat * 0.5,
                    0.10, 0.42 if eighth % 4 == 1 else -0.42)
            add(output, pitch(bass, (-7, -5, -2, 0)[bar % 4]),
                start, 0.20)
        if bar in (3, 7):
            add(output, pitch(s["bell"], -5), start + 3 * beat,
                0.12, 0.55)
    breath = fade(filter_fft(s["reverse_breath"], low=300, high=5200),
                  0.15, 0.12)
    add(output, breath, 5 * 4 * beat - 1.2, 0.13)
    add(output, s["vinyl"], 4 * 4 * beat - 0.03, 0.34)
    return output


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("--output", type=Path,
                        default=AUDIO / "FeyaBeats")
    args = parser.parse_args()
    source = samples()
    builds = {
        "fridge_F.wav": build_fridge,
        "door2.wav": build_door,
        "untitled_47.wav": build_untitled,
        "ashline_86.wav": build_ashline,
        "after_3am.wav": build_after_three,
    }
    for name, builder in builds.items():
        path = args.output / name
        write(path, builder(source))
        print(path)


if __name__ == "__main__":
    main()
