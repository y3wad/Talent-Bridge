namespace TalentBridge.Services;

/// <summary>
/// Where people write about their data or their account (D126). The privacy policy and the terms name it. It is a setting,
/// so the address stands nowhere in the repository; without it both pages say that it is missing.
/// </summary>
public sealed class ContactOptions
{
    public const string SectionName = "Contact";

    public string? Email { get; set; }
}
