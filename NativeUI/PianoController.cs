namespace CupheadTrainingApp.Native;

internal interface IPianoOutput
{
    bool NoteOn(int note);
    bool NoteOff(int note);
    bool Stop();
}

internal sealed class PianoController(IPianoOutput output)
{
    public const string Bindings = "Q2W3ER5T6Y7UI9O0P";
    readonly Dictionary<int, int> sounding = new();
    public IReadOnlyDictionary<int, int> Sounding => sounding;
    public int Octave { get; private set; } = 4;
    public int FirstNote => (Octave + 1) * 12;
    public bool AudioFailed
    {
        get; private set;
    }
    public event Action<int> NoteChanged;
    public event Action StateChanged;

    void SetAudioFailed(bool failed)
    {
        if (AudioFailed == failed)
            return;
        AudioFailed = failed;
        StateChanged?.Invoke();
    }

    public void ShiftOctave(int direction)
    {
        int next = Math.Clamp(Octave + direction, 0, 8);
        if (next == Octave)
            return;
        Octave = next;
        StateChanged?.Invoke();
    }

    public bool KeyDown(int key, bool control = false, bool alt = false)
    {
        if (control || alt)
            return false;
        if (key is 'Z' or 'X')
        {
            ShiftOctave(key == 'Z' ? -1 : 1);
            return true;
        }
        int index = Bindings.IndexOf((char)key);
        if (index < 0)
            return false;
        Play(key, index);
        return true;
    }

    public void Play(int source, int index)
    {
        if ((uint)index >= Bindings.Length)
            throw new ArgumentOutOfRangeException(nameof(index));
        if (sounding.ContainsKey(source))
            return;
        int note = FirstNote + index;
        if (!sounding.ContainsValue(note) && !output.NoteOn(note))
        {
            SetAudioFailed(true);
            return;
        }
        sounding.Add(source, note);
        SetAudioFailed(false);
        NoteChanged?.Invoke(note);
    }

    public void Release(int source)
    {
        if (!sounding.TryGetValue(source, out int note))
            return;
        if (sounding.Count(pair => pair.Value == note) == 1 && !output.NoteOff(note))
        {
            // Retain the note until a reset confirms that the device is silent.
            SetAudioFailed(true);
            Stop();
            return;
        }
        sounding.Remove(source);
        NoteChanged?.Invoke(note);
    }

    public void Stop()
    {
        if (!output.Stop())
        {
            SetAudioFailed(true);
            return;
        }
        sounding.Clear();
        StateChanged?.Invoke();
    }
}
