namespace CupheadTrainingApp.Native;

internal static class PianoVerification
{
    sealed class RecordingOutput : IPianoOutput
    {
        public readonly List<(bool On, int Note)> Messages = new();
        public bool FailOn, FailOff, FailStop;
        public int Stops;
        public bool NoteOn(int note)
        {
            Messages.Add((true, note));
            return !FailOn;
        }
        public bool NoteOff(int note)
        {
            Messages.Add((false, note));
            return !FailOff;
        }
        public bool Stop()
        {
            Stops++;
            return !FailStop;
        }
    }

    public static void Run(Action<bool, string> check)
    {
        var output = new RecordingOutput();
        var piano = new PianoController(output);
        check(!piano.KeyDown('Q', control: true) && !piano.KeyDown('Q', alt: true) &&
            !piano.KeyDown('A') && output.Messages.Count == 0, "Ignore modified and unbound keys");
        foreach (char key in PianoController.Bindings)
        {
            int note = piano.FirstNote + PianoController.Bindings.IndexOf(key);
            check(piano.KeyDown(key) && piano.Sounding[key] == note, "Keyboard note mapping");
            piano.KeyDown(key);
            check(output.Messages.Count == 1, "Key repeat must not retrigger a held note");
            piano.Release(key);
            check(output.Messages.SequenceEqual(new[] { (true, note), (false, note) }) &&
                piano.Sounding.Count == 0, "Key release must stop its original note");
            output.Messages.Clear();
        }

        piano.KeyDown('Q');
        piano.Play(-1, 0);
        piano.Release('Q');
        check(output.Messages.Count == 1 && piano.Sounding.ContainsKey(-1), "Mouse and keyboard share a note");
        piano.Release(-1);
        check(output.Messages.Count == 2 && !output.Messages[1].On, "Last source releases the shared note");
        output.Messages.Clear();

        piano.KeyDown('Q');
        piano.KeyDown('X');
        piano.KeyDown('W');
        piano.Release('Q');
        piano.Release('W');
        check(output.Messages.SequenceEqual(new[] { (true, 60), (true, 74), (false, 60), (false, 74) }),
            "Octave changes preserve the pitch of notes already held");
        for (int i = 0; i < 20; i++)
            piano.KeyDown('X');
        check(piano.Octave == 8, "Upper octave bound");
        for (int i = 0; i < 20; i++)
            piano.KeyDown('Z');
        check(piano.Octave == 0, "Lower octave bound");

        output.FailOn = true;
        piano.KeyDown('Q');
        check(piano.AudioFailed && piano.Sounding.Count == 0, "Failed note-on must not activate a key");
        output.FailOn = false;
        piano.KeyDown('Q');
        check(!piano.AudioFailed && piano.Sounding.Count == 1, "Retry after note-on failure");
        output.FailOff = output.FailStop = true;
        piano.Release('Q');
        check(piano.AudioFailed && piano.Sounding.Count == 1 && output.Stops == 1,
            "Failed note-off and reset must retain the unresolved note");
        output.FailStop = false;
        piano.Stop();
        check(piano.Sounding.Count == 0, "Successful reset clears unresolved notes");
        output.FailOff = false;
        piano.KeyDown('W');
        piano.Stop();
        check(piano.Sounding.Count == 0, "Deactivation and navigation stop all notes");
        piano.KeyDown('W');
        check(piano.Sounding.Count == 1, "A stopped keyboard can play again");
        output.FailOff = true;
        piano.Release('W');
        check(piano.AudioFailed && piano.Sounding.Count == 0, "Failed note-off falls back to reset");
    }
}
