"""Every game method the plugin hooks: active probe lines plus each AccessTools.Method(...) in the feature code."""
import re

PATCH = re.compile(r'AccessTools\.Method\(\s*typeof\(global::([\w.]+)\)\s*,\s*"(\w+)"')


def collect(plugin_dir):
    targets = []
    for line in (plugin_dir / "probes.txt").read_text(encoding="utf8").splitlines():
        if re.match(r"[A-Z]\w*(\.\w+)+$", line.strip()):
            targets.append(line.strip())
    for source in sorted((plugin_dir / "Features").glob("*.cs")):
        targets += [f"{t}.{m}" for t, m in PATCH.findall(source.read_text(encoding="utf8"))]
    return list(dict.fromkeys(targets))
