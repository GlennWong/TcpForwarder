namespace TcpForwarder;

public sealed record ForwarderConfig
{
    public string ListenHost { get; init; } = "0.0.0.0";
    public int ListenPort { get; init; } = 9200;
    public string TargetHost { get; init; } = "";
    public int TargetPort { get; init; } = 443;
    public bool TlsEnabled { get; init; }
    public bool Insecure { get; init; }
    public bool Verbose { get; init; }
}

public static class CommandLine
{
    public static ForwarderConfig Parse(string[] args)
    {
        var config = new ForwarderConfig();
        for (var i = 0; i < args.Length; i++)
        {
            switch (args[i].ToLowerInvariant())
            {
                case "--listen-host" when i + 1 < args.Length:
                    config = config with { ListenHost = args[++i] };
                    break;
                case "--listen-port" when i + 1 < args.Length:
                    if (!int.TryParse(args[++i], out var listenPort) || listenPort < 1 || listenPort > 65535)
                        throw new ArgumentException($"Invalid listen port: {args[i]}");
                    config = config with { ListenPort = listenPort };
                    break;
                case "--target-host" when i + 1 < args.Length:
                    config = config with { TargetHost = args[++i] };
                    break;
                case "--target-port" when i + 1 < args.Length:
                    if (!int.TryParse(args[++i], out var targetPort) || targetPort < 1 || targetPort > 65535)
                        throw new ArgumentException($"Invalid target port: {args[i]}");
                    config = config with { TargetPort = targetPort };
                    break;
                case "--tls":
                    config = config with { TlsEnabled = true };
                    break;
                case "--insecure":
                    config = config with { Insecure = true };
                    break;
                case "--verbose":
                    config = config with { Verbose = true };
                    break;
                default:
                    throw new ArgumentException($"Unknown argument: {args[i]}");
            }
        }

        if (string.IsNullOrWhiteSpace(config.TargetHost))
            throw new ArgumentException("--target-host is required");

        return config;
    }

    public static void PrintUsage()
    {
        Console.Error.WriteLine("""
            Usage: TcpForwarder --target-host <host> [options]

            Options:
              --listen-host <ip>     Address to bind (default: 0.0.0.0)
              --listen-port <port>   Port to listen on (default: 9200)
              --target-host <host>   Remote target hostname (required)
              --target-port <port>   Remote target port (default: 443)
              --tls                  Enable TLS to target
              --insecure             Skip certificate validation (debug only)
              --verbose              Verbose logging
            """);
    }
}
