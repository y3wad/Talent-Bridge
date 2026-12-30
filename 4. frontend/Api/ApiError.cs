using TalentBridge.Services;

namespace TalentBridge.Api;

/// <summary>
/// A failed API call, read from the backend's ProblemDetails body (D72): the status, the English title, field
/// errors, the trace id to quote to support and, for 429, how long to wait. <see cref="Status"/> 0 means the API
/// could not be reached. Shown by the ApiProblem component with a short message by status, in the page's language (D91).
/// </summary>
public sealed record ApiError(
    int Status,
    string? Title,
    string? TraceId,
    IReadOnlyDictionary<string, string[]> Errors,
    TimeSpan? RetryAfter,
    DateTime CreatedAt)
{
    public const int Unreachable = 0;

    public bool IsValidation => Status == 400 && Errors.Count > 0;
    public bool IsRateLimited => Status == 429;

    /// <summary>When the form may be sent again after a 429 (UTC); null when there is no wait.</summary>
    public DateTime? RetryAt => IsRateLimited ? CreatedAt + (RetryAfter ?? TimeSpan.FromMinutes(1)) : null;

    /// <summary>The short message for the status, in the language of the page (D91, D95).</summary>
    public string Message(LanguageState l) => Status switch
    {
        Unreachable => l.T("تعذّر الاتصال بالخادم. تحقّق من الاتصال وحاول مرة أخرى.", "The server could not be reached. Check your connection and try again."),
        400 when IsValidation => l.T("بعض البيانات المدخلة غير صحيحة. راجِع الحقول المحدّدة.", "Some of the information is not correct. Check the fields listed below."),
        400 => l.T("لم يُقبل الطلب. راجِع البيانات وحاول مرة أخرى.", "The request was not accepted. Check the information and try again."),
        401 => l.T("لم يتم التحقق من هويتك: بيانات الدخول غير صحيحة أو انتهت الجلسة.", "You could not be signed in: the sign-in details are wrong or the session has ended."),
        403 => l.T("ليس لديك صلاحية لهذا الإجراء.", "You are not allowed to do this."),
        404 => l.T("العنصر المطلوب غير موجود.", "This item was not found."),
        409 => l.T("تعذّر إكمال الطلب لأنه يتعارض مع الحالة الحالية.", "The request could not be completed because it conflicts with the current state."),
        413 => l.T("الملف أكبر من الحجم المسموح.", "The file is larger than allowed."),
        429 => l.T("محاولات كثيرة. انتظر قليلاً ثم حاول مرة أخرى.", "Too many attempts. Wait a little, then try again."),
        >= 500 => l.T("حدث خطأ في الخادم. حاول مرة أخرى لاحقاً.", "Something went wrong on the server. Try again later."),
        _ => l.T("تعذّر إكمال الطلب.", "The request could not be completed."),
    };

    public static ApiError NotReachable(DateTime now) =>
        new(Unreachable, null, null, new Dictionary<string, string[]>(), null, now);
}

/// <summary>The result of an API call: a value, or an error.</summary>
public sealed record ApiResult<T>(T? Value, ApiError? Error)
{
    public bool Succeeded => Error is null;

    public static ApiResult<T> Ok(T? value) => new(value, null);
    public static ApiResult<T> Fail(ApiError error) => new(default, error);
}

/// <summary>An API call with no body in its answer (204).</summary>
public readonly record struct NoContent;
