#!/usr/bin/env python3
"""Build compact offline rhyme indexes from Unihan and CMUdict."""

import argparse
import re
import unicodedata
import zipfile
from pathlib import Path


INITIALS = (
    "zh", "ch", "sh", "b", "p", "m", "f", "d", "t", "n", "l",
    "g", "k", "h", "j", "q", "x", "r", "z", "c", "s",
)


def plain_pinyin(value: str) -> str:
    value = (value.split()[0].lower()
             .replace("ü", "v").replace("ǖ", "v").replace("ǘ", "v")
             .replace("ǚ", "v").replace("ǜ", "v"))
    return "".join(character for character in unicodedata.normalize("NFD", value)
                   if unicodedata.category(character) != "Mn")


def pinyin_final(value: str) -> str:
    value = plain_pinyin(value)
    y_forms = {
        "yi": "i", "ya": "ia", "yo": "io", "ye": "ie",
        "yao": "iao", "you": "iou", "yan": "ian", "yin": "in",
        "yang": "iang", "ying": "ing", "yong": "iong",
        "yu": "v", "yue": "ve", "yuan": "van", "yun": "vn",
    }
    w_forms = {
        "wu": "u", "wa": "ua", "wo": "uo", "wai": "uai",
        "wei": "uei", "wan": "uan", "wen": "uen",
        "wang": "uang", "weng": "ueng",
    }
    if value in y_forms:
        return y_forms[value]
    if value in w_forms:
        return w_forms[value]
    for initial in INITIALS:
        if value.startswith(initial) and len(value) > len(initial):
            final = value[len(initial):]
            # Pinyin writes three different Mandarin vowels as "i". The
            # retroflex apical vowel in zhi/chi/shi/ri and the alveolar apical
            # vowel in zi/ci/si must not rhyme with the ordinary vowel in li.
            if final == "i" and initial in ("zh", "ch", "sh", "r"):
                return "ir"
            if final == "i" and initial in ("z", "c", "s"):
                return "iz"
            if initial in ("j", "q", "x") and final.startswith("u"):
                final = "v" + final[1:]
            return {"iu": "iou", "ui": "uei", "un": "uen"}.get(final, final)
    return {"iu": "iou", "ui": "uei", "un": "uen"}.get(value, value)


def build_mandarin(unihan_zip: Path, output: Path) -> int:
    readings = {}
    with zipfile.ZipFile(unihan_zip) as archive:
        with archive.open("Unihan_Readings.txt") as source:
            for raw in source:
                line = raw.decode("utf-8").strip()
                if "\tkMandarin\t" not in line:
                    continue
                codepoint, _, reading = line.split("\t", 2)
                number = int(codepoint[2:], 16)
                if number > 0xFFFF:
                    continue
                final = pinyin_final(reading)
                if final:
                    readings[chr(number)] = final
    output.write_text("".join(f"{char}\t{final}\n"
                              for char, final in sorted(readings.items())),
                      encoding="utf-8")
    return len(readings)


VOWELS = {
    "AA", "AE", "AH", "AO", "AW", "AY", "EH", "ER", "EY",
    "IH", "IY", "OW", "OY", "UH", "UW",
}


def rhyme_phones(phones):
    stressed = [index for index, phone in enumerate(phones)
                if re.search(r"[12]$", phone)]
    vowels = [index for index, phone in enumerate(phones)
              if re.sub(r"\d", "", phone) in VOWELS]
    start = stressed[-1] if stressed else (vowels[-1] if vowels else -1)
    if start < 0:
        return ""
    return " ".join(re.sub(r"\d", "", phone) for phone in phones[start:])


def build_english(cmudict: Path, output: Path) -> int:
    readings = {}
    for line in cmudict.read_text(encoding="utf-8", errors="ignore").splitlines():
        if not line or line.startswith(";;; ") or " " not in line:
            continue
        word, phones = line.split(" ", 1)
        word = re.sub(r"\(\d+\)$", "", word.lower())
        if word in readings or not re.fullmatch(r"[a-z][a-z'._-]*", word):
            continue
        rhyme = rhyme_phones(phones.split())
        if rhyme:
            readings[word] = rhyme
    output.write_text("".join(f"{word}\t{rhyme}\n"
                              for word, rhyme in sorted(readings.items())),
                      encoding="utf-8")
    return len(readings)


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--unihan", type=Path, required=True)
    parser.add_argument("--cmudict", type=Path, required=True)
    parser.add_argument("--output", type=Path, required=True)
    args = parser.parse_args()
    args.output.mkdir(parents=True, exist_ok=True)
    chinese = build_mandarin(args.unihan, args.output / "MandarinRhymeMap.txt")
    english = build_english(args.cmudict, args.output / "EnglishRhymeMap.txt")
    print(f"Generated {chinese} Mandarin readings and {english} English pronunciations")


if __name__ == "__main__":
    main()
