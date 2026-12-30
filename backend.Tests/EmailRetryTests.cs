using System.Diagnostics;
using backend.Email;
using backend.Tests.Infrastructure;
using static backend.Tests.Infrastructure.FakeMailServer;

namespace backend.Tests;

/// <summary>
/// Reaching the mail server is tried again within the time limit; the email itself goes out once (D122). Against a
/// mail server on this computer, with the real mail library.
/// </summary>
public class EmailRetryTests
{
    private static readonly EmailMessage Email = EmailTexts.Code("a@uni.example", "123456", 15, "en");

    [Fact]
    public async Task An_email_goes_out_at_the_first_try_when_nothing_is_wrong()
    {
        await using var server = new FakeMailServer();
        await new SenderToFakeServer(SenderToFakeServer.OptionsFor(server.Port)).SendAsync(Email);
        Assert.Equal((1, 1), (server.Connections, server.Emails));
    }

    [Fact]
    public async Task A_failed_lookup_is_tried_again()
    {
        await using var server = new FakeMailServer();
        await new SenderToFakeServer(SenderToFakeServer.OptionsFor(server.Port), failedLookups: 3).SendAsync(Email);
        Assert.Equal((1, 1), (server.Connections, server.Emails));
    }

    [Theory]
    [InlineData(Fault.HangsUpAtOnce)]
    [InlineData(Fault.SaysNothing)] // the first try may not use up all the time
    [InlineData(Fault.Busy)]
    [InlineData(Fault.BreaksInTls)]
    [InlineData(Fault.HangsUpAtSignIn)]
    public async Task A_connection_that_fails_before_the_email_is_tried_again_and_the_email_arrives_once(Fault fault)
    {
        await using var server = new FakeMailServer(fault, fault);
        await new SenderToFakeServer(SenderToFakeServer.OptionsFor(server.Port)).SendAsync(Email);
        Assert.Equal((3, 1), (server.Connections, server.Emails));
    }

    [Fact]
    public async Task A_connection_that_breaks_after_the_email_is_never_tried_again()
    {
        await using var server = new FakeMailServer(Fault.HangsUpAfterTheEmail);
        var error = await Assert.ThrowsAsync<EmailNotSentException>(() => new SenderToFakeServer(SenderToFakeServer.OptionsFor(server.Port)).SendAsync(Email));
        Assert.True(error.MaybeSent);
        Assert.Equal((1, 1), (server.Connections, server.Emails));
    }

    [Fact]
    public async Task An_email_the_server_refuses_is_not_sent_again_and_did_not_go_out()
    {
        await using var server = new FakeMailServer(Fault.RefusesTheEmail);
        var error = await Assert.ThrowsAsync<EmailNotSentException>(() => new SenderToFakeServer(SenderToFakeServer.OptionsFor(server.Port)).SendAsync(Email));
        Assert.False(error.MaybeSent);
        Assert.Contains("answered 450: 4.7.1 not now", error.Message);
        Assert.Equal((1, 1), (server.Connections, server.Emails));
    }

    [Fact]
    public async Task A_wrong_key_or_certificate_is_not_tried_again()
    {
        await using var server = new FakeMailServer(Fault.WrongKey, Fault.None);
        var options = SenderToFakeServer.OptionsFor(server.Port);
        var error = await Assert.ThrowsAsync<EmailNotSentException>(() => new SenderToFakeServer(options).SendAsync(Email));
        Assert.StartsWith("The mail server refused the login or the key", error.Message);
        Assert.DoesNotContain("key-for-the-test", error.ToString());
        Assert.Equal(1, server.Connections);

        error = await Assert.ThrowsAsync<EmailNotSentException>(() => new SenderToFakeServer(options, acceptCertificate: false).SendAsync(Email));
        Assert.Contains("certificate was not accepted", error.Message);
        Assert.Equal((2, 0), (server.Connections, server.Emails));
    }

    [Fact]
    public async Task It_gives_up_within_the_time_limit()
    {
        await using var server = new FakeMailServer([.. Enumerable.Repeat(Fault.SaysNothing, 10)]);
        var started = Stopwatch.GetTimestamp();
        var error = await Assert.ThrowsAsync<EmailNotSentException>(() => new SenderToFakeServer(SenderToFakeServer.OptionsFor(server.Port)).SendAsync(Email));
        Assert.InRange(Stopwatch.GetElapsedTime(started).TotalSeconds, 2.5, 5);
        Assert.False(error.MaybeSent);
        Assert.Equal("The mail server did not answer within 3 seconds. (tried 3 times)", error.Message);

        var none = new SenderToFakeServer(SenderToFakeServer.OptionsFor(server.Port), failedLookups: 100);
        error = await Assert.ThrowsAsync<EmailNotSentException>(() => none.SendAsync(Email));
        Assert.EndsWith($"(tried {EmailSender.MostTries} times)", error.Message);
        Assert.Equal((3, 0), (server.Connections, server.Emails));
    }

    [Fact]
    public async Task The_check_command_signs_in_without_sending()
    {
        await using var server = new FakeMailServer(Fault.None, Fault.HangsUpAtOnce);
        async Task<(int Code, string Said)> Run(EmailOptions options, params string[] args)
        {
            var output = new StringWriter();
            return (await CheckEmailServerCommand.RunAsync(new SenderToFakeServer(options), [CheckEmailServerCommand.Name, .. args], output), output.ToString());
        }

        var options = SenderToFakeServer.OptionsFor(server.Port);
        var (code, said) = await Run(options, "2");
        Assert.Equal(0, code);
        Assert.Contains("1 of 2: signed in (", said);
        Assert.Contains("2 of 2: signed in at try 2 (", said);
        Assert.Contains("No email was sent.", said);
        Assert.Equal((3, 0), (server.Connections, server.Emails));

        await using var wrong = new FakeMailServer(Fault.WrongKey);
        (code, said) = await Run(SenderToFakeServer.OptionsFor(wrong.Port));
        Assert.Equal(1, code);
        Assert.Contains("1 of 1: FAILED. The mail server refused the login or the key", said);
        Assert.DoesNotContain("key-for-the-test", said);

        Assert.Equal((1, true), await Run(new EmailOptions()) is var none ? (none.Code, none.Said.Contains("Email is not set up.")) : default);
        foreach (var bad in new[] { "0", "101", "x" })
            Assert.Equal(2, (await Run(options, bad)).Code);
    }
}
