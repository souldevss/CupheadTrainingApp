using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;

namespace CupheadTrainingApp.Native;

internal sealed partial class NativeForm
{
    int pianoOctave = 4;
    int FirstNote => (pianoOctave + 1) * 12;

    void ShiftOctave(int direction)
    {
        int next = Math.Clamp(pianoOctave + direction, 0, 8);
        if (next == pianoOctave) return;
        pianoOctave = next;
        Invalidate();
    }
    // Chromatic order: each black key uses the digit between its neighboring letters.
    const string PianoBindings = "Q2W3ER5T6Y7UI9O0P";
    static readonly string[] NoteNames = {"C","C♯","D","D♯","E","F","F♯","G","G♯","A","A♯","B"};
    static readonly int[] WhiteKeys = Enumerable.Range(0,17).Where(i => !IsBlack(i)).ToArray();
    readonly RectangleF[] pianoKeys = new RectangleF[17];
    static bool IsBlack(int index) => NoteNames[index % 12].Length == 2;
    static string Binding(int index) => PianoBindings[index].ToString();
    readonly Dictionary<int,int> sounding = new();
    bool pianoOpen, audioFailed;
    bool pianoDragging;
    int mousePianoKey = -1;
    nint midi;

    [DllImport("winmm.dll")] static extern uint midiOutOpen(out nint handle, uint device, nint callback, nint instance, uint flags);
    [DllImport("winmm.dll")] static extern uint midiOutShortMsg(nint handle, uint message);
    [DllImport("winmm.dll")] static extern uint midiOutReset(nint handle);
    [DllImport("winmm.dll")] static extern uint midiOutClose(nint handle);

    void InitPiano()
    {
        KeyDown += (_, e) => {
            if (page != "fun" || !pianoOpen || e.Control || e.Alt) return;
            if (e.KeyCode is Keys.Z or Keys.X) {
                ShiftOctave(e.KeyCode == Keys.Z ? -1 : 1);
                e.SuppressKeyPress = true;
                return;
            }
            int index = PianoBindings.IndexOf((char)e.KeyCode);
            if (index < 0) return;
            e.SuppressKeyPress = true;
            PlayPiano((int)e.KeyCode, index);
        };
        KeyUp += (_, e) => ReleasePiano((int)e.KeyCode);
        MouseCaptureChanged += (_, _) => { if (!Capture) EndPianoDrag(); };
        Deactivate += (_, _) => StopPiano();
        FormClosed += (_, _) => StopPiano();
    }

    int PianoKeyUnderMouse(Point point) => watcherScreenBounds.Contains(point) ? -1 :
        PianoKeyAt(new PointF(point.X / zoom, (point.Y + scroll.Value) / zoom));

    void SetMousePianoKey(int key)
    {
        if (mousePianoKey == key) return;
        ReleasePiano(-1);
        mousePianoKey = key;
        if (key >= 0) PlayPiano(-1, key);
    }

    void EndPianoDrag()
    {
        pianoDragging = false;
        SetMousePianoKey(-1);
    }

    int PianoKeyAt(PointF position)
    {
        // The short black keys sit on top of the longer white keys.
        for (int i = 0; i < pianoKeys.Length; i++)
            if (IsBlack(i) && pianoKeys[i].Contains(position)) return i;
        return Array.FindIndex(pianoKeys, r => r.Contains(position));
    }

    void SwitchPiano(bool open)
    {
        if (wheelTimer.Enabled) { wheelTimer.Stop(); wheelAngle = wheelTo % 360; }
        StopPiano();
        pianoOpen = open;
        scroll.Value = 0;
        Invalidate();
    }

    void PlayPiano(int source, int index)
    {
        if (sounding.ContainsKey(source)) return;
        if (midi == 0 && midiOutOpen(out midi, uint.MaxValue, 0, 0, 0) != 0) {
            audioFailed = true; Invalidate(); return;
        }
        if (audioFailed) { audioFailed = false; Invalidate(); }
        int note = FirstNote + index;
        if (!sounding.ContainsValue(note)) midiOutShortMsg(midi, (uint)(0x90 | note << 8 | 90 << 16));
        sounding[source] = note;
        InvalidatePianoNote(note);
    }

