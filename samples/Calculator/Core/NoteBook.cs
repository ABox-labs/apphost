namespace Calculator.Core;

public sealed class NoteBook
{
    private readonly object gate = new();
    private readonly List<Note> notes = [];

    public Note Add(string text, string[]? tags = null)
    {
        lock(gate)
        {
            Note note = new Note(notes.Count + 1, text, tags ?? []);
            notes.Add(note);
            return note;
        }
    }

    public IReadOnlyList<Note> All()
    {
        lock(gate)
        {
            return [.. notes];
        }
    }
}
