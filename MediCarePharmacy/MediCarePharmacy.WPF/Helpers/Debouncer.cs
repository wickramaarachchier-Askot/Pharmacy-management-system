using System.Windows.Threading;

namespace MediCarePharmacy.WPF.Helpers;

/// <summary>Runs an action once the user has stopped typing for the given delay.</summary>
public sealed class Debouncer
{
    private readonly DispatcherTimer _timer;
    private Func<Task>? _action;

    public Debouncer(TimeSpan delay)
    {
        _timer = new DispatcherTimer { Interval = delay };
        _timer.Tick += async (_, _) =>
        {
            _timer.Stop();
            if (_action is not null) await _action();
        };
    }

    public void Run(Func<Task> action)
    {
        _action = action;
        _timer.Stop();
        _timer.Start();
    }
}
