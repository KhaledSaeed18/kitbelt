using Kitbelt.Core;

namespace Kitbelt.Tools.Texts;

/// <summary>What a list of saved texts has in common with the others.</summary>
internal static class TextRows
{
    private const string NameHint = "The first words, if you leave it empty";

    /// <param name="group">The folder for it, or null for none.</param>
    public static TextDraft New(string title, TextFiles files, string? group = null) =>
        new(title, "", NameHint, "", (name, text) => files.Add(name, text, group));

    /// <param name="before">With a text that can be read.</param>
    public static TextDraft Edit(string title, SavedText before, TextFiles files) =>
        new(title, before.Name, NameHint, before.Text!, (name, text) => files.Change(before, name, text));

    public static OpenAction OpenFolder(SavedText text) => OpenAction.ForFolder("Open folder", Path.GetDirectoryName(text.Path)!);

    public static DoAction Delete(SavedText text, TextFiles files) => new("Delete", () =>
        files.Recycle(text)
            ? new($"\"{text.Name}\" is in the Recycle Bin.", Worked: true)
            : new($"\"{text.Name}\" is still there, because it can't go to the Recycle Bin.", Worked: false)
            {
                Next = new("Delete for good", () =>
                {
                    TextFiles.DeleteForGood(text);
                    return new($"\"{text.Name}\" is deleted.", Worked: true);
                }),
            });

    /// <summary>
    /// Without line breaks at the end, because a terminal could take one for Enter and send the text before
    /// anybody read it.
    /// </summary>
    public static CopyAction Copy(string text) => new("Copy", text.TrimEnd().Replace("\n", "\r\n"));
}
