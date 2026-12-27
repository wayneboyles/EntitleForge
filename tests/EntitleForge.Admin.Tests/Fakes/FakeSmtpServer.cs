using System.Net;
using System.Net.Sockets;

namespace EntitleForge.Admin.Tests.Fakes;

/// <summary>
/// An SMTP server on this machine that accepts one message, without encryption.
/// </summary>
internal sealed class FakeSmtpServer : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

    /// <summary>
    /// Starts the server on a free port.
    /// </summary>
    public FakeSmtpServer()
    {
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        Received = ReceiveAsync();
    }

    /// <summary>
    /// Gets the port.
    /// </summary>
    public int Port { get; }

    /// <summary>
    /// Gets everything the client sent, once it has disconnected.
    /// </summary>
    public Task<string> Received { get; }

    /// <summary>
    /// Stops the server.
    /// </summary>
    public void Dispose() => _listener.Dispose();

    private async Task<string> ReceiveAsync()
    {
        using var client = await _listener.AcceptTcpClientAsync();
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream);
        await using var writer = new StreamWriter(stream) { AutoFlush = true, NewLine = "\r\n" };
        await writer.WriteLineAsync("220 test");
        var all = new List<string>();
        var inMessage = false;
        while (await reader.ReadLineAsync() is { } line)
        {
            all.Add(line);
            if (inMessage && line != ".")
            {
                continue;
            }

            inMessage = line == "DATA";
            await writer.WriteLineAsync(inMessage ? "354 go on" : line == "QUIT" ? "221 bye" : "250 ok");
        }

        return string.Join('\n', all);
    }
}
