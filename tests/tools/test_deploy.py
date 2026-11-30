import importlib.util, pathlib, tempfile, unittest

SCRIPT = pathlib.Path(__file__).resolve().parents[2] / "tools" / "deploy.py"


def load():
    spec = importlib.util.spec_from_file_location("deploy", SCRIPT)
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class Deploy(unittest.TestCase):
    def setUp(self):
        self.tmp = pathlib.Path(tempfile.mkdtemp())
        self.out, self.dest = self.tmp / "out", self.tmp / "plugins" / "ExoddusMod"
        self.out.mkdir()
        for name in ("ExoddusMod.dll", "ExoddusMod.Core.dll"):
            (self.out / name).write_bytes(name.encode())
        self.probes = self.tmp / "probes.txt"
        self.probes.write_text("new")

    def deploy(self, **kw):
        load().install(self.out, self.probes, self.dest, **kw)

    def test_copies_dlls_and_probe_list(self):
        self.deploy()
        self.assertEqual((self.dest / "ExoddusMod.dll").read_bytes(), b"ExoddusMod.dll")
        self.assertEqual((self.dest / "ExoddusMod.Core.dll").read_bytes(), b"ExoddusMod.Core.dll")
        self.assertEqual((self.dest / "probes.txt").read_text(), "new")

    def test_keeps_edited_probe_list_unless_reset(self):
        self.deploy()
        (self.dest / "probes.txt").write_text("edited")
        self.deploy()
        self.assertEqual((self.dest / "probes.txt").read_text(), "edited")
        self.deploy(reset_probes=True)
        self.assertEqual((self.dest / "probes.txt").read_text(), "new")

    def test_missing_dll_copies_nothing(self):
        (self.out / "ExoddusMod.Core.dll").unlink()
        module = load()  # outside assertRaises: a missing script must not satisfy this test
        with self.assertRaises(FileNotFoundError):
            module.install(self.out, self.probes, self.dest)
        self.assertFalse(self.dest.exists())

    def test_works_before_a_probe_list_exists(self):
        self.probes.unlink()
        self.deploy()
        self.assertFalse((self.dest / "probes.txt").exists())


if __name__ == "__main__":
    unittest.main()
