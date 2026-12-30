namespace TalentBridge.Data;

/// <summary>
/// The notes that the backend itself writes on a cancelled transfer (backend/Organizations/MajorTransferService.cs), in the
/// language of the page. What people wrote stays as it is. A test compares the texts with the backend's source.
/// </summary>
public static class TransferNotes
{
    private static readonly Dictionary<string, string> Arabic = new()
    {
        ["The major was changed directly."] = "تغيّر التخصص مباشرة.",
        ["No longer needed: the student's major changed since the request."] = "لم يعد مطلوباً: تغيّر تخصص الطالب بعد الطلب.",
    };

    public static IEnumerable<string> Known => Arabic.Keys;

    public static string? Shown(string? note, bool english) => note is null || english ? note : Arabic.GetValueOrDefault(note, note);
}
