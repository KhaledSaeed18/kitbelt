using Kitbelt.Core;
using Microsoft.UI.Dispatching;

namespace Kitbelt;

/// <summary>Asks the tools that tell about news, also while the window is hidden.</summary>
internal sealed class AlertWatcher
{
    private static readonly TimeSpan AskEvery = TimeSpan.FromSeconds(3);

    private readonly Toolbox _toolbox;
    private readonly DispatcherQueueTimer _askAgain;
    private readonly Dictionary<ListTool, (string Choices, Func<Alert?> Ask)> _watched = [];
    private bool _asking;

    public AlertWatcher(Toolbox toolbox)
    {
        _toolbox = toolbox;
        _askAgain = DispatcherQueue.GetForCurrentThread().CreateTimer();
        _askAgain.Interval = AskEvery;
        _askAgain.Tick += (_, _) => Ask();

        toolbox.Options.Changed += Use;
        toolbox.Arranged += Use;
        Use();
    }

    public event Action<ListTool, Alert>? Alerted;

    /// <summary>
    /// A tool that isn't shown is silent. One whose options stay the same goes on, or it would tell its
    /// news again.
    /// </summary>
    private void Use()
    {
        var before = _watched.ToDictionary();
        _watched.Clear();

        foreach (var tool in _toolbox.Arrangement.Shown.OfType<ListTool>())
        {
            var options = _toolbox.Options.Of(tool);
            var choices = string.Join('\n', options.Values);

            if (before.TryGetValue(tool, out var known) && known.Choices == choices)
            {
                _watched[tool] = known;
            }
            else if (tool.Watch?.Invoke(options) is { } ask)
            {
                _watched[tool] = (choices, ask);
            }
        }

        if (_watched.Count > 0)
        {
            _askAgain.Start();
        }
        else
        {
            _askAgain.Stop();
        }
    }

    private async void Ask()
    {
        if (_asking)
        {
            return;
        }

        _asking = true;

        foreach (var (tool, watched) in _watched.ToArray())
        {
            var alert = await Task.Run(() => AskSafely(watched.Ask));

            // It may have been turned off in the meantime.
            if (alert is not null && _watched.TryGetValue(tool, out var now) && now == watched)
            {
                Alerted?.Invoke(tool, alert);
            }
        }

        _asking = false;
    }

    private static Alert? AskSafely(Func<Alert?> ask)
    {
        try
        {
            return ask();
        }
        catch (Exception)
        {
            // A file or Windows didn't answer this time. The next time is only seconds away.
            return null;
        }
    }
}
