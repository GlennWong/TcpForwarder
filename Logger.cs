using System.Diagnostics;

namespace TcpForwarder;

public sealed class Logger
{
    private readonly bool _verbose;

    private static readonly object Lock = new();

    public Logger(bool verbose)
    {
        _verbose = verbose;
    }

    public void Info(string message)
    {
        WriteLine($"[{Now()}] {message}");
    }

    public void Verbose(string message)
    {
        if (_verbose)
            WriteLine($"[{Now()}] [VERBOSE] {message}");
    }

    public void Error(string message)
    {
        WriteLine($"[{Now()}] [ERROR] {message}");
    }

    private static string Now() => DateTime.Now.ToString("HH:mm:ss");

    private static void WriteLine(string line)
    {
        lock (Lock)
        {
            Console.Out.WriteLine(line);
        }
    }
}
