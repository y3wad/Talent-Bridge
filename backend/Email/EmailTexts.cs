using System.Net;

namespace backend.Email;

/// <summary>The site's emails, in Arabic and English (D100): the code, how long it works, and no links.</summary>
public static class EmailTexts
{
    public const string Arabic = "ar";
    public const string English = "en";

    public static EmailMessage Code(string to, string code, int minutes, string language) => language == English
        ? Build(to, language, "Your TalentBridge confirmation code",
            "Enter this code on the TalentBridge registration page to confirm your email address:", code,
            $"The code works for {minutes} minutes.",
            "Ignore this email if you didn't ask for it. Nobody can open an account with your address without this code.")
        : Build(to, language, "رمز تأكيد بريدك في TalentBridge",
            "أدخل هذا الرمز في صفحة التسجيل في TalentBridge لتأكيد بريدك الإلكتروني:", code,
            $"مدة صلاحية الرمز {minutes} دقيقة.",
            "تجاهل هذه الرسالة إن لم تطلبها. لا يستطيع أحد فتح حساب ببريدك دون هذا الرمز.");

    /// <summary>The code for a forgotten password (D103).</summary>
    public static EmailMessage PasswordCode(string to, string code, int minutes, string language) => language == English
        ? Build(to, language, "Your TalentBridge password code",
            "Enter this code on the TalentBridge page where you asked for it, and choose a new password:", code,
            $"The code works for {minutes} minutes.",
            "Ignore this email if you didn't ask for it. Your password stays as it is. Never give this code to anybody.")
        : Build(to, language, "رمز كلمة المرور في TalentBridge",
            "أدخل هذا الرمز في صفحة TalentBridge التي طلبته منها، واختر كلمة مرور جديدة:", code,
            $"مدة صلاحية الرمز {minutes} دقيقة.",
            "تجاهل هذه الرسالة إن لم تطلبها. تبقى كلمة مرورك كما هي. لا تعطِ هذا الرمز لأحد.");

    /// <summary>What the server's test command sends.</summary>
    public static EmailMessage Test(string to, string language) => language == English
        ? Build(to, language, "TalentBridge test email", "This is a test email from the TalentBridge server.", null, "Email is set up.", "You don't need to do anything.")
        : Build(to, language, "رسالة تجريبية من TalentBridge", "هذه رسالة تجريبية من خادم TalentBridge.", null, "إرسال البريد يعمل.", "لا يلزمك فعل أي شيء.");

    private static EmailMessage Build(string to, string language, string subject, string intro, string? code, string note, string end)
    {
        var direction = language == English ? "ltr" : "rtl";
        var text = string.Join("\n\n", new[] { intro, code, note, end, "TalentBridge" }.Where(line => line is not null));
        // Tables and inline styles only: that is what every mail program draws the same way.
        var box = code is null ? "" :
            $"""<p dir="ltr" style="margin:24px 0;padding:16px;background:#eef3ff;border-radius:12px;text-align:center;font-size:32px;font-weight:bold;letter-spacing:8px;color:#1a2b5f">{WebUtility.HtmlEncode(code)}</p>""";
        var html = $"""
            <!DOCTYPE html>
            <html lang="{language}" dir="{direction}">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width"><title>{WebUtility.HtmlEncode(subject)}</title></head>
            <body style="margin:0;background:#f4f6fb;font-family:Tahoma,Arial,sans-serif;color:#1f2937">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" dir="{direction}"><tr><td align="center" style="padding:24px 12px">
            <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="max-width:480px;background:#ffffff;border-radius:16px"><tr><td align="{(language == English ? "left" : "right")}" style="padding:28px;font-size:16px;line-height:1.7">
            <p style="margin:0 0 16px;font-size:20px;font-weight:bold;color:#1a2b5f">TalentBridge</p>
            <p style="margin:0">{WebUtility.HtmlEncode(intro)}</p>
            {box}
            <p style="margin:16px 0 0">{WebUtility.HtmlEncode(note)}</p>
            <p style="margin:16px 0 0;font-size:14px;color:#6b7280">{WebUtility.HtmlEncode(end)}</p>
            </td></tr></table>
            </td></tr></table>
            </body>
            </html>
            """;
        return new EmailMessage(to, subject, text, html, language);
    }
}
