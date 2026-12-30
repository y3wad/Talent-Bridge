using System.Text.RegularExpressions;
using TalentBridge.Data;

namespace TalentBridge.Api;

/// <summary>
/// The messages on single fields of a refused form (400), in plain words and in the language of the page (D110). ASP.NET
/// writes them for programmers, for example "The field Name must be a string or array type with a maximum length of
/// '200'." The pages check most of it before they send a form, so these are seldom seen. FieldErrorsTests reads the fields
/// and their rules from the backend's source and fails when one has no text here.
/// </summary>
public static partial class FieldErrors
{
    private const string NotReadable = "The JSON value could not be converted to {type}";

    private static readonly (string Written, string Arabic, string English)[] Texts =
    [
        ("The {name} field is required.", "مطلوب.", "Required."),
        ("The field {name} must be a string or array type with a maximum length of '{max}'.", "أقصى حد هو {max}.", "At most {max}."),
        ("The field {name} must be a string or array type with a minimum length of '{min}'.", "أقل حد هو {min}.", "At least {min}."),
        ("The field {name} must be between 1 and 2147483647.", "اختر قيمة من القائمة.", "Choose a value from the list."), // an ID
        ("The field {name} must be between {min} and {max}.", "يجب أن تكون القيمة بين {min} و{max}.", "Must be between {min} and {max}."),
        ("The {name} field is not a valid e-mail address.", "اكتب بريداً إلكترونياً صحيحاً.", "Enter a valid email address."),
        ("The {name} field does not equal any of the values specified in AllowedValuesAttribute.", "هذه القيمة غير مقبولة.", "This value is not accepted."),
        // the password standard (D129)
        ("The new password needs at least 8 characters.", "تحتاج إلى 8 أحرف أو أرقام أو رموز على الأقل.", "At least 8 characters."),
        ("The new password needs a capital letter, A to Z.", "تحتاج إلى حرف إنجليزي كبير (A–Z).", "Needs a capital letter (A–Z)."),
        ("The new password needs a small letter, a to z.", "تحتاج إلى حرف إنجليزي صغير (a–z).", "Needs a small letter (a–z)."),
        ("The new password needs a number, 0 to 9.", "تحتاج إلى رقم (0–9).", "Needs a number (0–9)."),
        ("The letters of the new password must be English.", "يجب أن تكون أحرفها إنجليزية.", "The letters must be English."),
        ("The new password is one of the most common ones.", "هذه من كلمات المرور الشائعة. اختر غيرها.", "One of the most common passwords. Choose another one."),
        (ApiTitles.PersonalPassword, "يجب ألا تحتوي على اسم صاحبها أو بريده.", "Must not contain the name or the email address of its owner."),
        ("The value '{value}' is not valid.", "القيمة {value} غير صحيحة.", "{value} is not valid."),
        ("The value '{value}' is not valid for {name}.", "القيمة {value} غير صحيحة.", "{value} is not valid."),
        ("The value '{value}' is invalid.", "القيمة {value} غير صحيحة.", "{value} is not valid."),
        (NotReadable, "هذه القيمة غير صحيحة.", "This value is not valid."),
        ("A non-empty request body is required.", "لم تصل بيانات النموذج. حاول مرة أخرى.", "The form did not arrive. Try again."),
    ];

    private static readonly FilledTexts Arabic = new(Texts.ToDictionary(t => t.Written, t => t.Arabic));
    private static readonly FilledTexts English = new(Texts.ToDictionary(t => t.Written, t => t.English));

