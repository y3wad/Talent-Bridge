using System.Collections.Concurrent;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using backend.Email;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace backend.Tests.Infrastructure;

/// <summary>
/// A small mail server on this computer, with STARTTLS (D122). For each connection a test says where it goes wrong;
/// after the last one everything works.
/// </summary>
public sealed class FakeMailServer : IAsyncDisposable
{
    public enum Fault { None, HangsUpAtOnce, SaysNothing, Busy, BreaksInTls, HangsUpAtSignIn, WrongKey, HangsUpAfterTheEmail, RefusesTheEmail }

    private static readonly X509Certificate2 Certificate = NewCertificate();
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private readonly ConcurrentQueue<Fault> _faults;
    private readonly Task _running;
    private int _connections, _emails;

    public FakeMailServer(params Fault[] faults)
    {
        _faults = new(faults);
        _listener.Start();
        _running = RunAsync();
    }

    public int Port => ((IPEndPoint)_listener.LocalEndpoint).Port;
    public int Connections => _connections;
    /// <summary>Emails whose whole text arrived, whatever was answered.</summary>
    public int Emails => _emails;

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync();
        _listener.Stop();
        await _running;
        _stop.Dispose();
    }

    private async Task RunAsync()
    {
        var open = new List<Task>();
        try
        {
            while (true)
                open.Add(ServeAsync(await _listener.AcceptTcpClientAsync(_stop.Token)));
        }
        catch (Exception ex) when (ex is OperationCanceledException or SocketException or ObjectDisposedException) { }
        await Task.WhenAll(open);
    }

    private async Task ServeAsync(TcpClient client)
    {
        Interlocked.Increment(ref _connections);
        var fault = _faults.TryDequeue(out var next) ? next : Fault.None;
        using (client)
            try
            {
                var plain = client.GetStream();
                if (fault == Fault.HangsUpAtOnce)
                    return;
                if (fault == Fault.SaysNothing)
                {
                    await Task.Delay(Timeout.Infinite, _stop.Token);
                    return;
                }
                if (fault == Fault.Busy)
                {
                    await SayAsync(plain, "421 4.7.0 busy, come back later");
                    return;
                }
                await SayAsync(plain, "220 mail.test ready");
                await HearAsync(plain); // EHLO
                await SayAsync(plain, "250-mail.test\r\n250 STARTTLS");
                await HearAsync(plain); // STARTTLS
                await SayAsync(plain, "220 go on");
                if (fault == Fault.BreaksInTls)
                    return;
                await using var stream = new SslStream(plain);
                await stream.AuthenticateAsServerAsync(new SslServerAuthenticationOptions { ServerCertificate = Certificate }, _stop.Token);
                while (await HearAsync(stream) is { } line)
                {
                    if (line.StartsWith("EHLO"))
                        await SayAsync(stream, "250-mail.test\r\n250 AUTH PLAIN");
                    else if (line.StartsWith("AUTH"))
                    {
                        if (fault == Fault.HangsUpAtSignIn)
                            return;
                        await SayAsync(stream, fault == Fault.WrongKey ? "535 5.7.8 wrong login or key" : "235 welcome");
                    }
                    else if (line == "DATA")
                    {
                        await SayAsync(stream, "354 go on");
                        while (await HearAsync(stream) is { } text && text != ".") { }
                        Interlocked.Increment(ref _emails);
                        if (fault == Fault.HangsUpAfterTheEmail)
                            return;
                        await SayAsync(stream, fault == Fault.RefusesTheEmail ? "450 4.7.1 not now" : "250 taken");
                    }
                    else if (line == "QUIT")
                    {
                        await SayAsync(stream, "221 bye");
                        return;
                    }
                    else
                        await SayAsync(stream, "250 ok");
                }
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException or SocketException or AuthenticationException or System.Security.Authentication.AuthenticationException) { }
    }

    private Task SayAsync(Stream stream, string line) => stream.WriteAsync(Encoding.ASCII.GetBytes(line + "\r\n"), _stop.Token).AsTask();

    /// <summary>One line, read byte by byte: what follows it can be TLS already.</summary>
    private async Task<string?> HearAsync(Stream stream)
    {
        var line = new List<byte>();
        var one = new byte[1];
        while (await stream.ReadAsync(one, _stop.Token) == 1)
        {
            if (one[0] == '\n')
                return Encoding.UTF8.GetString([.. line]).TrimEnd('\r');
            line.Add(one[0]);
        }
        return null;
    }

    private static X509Certificate2 NewCertificate()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=mail.test", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        using var made = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        return X509CertificateLoader.LoadPkcs12(made.Export(X509ContentType.Pfx), null); // Windows needs the key in this form
    }
}

/// <summary>The real sender, which accepts the certificate of <see cref="FakeMailServer"/> and can fail to look up its name.</summary>
public sealed class SenderToFakeServer(EmailOptions options, int failedLookups = 0, bool acceptCertificate = true)
    : EmailSender(Options.Create(options), new Production(), TimeProvider.System)
{
    private int _failedLookups = failedLookups;

    public static EmailOptions OptionsFor(int port, int timeoutSeconds = 3) => new()
    {
        Server = "127.0.0.1", Port = port, Login = "login", Key = "key-for-the-test",
        SenderAddress = "noreply@site.test", SiteAddress = "https://site.test", TimeoutSeconds = timeoutSeconds
    };

    protected override SmtpClient NewClient()
    {
        var client = new Client(Interlocked.Decrement(ref _failedLookups) >= 0);
        if (acceptCertificate)
            client.ServerCertificateValidationCallback = (_, _, _, _) => true;
        return client;
    }

    private sealed class Client(bool lookupFails) : SmtpClient
    {
        // What Linux says when no name server answered in time (EAI_AGAIN).
        public override Task ConnectAsync(string host, int port, SecureSocketOptions options, CancellationToken cancellationToken) =>
            lookupFails ? throw new SocketException((int)SocketError.TryAgain) : base.ConnectAsync(host, port, options, cancellationToken);
    }

    private sealed class Production : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = "Production";
        public string ApplicationName { get; set; } = "backend";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }
}
