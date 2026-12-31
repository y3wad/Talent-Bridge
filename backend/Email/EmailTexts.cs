using System.Globalization;
using System.Net;

namespace backend.Email;

/// <summary>The site's emails, in Arabic and English (D100). An email with a code has no link; the others lead to the website (D104).</summary>
public static class EmailTexts
{
    public const string Arabic = "ar";
    public const string English = "en";

    public static EmailMessage Code(string to, string code, int minutes, string language) => language == English
        ? Build(to, language, "Your TalentBridge confirmation code",
            "Enter this code on the TalentBridge registration page to confirm your email address:", code,
            $"The code is valid for {minutes} minutes.",
            "Ignore this email if you didn't ask for it. Nobody can open an account with your address without this code.")
        : Build(to, language, "رمز تأكيد بريدك في TalentBridge",
            "أدخل هذا الرمز في صفحة التسجيل في TalentBridge لتأكيد بريدك الإلكتروني:", code,
            $"مدة صلاحية الرمز {minutes} دقيقة.",
            "تجاهل هذه الرسالة إن لم تطلبها. لا يستطيع أحد فتح حساب ببريدك دون هذا الرمز.");

    /// <summary>The code for a forgotten password (D103).</summary>
    public static EmailMessage PasswordCode(string to, string code, int minutes, string language) => language == English
        ? Build(to, language, "Your TalentBridge password code",
            "Enter this code on the TalentBridge page where you asked for it, and choose a new password:", code,
            $"The code is valid for {minutes} minutes.",
            "Ignore this email if you didn't ask for it. Your password stays as it is. Never give this code to anybody.")
        : Build(to, language, "رمز كلمة المرور في TalentBridge",
            "أدخل هذا الرمز في صفحة TalentBridge التي طلبته منها، واختر كلمة مرور جديدة:", code,
            $"مدة صلاحية الرمز {minutes} دقيقة.",
            "تجاهل هذه الرسالة إن لم تطلبها. تبقى كلمة مرورك كما هي. لا تعطِ هذا الرمز لأحد.");

    /// <summary>The code that asks to turn two-factor authentication off (D108). Whoever asked for it knew the password.</summary>
    public static EmailMessage TwoFactorResetCode(string to, string code, int minutes, string language) => language == English
        ? Build(to, language, "Your TalentBridge code for a lost phone",
            "Enter this code on the TalentBridge page where you asked for it, to turn off two-step verification for your account:", code,
            $"The code is valid for {minutes} minutes.",
            "If you didn't ask for it, somebody knows your password. Change it now, and never give this code to anybody.")
        : Build(to, language, "رمز TalentBridge لمن فقد هاتفه",
            "أدخل هذا الرمز في صفحة TalentBridge التي طلبته منها، لإيقاف التحقق بخطوتين في حسابك:", code,
            $"مدة صلاحية الرمز {minutes} دقيقة.",
            "إن لم تطلبه فهناك من يعرف كلمة مرورك. غيّرها الآن، ولا تعطِ هذا الرمز لأحد.");

    /// <summary>Two-factor authentication will be turned off, with the way to cancel that (D108).</summary>
    public static EmailMessage TwoFactorResetAsked(string to, DateTime takesEffectAt, string cancel, string language)
    {
        var at = takesEffectAt.ToString("yyyy-MM-dd HH:mm 'UTC'", CultureInfo.InvariantCulture);
        return language == English
            ? Build(to, language, "Two-step verification will be turned off for your TalentBridge account",
                "You asked for this with your password and a code from your email, because you lost your phone and your recovery codes. It happens at this time:", at,
                "Until then nothing changes. If you find your phone or a recovery code, sign in with it: that cancels the request.",
                "If you didn't ask for this, press the button, and then change the passwords of your TalentBridge account and your mailbox: somebody knows both.",
                ("Keep two-step verification on", cancel))
            : Build(to, language, "سيتوقف التحقق بخطوتين في حسابك على TalentBridge",
                "طلبتَ ذلك بكلمة مرورك ورمز من بريدك، لأنك فقدت هاتفك ورموز الاسترداد. وسيحدث في هذا الوقت:", at,
                "حتى ذلك الحين لا يتغيّر شيء. إن وجدت هاتفك أو أحد رموز الاسترداد فسجّل الدخول به، فيُلغى الطلب.",
                "إن لم تطلب ذلك فاضغط الزر، ثم غيّر كلمة مرور حسابك على TalentBridge وكلمة مرور بريدك: هناك من يعرفهما.",
                ("إبقاء التحقق بخطوتين", cancel));
    }

    /// <summary>
    /// An Admin has decided on an ID application (D104). It does not say how, and a rejection's reason stands only on the
    /// site: anybody who can read the mailbox could read it.
    /// </summary>
    public static EmailMessage ApplicationDecided(string to, string signIn, string language) => language == English
        ? Build(to, language, "A decision has been made on your TalentBridge application",
            "We have reviewed the application you sent with your student ID.", null,
            "Sign in with the email address and the password you chose when you applied, and you will see the result.",
            "Ignore this email if you didn't apply. Nobody else can sign in without the password.", ("Sign in and see the result", signIn))
        : Build(to, language, "صدر القرار في طلبك على TalentBridge",
            "راجعنا الطلب الذي قدّمته ببطاقتك الجامعية.", null,
            "سجّل الدخول ببريدك وكلمة المرور التي اخترتها عند التقديم، وستظهر لك النتيجة.",
            "تجاهل هذه الرسالة إن لم تقدّم طلباً. لا يستطيع أحد الدخول دون كلمة المرور.", ("تسجيل الدخول ورؤية النتيجة", signIn));

    /// <summary>What the server's test command sends.</summary>
    public static EmailMessage Test(string to, string language) => language == English
        ? Build(to, language, "TalentBridge test email", "This is a test email from the TalentBridge server.", null, "Sending emails works.", "You don't need to do anything.")
        : Build(to, language, "رسالة تجريبية من TalentBridge", "هذه رسالة تجريبية من خادم TalentBridge.", null, "إرسال البريد يعمل.", "لا يلزمك فعل أي شيء.");

    /// <summary><paramref name="marked"/> stands in a box of its own: a code, or a time.</summary>
    private static EmailMessage Build(string to, string language, string subject, string intro, string? marked, string note, string end,
        (string Label, string Address)? link = null)
    {
        var direction = language == English ? "ltr" : "rtl";
        var text = string.Join("\n\n", new[] { intro, marked, note, link?.Address, end, "TalentBridge" }.Where(line => line is not null));
        // Tables and inline styles only: that is what every mail program draws the same way.
        var size = marked is { Length: > 8 } ? "font-size:20px" : "font-size:32px;letter-spacing:8px";
        var box = marked is null ? "" :
            $"""<p dir="ltr" style="margin:24px 0;padding:16px;background:#eef3ff;border-radius:12px;text-align:center;{size};font-weight:bold;color:#1a2b5f">{WebUtility.HtmlEncode(marked)}</p>""";
        var button = link is not var (label, address) ? "" :
            $"""<p style="margin:24px 0 0"><a href="{WebUtility.HtmlEncode(address)}" style="display:inline-block;padding:12px 22px;background:#2f6bff;border-radius:12px;color:#ffffff;font-weight:bold;text-decoration:none">{WebUtility.HtmlEncode(label)}</a></p>""";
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
            {button}
            <p style="margin:16px 0 0;font-size:14px;color:#6b7280">{WebUtility.HtmlEncode(end)}</p>
            </td></tr></table>
            </td></tr></table>
            </body>
            </html>
            """;
        return new EmailMessage(to, subject, text, html, language);
    }
}
