import importlib.util
import pathlib
import struct
import unittest
ROOT = pathlib.Path(__file__).resolve().parents[2]
spec = importlib.util.spec_from_file_location('build_gas_voice', ROOT/'tools/build_gas_voice.py')
voice = importlib.util.module_from_spec(spec); spec.loader.exec_module(voice)

class GasVoiceTest(unittest.TestCase):
    def test_event_only_bank_targets_one_original_sound(self):
        data = (ROOT/'src/ExoddusMod.Plugin/Assets/GasComplaint.bnk').read_bytes()
        chunks = {}; at = 0
        while at < len(data):
            tag, size = struct.unpack_from('<4sI',data,at)
            self.assertLessEqual(at+8+size,len(data))
            chunks[tag] = data[at+8:at+8+size]; at += 8+size
        self.assertEqual(at,len(data))
        self.assertEqual(set(chunks),{b'BKHD',b'HIRC'}) # no redistributed voice media
        self.assertEqual(struct.unpack_from('<I',chunks[b'BKHD'],4)[0],voice.BANK)
        hirc = chunks[b'HIRC']; self.assertEqual(struct.unpack_from('<I',hirc)[0],2)
        nodes = {}; at = 4
        while at < len(hirc):
            kind,size=struct.unpack_from('<BI',hirc,at); payload=hirc[at+5:at+5+size]
            nodes[kind] = payload; at += 5+size
        self.assertEqual(at,len(hirc))
        self.assertEqual(struct.unpack('<IBI',nodes[4]),(voice.EVENT,1,voice.ACTION))
        self.assertEqual(struct.unpack_from('<I',nodes[3])[0],voice.ACTION)
        self.assertEqual(nodes[3][4:6],bytes([3,4]))
        self.assertEqual(struct.unpack_from('<I',nodes[3],6)[0],voice.SOUND)

    def test_bank_reproduces_from_native_metadata(self):
        if not voice.SOURCE.exists(): self.skipTest('game audio bank not installed')
        expected = voice.build(voice.SOURCE.read_bytes())
        self.assertEqual(expected,(ROOT/'src/ExoddusMod.Plugin/Assets/GasComplaint.bnk').read_bytes())

if __name__ == '__main__': unittest.main()
