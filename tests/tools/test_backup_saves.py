import pathlib, subprocess, sys, tempfile, unittest

SCRIPT = pathlib.Path(__file__).resolve().parents[2] / "tools" / "backup-saves.py"


def run(source, root):
    return subprocess.run([sys.executable, "-I", str(SCRIPT), "--source", str(source), "--backup-root", str(root)],
                          capture_output=True, text=True)


class BackupSaves(unittest.TestCase):
    def setUp(self):
        self.tmp = pathlib.Path(tempfile.mkdtemp())
        self.src, self.root = self.tmp / "src", self.tmp / "backup"
        self.src.mkdir()

    def test_copies_all_files_byte_for_byte(self):
        (self.src / "Checkpoint0.odd").write_bytes(b"\x00\x01save")
        (self.src / "sub").mkdir()
        (self.src / "sub" / "steam_autocloud.vdf").write_bytes(b"v")
        r = run(self.src, self.root)
        self.assertEqual(r.returncode, 0, r.stderr)
        (made,) = self.root.iterdir()
        self.assertTrue(made.name.startswith("saves-"))
        self.assertEqual((made / "Checkpoint0.odd").read_bytes(), b"\x00\x01save")
        self.assertEqual((made / "sub" / "steam_autocloud.vdf").read_bytes(), b"v")

    def test_refuses_folder_without_saves(self):
        (self.src / "notes.txt").write_text("x")
        r = run(self.src, self.root)
        self.assertNotEqual(r.returncode, 0)
        self.assertIn("No .odd save files", r.stderr)
        self.assertFalse(self.root.exists())

    def test_refuses_missing_folder(self):
        r = run(self.tmp / "nope", self.root)
        self.assertNotEqual(r.returncode, 0)
        self.assertIn("Save folder not found", r.stderr)


if __name__ == "__main__":
    unittest.main()
