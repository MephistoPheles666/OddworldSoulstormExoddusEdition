"""Build a standalone single-sound event for the native 'This guy stinks' media. No media copied."""
from pathlib import Path
import struct
ROOT = Path(__file__).resolve().parents[1]
SOURCE = ROOT.parent / 'soulstorm_Data/StreamingAssets/Audio/GeneratedSoundBanks/Windows/English(US)/VO_Mudokons.bnk'
EVENT = 0x7E1D5201
ACTION = 0x7E1D5202
BANK = 0x7E1D5203
DIRECT_SOUND = 0x7E1D5204
SOUND = 273853176
MEDIA = 92394624

def chunk(tag, data): return tag + struct.pack('<I', len(data)) + data

def build(source):
    chunks = {}; at = 0
    while at < len(source):
        tag, size = struct.unpack_from('<4sI', source, at)
        chunks[tag] = source[at+8:at+8+size]; at += 8 + size
    hirc = chunks[b'HIRC']; nodes = {}; at = 4
    for _ in range(struct.unpack_from('<I', hirc)[0]):
        kind, size = struct.unpack_from('<BI', hirc, at)
        data = hirc[at+5:at+5+size]; nodes[struct.unpack_from('<I',data)[0]] = (kind,data); at += 5 + size
    kind, sound = nodes[SOUND]
    assert kind == 2 and struct.unpack_from('<I',sound,9)[0] == MEDIA
    kind, event = nodes[3030196359]  # Play_VO_Mudslave_ReturnToIdle
    assert kind == 4 and event[4] == 1
    kind, action = nodes[struct.unpack_from('<I',event,5)[0]]
    assert kind == 3 and action[4:6] == bytes([3,4]) # game-object Play
    # A Play action aimed at a child still follows its playable parent. Clone the source without that random parent.
    parent = struct.unpack_from('<I',sound,27)[0]
    assert parent in nodes and nodes[parent][0] in (5,6), 'expected native random/switch parent'
    parent_bytes = struct.pack('<I',parent)
    assert sound.count(parent_bytes) == 1
    parent_offset = sound.index(parent_bytes)
    assert parent_offset == 27, 'unexpected Sound NodeBase layout'
    sound = bytearray(sound)
    struct.pack_into('<I',sound,0,DIRECT_SOUND)
    struct.pack_into('<I',sound,parent_offset,0)
    action = bytearray(action)
    struct.pack_into('<I',action,0,ACTION)
    struct.pack_into('<I',action,6,DIRECT_SOUND)
    assert struct.unpack_from('<I',action,len(action)-4)[0] == struct.unpack_from('<I',chunks[b'BKHD'],4)[0]
    struct.pack_into('<I',action,len(action)-4,BANK)
    event = struct.pack('<IBI', EVENT, 1, ACTION)
    header = bytearray(chunks[b'BKHD']); struct.pack_into('<I',header,4,BANK)
    hirc = struct.pack('<I',3) + struct.pack('<BI',2,len(sound)) + sound + struct.pack('<BI',3,len(action)) + action + struct.pack('<BI',4,len(event)) + event
    return chunk(b'BKHD',header) + chunk(b'HIRC',hirc)

if __name__ == '__main__':
    out = ROOT/'src/ExoddusMod.Plugin/Assets/GasComplaint.bnk'; out.parent.mkdir(exist_ok=True)
    out.write_bytes(build(SOURCE.read_bytes()))
    print('Single-sound gas complaint bank:',out.stat().st_size,'bytes; references native sound',SOUND)
