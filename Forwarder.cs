using System.Net;
using System.Net.Sockets;

namespace TcpForwarder;

public sealed class Forwarder : IAsyncDisposable
{
    private readonly ForwarderConfig _config;
    private readonly Logger _log;
    private readonly CancellationTokenSource _shutdownCts;

    private TcpListener? _listener;
    private Task? _listenTask;
    private bool _disposed;

    public Forwarder(ForwarderConfig config, Logger log, CancellationTokenSource shutdownCts)
    {
        _config = config;
        _log = log;
        _shutdownCts = shutdownCts;
    }

    public void Start()
    {
        var endpoint = new IPEndPoint(
            string.IsNullOrWhiteSpace(_config.ListenHost) || _config.ListenHost == "0.0.0.0"
                ? IPAddress.Any
                : IPAddress.Parse(_config.ListenHost),
            _config.ListenPort);

        _listener = new TcpListener(endpoint);
        _listener.Start();

        _log.Info($"Listening on {endpoint}");
        _log.Info($"Forwarding to {(_config.TlsEnabled ? "tls://" : "tcp://")}{_config.TargetHost}:{_config.TargetPort}");

        _listenTask = AcceptLoopAsync();
    }

    private async Task AcceptLoopAsync()
    {
        var ct = _shutdownCts.Token;

        try
        {
            while (!ct.IsCancellationRequested)
            {
                TcpClient client;
                try
                {
                    client = await _listener!.AcceptTcpClientAsync(ct);
                }
                catch (OperationCanceledException)
                {
                    break;
                }
                catch (SocketException) when (ct.IsCancellationRequested)
                {
                    break;
                }

                _ = RunSessionAsync(client, ct);
            }
        }
        catch (ObjectDisposedException)
        {
        }

        _log.Info("Listener stopped");
    }

    private async Task RunSessionAsync(TcpClient client, CancellationToken ct)
    {
        try
        {
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
            var session = await ConnectionSession.CreateAsync(client, _config, _log, linkedCts.Token);
            await session.RunAsync();
        }
        catch (OperationCanceledException)
        {
        }
        catch (SocketException ex)
        {
            _log.Verbose($"Socket error creating session: {ex.Message}");
        }
        catch (Exception ex)
        {
            _log.Verbose($"Session creation failed: {ex.Message}");
        }
    }

    public async Task StopAsync()
    {
        _log.Info("Shutting down...");

        try
        {
            _listener?.Stop();
        }
        catch
        {
        }

        if (_listenTask is not null)
        {
            try
            {
                await _listenTask;
            }
            catch
            {
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (_disposed) return;
        _disposed = true;
        await StopAsync();
    }
}
