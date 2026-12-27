namespace Kitbelt.Tools.Snippets;

/// <param name="Name">The snippet that was typed, without its sign.</param>
/// <param name="Length">How many letters to delete in the app.</param>
/// <param name="After">What was typed right after it, and belongs behind the text.</param>
public sealed record TypedSnippet(string Name, int Length, string After);

/// <summary>
/// Notices when a snippet such as ;mail is typed. It holds only letters after a ; that can still become a
/// snippet, so it never knows anything of a normal text or a password.
/// </summary>
/// <param name="names">All snippets, without the sign.</param>
public sealed class SnippetMatcher(IEnumerable<string> names)
{
    /// <summary>Every snippet starts with it, so normal words never change.</summary>
    public const char Sign = ';';

    private readonly HashSet<string> _names = new(names, StringComparer.CurrentCultureIgnoreCase);

    private string _typed = "";

    // In code, a ; often comes right after a word, and then it is no snippet.
    private bool _isInWord;

    /// <summary>What it holds right now.</summary>
    internal string Held => _typed;

    /// <returns>The snippet that is complete with this letter, or null.</returns>
    public TypedSnippet? Type(char letter)
    {
        var before = _typed;
        _typed = "";

        if (before.Length > 0)
        {
            var typed = before + letter;
            var fitting = _names.Where(name => name.StartsWith(typed[1..], StringComparison.CurrentCultureIgnoreCase)).ToArray();

            // With a longer one that starts in the same way, only the next letter tells which one it is.
            if (fitting is [var only] && only.Length == typed.Length - 1)
            {
                _isInWord = true;
                return new(only, typed.Length, "");
            }

            if (fitting.Length > 0)
            {
                _typed = typed;
                return null;
            }

            if (!char.IsLetterOrDigit(letter) && _names.TryGetValue(before[1..], out var name))
            {
                _isInWord = false;
                return new(name, typed.Length, letter.ToString());
            }
        }

        if (letter == Sign && !_isInWord)
        {
            _typed = Sign.ToString();
        }

        _isInWord = char.IsLetterOrDigit(letter);
        return null;
    }

    /// <summary>The last letter was deleted.</summary>
    public void Back()
    {
        _typed = _typed.Length > 0 ? _typed[..^1] : "";
        _isInWord = false;
    }

    /// <summary>For Enter, a click, another window and everything else after which the text goes on elsewhere.</summary>
    public void Forget()
    {
        _typed = "";
        _isInWord = false;
    }
}
