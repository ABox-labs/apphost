using ABox.AppHost;
using ABox.Messages.Contracts;
using Calculator.Core;

namespace Calculator.Full;

[Operations("notes")]
public sealed class NotesOperations(NoteBook book)
{
    [Operation("Adds a note.")]
    public Note Add(string text, string[]? tags = null)
    {
        return book.Add(text, tags);
    }

    [Operation("Lists the notes.", Effect = Effect.Read)]
    public async Task<IReadOnlyList<Note>> ListAsync(CancellationToken ct)
    {
        await Task.Yield();
        ct.ThrowIfCancellationRequested();
        return book.All();
    }
}
