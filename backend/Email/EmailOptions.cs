namespace backend.Email;

/// <summary>How the site sends email (D100), from the <c>Email</c> section. Another mail service needs only other settings.</summary>
public class EmailOptions
{
    public const string SectionName = "Email";

    /// <summary>The ending of invented addresses (RFC 2606): no real mailbox can have it.</summary>
    public const string TestEnding = ".test";

    /// <summary>The mail server's name, for example smtp-relay.brevo.com.</summary>
    public string Server { get; set; } = string.Empty;

    /// <summary>587 or 2525: the connection must switch to TLS (STARTTLS) before anything is sent. 465: TLS from the start.</summary>
    public int Port { get; set; } = 587;

    public string Login { get; set; } = string.Empty;

    /// <summary>A secret: keep it in user secrets or an environment variable, never in the repo.</summary>
    public string Key { get; set; } = string.Empty;

    public string SenderName { get; set; } = "TalentBridge";
    public string SenderAddress { get; set; } = string.Empty;

    /// <summary>How long sending one email may take. The student waits for it.</summary>
    public int TimeoutSeconds { get; set; } = 20;

    /// <summary>Development only: every email is written to this folder instead of being sent.</summary>
    public string Folder { get; set; } = string.Empty;

    /// <summary>
    /// A test site only: emails to addresses ending in .test are written to this folder, where a script reads the
    /// codes of its invented students. Every other address is sent to as usual.
    /// </summary>
    public string TestFolder { get; set; } = string.Empty;

    /// <summary>The settings still missing before an email can go to the mail server, as environment variables.</summary>
    public IReadOnlyList<string> Missing()
    {
        var missing = new List<string>();
        void Need(string value, string name)
        {
            if (string.IsNullOrWhiteSpace(value))
                missing.Add($"{SectionName}__{name}");
        }
        Need(Server, nameof(Server));
        Need(Login, nameof(Login));
        Need(Key, nameof(Key));
        Need(SenderAddress, nameof(SenderAddress));
        if (Port is < 1 or > 65535)
            missing.Add($"{SectionName}__{nameof(Port)}");
        return missing;
    }
}
