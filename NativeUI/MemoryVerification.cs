using System.Diagnostics;
using System.Runtime.InteropServices;
using CupheadMusicPlayer.Engine.Memory;

namespace CupheadTrainingApp.Native;

internal static class MemoryVerification
{
    sealed class FixedPointer(nint address) : IFindPointer
    {
        public PointerVersion Version => PointerVersion.Steam115;
        public nint FindPointer(Process program) => address;
        public bool FoundBaseAddress() => true;
        public void VerifyPointer(Process program, ref nint pointer)
        {
            pointer = address;
        }
    }

    public static void Run(Action<bool, string> check)
    {
        using var process = Process.GetCurrentProcess();
        nint address = Marshal.AllocHGlobal(16);
        try
        {
            MemoryReader.Update64Bit(process);
            Marshal.WriteInt64(address, 0x102030405060708);
            var bytes = new byte[8];
            check(WinAPI.ReadProcessMemory(process.Handle, address, bytes, bytes.Length, out int read) && read == 8,
                "Memory reads must return the pointer-sized native byte count safely");
            check(process.Read<long>(address) == 0x102030405060708, "Typed memory read must preserve all bytes");
            try
            {
                process.Read<int>((nint)1);
                throw new InvalidOperationException("An invalid memory read was accepted");
            }
            catch (IOException) { }
            var pointer = new ProgramPointer(new FixedPointer(address));
            check(pointer.Version == PointerVersion.Unknown, "An unresolved pointer must not claim a game version");
            check(pointer.GetPointer(process) == address && pointer.Version == PointerVersion.Steam115,
                "A resolved pointer uses its finder's version");
            pointer.GetPointer(null);
            check(pointer.Version == PointerVersion.Unknown, "Detaching must clear the pointer version");
            var searcher = new MemorySearcher();
            check(searcher.VerifySignature(process, address, "08070605????????"), "Signature verification supports wildcard bytes");
            check(!searcher.VerifySignature(process, address, "FFFFFFFF"), "A mismatched signature must be rejected");
        }
        finally { Marshal.FreeHGlobal(address); }
    }
}
