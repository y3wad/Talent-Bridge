namespace TalentBridge.Data;

/// <summary>
/// The picture on top of a challenge: an icon and a colour for its main category (D100). Challenges have no pictures of
/// their own. The colours are classes of <c>.cover-art</c> in css/common.css.
/// </summary>
public static class CategoryArt
{
    private static readonly (string Icon, string Color) Other = ("target", "blue");

    // The keys are the platform's default categories, as in CategoryNames; a test compares the two lists.
    public static readonly IReadOnlyDictionary<string, (string Icon, string Color)> Pictures = new Dictionary<string, (string, string)>(StringComparer.OrdinalIgnoreCase)
    {
        ["Computer Science"] = ("code-xml", "blue"),
        ["Software Engineering"] = ("code-xml", "blue"),
        ["Computer Engineering"] = ("network", "blue"),
        ["Data Science and Artificial Intelligence"] = ("brain", "purple"),
        ["Cybersecurity"] = ("shield-check", "blue"),
        ["Information Systems"] = ("database", "blue"),
        ["Electrical Engineering"] = ("zap", "orange"),
        ["Mechanical Engineering"] = ("settings", "orange"),
        ["Civil Engineering"] = ("building-2", "orange"),
        ["Industrial Engineering"] = ("package", "orange"),
        ["Chemical Engineering"] = ("flask-conical", "orange"),
        ["Architecture"] = ("building", "orange"),
        ["Business Administration"] = ("briefcase", "purple"),
        ["Accounting and Finance"] = ("chart-pie", "purple"),
        ["Marketing"] = ("megaphone", "pink"),
        ["Economics"] = ("trending-up", "purple"),
        ["Pharmacy"] = ("pill", "green"),
        ["Medicine"] = ("stethoscope", "green"),
        ["Nursing"] = ("heart-handshake", "green"),
        ["Dentistry"] = ("stethoscope", "green"),
        ["Biology"] = ("leaf", "green"),
        ["Chemistry"] = ("flask-conical", "green"),
        ["Law"] = ("scale", "purple"),
        ["Graphic Design"] = ("palette", "pink"),
        ["Media and Communication"] = ("video", "pink"),
        ["Education"] = ("graduation-cap", "pink"),
        ["Languages and Translation"] = ("languages", "pink"),
    };

    /// <summary>The picture for a category as the API names it. A category that an Admin added gets the general one.</summary>
    public static (string Icon, string Color) Of(string? storedName) =>
        storedName is not null && Pictures.TryGetValue(storedName.Trim(), out var picture) ? picture : Other;
}
