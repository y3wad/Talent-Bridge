using System.Net;
using System.Net.Sockets;
using System.Text;
using backend.Common;
using backend.Email;
using backend.Tests.Infrastructure;
using MailKit.Net.Smtp;
using MailKit.Security;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace backend.Tests;

/// <summary>
/// Sending email (D100): a folder in development and for a test site's invented addresses, TLS or nothing with a mail
/// server, the startup checks, and the server's test command.
/// </summary>
public sealed class EmailSenderTests(ApiFactory api) : ApiTest(api), IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "talentbridge-tests", "emails-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_folder))
            Directory.Delete(_folder, recursive: true);
    }

    private sealed class Host(string environment) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environment;
        public string ApplicationName { get; set; } = "backend";
        public string ContentRootPath { get; set; } = "";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private static EmailSender Sender(EmailOptions options, string environment = "Production") =>
        new(Options.Create(options), new Host(environment), TimeProvider.System);

    private static EmailOptions Server(int port, string testFolder = "") => new()
    {
        Server = "127.0.0.1", Port = port, Login = "login", Key = "key-for-the-test", SenderAddress = "noreply@site.test", SiteAddress = "https://site.test", TimeoutSeconds = 5, TestFolder = testFolder
    };

    [Fact]
    public async Task In_development_every_email_goes_to_the_folder()
    {
        var sender = Sender(new EmailOptions { Folder = _folder }, "Development");
        Assert.True(sender.CanSendTo("lina@somewhere.example"));
        await sender.SendAsync(EmailTexts.Code("lina@somewhere.example", "042917", 15, "ar"));

        var text = await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(_folder, "*.txt")));
        Assert.StartsWith("To: lina@somewhere.example\nSubject: رمز تأكيد", text);
        Assert.Contains("\n042917\n", text);
        Assert.Contains("042917", await File.ReadAllTextAsync(Assert.Single(Directory.GetFiles(_folder, "*.html"))));
        Assert.Equal(2, Directory.GetFiles(_folder).Length); // no half-written file is left
    }

    [Fact]
    public async Task Files_older_than_a_day_are_removed_and_nothing_else()
    {
        Directory.CreateDirectory(_folder);
        foreach (var name in new[] { "old.txt", "old.html", "notes.md" })
        {
            File.WriteAllText(Path.Combine(_folder, name), "x");
            File.SetLastWriteTimeUtc(Path.Combine(_folder, name), DateTime.UtcNow.AddHours(-25));
        }
        await Sender(new EmailOptions { Folder = _folder }, "Development").SendAsync(EmailTexts.Test("a@b.example", "en"));
        Assert.Equal(["notes.md"], Directory.GetFiles(_folder).Select(Path.GetFileName).Where(n => n!.StartsWith("old") || n == "notes.md"));
    }

    [Fact]
    public async Task On_a_test_site_only_addresses_ending_in_test_go_to_the_folder()
    {
        var sender = Sender(new EmailOptions { TestFolder = _folder });
        Assert.True(sender.CanSendTo("student1@uni.test"));
        foreach (var real in new[] { "a@uni.example", "a@uni.test.example", "test@uni.example", "a@mytest" })
            Assert.False(sender.CanSendTo(real)); // no mail server is set
        await sender.SendAsync(EmailTexts.Code("Student1@Uni.TEST", "123456", 15, "en"));
        Assert.Single(Directory.GetFiles(_folder, "*.txt"));
        await Assert.ThrowsAsync<EmailNotSentException>(() => sender.SendAsync(EmailTexts.Code("a@uni.example", "123456", 15, "en")));
    }

    [Fact]
    public void The_development_folder_does_nothing_outside_development() =>
        Assert.False(Sender(new EmailOptions { Folder = _folder }).CanSendTo("a@uni.test"));

    [Theory]
    [InlineData(587, SecureSocketOptions.StartTls)]
    [InlineData(2525, SecureSocketOptions.StartTls)]
    [InlineData(465, SecureSocketOptions.SslOnConnect)]
    public void The_connection_is_always_encrypted(int port, SecureSocketOptions expected) => Assert.Equal(expected, EmailSender.Security(port));

    [Fact]
    public async Task A_mail_server_without_TLS_gets_neither_the_login_nor_the_email()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var heard = new StringBuilder();
        var server = Task.Run(async () =>
        {
            using var client = await listener.AcceptTcpClientAsync();
            using var reader = new StreamReader(client.GetStream(), Encoding.ASCII);
            await using var writer = new StreamWriter(client.GetStream(), Encoding.ASCII) { NewLine = "\r\n", AutoFlush = true };
            await writer.WriteLineAsync("220 plain.test ready");
            try
            {
                while (await reader.ReadLineAsync() is { } line)
                {
                    heard.AppendLine(line);
                    await writer.WriteLineAsync(line.StartsWith("EHLO") ? "250-plain.test\r\n250 AUTH PLAIN LOGIN" : "250 ok");
                }
            }
            catch (IOException) { }
        });

        var error = await Assert.ThrowsAsync<EmailNotSentException>(() =>
            Sender(Server(((IPEndPoint)listener.LocalEndpoint).Port)).SendAsync(EmailTexts.Code("a@uni.example", "123456", 15, "en")));
        await server.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Contains("offers no TLS", error.Message);
        Assert.False(error.MaybeSent);
        Assert.StartsWith("EHLO", heard.ToString());
        Assert.DoesNotContain("AUTH", heard.ToString());
        Assert.DoesNotContain("MAIL FROM", heard.ToString());
    }

    [Fact]
    public async Task A_server_that_cannot_be_reached_is_reported_without_the_key()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();
        var error = await Assert.ThrowsAsync<EmailNotSentException>(() => Sender(Server(port)).SendAsync(EmailTexts.Test("a@uni.example", "en")));
        Assert.False(error.MaybeSent);
        Assert.DoesNotContain("key-for-the-test", error.ToString());
    }

    [Fact]
    public void The_mail_servers_own_words_are_kept_for_the_log() =>
        Assert.Equal("The mail server answered 450: 4.7.1 Your SMTP account is not yet activated", EmailSender.Explain(
            new SmtpCommandException(SmtpErrorCode.MessageNotAccepted, SmtpStatusCode.MailboxBusy, "4.7.1 Your SMTP account is not yet activated"), 20));

    [Fact]
    public void Missing_settings_are_named_at_startup_and_do_not_stop_it()
    {
        var logs = new CapturedLogs();
        using var site = Api.WithWebHostBuilder(b =>
        {
            b.UseSetting("Email:Server", "smtp.site.test");
            b.UseSetting("Email:SenderAddress", "noreply@site.test");
            b.ConfigureLogging(l => l.AddProvider(logs));
        });
        using var client = site.CreateClient();
        var warning = Assert.Single(logs.Entries, e => e.Message.StartsWith("Email is not set up"));
        Assert.Equal(LogLevel.Warning, warning.Level);
        Assert.Contains("Missing: Email__Login, Email__Key, Email__SiteAddress", warning.Message);
    }

    [Fact]
    public void Emails_to_files_are_refused_outside_development_and_a_test_folder_is_warned_about()
    {
        using var wrong = Api.WithWebHostBuilder(b => b.UseSetting("Email:Folder", _folder));
        Assert.Contains("Email:Folder is for development only", Assert.ThrowsAny<Exception>(() => wrong.CreateClient()).ToString());

        var logs = new CapturedLogs();
        using var staging = Api.WithWebHostBuilder(b =>
        {
            b.UseSetting("Email:TestFolder", _folder);
            b.ConfigureLogging(l => l.AddProvider(logs));
        });
        using var client = staging.CreateClient();
        Assert.Contains(logs.Entries, e => e.Level == LogLevel.Warning && e.Message.StartsWith("Email:TestFolder is set"));
    }

    [Fact]
    public async Task The_test_command_sends_one_email_and_tells_what_went_wrong()
    {
        async Task<(int Code, string Said)> Run(params string[] args)
        {
            var output = new StringWriter();
            return (await TestEmailCommand.RunAsync(Api.Services, [TestEmailCommand.Name, .. args], output), output.ToString());
        }

        Assert.Equal(2, (await Run()).Code);
        Assert.Equal(2, (await Run("not-an-address")).Code);
        Assert.Equal(2, (await Run("a@uni.example", "fr")).Code);
        Assert.Empty(Api.Emails.Sent);

        Assert.Equal(0, (await Run("a@uni.example", "en")).Code);
        Assert.Equal("TalentBridge test email", Assert.Single(Api.Emails.Sent).Subject);

        Api.Emails.Failure = new EmailNotSentException("The mail server answered 450: not yet activated", maybeSent: false);
        var failed = await Run("a@uni.example");
        Assert.Equal(1, failed.Code);
        Assert.Contains("answered 450: not yet activated", failed.Said);

        Api.Emails.Reset();
        Api.Emails.SetUp = false;
        var missing = await Run("a@uni.example");
        Assert.Equal(1, missing.Code);
        Assert.Contains("Email is not set up. Missing: Email__Server", missing.Said);
    }

    [Theory]
    [InlineData(20, "Try again in a minute.")]
    [InlineData(61, "Try again in 2 minutes.")]
    [InlineData(89 * 60, "Try again in 89 minutes.")]
    [InlineData(91 * 60, "Try again in 2 hours.")]
    [InlineData(24 * 3600, "Try again in 24 hours.")]
    public void Long_waits_are_given_in_hours(int seconds, string expected) =>
        Assert.Equal(expected, backend.Auth.RateLimitAnswers.TryAgainIn(TimeSpan.FromSeconds(seconds)));
}
