"""Which probe targets share their native code with other methods? Reads GameAssembly.dll and the metadata only.

IL2CPP builds can fold identical function bodies into one address. A hook on such an address also fires for every
other method that shares it, with a foreign object behind it.
"""
import collections, pathlib, re, struct, sys

HERE = pathlib.Path(__file__).resolve().parent
GAME = HERE.parents[1]
CODE_REGISTRATION = 0x182312000  # "Got Binary codereg" in BepInEx's first-launch log

ns = {}
src = (HERE / "meta.py").read_text(encoding="utf8").split("mode, pat")[0]
exec(src, ns)
d, S, s, types = ns["d"], ns["S"], ns["s"], ns["types"]

pe = (GAME / "GameAssembly.dll").read_bytes()
nt = struct.unpack_from("<I", pe, 0x3C)[0]
n_sections, opt_size = struct.unpack_from("<H", pe, nt + 6)[0], struct.unpack_from("<H", pe, nt + 20)[0]
image_base = struct.unpack_from("<Q", pe, nt + 24 + 24)[0]
sections = []
for i in range(n_sections):
    o = nt + 24 + opt_size + 40 * i
    vsize, va, rsize, raw = struct.unpack_from("<4I", pe, o + 8)
    sections.append((image_base + va, max(vsize, rsize), raw, rsize))


def off(va):
    for start, size, raw, rsize in sections:
        if start <= va < start + size and va - start < rsize:
            return raw + va - start
    return None


def u64(va):
    return struct.unpack_from("<Q", pe, off(va))[0]


def cstr(va):
    o = off(va)
    return pe[o:pe.index(b"\0", o)].decode("ascii", "replace")


# Find codeGenModules: the last (count, pointer) pair whose first module has a "*.dll" name.
modules = None
for k in range(10, 18):
    count, ptr = u64(CODE_REGISTRATION + 8 * k), u64(CODE_REGISTRATION + 8 * k + 8)
    if 0 < count < 400 and off(ptr) is not None:
        first = u64(ptr)
        if off(first) is not None and off(u64(first)) is not None and cstr(u64(first)).endswith(".dll"):
            modules = [u64(ptr + 8 * i) for i in range(count)]
if modules is None:
    sys.exit("codeGenModules not found")

pointers = {cstr(u64(m)): (u64(m + 8), u64(m + 16)) for m in modules}  # name -> (count, array)

# image table: which types belong to which dll
hdr = struct.unpack_from("<66i", d, 8)
images_off, images_size = hdr[2 * 20], hdr[2 * 20 + 1]
IMAGE = 40
assert images_size % IMAGE == 0, images_size
owner = {}
for i in range(images_size // IMAGE):
    name_index, _asm, type_start, type_count = struct.unpack_from("<iiiI", d, images_off + IMAGE * i)
    for t in range(type_start, type_start + type_count):
        owner[t] = s(name_index)

by_address = collections.defaultdict(list)
address_of = collections.defaultdict(list)
aliases = {}  # "Namespace.Type.Method" -> "Type.Method"
for index, t in enumerate(types):
    module = owner.get(index)
    if module not in pointers:
        continue
    count, array = pointers[module]
    o = S["typeDefs"][0] + index * ns["TD"]
    v = struct.unpack_from("<17i8H2I", d, o)
    method_start, method_count = v[10], v[17]
    for j in range(method_count):
        mo = S["methods"][0] + (method_start + j) * ns["MD"]
        m = struct.unpack_from("<6i4H", d, mo)
        rid = m[5] & 0x00FFFFFF
        if not 0 < rid <= count:
            continue
        address = u64(array + 8 * (rid - 1))
        if address:
            full = f"{t['full']}.{s(m[0])}"
            by_address[address].append(full)
            address_of[full].append(address)
            if t["ns"]:
                aliases[f"{t['ns']}.{full}"] = full

sys.path.insert(0, str(HERE))  # the script runs with -I, which leaves its own folder off the path
from hook_targets import collect

targets = collect(HERE.parent / "src" / "ExoddusMod.Plugin")
problems = 0
for written in targets:
    target = aliases.get(written, written)
    if target not in address_of:
        problems += 1
        print(f"NO ADDRESS  {target}")
        continue
    for address in address_of[target]:
        others = [x for x in by_address[address] if x != target]
        if others:
            problems += 1
            print(f"SHARED      {target} @ {address:#x} with {len(others)} others, e.g. {others[:4]}")
print(f"checked {len(targets)} active targets, unsafe: {problems}")
sys.exit(1 if problems or not targets else 0)
