#!/usr/bin/env python3
import json
import re
import sys
from pathlib import Path


def main() -> None:
    if len(sys.argv) != 3:
        raise SystemExit("usage: extract_lyrics.py KeyboardPet.cs lyrics.json")
    source = Path(sys.argv[1]).read_text(encoding="utf-8")
    entries = [
        {"text": text, "song": song}
        for text, song in re.findall(
            r'\{\s*"([^"]+)",\s*"《([^》]+)》"\s*\}', source
        )
    ]
    if len(entries) < 60:
        raise SystemExit(f"expected at least 60 lyrics, found {len(entries)}")
    output = Path(sys.argv[2])
    output.parent.mkdir(parents=True, exist_ok=True)
    output.write_text(
        json.dumps(entries, ensure_ascii=False, indent=2) + "\n",
        encoding="utf-8",
    )
    print(f"lyrics={len(entries)} output={output}")


if __name__ == "__main__":
    main()
