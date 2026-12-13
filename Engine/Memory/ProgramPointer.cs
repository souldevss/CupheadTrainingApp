using System;
using System.Diagnostics;

namespace CupheadMusicPlayer.Engine.Memory
{
    public class ProgramPointer
    {
        private int lastID;
        private DateTime lastTry;
        private IFindPointer currentFinder;
        public IntPtr Pointer
        {
            get; private set;
        }
        public IFindPointer[] Finders
        {
            get; private set;
        }
        public PointerVersion Version => currentFinder?.Version ?? PointerVersion.Unknown;

        public ProgramPointer(params IFindPointer[] finders)
        {
            Finders = finders;
            lastID = -1;
            lastTry = DateTime.MinValue;
        }

        public T Read<T>(Process program, params int[] offsets) where T : unmanaged
        {
            GetPointer(program);
            return program.Read<T>(Pointer, offsets);
        }

        public string Read(Process program, params int[] offsets)
        {
            GetPointer(program);
            return program.ReadString(Pointer, offsets);
        }

        public IntPtr GetPointer(Process program)
        {
            if (program == null)
            {
                Pointer = IntPtr.Zero;
                lastID = -1;
                currentFinder = null;
                return Pointer;
            }
            else if (program.Id != lastID)
            {
                Pointer = IntPtr.Zero;
                lastID = program.Id;
                currentFinder = null;
                lastTry = DateTime.MinValue;
            }
            else if (Pointer != IntPtr.Zero)
            {
                IntPtr ptr = Pointer;
                currentFinder?.VerifyPointer(program, ref ptr);
                Pointer = ptr;
            }

            if (Pointer == IntPtr.Zero && DateTime.Now > lastTry)
            {
                lastTry = DateTime.Now.AddSeconds(1);

                for (int i = 0; i < Finders.Length; i++)
                {
                    IFindPointer finder = Finders[i];
                    try
                    {
                        Pointer = finder.FindPointer(program);
                        if (Pointer != IntPtr.Zero || finder.FoundBaseAddress())
                        {
                            currentFinder = finder;
                            break;
                        }
                    }
                    catch { }
                }
            }
            return Pointer;
        }

        public static IntPtr DerefPointer(Process program, IntPtr pointer, AutoDeref autoDeref)
        {
            if (pointer != IntPtr.Zero)
            {
                if (autoDeref != AutoDeref.None)
                {
                    pointer = program.Read<IntPtr>(pointer);
                    if (autoDeref == AutoDeref.Double)
                        pointer = program.Read<IntPtr>(pointer);
                }
            }
            return pointer;
        }

    }
}
