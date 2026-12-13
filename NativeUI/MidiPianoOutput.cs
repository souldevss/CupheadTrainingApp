using System.Runtime.InteropServices;

namespace CupheadTrainingApp.Native;

internal sealed class MidiPianoOutput : IPianoOutput
{
    nint handle;

    public bool NoteOn(int note)
    {
        if (handle == 0)
        {
            if (midiOutOpen(out var opened, uint.MaxValue, 0, 0, 0) != 0)
                return false;
            handle = opened;
        }
        return midiOutShortMsg(handle, (uint)(0x90 | note << 8 | 90 << 16)) == 0;
    }

    public bool NoteOff(int note) => handle != 0 && midiOutShortMsg(handle, (uint)(0x80 | note << 8)) == 0;

    public bool Stop()
    {
        if (handle == 0)
            return true;
        if (midiOutReset(handle) != 0)
            return false;
        // Reset confirms silence. Retain a handle that could not close so a later stop can retry.
        if (midiOutClose(handle) == 0)
            handle = 0;
        return true;
    }

    [DllImport("winmm.dll")] static extern uint midiOutOpen(out nint handle, uint device, nint callback, nint instance, uint flags);
    [DllImport("winmm.dll")] static extern uint midiOutShortMsg(nint handle, uint message);
    [DllImport("winmm.dll")] static extern uint midiOutReset(nint handle);
    [DllImport("winmm.dll")] static extern uint midiOutClose(nint handle);
}
