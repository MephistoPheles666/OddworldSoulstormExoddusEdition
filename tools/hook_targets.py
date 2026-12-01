"""Every game method the plugin hooks: active probe lines plus each AccessTools.Method(...) in the feature code."""
import re

PATCH = re.compile(r'AccessTools\.Method\(\s*typeof\(global::([\w.]+)\)\s*,\s*"(\w+)"')


def collect(plugin_dir):
    targets = []
    for line in (plugin_dir / "probes.txt").read_text(encoding="utf8").splitlines():
        if re.match(r"[A-Z]\w*(\.\w+)+$", line.strip()):
            targets.append(line.strip())
    for source in sorted((plugin_dir / "Features").glob("*.cs")):
        code = source.read_text(encoding="utf8")
        found = PATCH.findall(code)
        # A target built from a variable cannot be checked, and an unchecked hook can crash the game's start.
        if code.count("AccessTools.Method(") != len(found):
            raise ValueError(f"{source.name}: a hook target is not written out as typeof(global::X), \"Method\"")
        targets += [f"{t}.{m}" for t, m in found]
    return list(dict.fromkeys(targets))
