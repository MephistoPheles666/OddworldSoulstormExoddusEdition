using System;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
namespace ExoddusMod.Plugin.Features
{
    /// <summary>A standalone single-sound node referencing native voice media without its random idle parent.</summary>
    internal static class GasComplaint
    {
        private const uint Event = 0x7E1D5201;
        // The previous media was rejected by the owner as a sigh. Do not play any substitute before verification.
        private static readonly bool ComplaintVerified = false;
        private static IntPtr _bankMemory;
        private static bool _ready;
        public static void Play(global::MudokonSlave mud)
        {
            if (!ComplaintVerified)
            {
                Probe.Note($"BREWFART recovered Mudokon {mud.name}: unverified complaint omitted; no sigh substitute");
                return;
            }
            if (!_ready)
            {
                var result = global::AkSoundEngine.LoadBank("VO_Mudokons", out var originalBank);
                if (result != global::AKRESULT.AK_Success && result != global::AKRESULT.AK_BankAlreadyLoaded)
                    throw new InvalidOperationException("Native Mudokon voice bank: " + result);
                using var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("ExoddusMod.GasComplaint.bnk");
                if (stream == null) throw new InvalidOperationException("Gas complaint event bank unavailable");
                using var data = new MemoryStream(); stream.CopyTo(data);
                var bytes = data.ToArray();
                var memory = Marshal.AllocHGlobal(bytes.Length);
                try
                {
                    Marshal.Copy(bytes, 0, memory, bytes.Length);
                    result = global::AkSoundEngine.LoadBankMemoryView(memory, (uint)bytes.Length, out var bank);
                    if (result != global::AKRESULT.AK_Success)
                        throw new InvalidOperationException("Gas complaint event bank: " + result);
                    // Wwise memory-view requires this tiny buffer to remain resident for the bank's lifetime.
                    _bankMemory = memory; memory = IntPtr.Zero; _ready = true;
                    Probe.Note($"BREWFART single-sound complaint bank v2 loaded: {bank}, media=92394624, random parent removed");
                }
                finally { if (memory != IntPtr.Zero) Marshal.FreeHGlobal(memory); }
            }
            // Recovery may already have started the native random idle response. Stop that event on this actor only.
            global::AkSoundEngine.ExecuteActionOnEvent(3030196359u,
                global::AkActionOnEventType.AkActionOnEventType_Stop, mud.gameObject, 40,
                global::AkCurveInterpolation.AkCurveInterpolation_Linear);
            var playing = global::AkSoundEngine.PostEvent(Event, mud.gameObject);
            Probe.Note($"BREWFART recovered Mudokon {mud.name}: fixed media=92394624; playing={playing}");
        }
    }
}
