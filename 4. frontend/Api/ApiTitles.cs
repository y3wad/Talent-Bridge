namespace TalentBridge.Api;

/// <summary>
/// The API's error titles in Arabic, for the pages that are built: sign-in, registration and the ID application (D91,
/// D98, D100). A title that is not here is shown in English, as the API sent it. The keys are the backend's own texts;
/// ApiTitlesTests fails when one of them is no longer in the backend.
/// </summary>
public static class ApiTitles
{
    /// <summary>The titles this frontend writes itself.</summary>
    public const string SessionEnded = "Your session has ended. Sign in again.";
    public const string OtherAccount = "Cancelled: another account signed in in this browser.";
    public const string StepExpired = "The sign-in step expired. Sign in again.";

    /// <summary>Two of the backend's titles that send the student back to the first step of the registration (D100).</summary>
    public const string EmailNotConfirmed = "Confirm your email address first.";
    public const string EmailProofExpired = "The confirmation of your email address has expired. Confirm it again.";

    // What the backend adds to its 429 titles. The page counts the wait down itself (ApiProblem).
    private const string Wait = " Try again in ";

    // The code that confirms the email address (D100). These say everything: they are shown without the message by status.
    private static readonly Dictionary<string, string> EmailCodes = new()
    {
        [EmailNotConfirmed] = "أكّد بريدك الإلكتروني أولاً.",
        [EmailProofExpired] = "انتهت صلاحية تأكيد بريدك. أكّده من جديد.",
        ["The code is not correct. Check it and try again."] = "الرمز غير صحيح. تأكد منه وحاول مرة أخرى.",
        ["Too many wrong codes. Ask for a new one."] = "أدخلت رموزاً خاطئة كثيرة. اطلب رمزاً جديداً.",
        ["This code has expired. Ask for a new one."] = "انتهت صلاحية هذا الرمز. اطلب رمزاً جديداً.",
        ["This code was already used. Ask for a new one."] = "استُخدم هذا الرمز من قبل. اطلب رمزاً جديداً.",
        ["A newer code was sent. Use the one in the newest email."] = "أُرسل رمز أحدث. استخدم الرمز الموجود في أحدث رسالة.",
        ["This code no longer works. Ask for a new one."] = "لم يعد هذا الرمز صالحاً. اطلب رمزاً جديداً.",
        ["A code was just sent to this address."] = "أُرسل رمز إلى هذا البريد قبل قليل.",
        ["Too many codes for this email address."] = "أُرسلت رموز كثيرة إلى هذا البريد.",
        ["Too many codes requested from this network."] = "طُلبت رموز كثيرة من هذه الشبكة.",
        ["The site has sent all the emails it can send today."] = "أرسل الموقع كل الرسائل التي يستطيع إرسالها اليوم.",
        ["We could not send the email. Check the address and try again."] = "تعذّر إرسال الرسالة. تأكد من البريد وحاول مرة أخرى.",
        ["Registration is not possible yet: this site cannot send emails."] = "التسجيل غير متاح بعد: لا يستطيع الموقع إرسال الرسائل.",
    };

    private static readonly Dictionary<string, string> Arabic = new(EmailCodes)
    {
        [SessionEnded] = "انتهت الجلسة. سجّل الدخول من جديد.",
        [OtherAccount] = "أُلغي الإجراء: سُجّل الدخول بحساب آخر في هذا المتصفح.",
        [StepExpired] = "انتهت مهلة هذه الخطوة. سجّل الدخول من جديد.",

        // sign-in
        ["Invalid email or password."] = "البريد الإلكتروني أو كلمة المرور غير صحيحة.",
        ["This account is disabled."] = "هذا الحساب موقوف.",
        ["The code is not valid or was already used."] = "الرمز غير صحيح أو استُخدم من قبل.",
        ["Two-factor authentication is already on."] = "التحقق بخطوتين مفعّل من قبل.",
        ["Start the setup first."] = "ابدأ التفعيل أولاً.",
        ["Too many sign-in attempts for this account."] = "محاولات دخول كثيرة إلى هذا الحساب.",
        ["Too many sign-in attempts from this network."] = "محاولات دخول كثيرة من هذه الشبكة.",
        ["Too many two-factor attempts for this account."] = "محاولات كثيرة لرمز التحقق في هذا الحساب.",
        ["Too many two-factor attempts from this network."] = "محاولات كثيرة لرمز التحقق من هذه الشبكة.",

        // registration with a university email (flow 1)
        ["University not found."] = "لم نجد هذه الجامعة. اخترها من القائمة من جديد.",
        ["Major not found at this university."] = "لم نجد هذا التخصص في هذه الجامعة. اختره من القائمة من جديد.",
        ["This university is not a partner. Apply with student ID verification instead."] = "هذه الجامعة ليست شريكة. قدّم طلباً ببطاقتك الجامعية.",
        ["Use your university email address."] = "استخدم بريدك الجامعي.",
        ["This email is already registered."] = "هذا البريد مسجّل من قبل.",
        ["Too many registration attempts for this email."] = "محاولات تسجيل كثيرة بهذا البريد.",
        ["Too many registrations from this network."] = "عمليات تسجيل كثيرة من هذه الشبكة.",

        // the application with a university ID (flow 9)
        ["This university is a TalentBridge partner. Register with your university email address instead."] = "هذه الجامعة شريكة في TalentBridge. اخترها من القائمة وسجّل ببريدك الجامعي.",
        ["This email belongs to a TalentBridge partner university. Register with it instead of applying with an ID."] = "هذا البريد لجامعة شريكة في TalentBridge. اختر جامعتك من القائمة وسجّل به، دون صورة بطاقة.",
        ["An application for this email is already waiting for review."] = "لهذا البريد طلب قيد المراجعة.",
        ["Attach a photo or scan of your student ID."] = "أرفق صورة بطاقتك الجامعية.",
        ["The ID image must be at most 5 MB. Make it smaller (crop it or lower the photo quality) and upload it again."] = "أقصى حجم لصورة البطاقة 5 ميغابايت. صغّرها (قصّها أو خفّض جودتها) ثم ارفعها من جديد.",
        ["The ID image must be a JPEG, PNG or WebP image."] = "يجب أن تكون صورة البطاقة من نوع JPEG أو PNG أو WebP.",
        ["The upload is too large. An ID image must be at most 5 MB: make it smaller and upload it again."] = "الملف كبير جداً. أقصى حجم لصورة البطاقة 5 ميغابايت: صغّرها ثم ارفعها من جديد.",
        ["Too many attempts for this email address. Try again later."] = "محاولات كثيرة بهذا البريد. حاول لاحقاً.",
        ["Too many applications from this address. Try again later."] = "طلبات كثيرة من هذه الشبكة. حاول لاحقاً.",
    };

    /// <summary>The titles that have an Arabic text.</summary>
    public static IEnumerable<string> Known => Arabic.Keys;

    /// <summary>The title in Arabic, or null when it is not known.</summary>
    public static string? InArabic(string? title) =>
        title is null ? null : Arabic.GetValueOrDefault(title) ?? Arabic.GetValueOrDefault(WithoutWait(title));

    /// <summary>True for a title that needs no message by status above it.</summary>
    public static bool SaysItAll(string? title) => title is not null && EmailCodes.ContainsKey(WithoutWait(title));

    /// <summary>The title without "Try again in 4 minutes."</summary>
    public static string WithoutWait(string title) =>
        title.IndexOf(Wait, StringComparison.Ordinal) is > 0 and var wait ? title[..wait] : title;
}
