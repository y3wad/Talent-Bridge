namespace TalentBridge.Services;

/// <summary>
/// What the platform admin reviews:
///  1. account requests: companies and universities that registered and wait for their identity to be checked
///     (the register page tells them "سيتم رفع طلبك لنتمكن من مراجعته")
///  2. challenges that companies published, before students can see them
///     (the "نشر تحدٍ جديد" page says "تم إرسال التحدي للمراجعة")
/// Shared by the admin dashboard, the two review pages and the counts in the sidebar.
/// Design data: the real data will come from the backend.
/// </summary>
public class AdminState
{
    public class AccountRequest
    {
        public int Id { get; init; }
        public string Type { get; init; } = "company";   // "company" or "university"
        public string Name { get; init; } = "";
        public string Logo { get; init; } = "";
        public string Color { get; init; } = "#2f6bff";
        public string Field { get; init; } = "";          // company sector, or university type
        public string City { get; init; } = "";
        public string Email { get; init; } = "";
        public string Contact { get; init; } = "";
        public string[] Documents { get; init; } = Array.Empty<string>();
        public string Received { get; init; } = "";
        public string Status { get; set; } = "pending";  // "pending", "approved", "declined"
        public string Reason { get; set; } = "";
    }

    public class ChallengeReview
    {
        public int Id { get; init; }
        public string Title { get; init; } = "";
        public string Company { get; init; } = "";
        public string Logo { get; init; } = "";
        public string Color { get; init; } = "#2f6bff";
        public string Summary { get; init; } = "";
        public string Audience { get; init; } = "عام";
        public string Level { get; init; } = "متوسط";
        public string Dates { get; init; } = "";
        public string Prize { get; init; } = "";
        public string Image { get; init; } = "assets/challenge-1.jpg";
        public string Sent { get; init; } = "";
        public bool[] Checks { get; set; } = new bool[4];  // the review checklist
        public string Status { get; set; } = "pending";    // "pending", "published", "changes", "declined"
        public string Note { get; set; } = "";
    }

    // the review checklist shown for every challenge
    public static readonly string[] CheckNames =
    {
        "وصف المشكلة واضح ومفهوم",
        "المواعيد والجوائز محددة ومنطقية",
        "معايير التقييم مجموعها 100%",
        "لا يطلب بيانات شخصية من الطلاب",
    };

    public List<AccountRequest> Accounts { get; } = new()
    {
        new() { Id = 1, Type = "company", Name = "شركة نماء للحلول الزراعية", Logo = "نماء", Color = "#15803d",
                Field = "الزراعة والغذاء", City = "المفرق", Email = "info@namaa-agri.jo", Contact = "م. رامي الخالدي — المدير التنفيذي",
                Documents = new[] { "السجل التجاري.pdf", "شهادة التأسيس.pdf" }, Received = "منذ 3 ساعات" },
        new() { Id = 2, Type = "university", Name = "الجامعة الألمانية الأردنية", Logo = "GJU", Color = "#b91c1c",
                Field = "جامعة حكومية", City = "مادبا", Email = "innovation@gju.edu.jo", Contact = "د. سمر حدادين — مكتب الابتكار",
                Documents = new[] { "كتاب تفويض رسمي.pdf" }, Received = "منذ 6 ساعات" },
        new() { Id = 3, Type = "company", Name = "شركة دروب للنقل الذكي", Logo = "دروب", Color = "#c2410c",
                Field = "النقل والخدمات اللوجستية", City = "عمّان", Email = "hello@duroob.jo", Contact = "ليلى السعدي — مديرة المنتجات",
                Documents = new[] { "السجل التجاري.pdf", "رخصة المهن.jpg" }, Received = "أمس" },
        new() { Id = 4, Type = "university", Name = "كلية عمون الجامعية التطبيقية", Logo = "عمون", Color = "#1d4ed8",
                Field = "كلية جامعية", City = "عمّان", Email = "dean@ammon.edu.jo", Contact = "د. وائل الحياري — العميد",
                Documents = new[] { "كتاب تفويض رسمي.pdf", "صورة الترخيص.pdf" }, Received = "منذ يومين" },
        new() { Id = 5, Type = "company", Name = "شركة أفق للاتصالات", Logo = "أفق", Color = "#6d28d9",
                Field = "الاتصالات وتكنولوجيا المعلومات", City = "عمّان", Email = "innovation@ofuq-telecom.jo", Contact = "م. سامر الحسن",
                Documents = new[] { "السجل التجاري.pdf" }, Received = "يناير 2026", Status = "approved" },
        new() { Id = 6, Type = "university", Name = "جامعة اليرموك", Logo = "YU", Color = "#0f766e",
                Field = "جامعة حكومية", City = "إربد", Email = "innovation@yu.edu.jo", Contact = "د. نبيل الشرمان",
                Documents = new[] { "كتاب تفويض رسمي.pdf" }, Received = "سبتمبر 2025", Status = "approved" },
        new() { Id = 7, Type = "company", Name = "شركة إعلانات المدينة", Logo = "إعلان", Color = "#be123c",
                Field = "التسويق والإعلان", City = "الزرقاء", Email = "ads@city-ads.jo", Contact = "—",
                Documents = new[] { "صورة غير واضحة.jpg" }, Received = "أغسطس 2026", Status = "declined",
                Reason = "المستندات غير واضحة ولا تثبت تسجيل الشركة." },
    };

