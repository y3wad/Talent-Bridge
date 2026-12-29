namespace TalentBridge.Data;

/// <summary>
/// What the ID check noticed on a picture (ai/id-service), in the language of the page. A text that is not here is shown
/// in English, as the service wrote it. A test compares the texts with the service's source.
/// </summary>
public static class IdCheckReasons
{
    private static readonly Dictionary<string, string> Arabic = new()
    {
        // the picture itself
        ["The {part} looks AI-generated or edited (detector score {score})."] = "يبدو {part} مولَّداً بالذكاء الاصطناعي أو معدَّلاً (درجة الكاشف {score}).",
        ["The image is small (under 384 pixels on a side), so fine detail could not be checked."] = "الصورة صغيرة (أحد أبعادها أقل من 384 بكسل)، فلم تُفحص التفاصيل الدقيقة.",
        ["No face was found on the card, so the portrait was not checked on its own."] = "لم يُعثر على وجه في البطاقة، فلم تُفحص الصورة الشخصية وحدها.",
        ["The image looks like a photo of a screen (moire pattern and screen glare)."] = "تبدو الصورة ملتقطة عن شاشة (نمط تموّج ولمعان شاشة).",
        ["A periodic pattern like the moire of a photographed screen was found, with a bright glare spot."] = "ظهر نمط متكرر يشبه تموّج شاشة مصوَّرة، مع بقعة لمعان.",
        ["A periodic pattern like the moire of a photographed screen was found."] = "ظهر نمط متكرر يشبه تموّج شاشة مصوَّرة.",

        // the text on the card
        ["The card's text could not be read."] = "تعذّرت قراءة نص البطاقة.",
        ["The name was not checked: the card's text is in a different script from the typed name."] = "لم يُقارن الاسم: نص البطاقة بأحرف لغة أخرى غير الاسم المكتوب في الطلب.",
        ["The name was not checked: no text could be read on the card."] = "لم يُقارن الاسم: لم يُقرأ أي نص على البطاقة.",
        ["Only part of the applicant's name was found on the card."] = "وُجد جزء فقط من اسم مقدّم الطلب على البطاقة.",
        ["The applicant's name does not appear on the card."] = "اسم مقدّم الطلب غير موجود على البطاقة.",
        ["The applicant's name could not be found in the little text that was readable on the card."] = "لم يُعثر على اسم مقدّم الطلب في النص القليل الذي أمكنت قراءته.",
        ["The university's name was not found on the card."] = "لم يُعثر على اسم الجامعة على البطاقة.",
        ["MRZ check digits do not match ({parts})."] = "أرقام التحقق في السطر المقروء آلياً (MRZ) غير متطابقة ({parts}).",
        ["MRZ check digits do not match ({parts}). The MRZ was hard to read, so this may be a reading error."] = "أرقام التحقق في السطر المقروء آلياً (MRZ) غير متطابقة ({parts}). كانت قراءته صعبة، فقد يكون خطأ في القراءة.",

        // barcodes
        ["A {code} code links to {host}; the Admin can open it to confirm the card."] = "رمز {code} على البطاقة يفتح موقع {host}، ويمكنك فتحه للتأكد من البطاقة.",
        ["The {code} number does not match the number printed on the card."] = "رقم رمز {code} لا يطابق الرقم المطبوع على البطاقة.",
        ["The name in the {code} code does not match the applicant."] = "الاسم في رمز {code} لا يطابق اسم مقدّم الطلب.",

        // the file
        ["The file says it was made by an AI image generator ({software})."] = "يذكر الملف أنه من إنشاء مولّد صور بالذكاء الاصطناعي ({software}).",
        ["The file was saved by image-editing software ({software})."] = "حُفظ الملف ببرنامج تحرير صور ({software}).",
        ["The file carries AI image generator settings."] = "في الملف إعدادات مولّد صور بالذكاء الاصطناعي.",
        ["No camera information in the file (screenshots and messaging apps also remove it)."] = "لا معلومات عن الكاميرا في الملف (لقطات الشاشة وتطبيقات المراسلة تحذفها أيضاً).",
        ["The file's metadata declares it as AI-generated media."] = "تصرّح بيانات الملف بأنه مولَّد بالذكاء الاصطناعي.",
        ["Its content credentials (C2PA) say the image was made or changed with AI."] = "تذكر بيانات المصدر (C2PA) أن الصورة أُنشئت أو عُدّلت بالذكاء الاصطناعي.",
        ["Its content credentials (C2PA) name editing or generating software ({names})."] = "تذكر بيانات المصدر (C2PA) برنامج تحرير أو توليد ({names}).",
        ["The file has content credentials (C2PA) from {names}."] = "في الملف بيانات مصدر (C2PA) من {names}.",
    };

    // the parts of the picture that the detector looks at, and those of the machine-readable lines
    private static readonly Dictionary<string, string> Parts = new()
    {
        ["face"] = "الوجه",
        ["text"] = "جزء النص",
        ["full card"] = "شكل البطاقة كاملة",
        ["document number"] = "رقم الوثيقة",
        ["birth date"] = "تاريخ الميلاد",
        ["expiry date"] = "تاريخ الانتهاء",
        ["personal number"] = "الرقم الشخصي",
        ["overall"] = "الرقم الإجمالي",
    };

    private static readonly FilledTexts Texts = new(Arabic);

    /// <summary>The English texts that have an Arabic one.</summary>
    public static IEnumerable<string> Known => Arabic.Keys;

    /// <summary>The parts that are named inside a text, in English.</summary>
    public static IEnumerable<string> KnownParts => Parts.Keys;

    public static string Of(string reason, bool english) => english ? reason : Texts.InArabic(reason, InArabic) ?? reason;

    private static string InArabic(string filledIn) =>
        string.Join("، ", filledIn.Split(", ").Select(part => Parts.GetValueOrDefault(part, part)));
}
