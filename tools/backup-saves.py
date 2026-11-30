"""Back up the Soulstorm save folder and verify every copied file by SHA256."""
import argparse, datetime, hashlib, os, pathlib, shutil, sys

DEFAULT_SOURCE = (pathlib.Path(os.environ.get("USERPROFILE", "")) / "AppData" / "LocalLow"
                  / "Oddworld Inhabitants Inc" / "Oddworld_ Soulstorm Enhanced Edition")
DEFAULT_ROOT = pathlib.Path(__file__).resolve().parents[1] / "backup"


def sha256(path):
    return hashlib.sha256(path.read_bytes()).hexdigest()


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--source", type=pathlib.Path, default=DEFAULT_SOURCE)
    ap.add_argument("--backup-root", type=pathlib.Path, default=DEFAULT_ROOT)
    args = ap.parse_args()

    if not args.source.is_dir():
        sys.exit(f"Save folder not found: {args.source}")
    files = [p for p in args.source.rglob("*") if p.is_file()]
    if not any(p.suffix.lower() == ".odd" for p in files):
        sys.exit(f"No .odd save files in: {args.source}")

    target = args.backup_root / f"saves-{datetime.datetime.now():%Y%m%d-%H%M%S}"
    target.mkdir(parents=True, exist_ok=False)  # never overwrites an earlier backup
    for source in files:
        copy = target / source.relative_to(args.source)
        copy.parent.mkdir(parents=True, exist_ok=True)
        shutil.copy2(source, copy)
        if sha256(source) != sha256(copy):
            sys.exit(f"Hash mismatch: {source}")
    print(f"Backed up and verified {len(files)} files to {target}")


if __name__ == "__main__":
    main()
