import struct, sys, re

P = r"B:\Program Files (x86)\Steam\steamapps\common\Oddworld Soulstorm\soulstorm_Data\il2cpp_data\Metadata\global-metadata.dat"
d = open(P, "rb").read()
hdr = struct.unpack_from("<66i", d, 8)
names = ["stringLiteral", "stringLiteralData", "string", "events", "properties", "methods",
         "paramDefaults", "fieldDefaults", "defaultData", "marshaled", "parameters", "fields",
         "genericParams", "genericConstraints", "genericContainers", "nestedTypes",
         "interfaces", "vtable", "interfaceOffsets", "typeDefs"]
S = {n: (hdr[2 * i], hdr[2 * i + 1]) for i, n in enumerate(names)}

def s(i):
    o = S["string"][0] + i
    return d[o:d.index(b"\0", o)].decode("utf8", "replace")

TD, MD, FD = 92, 32, 12
for n, sz in (("typeDefs", TD), ("methods", MD), ("fields", FD)):
    assert S[n][1] % sz == 0, (n, S[n])

types = []
for k in range(S["typeDefs"][1] // TD):
    o = S["typeDefs"][0] + k * TD
    v = struct.unpack_from("<17i8H2I", d, o)
    t = dict(i=k, name=s(v[0]), ns=s(v[1]), byval=v[2], declaring=v[4], parent=v[5], enum=None)
    fs, ms, mc, fc = v[9], v[10], v[17], v[19]
    t["fields"] = [s(struct.unpack_from("<i", d, S["fields"][0] + (fs + j) * FD)[0]) for j in range(fc)]
    t["methods"] = []
    for j in range(mc):
        mo = S["methods"][0] + (ms + j) * MD
        m = struct.unpack_from("<6i4H", d, mo)
        ps = [s(struct.unpack_from("<i", d, S["parameters"][0] + (m[3] + p) * 12)[0]) for p in range(m[9])]
        t["methods"].append((s(m[0]), ps))
    types.append(t)

by_byval = {t["byval"]: t for t in types}
for t in types:
    n, p = t["name"], t["declaring"]
    if p >= 0 and p in by_byval:
        n = by_byval[p]["name"] + "." + n
    t["full"] = n

mode, pat = sys.argv[1], re.compile(sys.argv[2], re.I)
if mode == "types":          # type names matching
    for t in types:
        if pat.search(t["full"]):
            print(t["full"], f"f={len(t['fields'])} m={len(t['methods'])}")
elif mode == "dump":         # full dump of types matching
    for t in types:
        if pat.search(t["full"]):
            print("##", t["full"])
            print(" F:", " ".join(t["fields"]))
            print(" M:", " ".join(f"{a}({','.join(b)})" for a, b in t["methods"]))
elif mode == "members":      # fields/methods matching
    for t in types:
        f = [x for x in t["fields"] if pat.search(x)]
        m = [f"{a}({','.join(b)})" for a, b in t["methods"] if pat.search(a)]
        if f or m:
            print("##", t["full"], "| F:", " ".join(f), "| M:", " ".join(m))
