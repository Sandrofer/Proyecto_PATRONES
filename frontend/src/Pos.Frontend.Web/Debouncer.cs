namespace Pos.Frontend.Web;

// Espera una pausa en la escritura antes de consultar: cada tecla nueva cancela la espera anterior.
public sealed class Debouncer(int milliseconds = 300) : IDisposable
{
    CancellationTokenSource? _pending;

    // Devuelve true si pasó la pausa sin que llegara otra tecla.
    public async Task<bool> WaitAsync()
    {
        Cancel();
        var current = _pending = new CancellationTokenSource();
        try
        {
            await Task.Delay(milliseconds, current.Token);
            return true;
        }
        catch (TaskCanceledException)
        {
            return false;
        }
    }

    // Descarta la espera pendiente.
    public void Cancel() => _pending?.Cancel();

    public void Dispose() => Cancel();
}
