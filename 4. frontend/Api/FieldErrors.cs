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
        ("The new password is one of the most common ones.", "هذه من كلمات المرور الشائعة. اختر غيرها.", "This is one of the most common passwords. Choose another one."),
        (ApiTitles.PersonalPassword, "يجب ألا تحتوي على اسم صاحبها أو بريده.", "Must not contain the name or the email address of its owner."),
        ("The value '{value}' is not valid.", "القيمة {value} غير صحيحة.", "{value} is not valid."),
        ("The value '{value}' is not valid for {name}.", "القيمة {value} غير صحيحة.", "{value} is not valid."),
        ("The value '{value}' is invalid.", "القيمة {value} غير صحيحة.", "{value} is not valid."),
        (NotReadable, "هذه القيمة غير صحيحة.", "This value is not valid."),
        ("A non-empty request body is required.", "لم تصل بيانات النموذج. حاول مرة أخرى.", "The form data was not received. Try again."),
    ];

    private static readonly FilledTexts Arabic = new(Texts.ToDictionary(t => t.Written, t => t.Arabic));
    private static readonly FilledTexts English = new(Texts.ToDictionary(t => t.Written, t => t.English));

    private static readonly Dictionary<string, (string Arabic, string English)> Names = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Accept"] = ("الرد", "Answer"),
        ["AdminId"] = ("المسؤول", "Platform admin"),
        ["Amount"] = ("المبلغ", "Amount"),
        ["Approve"] = ("القرار", "Decision"),
        ["AttemptId"] = ("طلب الرمز", "Request for a code"),
        ["Body"] = ("الرسالة", "Message"),
        ["CategoryId"] = ("المجال", "Field"),
        ["CategoryIds"] = ("المجالات", "Fields"),
        ["City"] = ("المدينة", "City"),
        ["Code"] = ("الرمز", "Code"),
        ["CollegeId"] = ("الكلية", "College"),
        ["CurrentPassword"] = ("كلمة المرور الحالية", "Current password"),
        ["Deadline"] = ("آخر موعد", "Deadline"),
        ["Deliverables"] = ("المطلوب تسليمه", "What to submit"),
        ["Description"] = ("الوصف", "Description"),
        ["Email"] = ("البريد الإلكتروني", "Email"),
        ["EmailDomain"] = ("نطاق البريد", "Email domain"),
        ["EmailProof"] = ("تأكيد البريد", "Email confirmation"),
        ["EstimatedHours"] = ("ساعات العمل المتوقعة", "Expected hours of work"),
        ["EvaluationCriteria"] = ("معايير التقييم", "Evaluation criteria"),
        ["Feedback"] = ("الملاحظات", "Feedback"),
        ["FormerLeadCollegeId"] = ("كلية الممثل الرئيسي السابق", "College of the former lead representative"),
        ["FullName"] = ("الاسم الكامل", "Full name"),
        ["Goals"] = ("الغاية", "Goals"),
        ["JobTitle"] = ("المسمى الوظيفي", "Job title"),
        ["Language"] = ("اللغة", "Language"),
        ["MajorId"] = ("التخصص", "Major"),
        ["MaxTeamSize"] = ("أكبر عدد لأعضاء الفريق", "Largest team size"),
        ["MinTeamSize"] = ("أصغر عدد لأعضاء الفريق", "Smallest team size"),
        ["Name"] = ("الاسم", "Name"),
        ["NewPassword"] = ("كلمة المرور الجديدة", "New password"),
        ["NewUniversityName"] = ("اسم الجامعة", "University name"),
        ["Note"] = ("الملاحظة", "Note"),
        ["Objectives"] = ("الأهداف", "Objectives"),
        ["OrganizationId"] = ("الجهة", "Organization"),
        ["Picture"] = ("الصورة", "Picture"),
        ["Password"] = ("كلمة المرور", "Password"),
        ["Proof"] = ("صورة البطاقة", "Picture of the ID"),
        ["Reason"] = ("السبب", "Reason"),
        ["Reasons"] = ("الأسباب", "Reasons"),
        ["RecipientEmails"] = ("بريد المستلمين", "Recipients' emails"),
        ["RecoveryCode"] = ("رمز الاسترداد", "Recovery code"),
        ["RefreshToken"] = ("الجلسة", "Session"),
        ["ReportedStudentEmail"] = ("بريد الطالب", "Student's email"),
        ["RepresentativeId"] = ("الممثل", "Representative"),
        ["Revision"] = ("نسخة التحدي", "Version of the challenge"),
        ["Rewards"] = ("الجوائز", "Rewards"),
        ["Score"] = ("الدرجة", "Score"),
        ["Skills"] = ("المهارات", "Skills"),
        ["SolutionUrl"] = ("رابط الحل", "Solution link"),
        ["StudentEmail"] = ("بريد الطالب", "Student's email"),
        ["Subject"] = ("الموضوع", "Subject"),
        ["TeamId"] = ("الفريق", "Team"),
        ["Title"] = ("العنوان", "Title"),
        ["ToMajorId"] = ("التخصص الجديد", "New major"),
        ["Token"] = ("الرابط", "Link"),
        ["Type"] = ("النوع", "Type"),
        ["UniversityId"] = ("الجامعة", "University"),
        ["UpToId"] = ("الإشعار", "Notification"),
        ["Visibility"] = ("لمن التحدي", "Who the challenge is for"),
        ["WhatToImprove"] = ("ما يمكن تحسينه", "What to improve"),
        ["WhatWorkedWell"] = ("ما نجح", "What worked well"),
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

    /// <summary>The field of "$.rewards[1].amount" or "Rewards[1].Amount" is the second amount: "Amount (2)", and "SolutionUrl" is "Solution link".</summary>
    private static string Name(string key, bool english)
    {
        var parts = Part().Matches(key);
        if (parts.Count == 0 || key == "request")
            return "";
        var name = parts[^1].Groups["name"].Value;
        var number = parts.LastOrDefault(p => p.Groups["index"].Success)?.Groups["index"].Value;
        return (Names.TryGetValue(name, out var known) ? english ? known.English : known.Arabic : english ? char.ToUpperInvariant(name[0]) + name[1..] : name)
            + (int.TryParse(number, out var index) ? $" ({index + 1})" : "");
    }

    [GeneratedRegex(@"(?<name>[A-Za-z]\w*)(?:\[(?<index>\d+)\])?")]
    private static partial Regex Part();
}
