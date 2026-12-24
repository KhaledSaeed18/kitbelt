namespace Kitbelt.Tools.Tests;

/// <summary>
/// For tests that measure time, and for those that keep all cores busy. They run one after the other, once all
/// the others are done, so none of them makes another one slow.
/// </summary>
[CollectionDefinition(Name, DisableParallelization = true)]
public class Alone
{
    public const string Name = "Alone";
}
