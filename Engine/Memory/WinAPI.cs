using System;
using System.Runtime.InteropServices;
using System.Text;

namespace CupheadMusicPlayer.Engine.Memory
{
    internal static class WinAPI
    {
        public static unsafe bool ReadProcessMemory(IntPtr process, IntPtr address, byte[] buffer, int size, out int bytesRead)
        {
            if ((uint)size > buffer.Length)
                throw new ArgumentOutOfRangeException(nameof(size));
            fixed (byte* destination = buffer)
            {
                bool success = ReadProcessMemoryFast(process, address, destination, (nuint)size, out var read);
                bytesRead = (int)Math.Min((nuint)size, read);
                return success;
            }
        }

        [DllImport("kernel32.dll", EntryPoint = "ReadProcessMemory", SetLastError = true)]
        public static extern unsafe bool ReadProcessMemoryFast(IntPtr process, IntPtr address, void* buffer, nuint size, out nuint bytesRead);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool IsWow64Process(IntPtr hProcess, [MarshalAs(UnmanagedType.Bool)] out bool wow64Process);

        [DllImport("kernel32.dll", SetLastError = true)]
        public static extern int VirtualQueryEx(IntPtr hProcess, IntPtr lpAddress, out MemInfo lpBuffer, int dwLength);
    }
}
