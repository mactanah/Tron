namespace Tron.Services;

public interface IBackgroundTransferService
{
    Task StartAsync(string message);
    Task StopAsync();
}

public class UnsupportedBackgroundTransferService : IBackgroundTransferService
{
    public Task StartAsync(string message) => Task.CompletedTask;
    public Task StopAsync() => Task.CompletedTask;
}
