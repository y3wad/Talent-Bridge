namespace TalentBridge.Services;

/// <summary>
/// Challenges that companies sent to the university (جامعة اليرموك).
/// The university approves a request (the challenge then shows to its students) or declines it.
/// Shared by the dashboard, the requests page and the count in the sidebar, so they always agree.
/// Design data: the real requests will come from the backend.
/// </summary>
public class UniversityRequestsState
{
    public class Request
    {
        public int Id { get; init; }
        public string Company { get; init; } = "";
        public string Logo { get; init; } = "";        // short name shown in the logo box
        public string LogoColor { get; init; } = "#2f6bff";
        public string Title { get; init; } = "";
        public string Summary { get; init; } = "";
        public string[] Majors { get; init; } = Array.Empty<string>();
        public string Level { get; init; } = "متوسط";
        public string Dates { get; init; } = "";
        public string Prize { get; init; } = "";
        public string Received { get; init; } = "";
        public string Image { get; init; } = "assets/challenge-1.jpg";

        public string Status { get; set; } = "pending";  // "pending", "approved", "declined"
        public int Participants { get; set; }
        public string DeclineReason { get; set; } = "";
    }

    public List<Request> All { get; } = new()
    {
        new()
        {
            Id = 1, Company = "مستشفى الرعاية التخصصي", Logo = "رعاية", LogoColor = "#0f766e",
            Title = "نظام حجز مواعيد ذكي للعيادات الخارجية",
            Summary = "يقلل وقت انتظار المرضى بتوزيع المواعيد حسب نوع الحالة وتوفر الأطباء، مع تذكير بالرسائل.",
            Majors = new[] { "هندسة البرمجيات", "نظم المعلومات الحاسوبية", "المعلوماتية الصحية" },
            Level = "متوسط", Dates = "15 ديسمبر 2026 — 15 فبراير 2027", Prize = "1,200 دينار + تدريب صيفي",
            Received = "منذ يومين", Image = "assets/challenge-2.jpg"
        },
        new()
        {
            Id = 2, Company = "سلطة المياه الوطنية", Logo = "مياه", LogoColor = "#0e7490",
            Title = "مراقبة جودة مياه الشرب في مدارس إربد",
            Summary = "حساسات منخفضة التكلفة تقيس جودة المياه في خزانات المدارس وترسل تنبيهاً عند أي خلل.",
            Majors = new[] { "هندسة الحاسوب", "إنترنت الأشياء", "علم البيانات" },
            Level = "صعب", Dates = "1 يناير — 1 مارس 2027", Prize = "2,000 دينار",
            Received = "منذ 3 أيام", Image = "assets/challenge-3.jpg"
        },
        new()
        {
            Id = 3, Company = "مجموعة طاقة المستقبل", Logo = "طاقة", LogoColor = "#0369a1",
            Title = "عدادات ذكية لاستهلاك الكهرباء في سكن الطلاب",
            Summary = "لوحة تعرض استهلاك كل غرفة، وتقترح طرقاً بسيطة للتوفير، مع مسابقة بين الطوابق.",
            Majors = new[] { "هندسة الحاسوب", "تكنولوجيا المعلومات" },
            Level = "سهل", Dates = "10 ديسمبر 2026 — 31 يناير 2027", Prize = "800 دينار + شهادات",
            Received = "منذ 5 أيام", Image = "assets/challenge-1.jpg"
        },
        new()
        {
            Id = 4, Company = "شركة تعلّم الرقمية", Logo = "تعلّم", LogoColor = "#b45309",
            Title = "تطبيق \"ذاكر\" للمراجعة التفاعلية",
            Summary = "تطبيق يساعد طلاب المدارس على المراجعة باختبارات قصيرة ومسابقات.",
            Majors = new[] { "علم الحاسوب", "تكنولوجيا التعليم الإلكتروني" },
            Level = "متوسط", Dates = "1 أكتوبر — 30 نوفمبر 2026", Prize = "1,000 دينار",
            Received = "أكتوبر 2026", Image = "assets/challenge-4.jpg", Status = "approved", Participants = 26
        },
        new()
        {
            Id = 5, Company = "سلطة المياه الوطنية", Logo = "مياه", LogoColor = "#0e7490",
            Title = "تطوير نظام ذكي لإدارة استهلاك المياه",
            Summary = "نظام يرصد التسربات ويقلل هدر المياه في المباني باستخدام الحساسات والذكاء الاصطناعي.",
            Majors = new[] { "هندسة الحاسوب", "علم الحاسوب" },
            Level = "متوسط", Dates = "1 نوفمبر — 15 ديسمبر 2026", Prize = "1,500 دينار + تدريب",
            Received = "أكتوبر 2026", Image = "assets/challenge-3.jpg", Status = "approved", Participants = 48
        },
        new()
        {
            Id = 6, Company = "شركة أفق للاتصالات", Logo = "أفق", LogoColor = "#6d28d9",
            Title = "توقع استهلاك البيانات لدى المشتركين",
            Summary = "نموذج يتوقع استهلاك كل مشترك للبيانات لاقتراح الباقة الأنسب له.",
            Majors = new[] { "علم البيانات", "الذكاء الاصطناعي" },
            Level = "صعب", Dates = "مارس — يونيو 2026", Prize = "1,500 دينار",
            Received = "مارس 2026", Image = "assets/challenge-2.jpg", Status = "approved", Participants = 28
        },
        new()
        {
            Id = 7, Company = "شركة إعلانات المدينة", Logo = "إعلان", LogoColor = "#be123c",
            Title = "جمع بيانات الطلاب لأغراض تسويقية",
            Summary = "جمع أرقام هواتف الطلاب وبياناتهم لإرسال عروض تجارية.",
            Majors = new[] { "التسويق" },
            Level = "سهل", Dates = "—", Prize = "—",
            Received = "سبتمبر 2026", Status = "declined",
            DeclineReason = "لا يتوافق مع سياسة الجامعة في حماية بيانات الطلاب."
        },
    };

    public int Pending => All.Count(r => r.Status == "pending");

    public event Action? Changed;

    public void Approve(Request request)
    {
        request.Status = "approved";
        Changed?.Invoke();
    }

    public void Decline(Request request, string reason)
    {
        request.Status = "declined";
        request.DeclineReason = string.IsNullOrWhiteSpace(reason) ? "لم يُذكر سبب." : reason.Trim();
        Changed?.Invoke();
    }
}
