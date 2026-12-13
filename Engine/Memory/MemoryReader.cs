using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace CupheadMusicPlayer.Engine.Memory
{
    [StructLayout(LayoutKind.Sequential)]
    public struct MemInfo
    {
        public IntPtr BaseAddress;
        public IntPtr AllocationBase;
        public uint AllocationProtect;
        public IntPtr RegionSize;
        public uint State;
        public uint Protect;
        public uint Type;
        public override string ToString() => $"{BaseAddress} {Protect:X} {State:X} {Type:X} {RegionSize:X}";
    }

    public static class MemoryReader
    {
        public static bool is64Bit;

        public static void Update64Bit(Process program)
        {
            is64Bit = program.Is64Bit();
        }

        public static T Read<T>(this Process targetProcess, IntPtr address, params int[] offsets) where T : unmanaged
        {
            if (targetProcess == null || address == IntPtr.Zero)
                return default(T);

            int last = OffsetAddress(targetProcess, ref address, offsets);
            if (address == IntPtr.Zero)
                return default(T);

            unsafe
            {
                int size = sizeof(T);
                if (typeof(T) == typeof(IntPtr))
                    size = is64Bit ? 8 : 4;
                T value = default;
                if (!WinAPI.ReadProcessMemoryFast(targetProcess.Handle, address + last, &value, (nuint)size, out var bytesRead)
                    || bytesRead != (nuint)size)
                    throw new System.IO.IOException("Could not read the complete game-memory value.");
                return value;
            }
        }

        public static byte[] Read(this Process targetProcess, IntPtr address, int numBytes)
        {
            byte[] buffer = new byte[numBytes];
            if (targetProcess == null || address == IntPtr.Zero)
                return buffer;

            if (!WinAPI.ReadProcessMemory(targetProcess.Handle, address, buffer, numBytes, out int bytesRead) || bytesRead != numBytes)
                throw new System.IO.IOException("Could not read the complete game-memory buffer.");
            return buffer;
        }

        public static byte[] Read(this Process targetProcess, IntPtr address, int numBytes, params int[] offsets)
        {
            byte[] buffer = new byte[numBytes];
            if (targetProcess == null || address == IntPtr.Zero)
                return buffer;

            int last = OffsetAddress(targetProcess, ref address, offsets);
            if (address == IntPtr.Zero)
                return buffer;

            if (!WinAPI.ReadProcessMemory(targetProcess.Handle, address + last, buffer, numBytes, out int bytesRead) || bytesRead != numBytes)
                throw new System.IO.IOException("Could not read the complete game-memory buffer.");
            return buffer;
        }

        public static string ReadString(this Process targetProcess, IntPtr address)
        {
            if (targetProcess == null || address == IntPtr.Zero)
                return string.Empty;

            int length = Read<int>(targetProcess, address, is64Bit ? 0x10 : 0x8);
            if (length < 0 || length > 2048)
                return string.Empty;
            return Encoding.Unicode.GetString(Read(targetProcess, address + (is64Bit ? 0x14 : 0xc), 2 * length));
        }

        public static string ReadString(this Process targetProcess, IntPtr address, params int[] offsets)
        {
            if (targetProcess == null || address == IntPtr.Zero)
                return string.Empty;

            int last = OffsetAddress(targetProcess, ref address, offsets);
            if (address == IntPtr.Zero)
                return string.Empty;

            return ReadString(targetProcess, address + last);
        }

        private static unsafe int OffsetAddress(this Process targetProcess, ref IntPtr address, params int[] offsets)
        {
            nuint size = is64Bit ? 8u : 4u;
            for (int i = 0; i < offsets.Length - 1; i++)
            {
                ulong pointer = 0;
                if (!WinAPI.ReadProcessMemoryFast(targetProcess.Handle, address + offsets[i], &pointer, size, out var bytesRead)
                    || bytesRead != size)
                {
                    throw new System.IO.IOException("Could not read the complete game-memory pointer.");
                }
                address = (IntPtr)pointer;
                if (address == IntPtr.Zero)
                    break;
            }
            return offsets.Length > 0 ? offsets[offsets.Length - 1] : 0;
        }

        public static bool Is64Bit(this Process process)
        {
            if (process == null)
                return false;
            if (!WinAPI.IsWow64Process(process.Handle, out bool flag))
                throw new System.ComponentModel.Win32Exception();
            return Environment.Is64BitOperatingSystem && !flag;
        }

    }
}
