"""Zips the exported Xcode project (src/game/Builds/ios) for the cloud Mac build. See README.md.

    python tools/ios-build/pack.py [exported folder] [output.zip]
"""
import sys
import zipfile
from pathlib import Path

ROOT = Path(__file__).resolve().parents[2]
LIMIT = 2 * 1024**3  # GitHub release asset limit


def main() -> int:
    source = Path(sys.argv[1]) if len(sys.argv) > 1 else ROOT / "src/game/Builds/ios"
    output = Path(sys.argv[2]) if len(sys.argv) > 2 else ROOT / "src/game/Builds/xcode-project.zip"
    if not (source / "Unity-iPhone.xcodeproj/project.pbxproj").is_file():
        print(f"Xcode 프로젝트가 없습니다: {source}")
        return 1
    files = sorted(path for path in source.rglob("*") if path.is_file())
    with zipfile.ZipFile(output, "w", zipfile.ZIP_DEFLATED, compresslevel=6) as archive:
        for path in files:
            archive.write(path, path.relative_to(source).as_posix())
    size = output.stat().st_size
    print(f"{output}: 파일 {len(files)}개, {size / 1024**2:.0f} MB")
    if size >= LIMIT:
        print("GitHub 릴리스 파일 한도(2GB)를 넘습니다.")
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
