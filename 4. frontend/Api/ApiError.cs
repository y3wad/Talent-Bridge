namespace TalentBridge.Api;

/// <summary>
/// A failed API call, read from the backend's ProblemDetails body (D72): the status, the English title, field
/// errors, the trace id to quote to support and, for 429, how long to wait. <see cref="Status"/> 0 means the API
/// could not be reached. Shown by the ApiProblem component with a short Arabic message by status (D91).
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

    /// <summary>The short Arabic message for the status (D91).</summary>
    public string ArabicMessage => Status switch
    {
        Unreachable => "تعذّر الاتصال بالخادم. تحقّق من الاتصال وحاول مرة أخرى.",
        400 when IsValidation => "بعض البيانات المدخلة غير صحيحة. راجِع الحقول المحدّدة.",
        400 => "لم يُقبل الطلب. راجِع البيانات وحاول مرة أخرى.",
        401 => "لم يتم التحقق من هويتك: بيانات الدخول غير صحيحة أو انتهت الجلسة.",
        403 => "ليس لديك صلاحية لهذا الإجراء.",
        404 => "العنصر المطلوب غير موجود.",
        409 => "تعذّر إكمال الطلب لأنه يتعارض مع الحالة الحالية.",
        413 => "الملف أكبر من الحجم المسموح.",
        429 => "محاولات كثيرة. انتظر قليلاً ثم حاول مرة أخرى.",
        >= 500 => "حدث خطأ في الخادم. حاول مرة أخرى لاحقاً.",
        _ => "تعذّر إكمال الطلب.",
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
