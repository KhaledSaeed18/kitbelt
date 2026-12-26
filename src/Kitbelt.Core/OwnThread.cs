namespace Kitbelt.Core;

/// <summary>
/// Work that mostly waits, such as for what another program writes. The shared threads can all be busy, and then it
/// would start much too late.
/// </summary>
public static class OwnThread
{
    public static Task Run(Action work) =>
        Task.Factory.StartNew(work, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);

    public static Task<T> Run<T>(Func<T> work) =>
        Task.Factory.StartNew(work, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
}
