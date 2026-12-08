"""Build the installer: plugin (Release) + untouched BepInEx package -> payload, run the tests, compile the exe.

Without licence texts in installer/licenses the result is named so that it is not passed on by mistake.
With --pictures DIR the window's pages are also drawn into DIR.
"""
import argparse, pathlib, shutil, subprocess, sys, tempfile, zipfile

HERE = pathlib.Path(__file__).resolve().parent
REPO = HERE.parent
CSC = pathlib.Path(r"C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe")
VERSION = "1.0.0"
BEPINEX = REPO / "downloads" / "bepinex-793" / "BepInEx-Unity.IL2CPP-win-x64-6.0.0-be.793+dbc82f0.zip"
PLUGIN = REPO / "src" / "ExoddusMod.Plugin"
MOD = "BepInEx/plugins/ExoddusMod/"
# The loader's own default opens a console window beside the game.
LOADER_CONFIG = "[Logging.Console]\r\n\r\nEnabled = false\r\n"
FORBIDDEN = ("interop/", "unity-libs/", "/logs/", "probes.txt", "local.exoddusmod.cfg", "carried-items", "gameassembly", ".odd")
REFERENCES = ["System.dll", "System.Core.dll", "System.Drawing.dll", "System.Windows.Forms.dll", "System.IO.Compression.dll"]


def run(*command):
    if subprocess.run([str(c) for c in command]).returncode != 0:
        sys.exit("Failed: " + " ".join(str(c) for c in command[:3]))


def csc(out, sources, *options):
    run(CSC, "/nologo", "/utf8output", "/codepage:65001", "/warnaserror", "/optimize+", f"/out:{out}",
        *[f"/r:{r}" for r in REFERENCES], *options, *sources)


def licences():
    return sorted((HERE / "licenses").glob("*.txt"))


def make_payload(path):
    release = PLUGIN / "bin" / "Release" / "net6.0"
    with zipfile.ZipFile(BEPINEX) as source, zipfile.ZipFile(path, "w", zipfile.ZIP_DEFLATED) as out:
        for item in source.infolist():
            if not item.is_dir():
                out.writestr(item.filename, source.read(item))
        out.writestr("BepInEx/config/BepInEx.cfg", LOADER_CONFIG)
        for name in ("ExoddusMod.dll", "ExoddusMod.Core.dll"):
            out.write(release / name, MOD + name)
        for text in licences():
            out.write(text, MOD + "licenses/" + text.name)
    with zipfile.ZipFile(path) as check:
        bad = [n for n in check.namelist() if any(f in n.lower() for f in FORBIDDEN)]
        if bad:
            sys.exit(f"Must not be in the package: {bad}")


def main():
    ap = argparse.ArgumentParser(description=__doc__)
    ap.add_argument("--pictures", type=pathlib.Path)
    args = ap.parse_args()

    run("dotnet", "build", PLUGIN, "-c", "Release", "-nologo", "-v", "quiet")
    dist = REPO / "dist"
    dist.mkdir(exist_ok=True)
    cover = HERE / "assets" / "cover.jpg"
    with tempfile.TemporaryDirectory() as temp:
        temp = pathlib.Path(temp)
        sources = sorted((HERE / "src").glob("*.cs"))

        csc(temp / "tests.exe", [HERE / "src" / "Core.cs", HERE / "tests" / "Tests.cs"], "/target:exe")
        run(temp / "tests.exe")

        if args.pictures:
            args.pictures.mkdir(parents=True, exist_ok=True)
            window = [s for s in sources if s.name != "Program.cs"]
            csc(temp / "pictures.exe", window + [HERE / "tests" / "Pictures.cs"], "/target:winexe",
                f"/win32manifest:{HERE / 'app.manifest'}")
            run(temp / "pictures.exe", cover, args.pictures.resolve(), bool(licences()))

        make_payload(temp / "payload.zip")
        options = ["/target:winexe", f"/win32manifest:{HERE / 'app.manifest'}",
                   f"/resource:{temp / 'payload.zip'},payload.zip", f"/resource:{cover},cover.jpg"]
        magick = shutil.which("magick")
        if magick:
            # An icon cut from the cover (the faces).
            run(magick, cover, "-crop", "620x620+300+80", "+repage",
                "-define", "icon:auto-resize=256,64,48,32,16", temp / "setup.ico")
            options.append(f"/win32icon:{temp / 'setup.ico'}")

        suffix = "-NOT-FOR-DISTRIBUTION"
        if licences():
            (temp / "releasable").write_text("yes")
            options.append(f"/resource:{temp / 'releasable'},releasable")
            suffix = ""
        target = dist / f"ExoddusMod-Setup-{VERSION}{suffix}.exe"
        csc(target, sources, *options)
    print(f"{target}  ({target.stat().st_size / 1e6:.1f} MB), licence texts: {len(licences())}")


if __name__ == "__main__":
    main()
