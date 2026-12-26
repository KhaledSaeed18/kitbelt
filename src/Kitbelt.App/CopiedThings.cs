using System.Runtime.InteropServices;
using Kitbelt.Tools.Copied;
using Microsoft.UI.Dispatching;
using Windows.ApplicationModel.DataTransfer;

namespace Kitbelt;

/// <summary>Asks Windows for its clipboard history, which it only tells to the thread of a window.</summary>
internal sealed class CopiedThings : ICopiedThings
{
    // Reading a text takes a moment, and the list is read every few seconds.
    private static readonly TimeSpan ForgetAfter = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan AnswerWithin = TimeSpan.FromSeconds(5);

    private readonly DispatcherQueue _queue = DispatcherQueue.GetForCurrentThread();
    private readonly DispatcherQueueTimer _forget;
    private Dictionary<string, CopiedThing> _known = [];

    public CopiedThings()
    {
        _forget = _queue.CreateTimer();
        _forget.Interval = ForgetAfter;
        _forget.IsRepeating = false;
        _forget.Tick += (_, _) => _known = [];
    }

    public IReadOnlyList<CopiedThing>? Read() => OnWindowThread(ReadNow);

    public async Task<string?> Put(CopiedThing thing, bool isPlain)
    {
        const string busy = "Another app is using the clipboard right now. Try again.";

        if (isPlain)
        {
            // It is in the history already, and once is enough.
            return await ClipboardText.TrySet(thing.Text!, isRemembered: false) ? null : busy;
        }

        try
        {
            return await ItemOf(thing) is not { } item ? "This is no longer in the history of Windows."
                : Clipboard.SetHistoryItemAsContent(item) == SetHistoryItemAsContentStatus.Success ? null
                : busy;
        }
        catch (COMException)
        {
            return busy;
        }
    }

    public void Remove(CopiedThing thing) => OnWindowThread(async () =>
        await ItemOf(thing) is not { } item || Clipboard.DeleteItemFromHistory(item)
            ? true
            : throw new InvalidOperationException("Windows keeps it for now. Try again."));

    private async Task<IReadOnlyList<CopiedThing>?> ReadNow()
    {
        if (!Clipboard.IsHistoryEnabled())
        {
            return null;
        }

        // All at once, because each one is a question to another program.
        var things = await Task.WhenAll((await Items()).Select(async item =>
            _known.GetValueOrDefault(item.Id)
                ?? new(item.Id, item.Timestamp.UtcDateTime, item.Content.Contains(StandardDataFormats.Text) ? await item.Content.GetTextAsync() : null)));

        _known = things.ToDictionary(thing => thing.Id);
        _forget.Start();
        return things;
    }

    private static async Task<ClipboardHistoryItem?> ItemOf(CopiedThing thing) =>
        (await Items()).FirstOrDefault(item => item.Id == thing.Id);

    private static async Task<IReadOnlyList<ClipboardHistoryItem>> Items()
    {
        var result = await Clipboard.GetHistoryItemsAsync();

        return result.Status switch
        {
            ClipboardHistoryItemsResultStatus.Success => result.Items,
            // It was turned off a moment ago.
            ClipboardHistoryItemsResultStatus.ClipboardHistoryDisabled => [],
            _ => throw new InvalidOperationException("Windows doesn't show its history right now."),
        };
    }

    private T OnWindowThread<T>(Func<Task<T>> work)
    {
        var done = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);

        _queue.TryEnqueue(async () =>
        {
            try
            {
                done.SetResult(await work());
            }
            catch (Exception problem)
            {
                done.SetException(problem);
            }
        });

        return done.Task.WaitAsync(AnswerWithin).GetAwaiter().GetResult();
    }
}
