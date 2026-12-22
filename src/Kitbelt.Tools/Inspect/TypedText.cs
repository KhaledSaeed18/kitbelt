namespace Kitbelt.Tools.Inspect;

/// <summary>
/// Finds the parts of an app whose name is what somebody typed, such as in a mail that is being written in a
/// browser. Everywhere else the name of a part is its label.
/// </summary>
public static class TypedText
{
    // https://learn.microsoft.com/windows/win32/winauto/uiauto-controltype-ids
    private const int Edit = 50004;
    private const int Link = 50005;
    private const int ListItem = 50007;
    private const int Text = 50020;
    private const int Custom = 50025;
    private const int Group = 50026;
    private const int DataItem = 50029;
    private const int Document = 50030;

    /// <summary>Whether it is a box to type in, so everything inside it was typed.</summary>
    /// <param name="type">What Windows calls the type of control.</param>
    /// <param name="canChange">Whether it has a value that can be changed.</param>
    public static bool IsBox(int type, bool canChange) => canChange && (type is Edit or Document);

    /// <summary>Whether a browser says that this part of a page can be edited, without being a box.</summary>
    /// <param name="aria">What it says about it, such as "readonly=true;multiline=false".</param>
    public static bool IsEditable(int type, string aria) =>
        // Others, such as a check box, can be changed as well, but their name is a label.
        type is Text or Group or Link or ListItem or DataItem or Custom
        && aria.Contains("multiline=", StringComparison.Ordinal)
        && !aria.Contains("readonly=true", StringComparison.Ordinal);
}
