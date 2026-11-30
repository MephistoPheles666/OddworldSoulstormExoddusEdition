"""Write address -> method name and type -> field offsets for the disassembler (reads game files only)."""
import os, pathlib, struct, sys
HERE = pathlib.Path(__file__).resolve().parent
ns = {"__file__": str(HERE / "shared_code.py")}
exec((HERE / "shared_code.py").read_text(encoding="utf8").split("sys.path.insert(0, str(HERE))")[0], ns)
types, u64, off, pe = ns["types"], ns["u64"], ns["off"], ns["pe"]
METADATA_REGISTRATION = 0x1823159D0  # "metareg" in BepInEx's first-launch log
count, table = u64(METADATA_REGISTRATION + 80), u64(METADATA_REGISTRATION + 88)
assert count == len(types), (count, len(types))
out = pathlib.Path(sys.argv[1])
with out.open("w", encoding="utf8") as f:
    for address, names in ns["by_address"].items():
        f.write(f"M\t{address:x}\t{len(names)}\t{names[0]}\n")
    for i, t in enumerate(types):
        array = u64(table + 8 * i)
        if not array or off(array) is None:
            continue
        for j, name in enumerate(t["fields"]):
            value = struct.unpack_from("<i", pe, off(array) + 4 * j)[0]
            f.write(f"F\t{t['full']}\t{value & 0xffffffff:x}\t{name}\n")
print("ok", out)
