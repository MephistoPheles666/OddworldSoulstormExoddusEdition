import importlib.util, pathlib, tempfile, unittest

TOOLS = pathlib.Path(__file__).resolve().parents[2] / "tools"


def load():
    spec = importlib.util.spec_from_file_location("hook_targets", TOOLS / "hook_targets.py")
    module = importlib.util.module_from_spec(spec)
    spec.loader.exec_module(module)
    return module


class HookTargets(unittest.TestCase):
    def test_reads_active_probe_lines_and_every_feature_patch(self):
        tmp = pathlib.Path(tempfile.mkdtemp())
        (tmp / "Features").mkdir()
        (tmp / "probes.txt").write_text("# 1: x\nGreeter.ZapCharacter\n#Greeter.ReceiveDamage  (UNSAFE)\n")
        (tmp / "Features" / "A.cs").write_text(
            'harmony.Patch(AccessTools.Method(typeof(global::Movie), "Update"), prefix: p);\n'
            'harmony.Patch(AccessTools.Method(typeof(global::Projectile),\n    "OddUpdate"));\n')
        self.assertEqual(load().collect(tmp), ["Greeter.ZapCharacter", "Movie.Update", "Projectile.OddUpdate"])

    def test_a_hook_whose_target_cannot_be_read_stops_the_check(self):
        tmp = pathlib.Path(tempfile.mkdtemp())
        (tmp / "Features").mkdir()
        (tmp / "probes.txt").write_text("")
        (tmp / "Features" / "A.cs").write_text(
            'foreach (var name in names) harmony.Patch(AccessTools.Method(typeof(global::Movie), name), p);')
        with self.assertRaisesRegex(ValueError, "A.cs"):
            load().collect(tmp)

    def test_the_real_sources_include_the_feature_hooks(self):
        targets = load().collect(TOOLS.parent / "src" / "ExoddusMod.Plugin")
        for name in ("CutsceneHandler.OddUpdate", "Movie.Update", "ThrowablePickup.OddFixedUpdate",
                     "ThrowablePickup.HandleEnvironmentHitV2", "Projectile.OddUpdate",
                     "ChantSuppressor.GetPossessionOrbInRange", "ChantSuppressor.GetCharacterChantingInRange",
                     "ChantSuppressor.GetPossessedCharacterInRange", "Greeter.ZapCharacter"):
            self.assertIn(name, targets)


if __name__ == "__main__":
    unittest.main()
