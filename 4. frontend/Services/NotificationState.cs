namespace TalentBridge.Services;

/// <summary>
/// Keeps which notifications are still unread, so the notifications page and the
/// red dot in the sidebar / top bar always agree (shared by every page).
/// </summary>
public class NotificationState
{
    // ids of the unread notifications (the notifications page uses the same ids)
    private readonly HashSet<int> unread = new() { 1, 2, 3, 4 };

    public int UnreadCount => unread.Count;

    public event Action? Changed;

    public bool IsUnread(int id) => unread.Contains(id);

    public void MarkRead(int id)
    {
        if (unread.Remove(id)) Changed?.Invoke();
    }

    public void MarkAllRead()
    {
        unread.Clear();
        Changed?.Invoke();
    }
}

/// <summary>
/// The same thing for the company account: its own unread notifications
/// (a separate class so the company and the student each get their own copy).
/// </summary>
public class CompanyNotificationState : NotificationState
{
}

/// <summary>The university account's own unread notifications.</summary>
public class UniversityNotificationState : NotificationState
{
}
