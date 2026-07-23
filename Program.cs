using TcpForwarder;

var config = ParseArgs(args);
if (config is null) return 1;

var log = new Logger(config.Verbose);
var shutdownCts = new CancellationTokenSource();

Console.CancelKeyPress += (sender, e) =>
{
    e.Cancel = true;
    log.Info("Ctrl+C received, initiating shutdown...");
    try
    {
        shutdownCts.Cancel();
    }
    catch
    {
    }
};

var forwarder = new Forwarder(config, log, shutdownCts);
forwarder.Start();

try
{
    await Task.Delay(Timeout.Infinite, shutdownCts.Token);
}
catch (OperationCanceledException)
{
}

await forwarder.StopAsync();
log.Info("Shutdown complete");
return 0;

static ForwarderConfig? ParseArgs(string[] args)
{
    if (args.Length == 0 || args[0] is "--help" or "-h" or "/?")
    {
        CommandLine.PrintUsage();
        return null;
    }

    try
    {
        return CommandLine.Parse(args);
    }
    catch (ArgumentException ex)
    {
        Console.Error.WriteLine($"Error: {ex.Message}");
        Console.Error.WriteLine();
        CommandLine.PrintUsage();
        return null;
    }
}