    private static readonly Dictionary<string, string> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Accept"] = "الرد",
        ["AdminId"] = "المسؤول",
        ["Amount"] = "المبلغ",
        ["Approve"] = "القرار",
        ["AttemptId"] = "طلب الرمز",
        ["Body"] = "الرسالة",
        ["CategoryId"] = "المجال",
        ["CategoryIds"] = "المجالات",
        ["City"] = "المدينة",
        ["Code"] = "الرمز",
        ["CollegeId"] = "الكلية",
        ["CurrentPassword"] = "كلمة المرور الحالية",
        ["Deadline"] = "آخر موعد",
        ["Deliverables"] = "المطلوب تسليمه",
        ["Description"] = "الوصف",
        ["Email"] = "البريد الإلكتروني",
        ["EmailDomain"] = "نطاق البريد",
        ["EmailProof"] = "تأكيد البريد",
        ["EstimatedHours"] = "ساعات العمل المتوقعة",
        ["EvaluationCriteria"] = "معايير التقييم",
        ["Feedback"] = "الملاحظات",
        ["FormerLeadCollegeId"] = "كلية الممثل الرئيسي السابق",
        ["FullName"] = "الاسم الكامل",
        ["Goals"] = "الغاية",
        ["JobTitle"] = "المسمى الوظيفي",
        ["Language"] = "اللغة",
        ["MajorId"] = "التخصص",
        ["MaxTeamSize"] = "أكبر عدد لأعضاء الفريق",
        ["MinTeamSize"] = "أصغر عدد لأعضاء الفريق",
        ["Name"] = "الاسم",
        ["NewPassword"] = "كلمة المرور الجديدة",
        ["NewUniversityName"] = "اسم الجامعة",
        ["Note"] = "الملاحظة",
        ["Objectives"] = "الأهداف",
        ["OrganizationId"] = "الجهة",
        ["Picture"] = "الصورة",
        ["Password"] = "كلمة المرور",
        ["Proof"] = "صورة البطاقة",
        ["Reasons"] = "الأسباب",
        ["RecipientEmails"] = "بريد المستلمين",
        ["RecoveryCode"] = "رمز الاسترداد",
        ["RefreshToken"] = "الجلسة",
        ["ReportedStudentEmail"] = "بريد الطالب",
        ["RepresentativeId"] = "الممثل",
        ["Rewards"] = "الجوائز",
        ["Score"] = "الدرجة",
        ["Skills"] = "المهارات",
        ["SolutionUrl"] = "رابط الحل",
        ["StudentEmail"] = "بريد الطالب",
        ["Subject"] = "الموضوع",
        ["TeamId"] = "الفريق",
        ["Title"] = "العنوان",
        ["ToMajorId"] = "التخصص الجديد",
        ["Token"] = "الرابط",
        ["Type"] = "النوع",
        ["UniversityId"] = "الجامعة",
        ["UpToId"] = "الإشعار",
        ["Visibility"] = "لمن التحدي",
        ["WhatToImprove"] = "ما يمكن تحسينه",
        ["WhatWorkedWell"] = "ما نجح",
    };

    public static IEnumerable<string> KnownNames => Names.Keys;

    /// <summary>Each message once, with the name of its field. One that is not known stays as the API sent it.</summary>
    public static IReadOnlyList<(string Field, string Message)> Of(IReadOnlyDictionary<string, string[]> errors, bool english)
    {
        // A value that cannot be read also gives "The request field is required.", which tells nobody anything.
        var shown = errors.Where(e => e.Key != "request" || errors.Count == 1).SelectMany(e => e.Value.Select(m => (Field: Name(e.Key, english), Message: InPlainWords(m, english) ?? m)));
        return [.. shown.Distinct()];
    }

    /// <summary>The message in the language of the page, or null when it is not known.</summary>
    public static string? InPlainWords(string message, bool english)
    {
        // "The JSON value could not be converted to System.DateTime. Path: $.deadline | LineNumber: 0 | …"
        var written = message.StartsWith("The JSON value could not be converted") ? NotReadable : message;
        return (english ? English : Arabic).Find(written);
    }

    /// <summary>The field of "$.rewards[1].amount" or "Rewards[1].Amount" is the second amount: "Amount (2)".</summary>
    private static string Name(string key, bool english)
    {
        var parts = Part().Matches(key);
        if (parts.Count == 0 || key == "request")
            return "";
        var name = parts[^1].Groups["name"].Value;
        var number = parts.LastOrDefault(p => p.Groups["index"].Success)?.Groups["index"].Value;
        return (english ? char.ToUpperInvariant(name[0]) + name[1..] : Names.GetValueOrDefault(name, name))
            + (int.TryParse(number, out var index) ? $" ({index + 1})" : "");
    }

    [GeneratedRegex(@"(?<name>[A-Za-z]\w*)(?:\[(?<index>\d+)\])?")]
    private static partial Regex Part();
}
