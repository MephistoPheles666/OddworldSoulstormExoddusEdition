// Usage: disasm <symbols.tsv> <GameAssembly.dll> <Type.Method> ... [--full]
// Prints, per method, the calls it makes (named) and the offsets it touches on its own object, in order.
using System.Globalization;
using Iced.Intel;

var methods = new Dictionary<ulong, (int Shared, string Name)>();
var byName = new Dictionary<string, List<ulong>>();
var fields = new Dictionary<string, Dictionary<long, string>>();
foreach (var line in File.ReadLines(args[0]))
{
    var p = line.Split('\t');
    if (p[0] == "M")
    {
        var a = ulong.Parse(p[1], NumberStyles.HexNumber);
        methods[a] = (int.Parse(p[2]), p[3]);
        if (!byName.TryGetValue(p[3], out var list)) byName[p[3]] = list = new();
        list.Add(a);
    }
    else
    {
        if (!fields.TryGetValue(p[1], out var map)) fields[p[1]] = map = new();
        map.TryAdd(long.Parse(p[2], NumberStyles.HexNumber), p[3]);
    }
}

var image = File.ReadAllBytes(args[1]);
var nt = BitConverter.ToInt32(image, 0x3C);
var sectionCount = BitConverter.ToUInt16(image, nt + 6);
var optional = BitConverter.ToUInt16(image, nt + 20);
var imageBase = BitConverter.ToUInt64(image, nt + 48);
var sections = Enumerable.Range(0, sectionCount).Select(i => nt + 24 + optional + 40 * i)
    .Select(o => (Start: imageBase + BitConverter.ToUInt32(image, o + 12), Size: BitConverter.ToUInt32(image, o + 16), Raw: BitConverter.ToUInt32(image, o + 20))).ToArray();
var starts = methods.Keys.OrderBy(a => a).ToArray();
var full = args.Contains("--full");

foreach (var wanted in args.Skip(2).Where(a => a != "--full"))
{
    if (!byName.TryGetValue(wanted, out var addresses)) { Console.WriteLine($"## {wanted}: not found"); continue; }
    var type = wanted[..wanted.LastIndexOf('.')];
    foreach (var address in addresses)
    {
        var next = starts.FirstOrDefault(s => s > address);
        var length = (int)Math.Min(next - address, 6000UL);
        var section = sections.First(s => address >= s.Start && address < s.Start + s.Size);
        var offset = (int)(address - section.Start + section.Raw);
        var decoder = Decoder.Create(64, new ByteArrayCodeReader(image, offset, length));
        decoder.IP = address;
        var formatter = new IntelFormatter();
        var output = new StringOutput();
        Console.WriteLine($"## {wanted} @ {address:x} ({length} bytes)");
        while (decoder.IP < address + (ulong)length)
        {
            var instruction = decoder.Decode();
            if (instruction.Mnemonic == Mnemonic.Int3) break;
            var notes = new List<string>();
            if ((instruction.FlowControl is FlowControl.Call or FlowControl.UnconditionalBranch) && instruction.Op0Kind == OpKind.NearBranch64
                && methods.TryGetValue(instruction.NearBranchTarget, out var callee))
                notes.Add($"CALL {callee.Name}{(callee.Shared > 1 ? $" (shared x{callee.Shared})" : "")}");
            if (instruction.MemoryBase is not (Register.None or Register.RSP or Register.RBP or Register.RIP)
                && fields.TryGetValue(type, out var own) && own.TryGetValue((long)instruction.MemoryDisplacement64, out var field)
                && instruction.MemoryDisplacement64 >= 0x18)
                notes.Add($"field? {field}");
            if (!full && notes.Count == 0 && instruction.FlowControl is not (FlowControl.ConditionalBranch or FlowControl.Return)) continue;
            formatter.Format(instruction, output);
            Console.WriteLine($"  {instruction.IP:x}  {output.ToStringAndReset(),-52} {string.Join("; ", notes)}");
        }
    }
}