    void ReleasePiano(int source)
    {
        if (!sounding.Remove(source, out int note)) return;
        if (!sounding.ContainsValue(note)) midiOutShortMsg(midi, (uint)(0x80 | note << 8));
        InvalidatePianoNote(note);
    }

    void InvalidatePianoNote(int note)
    {
        int index = note - FirstNote;
        if ((uint)index >= pianoKeys.Length) return;
        var r = pianoKeys[index];
        var screen = new RectangleF(r.X*zoom, r.Y*zoom-scroll.Value, r.Width*zoom, r.Height*zoom);
        screen.Inflate(2,2);
        base.Invalidate(Rectangle.Ceiling(screen));
    }

    void StopPiano()
    {
        if (pianoDragging) { EndPianoDrag(); Capture = false; }
        if (midi == 0) return;
        midiOutReset(midi);
        midiOutClose(midi);
        midi = 0;
        sounding.Clear();
        Invalidate();
    }

    void DrawPiano(Graphics g, float x, float y, float w)
    {
        Box(g, new RectangleF(x, y, w, 200), borderWidth: 2);
        x += 16; y += 12; w -= 32;
        float center = x + w / 2;
        Button(g, "−", new RectangleF(center-64,y-3,32,28), pianoOctave > 0 ? () => ShiftOctave(-1) : null);
        TextAt(g, $"C{pianoOctave}", center-30,y,60,14,d.Heading,true);
        Button(g, "+", new RectangleF(center+32,y-3,32,28), pianoOctave < 8 ? () => ShiftOctave(1) : null);
        if (audioFailed) TextAt(g, WheelText("MIDI unavailable", "MIDI indisponível"), x,y,w/2-66,14);
        float keyWidth = w / WhiteKeys.Length, top = y + 32;
        for (int j=0; j<WhiteKeys.Length; j++)
            pianoKeys[WhiteKeys[j]] = new RectangleF(x+j*keyWidth,top,keyWidth-2,139);
        for (int j=1; j<WhiteKeys.Length; j++)
            if (WhiteKeys[j]-WhiteKeys[j-1]==2)
                pianoKeys[WhiteKeys[j]-1] = new RectangleF(x+(j-.28f)*keyWidth,top,keyWidth*.56f,76);
        foreach (int index in WhiteKeys) DrawPianoKey(g,index,false);
        for (int i=0;i<pianoKeys.Length;i++) if (IsBlack(i)) DrawPianoKey(g,i,false);
        contentHeight = top + 162;
    }

    void DrawPianoKey(Graphics g, int index, bool active)
    {
        var rect = pianoKeys[index];
        bool black = IsBlack(index);
        Fill(g, active ? Color.Goldenrod : black ? Color.FromArgb(45,38,46) : Color.Ivory, rect);
        var ink = black && !active ? Color.White : Color.Black;
        TextAt(g, NoteNames[index % 12] + ((FirstNote+index)/12-1), rect.X, rect.Bottom-48, rect.Width, 14, ink, true);
        TextAt(g, Binding(index), rect.X, rect.Bottom-25, rect.Width, 12, ink, true);
    }

    void PaintHeldPianoKeys(Graphics g)
    {
        if (sounding.Count == 0) return;
        var state = g.Save();
        g.SetClip(RectangleF.Inflate(new RectangleF(watcherScreenBounds.X/zoom, watcherScreenBounds.Y/zoom,
            watcherScreenBounds.Width/zoom, watcherScreenBounds.Height/zoom),1,1),CombineMode.Exclude);
        g.TranslateTransform(0,-scroll.Value/zoom);
        foreach (int note in sounding.Values) {
            int i = note-FirstNote;
            if ((uint)i >= pianoKeys.Length) continue;
            var keyState = g.Save();
            if (!IsBlack(i)) {
                if (i>0 && IsBlack(i-1)) g.SetClip(pianoKeys[i-1],CombineMode.Exclude);
                if (i+1<pianoKeys.Length && IsBlack(i+1)) g.SetClip(pianoKeys[i+1],CombineMode.Exclude);
            }
            DrawPianoKey(g,i,true);
            g.Restore(keyState);
        }
        g.Restore(state);
    }
}
