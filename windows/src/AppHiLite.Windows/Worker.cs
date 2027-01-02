using System.Collections.Concurrent;

namespace AppHiLite.Windows;

/// <summary>One background STA thread that owns every shell and UI Automation object.</summary>
internal sealed class Worker<T> : IDisposable where T : class, IDisposable
{
    private readonly BlockingCollection<Action<Func<T>>> queue = [];
    private readonly Thread thread;

    public Worker(Func<T> create)
    {
        thread = new Thread(() =>
        {
            T? state = null;
            try
            {
                foreach (var job in queue.GetConsumingEnumerable()) job(() => state ??= create());
            }
            catch (Exception e) { Log.Error("Worker", e); }
            finally
            {
                queue.CompleteAdding();
                state?.Dispose();
            }
        }) { IsBackground = true, Name = "AppHiLite lookup" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
    }

    public Task<TResult> Run<TResult>(Func<T, TResult> work)
    {
        var done = new TaskCompletionSource<TResult>(TaskCreationOptions.RunContinuationsAsynchronously);
        try
        {
            queue.Add(state =>
            {
                try { done.SetResult(work(state())); }
                catch (Exception e) { done.SetException(e); }
            });
        }
        catch (InvalidOperationException e) { done.SetException(e); }
        return done.Task;
    }

    public void Dispose()
    {
        queue.CompleteAdding();
        thread.Join(500);
    }
}
