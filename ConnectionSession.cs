using System.Net.Sockets;
using System.Net.Security;
using System.Security.Cryptography.X509Certificates;

namespace TcpForwarder;

public sealed class ConnectionSession : IAsyncDisposable
{
    private static long _nextId;

    private readonly long _id;
    private readonly TcpClient _client;
    private readonly TcpClient _target;
    private readonly ForwarderConfig _config;
    private readonly Logger _log;
    private readonly CancellationToken _cancellationToken;

    private Stream? _clientStream;
    private Stream? _targetStream;
    private bool _disposed;

    private ConnectionSession(TcpClient client, TcpClient target, ForwarderConfig config, Logger log, CancellationToken ct)
    {
        _id = Interlocked.Increment(ref _nextId);
        _client = client;
        _target = target;
        _config = config;
        _log = log;
        _cancellationToken = ct;
    }

    public static async Task<ConnectionSession> CreateAsync(
        TcpClient client,
        ForwarderConfig config,
        Logger log,
        CancellationToken ct)
    {
        var clientHost = client.Client.RemoteEndPoint?.ToString() ?? "unknown";
        log.Info($"[{_nextId + 1}] Client connected from {clientHost}");

        var target = new TcpClient();
        try
        {
            await target.ConnectAsync(config.TargetHost, config.TargetPort, ct);
        }
        catch
        {
            client.Dispose();
            target.Dispose();
            throw;
        }

        log.Info($"[{_nextId + 1}] Connected to target {config.TargetHost}:{config.TargetPort}");

        return new ConnectionSession(client, target, config, log, ct);
    }

    public async Task RunAsync()
    {
        if (_disposed) throw new ObjectDisposedException(nameof(ConnectionSession));

        try
        {
            _clientStream = _client.GetStream();
            _targetStream = _target.GetStream();

            if (_config.TlsEnabled)
            {
                _targetStream = await EstablishTlsAsync(_targetStream);
            }

            var clientToTarget = CopyAsync(_clientStream, _targetStream, "client→target", _cancellationToken);
            var targetToClient = CopyAsync(_targetStream, _clientStream, "target→client", _cancellationToken);

            await Task.WhenAny(clientToTarget, targetToClient);

            _log.Info($"[{_id}] Session ended");
        }
        catch (OperationCanceledException)
        {
            _log.Verbose($"[{_id}] Session cancelled");
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _log.Verbose($"[{_id}] Session error: {ex.Message}");
        }
        finally
        {
            await DisposeAsync();
        }
    }

    private async Task<SslStream> EstablishTlsAsync(Stream stream)
    {
        var sslStream = new SslStream(
            stream,
            leaveInnerStreamOpen: false,
            userCertificateValidationCallback: _config.Insecure
                ? (RemoteCertificateValidationCallback)((_, _, _, _) => true)
                : null);

        await sslStream.AuthenticateAsClientAsync(
            new SslClientAuthenticationOptions
            {
                TargetHost = _config.TargetHost,
                RemoteCertificateValidationCallback = _config.Insecure
                    ? (_, _, _, _) => true
                    : null,
            });

        _log.Verbose($"[{_id}] TLS handshake completed with {_config.TargetHost}");
        return sslStream;
    }

    private async Task CopyAsync(Stream source, Stream destination, string direction, CancellationToken ct)
    {
        var buffer = new byte[81920];
        long totalBytes = 0;

        try
        {
            while (!ct.IsCancellationRequested)
            {
#if NET8_0_OR_GREATER
                var bytesRead = await source.ReadAsync(buffer, ct);
#else
                var bytesRead = await source.ReadAsync(buffer, 0, buffer.Length, ct);
#endif
                if (bytesRead == 0)
                    break;

#if NET8_0_OR_GREATER
                await destination.WriteAsync(buffer.AsMemory(0, bytesRead), ct);
#else
                await destination.WriteAsync(buffer, 0, bytesRead, ct);
#endif
                totalBytes += bytesRead;

                _log.Verbose($"[{_id}] {direction}: {bytesRead} bytes (total: {totalBytes})");
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex) when (ex is IOException or SocketException)
        {
            _log.Verbose($"[{_id}] {direction} disconnected: {ex.Message}");
        }

        _log.Verbose($"[{_id}] {direction} finished, {totalBytes} bytes transferred");
    }

    public ValueTask DisposeAsync()
    {
        if (_disposed) return ValueTask.CompletedTask;
        _disposed = true;

        _clientStream?.Dispose();
        _targetStream?.Dispose();
        _client.Dispose();
        _target.Dispose();

        _log.Verbose($"[{_id}] Resources disposed");

        return ValueTask.CompletedTask;
    }
}
