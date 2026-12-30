using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using Microsoft.Extensions.Options;

namespace backend.Email;

/// <summary>
/// Sends a test email from a shell on the server (D100): <c>dotnet backend.dll send-test-email &lt;address&gt; [ar|en]</c>.
/// It shows the mail server's own answer, never a setting's value.
/// </summary>
public static class TestEmailCommand
{
    public const string Name = "send-test-email";

    public static async Task<int> RunAsync(IServiceProvider services, string[] args, TextWriter output)
    {
        var language = args.Length > 2 ? args[2] : EmailTexts.Arabic;
        if (args.Length is not (2 or 3) || !new EmailAddressAttribute().IsValid(args[1]) || language is not (EmailTexts.Arabic or EmailTexts.English))
        {
            await output.WriteLineAsync($"Usage: dotnet backend.dll {Name} <address> [ar|en]");
            return 2;
        }
        var sender = services.GetRequiredService<IEmailSender>();
        if (!sender.CanSendTo(args[1]))
        {
            var missing = services.GetRequiredService<IOptions<EmailOptions>>().Value.Missing();
            await output.WriteLineAsync($"Email is not set up. Missing: {string.Join(", ", missing)}.");
            return 1;
        }
        try
        {
            await sender.SendAsync(EmailTexts.Test(args[1], language));
        }
        catch (EmailNotSentException ex)
        {
            await output.WriteLineAsync("The test email was not sent. " + ex.Message);
            return 1;
        }
        await output.WriteLineAsync("The test email was handed over. Check that it arrived, and that it is not in the spam folder.");
        return 0;
    }
}

/// <summary>
/// Connects to the mail server and signs in, without sending an email (D122), from a shell on the server:
/// <c>dotnet backend.dll check-email-server [times]</c>. Shows how long each time took and how many tries it needed.
/// </summary>
public static class CheckEmailServerCommand
{
    public const string Name = "check-email-server";

    public static async Task<int> RunAsync(EmailSender sender, string[] args, TextWriter output)
    {
        var times = 1;
        if (args.Length > 2 || args.Length == 2 && (!int.TryParse(args[1], out times) || times is < 1 or > 100))
        {
            await output.WriteLineAsync($"Usage: dotnet backend.dll {Name} [times, 1 to 100]");
            return 2;
        }
        var failed = 0;
        for (var i = 1; i <= times; i++)
        {
            var started = Stopwatch.GetTimestamp();
            string said;
            try
            {
                var tries = await sender.CheckServerAsync();
                said = $"signed in{(tries > 1 ? $" at try {tries}" : "")}";
            }
            catch (EmailNotSentException ex)
            {
                failed++;
                said = "FAILED. " + ex.Message;
            }
            await output.WriteLineAsync(FormattableString.Invariant($"{i} of {times}: {said} ({Stopwatch.GetElapsedTime(started).TotalSeconds:0.0} s)"));
        }
        await output.WriteLineAsync(failed == 0 ? "The mail server can be reached and accepts the login. No email was sent." : $"{failed} of {times} failed. No email was sent.");
        return failed == 0 ? 0 : 1;
    }
}
