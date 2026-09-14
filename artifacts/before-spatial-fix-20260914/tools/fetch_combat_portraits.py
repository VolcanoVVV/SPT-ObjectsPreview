"""Fetch and resize the optional combat portrait reference renders.

The files are deliberately kept outside the DLL so a mod packager can replace or
remove them without recompiling. Review Data/portraits/NOTICE.md before publishing.
"""

from pathlib import Path
import argparse
import subprocess
import sys
import urllib.parse
import urllib.request


ROOT = Path(__file__).resolve().parents[1]
OUTPUT = ROOT / "Data" / "portraits"
FFMPEG = Path(r"C:\Program Files\File Converter\ffmpeg.exe")
BASE = "https://img.eftarkov.com/upFiles/images/rw/"

PORTRAITS = {
    "tagilla": "Tagilla-1.webp",
    "killa": "Killa-1.webp",
    "sanitar": "Sanitar-1.webp",
    "glukhar": "Glukhar-1.webp",
    "reshala": "Reshala-1.webp",
    "shturman": "Shturman-1.webp",
    "kaban": "Kaban-1.webp",
    "kollontay": "Kollontay-1.webp",
    "zryachiy": "Zryachiy-1.webp",
    "cultist": "Cultist priest-1.webp",
    "knight": "Knight-1.webp",
    "birdeye": "Birdeye-1.webp",
    "big_pipe": "Big Pipe-1.webp",
    "shadow_tagilla": "Shadow of Tagilla-1.webp",
    "partisan": "Partisan-1.webp",
    "vengeful_killa": "Vengeful Killa-1.webp",
    "scav": "Scavs-1.webp",
    "rogue": "Rogue-1.webp",
    "raider": "Raider-1.webp",
    "usec": "https://img.eftarkov.com/upFiles/infoImg/202310290641201147.webp",
    "bear": "https://img.eftarkov.com/upFiles/infoImg/202310290628176602.webp",
    "sanitar_follower": "Sanitarfollower.webp",
    "glukhar_assault": "Glukharassaultfollower.webp",
    "glukhar_scout": "Glukharscoutfollower.webp",
    "glukhar_security": "Glukharsecurityfollower.webp",
    "reshala_follower": "Reshalafollower.webp",
    "shturman_follower": "Shturmanfollower.webp",
    "basmach": "Basmach.webp",
    "gus": "Gus.webp",
    "kaban_assault": "Kabanassaultfollower.webp",
    "kaban_sniper": "Kabansniperfollower.webp",
    "kollontay_security": "Kollontaysecurityfollower.webp",
    "kollontay_assault": "Kollontayassaultfollower.webp",
    "zryachiy_follower": "Zryachiyfollower.webp",
    "cultist_warrior": "Cultistwarrior.webp",
}


def main() -> int:
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--only", nargs="+", choices=sorted(PORTRAITS),
                        help="Refresh only selected portraits; omitted means all.")
    args = parser.parse_args()
    if not FFMPEG.exists():
        print(f"ffmpeg not found: {FFMPEG}", file=sys.stderr)
        return 2

    OUTPUT.mkdir(parents=True, exist_ok=True)
    failures = []
    for key, source_name in PORTRAITS.items():
        if args.only and key not in args.only:
            continue
        source = OUTPUT / f".{key}.webp"
        target = OUTPUT / f"{key}.png"
        url = source_name if source_name.startswith("https://") else BASE + urllib.parse.quote(source_name)
        try:
            request = urllib.request.Request(url, headers={"User-Agent": "Mozilla/5.0"})
            with urllib.request.urlopen(request, timeout=30) as response:
                source.write_bytes(response.read())
            subprocess.run(
                [
                    str(FFMPEG), "-y", "-loglevel", "error", "-i", str(source),
                    "-vf", "scale=384:768:force_original_aspect_ratio=decrease",
                    "-compression_level", "9", str(target),
                ],
                check=True,
            )
            print(f"{key}: {target.stat().st_size} bytes")
        except Exception as exc:
            failures.append((key, str(exc)))
            print(f"{key}: FAILED: {exc}", file=sys.stderr)
        finally:
            source.unlink(missing_ok=True)

    if failures:
        print(f"{len(failures)} portrait(s) failed", file=sys.stderr)
        return 1
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
