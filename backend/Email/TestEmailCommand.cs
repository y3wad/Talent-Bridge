using System.ComponentModel.DataAnnotations;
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
