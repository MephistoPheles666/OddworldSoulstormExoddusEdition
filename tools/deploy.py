"""Build the plugin (Release) and copy it into the game's BepInEx/plugins folder."""
import argparse, pathlib, shutil, subprocess, sys

REPO = pathlib.Path(__file__).resolve().parents[1]
PROJECT = REPO / "src" / "ExoddusMod.Plugin"
DEST = REPO.parent / "BepInEx" / "plugins" / "ExoddusMod"
DLLS = ("ExoddusMod.dll", "ExoddusMod.Core.dll")


def install(build_output, probes_source, dest, reset_probes=False):
    """Copy the DLLs; keep an already deployed probes.txt unless reset_probes."""
    sources = [build_output / name for name in DLLS]
    for source in sources:
        if not source.is_file():
            raise FileNotFoundError(source)  # check everything before copying anything
    dest.mkdir(parents=True, exist_ok=True)
    for source in sources:
        shutil.copy2(source, dest / source.name)
    probes = dest / "probes.txt"
    if probes_source.is_file() and (reset_probes or not probes.exists()):
        shutil.copy2(probes_source, probes)


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--reset-probes", action="store_true", help="overwrite the deployed probes.txt")
    args = ap.parse_args()
    build = subprocess.run(["dotnet", "build", str(PROJECT), "-c", "Release", "-nologo", "-v", "quiet"])
    if build.returncode != 0:
        sys.exit("Build failed, nothing copied.")
    install(PROJECT / "bin" / "Release" / "net6.0", PROJECT / "probes.txt", DEST, args.reset_probes)
    print(f"Deployed to {DEST}")


if __name__ == "__main__":
    main()
