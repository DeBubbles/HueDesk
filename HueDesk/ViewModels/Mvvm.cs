using System.ComponentModel;
using System.Runtime.CompilerServices;
using System.Windows.Input;

namespace HueDesk.ViewModels;

/// <summary>Basisklasse voor viewmodels (INotifyPropertyChanged).</summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? name = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));

    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? name = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(name);
        return true;
    }
}

/// <summary>Eenvoudig command; ondersteunt ook async acties.</summary>
public class RelayCommand : ICommand
{
    private readonly Func<object?, Task> _execute;
    private readonly Func<object?, bool>? _canExecute;

    public RelayCommand(Action execute, Func<bool>? canExecute = null)
        : this(_ => { execute(); return Task.CompletedTask; }, canExecute == null ? null : _ => canExecute()) { }

    public RelayCommand(Func<Task> execute, Func<bool>? canExecute = null)
        : this(_ => execute(), canExecute == null ? null : _ => canExecute()) { }

    public RelayCommand(Func<object?, Task> execute, Func<object?, bool>? canExecute = null)
    {
        _execute = execute;
        _canExecute = canExecute;
    }

    public event EventHandler? CanExecuteChanged
    {
        add => CommandManager.RequerySuggested += value;
        remove => CommandManager.RequerySuggested -= value;
    }

    public bool CanExecute(object? parameter) => _canExecute?.Invoke(parameter) ?? true;

    public async void Execute(object? parameter)
    {
        try
        {
            await _execute(parameter);
        }
        catch (Exception ex)
        {
            App.ShowError(ex);
        }
    }
}

/// <summary>
/// Stuurt een waarde pas door na een korte pauze, en tijdens het slepen hoogstens om de interval.
/// Zo krijgt de bridge niet tientallen requests per seconde van een slider.
/// </summary>
public class Throttle
{
    private readonly TimeSpan _interval;
    private DateTime _last = DateTime.MinValue;
    private CancellationTokenSource? _pending;

    public Throttle(int milliseconds) => _interval = TimeSpan.FromMilliseconds(milliseconds);

    public void Run(Func<Task> action)
    {
        _pending?.Cancel();
        TimeSpan sinceLast = DateTime.Now - _last;
        if (sinceLast >= _interval)
        {
            _last = DateTime.Now;
            _ = Safe(action);
            return;
        }

        // Laatste waarde altijd nog versturen na de interval.
        var cts = new CancellationTokenSource();
        _pending = cts;
        _ = Task.Delay(_interval - sinceLast, cts.Token).ContinueWith(t =>
        {
            if (t.IsCanceled) return;
            _last = DateTime.Now;
            _ = Safe(action);
        }, TaskScheduler.FromCurrentSynchronizationContext());
    }

    private static async Task Safe(Func<Task> action)
    {
        try { await action(); }
        catch (Exception ex) { App.ShowError(ex); }
    }
}