    public List<ChallengeReview> Challenges { get; } = new()
    {
        new() { Id = 1, Title = "منصة لإدارة شكاوى العملاء ومتابعتها", Company = "شركة أفق للاتصالات", Logo = "أفق", Color = "#6d28d9",
                Summary = "منصة تستقبل شكاوى العملاء من كل القنوات، وتوزعها على الأقسام، وتتابع حلها حتى إغلاقها.",
                Level = "متوسط", Dates = "1 يناير — 28 فبراير 2027", Prize = "1,200 دينار + تدريب", Image = "assets/challenge-2.jpg",
                Sent = "منذ ساعتين", Checks = new[] { true, true, false, false } },
        new() { Id = 2, Title = "نظام حجز مواعيد ذكي للعيادات الخارجية", Company = "مستشفى الرعاية التخصصي", Logo = "رعاية", Color = "#0f766e",
                Summary = "يقلل وقت انتظار المرضى بتوزيع المواعيد حسب نوع الحالة وتوفر الأطباء، مع تذكير بالرسائل.",
                Audience = "موجه لجامعة اليرموك", Level = "متوسط", Dates = "15 ديسمبر 2026 — 15 فبراير 2027", Prize = "1,200 دينار + تدريب صيفي",
                Image = "assets/challenge-1.jpg", Sent = "منذ 5 ساعات" },
        new() { Id = 3, Title = "مراقبة جودة مياه الشرب في مدارس إربد", Company = "سلطة المياه الوطنية", Logo = "مياه", Color = "#0e7490",
                Summary = "حساسات منخفضة التكلفة تقيس جودة المياه في خزانات المدارس وترسل تنبيهاً عند أي خلل.",
                Audience = "موجه لجامعة اليرموك", Level = "صعب", Dates = "1 يناير — 1 مارس 2027", Prize = "2,000 دينار",
                Image = "assets/challenge-3.jpg", Sent = "أمس" },
        new() { Id = 4, Title = "عدادات ذكية لاستهلاك الكهرباء في سكن الطلاب", Company = "مجموعة طاقة المستقبل", Logo = "طاقة", Color = "#0369a1",
                Summary = "لوحة تعرض استهلاك كل غرفة وتقترح طرقاً بسيطة للتوفير.",
                Level = "سهل", Dates = "10 ديسمبر 2026 — 31 يناير 2027", Prize = "800 دينار + شهادات", Image = "assets/challenge-1.jpg",
                Sent = "منذ 4 أيام", Checks = new[] { true, true, false, true }, Status = "changes",
                Note = "يرجى إضافة معايير التقييم ونسبة كل معيار." },
        new() { Id = 5, Title = "نظام ذكي لكشف أعطال الشبكة قبل حدوثها", Company = "شركة أفق للاتصالات", Logo = "أفق", Color = "#6d28d9",
                Summary = "نموذج يتوقع أعطال أبراج الشبكة قبل حدوثها من بيانات الأداء.",
                Level = "صعب", Dates = "20 نوفمبر 2026 — 20 يناير 2027", Prize = "1,500 دينار", Image = "assets/challenge-4.jpg",
                Sent = "نوفمبر 2026", Checks = new[] { true, true, true, true }, Status = "published" },
    };

    public int PendingAccounts => Accounts.Count(a => a.Status == "pending");
    public int PendingChallenges => Challenges.Count(c => c.Status == "pending");

    public event Action? Changed;

    public void SetAccount(AccountRequest request, string status, string reason = "")
    {
        request.Status = status;
        request.Reason = reason.Trim();
        Changed?.Invoke();
    }

    public void SetChallenge(ChallengeReview challenge, string status, string note = "")
    {
        challenge.Status = status;
        challenge.Note = note.Trim();
        Changed?.Invoke();
    }
}
