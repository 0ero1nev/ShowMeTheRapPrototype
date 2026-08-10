#!/usr/bin/env python3
"""Generate cached opponent battle-rap takes for the Unity demo.

The API key is read only from OPENAI_API_KEY. It is never written to disk or
included in Unity. Existing valid WAV files are skipped unless --force is used.
"""

from __future__ import annotations

import argparse
import json
import os
from pathlib import Path
import sys
import urllib.error
import urllib.request
import wave


PROJECT_ROOT = Path(__file__).resolve().parents[1]
OUTPUT_ROOT = PROJECT_ROOT / "Assets/Resources/Audio/Diss/Opponent"
ENDPOINT = "https://api.openai.com/v1/audio/speech"

LINES = {
    "zh": {
        "fans": "你笑我链子网上批？\n你那点粉丝，一辆车都坐不齐。",
        "cash": "数我直播卖了几双？\n先看看你厂牌账上，还剩几张。",
        "days": "你查我到底住南区还是北区？\n你厂牌只剩三天，还跟我装硬气。",
        "default": "你把那支旧麦克风当传家宝？\n买家就在门口，等你唱完来拿走。",
    },
    "en": {
        "fans": (
            "You call my chain wholesale stock?\n"
            "Your whole fanbase couldn't fill one bus stop."
        ),
        "cash": (
            "Counting every pair I sold online?\n"
            "Count what's left in your label account this time."
        ),
        "days": (
            "You care which side of town I claim?\n"
            "Your label has three days left to its name."
        ),
        "default": (
            "You worship that old mic like a shrine?\n"
            "Its buyer's at the door, waiting till you finish this line."
        ),
    },
}

TAKE_DIRECTIONS = (
    (
        "controlled",
        "Start controlled and contemptuous, like you already own the room. "
        "Mock the first line conversationally, take one short beat of silence, "
        "then land the second line with a hard final-word punch.",
    ),
    (
        "explosive",
        "Perform with sharper live-battle energy. Throw the first line toward "
        "the opponent, leave one short breath between lines, then make the "
        "second line louder and more aggressive without shouting unclearly.",
    ),
)


def valid_wav(path: Path) -> bool:
    if not path.exists() or path.stat().st_size < 512:
        return False
    try:
        with wave.open(str(path), "rb") as handle:
            return handle.getnframes() > 1000 and handle.getframerate() >= 16000
    except (wave.Error, EOFError):
        return False


def generate(api_key: str, language: str, text: str, direction: str) -> bytes:
    language_note = (
        "Speak natural mainland Mandarin with a contemporary urban accent."
        if language == "zh"
        else "Speak natural contemporary American English."
    )
    instructions = (
        "You are the same male underground battle rapper in every take: late "
        "twenties, confident, slightly rough and breathy. Perform this as two "
        "compact rap bars over a medium-fast hip-hop beat, never as narration "
        "or an advertisement. Keep the supplied words exactly; add no intro, "
        "ad-libs, explanation, or sound effects. "
        f"{language_note} {direction}"
    )
    payload = json.dumps(
        {
            "model": "gpt-4o-mini-tts",
            "voice": "cedar",
            "input": text,
            "instructions": instructions,
            "response_format": "wav",
            "speed": 1.04,
        }
    ).encode("utf-8")
    request = urllib.request.Request(
        ENDPOINT,
        data=payload,
        method="POST",
        headers={
            "Authorization": f"Bearer {api_key}",
            "Content-Type": "application/json",
        },
    )
    with urllib.request.urlopen(request, timeout=120) as response:
        return response.read()


def main() -> int:
    parser = argparse.ArgumentParser()
    parser.add_argument("--force", action="store_true")
    args = parser.parse_args()

    api_key = os.environ.get("OPENAI_API_KEY", "").strip()
    if not api_key:
        print("OPENAI_API_KEY is missing", file=sys.stderr)
        return 2

    jobs = [
        (language, key, take_index, take_name, text, direction)
        for language, entries in LINES.items()
        for key, text in entries.items()
        for take_index, (take_name, direction) in enumerate(TAKE_DIRECTIONS, 1)
    ]
    for job_index, (language, key, take_index, take_name, text, direction) in enumerate(jobs, 1):
        folder = OUTPUT_ROOT / language / key
        folder.mkdir(parents=True, exist_ok=True)
        target = folder / f"{key}_take_{take_index:02d}_{take_name}.wav"
        if not args.force and valid_wav(target):
            print(f"[{job_index:02d}/{len(jobs)}] cached  {target.relative_to(PROJECT_ROOT)}")
            continue
        print(f"[{job_index:02d}/{len(jobs)}] generate {language}/{key} take {take_index}", flush=True)
        try:
            audio = generate(api_key, language, text, direction)
        except urllib.error.HTTPError as error:
            detail = error.read().decode("utf-8", errors="replace")
            print(f"OpenAI API error {error.code}: {detail}", file=sys.stderr)
            return 3
        except urllib.error.URLError as error:
            print(f"Network error: {error.reason}", file=sys.stderr)
            return 4

        temporary = target.with_suffix(".wav.part")
        temporary.write_bytes(audio)
        if not valid_wav(temporary):
            temporary.unlink(missing_ok=True)
            print("The API response was not a valid WAV file", file=sys.stderr)
            return 5
        temporary.replace(target)

    print(f"Generated opponent voices in {OUTPUT_ROOT.relative_to(PROJECT_ROOT)}")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
