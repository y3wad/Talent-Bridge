namespace TalentBridge.Services;

/// <summary>
/// A noun with the forms it takes after a number. Arabic has five: for 1 and 2 without the number (يوم واحد, يومان),
/// for 3 to 10 (3 أيام), for 11 to 99 (11 يوماً) and for 100, 101 and 102 (100 يوم), which start over in every hundred.
/// Use: <c>L.Count(5, Noun.Day)</c>.
/// </summary>
public sealed record Noun(string One, string Two, string Few, string Many, string Hundred, string English, string EnglishPlural)
{
    public static readonly Noun Day = new("يوم واحد", "يومان", "أيام", "يوماً", "يوم", "day", "days");
    public static readonly Noun Hour = new("ساعة واحدة", "ساعتان", "ساعات", "ساعة", "ساعة", "hour", "hours");
    public static readonly Noun Minute = new("دقيقة واحدة", "دقيقتان", "دقائق", "دقيقة", "دقيقة", "minute", "minutes");
    public static readonly Noun Member = new("عضو واحد", "عضوان", "أعضاء", "عضواً", "عضو", "member", "members");
    public static readonly Noun Account = new("حساب واحد", "حسابان", "حسابات", "حساباً", "حساب", "account", "accounts");
    public static readonly Noun Student = new("طالب واحد", "طالبان", "طلاب", "طالباً", "طالب", "student", "students");
    public static readonly Noun Representative = new("ممثل واحد", "ممثلان", "ممثلين", "ممثلاً", "ممثل", "representative", "representatives");
    public static readonly Noun Evaluator = new("مقيّم واحد", "مقيّمان", "مقيّمين", "مقيّماً", "مقيّم", "evaluator", "evaluators");
    public static readonly Noun Major = new("تخصص واحد", "تخصصان", "تخصصات", "تخصصاً", "تخصص", "major", "majors");
    public static readonly Noun Organization = new("جهة واحدة", "جهتان", "جهات", "جهة", "جهة", "organization", "organizations");
    public static readonly Noun Challenge = new("تحدٍ واحد", "تحديان", "تحديات", "تحدياً", "تحدٍ", "challenge", "challenges");
    public static readonly Noun Application = new("طلب واحد", "طلبان", "طلبات", "طلباً", "طلب", "application", "applications");
    public static readonly Noun Request = new("طلب واحد", "طلبان", "طلبات", "طلباً", "طلب", "request", "requests");
    public static readonly Noun Field = new("مجال واحد", "مجالان", "مجالات", "مجالاً", "مجال", "field", "fields");
    public static readonly Noun College = new("كلية واحدة", "كليتان", "كليات", "كلية", "كلية", "college", "colleges");
    public static readonly Noun Team = new("فريق واحد", "فريقان", "فرق", "فريقاً", "فريق", "team", "teams");
    public static readonly Noun Reward = new("جائزة واحدة", "جائزتان", "جوائز", "جائزة", "جائزة", "reward", "rewards");
    public static readonly Noun JobOffer = new("عرض عمل واحد", "عرضا عمل", "عروض عمل", "عرض عمل", "عرض عمل", "job offer", "job offers");
    public static readonly Noun Solution = new("حل واحد", "حلان", "حلول", "حلاً", "حل", "solution", "solutions");
    public static readonly Noun Conversation = new("محادثة واحدة", "محادثتان", "محادثات", "محادثة", "محادثة", "conversation", "conversations");
    public static readonly Noun Message = new("رسالة واحدة", "رسالتان", "رسائل", "رسالة", "رسالة", "message", "messages");
    public static readonly Noun RecoveryCode = new("رمز استرداد واحد", "رمزا استرداد", "رموز استرداد", "رمز استرداد", "رمز استرداد", "recovery code", "recovery codes");

    public string InArabic(long number) => number switch
    {
        1 => One,
        2 => Two,
        _ => (Math.Abs(number) % 100) switch
        {
            >= 3 and <= 10 => $"{number:N0} {Few}",
            >= 11 => $"{number:N0} {Many}",
            _ => $"{number:N0} {Hundred}",
        },
    };

    public string InEnglish(long number) => $"{number:N0} {(number == 1 ? English : EnglishPlural)}";
}
