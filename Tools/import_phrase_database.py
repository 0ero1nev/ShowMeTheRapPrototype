#!/usr/bin/env python3
"""Export the design workbook's PhraseDB sheet to a Unity Resources JSON asset."""

from __future__ import annotations

import argparse
import json
from pathlib import Path

import openpyxl


def as_text(value: object) -> str:
    return "" if value is None else str(value).strip()


def as_bool(value: object) -> bool:
    if isinstance(value, bool):
        return value
    return as_text(value).upper() in {"TRUE", "1", "YES"}


def as_int(value: object) -> int:
    if value is None or value == "":
        return 0
    return int(float(value))


def export_database(source: Path, destination: Path) -> int:
    workbook = openpyxl.load_workbook(source, read_only=True, data_only=True)
    sheet = workbook["PhraseDB"]
    rows = sheet.iter_rows(values_only=True)
    headers = [as_text(value) for value in next(rows)]
    phrases: list[dict[str, object]] = []

    for values in rows:
        row = dict(zip(headers, values))
        if not as_text(row.get("ID")):
            continue
        phrases.append(
            {
                "id": as_text(row.get("ID")),
                "themeId": as_text(row.get("Theme_ID")),
                "themeEn": as_text(row.get("Theme_EN")),
                "themeZh": as_text(row.get("主题_ZH")),
                "role": as_text(row.get("Role")).upper(),
                "phraseEn": as_text(row.get("Phrase_EN")),
                "phraseZh": as_text(row.get("短语_ZH")),
                "flavor": as_text(row.get("Flavor")).upper(),
                "hiddenQuality": as_text(row.get("Hidden_Quality")).upper(),
                "weirdness": as_int(row.get("Weirdness_0_100")),
                "viral": as_int(row.get("Viral_0_100")),
                "themeMatch": as_bool(row.get("Theme_Match")),
                "sourceTheme": as_text(row.get("Source_Theme")),
                "designNote": as_text(row.get("Design_Note")),
            }
        )

    destination.parent.mkdir(parents=True, exist_ok=True)
    destination.write_text(
        json.dumps({"phrases": phrases}, ensure_ascii=False, indent=2) + "\n",
        encoding="utf-8",
    )
    return len(phrases)


def main() -> None:
    parser = argparse.ArgumentParser()
    parser.add_argument("source", type=Path)
    parser.add_argument(
        "--output",
        type=Path,
        default=Path("Assets/Resources/Data/PhraseDatabase.json"),
    )
    arguments = parser.parse_args()
    count = export_database(arguments.source, arguments.output)
    print(f"Exported {count} phrases to {arguments.output}")


if __name__ == "__main__":
    main()
