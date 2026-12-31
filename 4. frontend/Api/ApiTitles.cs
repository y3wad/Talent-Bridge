using Microsoft.AspNetCore.WebUtilities;
using TalentBridge.Data;

namespace TalentBridge.Api;

/// <summary>
/// The API's error titles in Arabic (D91, D98). Every title that the backend can answer with is here (D110): ApiTitlesTests
/// reads them from the backend's source and fails when one has no Arabic text, and when a text here is no longer in the
/// backend. The keys are the backend's own texts, with a name in braces for a part that it fills in, such as an email.
/// The messages on single fields are in <see cref="FieldErrors"/>.
/// </summary>
public static partial class ApiTitles
{
    /// <summary>The titles this frontend writes itself.</summary>
    public const string SessionEnded = "Your session has ended. Sign in again.";
    public const string OtherAccount = "Cancelled: another account signed in in this browser.";
    public const string StepExpired = "The sign-in step expired. Sign in again.";

    /// <summary>Two of the backend's titles that send the student back to the first step of the registration (D100).</summary>
    public const string EmailNotConfirmed = "Confirm your email address first.";
    public const string EmailProofExpired = "The confirmation of your email address has expired. Confirm it again.";

    /// <summary>Two of the backend's titles for a password change (D92). The first is also shown for the password that turns on two-factor sign-in.</summary>
    public const string WrongPassword = "The current password is not correct.";
    public const string CodeMissing = "Enter the code from your authenticator app.";
    public const string PersonalPassword = "The new password must not contain the name or the email address of its owner.";

    /// <summary>The backend's title of every unexpected error (D72).</summary>
    public const string ServerError = "Something went wrong on our side. Try again later.";

    // What the backend adds to its 429 titles. The page counts the wait down itself (ApiProblem).
    private static readonly string[] Waits = [" Try again in ", " Try again later."];

    // The code that confirms the email address (D100), allows a new password (D103) or turns two-factor authentication off (D108).
    // These say everything: they are shown without the message by status.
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
        ["A new password cannot be set yet: this site cannot send emails."] = "لا يمكن اختيار كلمة مرور جديدة بعد: لا يستطيع الموقع إرسال الرسائل.",
        ["This is not possible yet: this site cannot send emails."] = "هذا غير متاح بعد: لا يستطيع الموقع إرسال الرسائل.",
        ["Only an Admin can reset two-factor authentication for your role."] = "لا يلغي التحقق بخطوتين لحسابك إلا مسؤول المنصة.",
        ["A reset of two-factor authentication was already asked for."] = "طُلب إيقاف التحقق بخطوتين من قبل. سجّل الدخول لترى موعده.",
        ["You chose a new password by email a short time ago, so two-factor authentication cannot be reset by email yet."] = "اخترت كلمة مرور جديدة عن طريق البريد قبل وقت قصير، فلا يمكن إيقاف التحقق بخطوتين عن طريق البريد بعد.",
        ["We could not send the email that confirms this, so nothing was changed. Try again."] = "تعذّر إرسال الرسالة التي تؤكد ذلك، فلم يتغيّر شيء. حاول مرة أخرى.",
        ["This link no longer works."] = "هذا الرابط لم يعد يعمل.",
        ["Two-factor authentication is already turned off."] = "توقف التحقق بخطوتين من قبل.",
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
        ["Two-factor authentication must be set up. Sign in again."] = "يجب تفعيل التحقق بخطوتين. سجّل الدخول من جديد.",
        ["Two-factor authentication is not on for this account. Sign in again."] = "لم يعد التحقق بخطوتين مفعّلاً في هذا الحساب. سجّل الدخول من جديد.",
        ["Your password was changed. Sign in again."] = "تغيّرت كلمة مرورك. سجّل الدخول من جديد.",
        ["Send either a code or a recovery code."] = "أدخل رمزاً واحداً: من تطبيق المصادقة أو من رموز الاسترداد.",
        ["Too many session refreshes from this network."] = "محاولات كثيرة لتجديد الجلسة من هذه الشبكة.",
        ["This account has no profile."] = "هذا الحساب ينقصه ملفه الشخصي. تواصل مع فريق المنصة.",
        ["This account is disabled or has no profile."] = "هذا الحساب موقوف، أو ينقصه ملفه الشخصي.",

        // registration with a university email (flow 1)
        ["University not found."] = "لم نجد هذه الجامعة. اخترها من القائمة من جديد.",
        ["Major not found at your university."] = "لم نجد هذا التخصص في جامعتك. اختره من القائمة من جديد.",
        ["“{skill}” is not in the list of skills."] = "المهارة «{skill}» ليست في قائمة المهارات.",
        ["Choose at least one skill first."] = "اختر مهارة واحدة على الأقل أولاً.",
        ["Your major is already set. Your college's representatives can change it."] = "اخترت تخصصك من قبل. يمكن لممثلي كليتك تغييره.",
        ["Your major is checked against your student ID. Ask your university's lead representative or TalentBridge staff to set it."] = "يُحدَّد تخصصك بحسب بطاقتك الجامعية. اطلب ذلك من ممثل جامعتك الرئيسي أو من فريق المنصة.",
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
        ["Enter a valid email address."] = "اكتب بريداً إلكترونياً صحيحاً.",
        ["A full name is required."] = "اكتب الاسم الكامل.",
        ["Pick your university from the list, or type its name if it is not there (not both)."] = "اختر جامعتك من القائمة، أو اكتب اسمها إن لم تكن فيها.",
        ["A university that is not listed has no majors yet. Leave the major empty."] = "لا تخصصات بعد لجامعة ليست في القائمة. اترك التخصص فارغاً.",
        ["Attach a photo or scan of your student ID."] = "أرفق صورة بطاقتك الجامعية.",
        ["The ID image must be at most 5 MB. Make it smaller (crop it or lower the photo quality) and upload it again."] = "أقصى حجم لصورة البطاقة 5 ميغابايت. صغّرها (قصّها أو خفّض جودتها) ثم ارفعها من جديد.",
        ["The ID image must be a JPEG, PNG or WebP image."] = "يجب أن تكون صورة البطاقة من نوع JPEG أو PNG أو WebP.",
        ["The ID image has too many pixels, at most 70 million in all. Take the photo in the phone's normal size and upload it again."] = "عدد بكسلات صورة البطاقة كبير جداً، والحد الأقصى 70 مليوناً. التقط الصورة بالحجم العادي للهاتف ثم ارفعها من جديد.",
        ["The upload is too large. A picture must be at most 5 MB. Make it smaller and upload it again."] = "الملف كبير جداً. أقصى حجم للصورة 5 ميغابايت. صغّرها ثم ارفعها من جديد.",
        ["The picture must be at most 5 MB. Make it smaller and upload it again."] = "أقصى حجم للصورة 5 ميغابايت. صغّرها ثم ارفعها من جديد.",
        ["The picture must be a JPEG, PNG or WebP image."] = "يجب أن تكون الصورة من نوع JPEG أو PNG أو WebP.",
        ["The picture is too small. Each side must have at least 96 pixels."] = "الصورة صغيرة جداً. يجب ألا يقل كل ضلع عن 96 بكسل.",
        ["The picture has too many pixels. At most 10000 on each side and 40 million in all."] = "عدد بكسلات الصورة كبير جداً. الحد الأقصى 10000 لكل ضلع و40 مليوناً في المجموع.",
        ["The picture cannot be read. It may be damaged. Choose another one."] = "تعذرت قراءة الصورة، وقد تكون تالفة. اختر صورة أخرى.",
        ["Too many pictures uploaded."] = "رفعت صوراً كثيرة.",
        ["Picture not found."] = "لم نجد هذه الصورة. ربما استُبدلت أو حُذفت.",
        ["Too many attempts for this email address. Try again later."] = "محاولات كثيرة بهذا البريد. حاول لاحقاً.",
        // an Admin's review of the applications (D116)
        ["Application not found."] = "لم نجد هذا الطلب.",
        ["This application has already been reviewed."] = "قرر مشرف آخر في هذا الطلب قبلك.",
        ["Only a rejected application can be deleted."] = "لا يُحذف إلا الطلب المرفوض.",
        ["Rejecting an application needs a note for the applicant."] = "اكتب للطالب سبب الرفض.",
        ["An account with this email already exists."] = "لهذا البريد حساب من قبل. ارفض الطلب واكتب ذلك لصاحبه.",
        ["A partner university's students register with their university email; link a non-partner university or reject."] = "يسجّل طلاب الجامعة الشريكة ببريدهم الجامعي. اختر جامعة غير شريكة أو ارفض الطلب.",
        ["The typed name matches a partner university; link a non-partner university or reject."] = "الاسم المكتوب لجامعة شريكة. اختر جامعة غير شريكة أو ارفض الطلب.",
        ["Major not found."] = "لم نجد هذا التخصص. اختره من القائمة من جديد.",
        ["The ID image was deleted after the retention period."] = "حُذفت صورة البطاقة بعد انتهاء مدة حفظها.",
        ["The ID image is missing from file storage."] = "صورة البطاقة غير موجودة في التخزين.",
        ["This application has no ID image."] = "لا صورة بطاقة في هذا الطلب.",
        ["Only TalentBridge staff review applications."] = "يراجع الطلبات مسؤولو المنصة فقط.",
        ["Only a pending application can be reviewed."] = "قرر مشرف آخر في هذا الطلب قبلك.",
        ["A pending application keeps its ID image."] = "تبقى صورة البطاقة حتى يُبتّ في الطلب.",
        ["Only an approval links a university or sets a major."] = "تُحدَّد الجامعة والتخصص عند قبول الطلب فقط.",
        ["This university has no major named \"{name}\". Pick one of its majors."] = "لا يوجد في هذه الجامعة تخصص باسم {name}. اختر أحد تخصصاتها.",

        ["Too many applications from this address. Try again later."] = "طلبات كثيرة من هذه الشبكة. حاول لاحقاً.",

        // challenges, teams and invitations (flows 3 and 4)
        ["Challenge not found."] = "لم نجد هذا التحدي. ربما أُغلق أو انتهى موعده.",
        ["{email} is already in a team for this challenge. A student can be in one team per challenge."] = "{email} في فريق آخر لهذا التحدي. لكل طالب فريق واحد في كل تحدٍ.",
        ["Team not found."] = "لم نجد هذا الفريق.",
        ["Only the team leader can do this."] = "هذا الإجراء لقائد الفريق فقط.",
        ["The team has submitted: its members are fixed until the result."] = "سلّم الفريق حلّه، فلا يتغير أعضاؤه حتى تظهر النتيجة.",
        ["The team is closed: its challenge has ended for it."] = "أُغلق الفريق لأن التحدي انتهى بالنسبة إليه.",
        ["No student with that email."] = "لا يوجد حساب طالب بهذا البريد.",
        ["{email} is already a member of this team."] = "{email} عضو في هذا الفريق.",
        ["{email} already has a pending invitation to this team."] = "لدى {email} دعوة إلى هذا الفريق لم يرد عليها بعد.",
        ["This challenge is only for students of its university; {email} is not eligible."] = "هذا التحدي لطلاب جامعته فقط، و{email} من جامعة أخرى.",
        ["The team represents its university, so every member must come from it; {email} does not."] = "يمثّل الفريق جامعته، فيجب أن يكون جميع أعضائه من طلابها، و{email} من جامعة أخرى.",
        ["This challenge allows at most {max} team members, counting pending invitations."] = "أقصى عدد لأعضاء الفريق في هذا التحدي {max}، مع الدعوات التي لم يُرد عليها.",
        ["This challenge allows at most {max} team members, and the team is full."] = "اكتمل الفريق: أقصى عدد لأعضائه في هذا التحدي {max}.",
        ["Invitation not found."] = "لم نجد هذه الدعوة.",
        ["Only a pending invitation can be cancelled."] = "لا يمكن إلغاء دعوة تم الرد عليها.",
        ["This invitation was already answered or cancelled."] = "تم الرد على هذه الدعوة أو أُلغيت من قبل.",
        ["{email} is not a member of this team."] = "{email} ليس عضواً في هذا الفريق.",
        ["The team leader cannot be removed."] = "لا يمكن إزالة قائد الفريق.",
        ["The team leader cannot leave the team."] = "لا يستطيع قائد الفريق مغادرته.",
        ["Your account has no university."] = "حسابك غير مرتبط بجامعة.",
        ["The team already asked to represent its university."] = "طلب الفريق تمثيل جامعته من قبل.",
        ["Every member must be from your university to represent it. From elsewhere: {emails}."] = "لتمثيل جامعتك يجب أن يكون جميع الأعضاء من طلابها. من جامعات أخرى: {emails}.",
        ["Cancel the invitations to students from other universities first: {emails}."] = "ألغِ أولاً دعوات الطلاب من جامعات أخرى: {emails}.",
        ["The team has no pending or approved representation."] = "لم يطلب الفريق تمثيل جامعته.",
        ["Only a pending representation request can be approved or declined."] = "رُدّ على هذا الطلب من قبل، أو سحبه الفريق.",
        ["Only a pending invitation can be answered or cancelled."] = "تم الرد على هذه الدعوة أو أُلغيت من قبل.",

        // solutions (flow 5)
        ["This team was formed for another challenge. Form a team for this one."] = "هذا الفريق لتحدٍ آخر. شكّل فريقاً لهذا التحدي.",
        ["This challenge is closed to new submissions."] = "أُغلق هذا التحدي، ولم يعد يستقبل حلولاً.",
        ["The solution link must be a full http or https address."] = "يجب أن يكون الرابط كاملاً ويبدأ بـ http أو https.",
        ["This team has already submitted. Edit that submission instead."] = "سلّم هذا الفريق حلّه من قبل. غيّر الرابط بدلاً من ذلك.",
        ["This team has already submitted."] = "سلّم هذا الفريق حلّه من قبل.",
        ["Submission not found."] = "لم نجد هذا الحل.",
        ["A submission can be changed only before its review starts."] = "بدأ تقييم الحل، فلم يعد تغييره ممكناً.",
        ["The challenge is closed; the submission can no longer be changed."] = "أُغلق التحدي، فلم يعد تغيير الحل ممكناً.",
        ["This challenge needs a team of at least {min} members."] = "أقل عدد لأعضاء الفريق في هذا التحدي {min}.",
        ["This challenge allows at most {max} team members."] = "أقصى عدد لأعضاء الفريق في هذا التحدي {max}.",
        ["This challenge is only for students of its university. Not eligible: {emails}."] = "هذا التحدي لطلاب جامعته فقط. من جامعات أخرى: {emails}.",
        ["Only the posting organization can see its submissions."] = "ترى الحلول الجهة التي نشرت التحدي فقط.",
        ["Only the challenge's college and the university's lead can see its submissions."] = "ترى الحلول كلية التحدي وممثل الجامعة الرئيسي فقط.",

        // posting and changing challenges (UC7, UC8)
        ["The deadline must be in the future."] = "اختر موعداً لم يمضِ.",
        ["The maximum team size cannot be below the minimum."] = "أكبر عدد لأعضاء الفريق أقل من أصغر عدد.",
        ["Only partner universities can post University challenges."] = "التحدي الخاص بطلاب الجامعة متاح للجامعات الشريكة فقط.",
        ["Choose the partner university for a University challenge."] = "اختر الجامعة الشريكة.",
        ["The target university must be a partner university."] = "لم تعد هذه الجامعة شريكة. اختر جامعة أخرى.",
        ["Choose the college this challenge belongs to."] = "اختر كلية التحدي.",
        ["Only the university's colleges and its lead post its challenges."] = "ينشر تحديات الجامعة ممثلها الرئيسي وممثلو كلياتها ومقيّموها فقط.",
        ["You post and edit challenges for your own college only."] = "تنشر تحديات كليتك وتعدّلها فقط.",
        ["Only the posting organization can change this challenge."] = "تعدّل التحدي الجهة التي نشرته فقط.",
        ["Only the challenge's college and the university's lead can change this challenge."] = "تعدّل التحدي كليته وممثل الجامعة الرئيسي فقط.",
        ["Only an open challenge can be closed."] = "يُغلق التحدي وهو مفتوح فقط، وهذا لم يعد مفتوحاً أو لم يُنشر بعد.",
        ["Only representatives and evaluators can post challenges."] = "ينشر التحديات ممثلو الجهات ومقيّموها فقط.",
        ["{section} must have at least one item."] = "اكتب بنداً واحداً على الأقل في: {section}.",
        ["Each item in {section} can be at most {max} characters."] = "أقصى طول لكل بند في {section} هو {max} حرفاً.",
        ["Skill names can be at most {max} characters."] = "أقصى طول لاسم المهارة {max} حرفاً.",
        ["A Public challenge has no target university."] = "التحدي العام لجميع الطلاب، فلا تُحدَّد له جامعة.",
        ["A university's University challenge targets the university itself."] = "تحدي الجامعة الخاص يكون لطلابها هي.",
        ["A company's challenge has no college."] = "تحديات الشركات لا ترتبط بكلية.",
        ["A closed or archived challenge cannot be changed."] = "أُغلق هذا التحدي، فلم يعد تعديله ممكناً.",
        ["This challenge has just been changed by somebody else. Open it again before you change it."] = "عدّل شخص آخر هذا التحدي قبل لحظات. افتحه من جديد قبل أن تعدّله.",

        // a company's challenge together with a university (UC68 to UC71, D135)
        ["Who a challenge is for cannot change after it has ended."] = "انتهى هذا التحدي، فلم يعد ممكناً تغيير الطلاب الموجَّه إليهم.",
        ["Teams have already formed for this challenge, so who it is for can no longer change."] = "تشكّلت فرق لهذا التحدي، فلم يعد ممكناً تغيير الطلاب الموجَّه إليهم.",
        ["This university declined the challenge. Change the challenge before you ask it again."] = "لم توافق هذه الجامعة على التحدي. عدّل التحدي قبل أن تطلب منها مرة أخرى.",
        ["Only a challenge that waits for the university, or that it declined, can be withdrawn."] = "يُسحب التحدي وهو ينتظر رد الجامعة، أو بعد أن لم توافق عليه فقط.",
        ["A closed, archived or withdrawn challenge cannot be changed."] = "انتهى هذا التحدي، فلم يعد تعديله ممكناً.",
        ["The challenge does not wait for a university."] = "لا ينتظر هذا التحدي رد جامعة.",
        ["Only a pending or accepted collaboration can be left."] = "انتهى هذا التعاون من قبل.",
        ["A withdrawn challenge cannot be changed."] = "سُحب هذا التحدي، فلم يعد تعديله ممكناً.",
        ["Request not found."] = "لم نجد هذا الطلب.",
        ["This request has already been answered or taken back."] = "تم الرد على هذا الطلب من قبل، أو سحبته الشركة.",
        ["The university has an active lead representative, who answers this request."] = "للجامعة ممثل رئيسي حسابه نشط، وهو من يرد على هذا الطلب.",
        ["Only the lead representative answers a company's request."] = "يرد على طلبات الشركات ممثل الجامعة الرئيسي فقط.",
        ["The company has changed this challenge, and the change is being checked. You can answer when it is approved."] = "عدّلت الشركة هذا التحدي، والتعديل قيد المراجعة. يمكنك الرد بعد اعتماده.",
        ["The company has changed this challenge. Read it again before you answer."] = "عدّلت الشركة هذا التحدي. اقرأه من جديد قبل الرد.",
        ["A reason is required to decline."] = "اكتب سبب عدم الموافقة.",
        ["The deadline has passed. The company has to set a new one before you can accept."] = "مضى آخر موعد لهذا التحدي. يجب أن تحدد الشركة موعداً جديداً قبل أن توافق.",
        ["This university is no longer a partner university, so it cannot accept."] = "لم تعد هذه الجامعة شريكة، فلا يمكنها الموافقة.",

        // scoring the solutions (D115)
        ["Only a submitted submission can be put under review."] = "بدأ مقيّم آخر مراجعة هذا الحل قبلك.",
        ["Start the review before evaluating."] = "ابدأ المراجعة قبل التقييم.",
        ["This submission already has its result."] = "ظهرت نتيجة هذا الحل من قبل.",
        ["The submission already has its result."] = "ظهرت نتيجة هذا الحل، فلم يعد تعديل التقييم ممكناً.",
        ["You already evaluated this submission. Change your evaluation instead."] = "قيّمت هذا الحل من قبل. عدّل تقييمك بدلاً من ذلك.",
        ["Evaluation not found."] = "لم نجد هذا التقييم.",
        ["Only the evaluator who wrote it can change an evaluation."] = "هذا تقييم زميل لك بالاسم نفسه. احفظ تقييمك أنت.",
        ["Only a rejected submission has rejection feedback."] = "هذا الحل ليس مرفوضاً.",
        ["This challenge already has a winner."] = "اختار مقيّم آخر فائز هذا التحدي قبلك.",
        ["Only an evaluated submission can be selected as the winner."] = "يجب تقييم الحل قبل اختياره فائزاً.",
        ["Evaluate or reject every other submission first. Still waiting: {ids}."] = "قيّم الحلول الأخرى أو ارفضها أولاً.",
        ["Only evaluators of the posting organization can do this."] = "يقيّم الحلول مقيّمو الجهة التي نشرت التحدي فقط.",
        ["Only evaluators of the challenge's college can do this."] = "يقيّم الحلول مقيّمو كلية التحدي فقط.",
        ["Review starts after the deadline, or once the challenge is closed."] = "يبدأ التقييم بعد آخر موعد، أو بعد إغلاق التحدي.",
        ["This challenge is not open for review."] = "هذا التحدي غير متاح للتقييم.",
        ["Only a submission under review can be evaluated."] = "ابدأ المراجعة قبل التقييم.",
        ["Only an evaluated submission can be marked as not selected."] = "يجب تقييم الحل أولاً.",
        ["A submission that already has its result cannot be rejected."] = "ظهرت نتيجة هذا الحل، فلم يعد رفضه ممكناً.",
        ["This challenge has already been completed by a team."] = "اختير فائز هذا التحدي من قبل.",
        ["Selecting a winner needs at least one reward."] = "أضف جائزة واحدة على الأقل قبل اختيار الفائز.",
        ["Reward {number}: a description is required."] = "اكتب وصفاً للجائزة رقم {number}.",
        ["Reward {number}: {error}"] = "الجائزة رقم {number}: {error}",

        // checking challenges (UC35)
        ["Only a blocked challenge can be unblocked."] = "هذا التحدي ليس محجوباً. ربما قرر مشرف آخر قبلك.",
        ["Only a challenge waiting for review can be checked by hand."] = "لم يعد هذا التحدي بانتظار المراجعة. ربما قرر مشرف آخر قبلك.",
        ["Reasons are required to block a challenge."] = "اكتب سبب الحجب.",

        // organizations and their people (UC4 to UC6, D55, D63)
        ["Organization not found."] = "لم نجد هذه الجهة.",
        ["Enter the organization's name."] = "اكتب اسم الجهة.",
        ["Enter an email domain such as example.edu.jo."] = "اكتب نطاق البريد، مثل example.edu.jo.",
        ["A partner university needs its email domain."] = "تحتاج الجامعة الشريكة إلى نطاق بريدها.",
        ["Another partner university uses this email domain."] = "تستخدم جامعة شريكة أخرى نطاق البريد هذا.",
        ["Choose Company or University."] = "اختر شركة أو جامعة.",
        ["Only a university can be a partner."] = "الشراكة للجامعات فقط.",
        ["A {type} with this name already exists."] = "توجد جهة من النوع نفسه بهذا الاسم.",
        ["A university representative is either its lead or in one of its colleges."] = "ممثل الجامعة إما ممثلها الرئيسي وإما في إحدى كلياتها.",
        ["This university already has a lead. Appoint a new one to replace them."] = "لهذه الجامعة ممثل رئيسي من قبل.",
        ["College not found at this university."] = "لم نجد هذه الكلية في هذه الجامعة.",
        ["Enter the representative's name."] = "اكتب اسم الممثل.",
        ["Only Admins and the university's lead representative rename representatives."] = "يغيّر أسماء الممثلين ممثل الجامعة الرئيسي ومسؤولو المنصة فقط.",
        ["Only an Admin renames the lead representative."] = "يغيّر اسم الممثل الرئيسي مسؤولو المنصة فقط.",
        ["Admin not found."] = "لم نجد هذا المسؤول.",
        ["Enter a valid email."] = "اكتب بريداً إلكترونياً صحيحاً.",
        ["This email is already registered, or the university already has a lead."] = "هذا البريد مسجّل من قبل، أو للجامعة ممثل رئيسي.",
        ["Representative not found."] = "لم نجد هذا الممثل.",
        ["The representative is already in that college."] = "هذا الممثل في تلك الكلية من قبل.",
        ["Only Admins and the university's lead representative add representatives."] = "يضيف الممثلين ممثل الجامعة الرئيسي ومسؤولو المنصة فقط.",
        ["Only Admins and the university's lead representative move representatives."] = "ينقل الممثلين ممثل الجامعة الرئيسي ومسؤولو المنصة فقط.",
        ["Only Admins and the university's lead representative disable representatives."] = "يوقف الممثلين ممثل الجامعة الرئيسي ومسؤولو المنصة فقط.",
        ["Only Admins appoint a university's lead."] = "يعيّن ممثل الجامعة الرئيسي مسؤولو المنصة فقط.",
        ["A company's representatives have no lead or college."] = "ليس للشركات ممثل رئيسي ولا كليات.",
        ["A company's representatives have no college."] = "ليس لممثلي الشركات كلية.",
        ["The lead has no college. Appoint another lead first; this one then moves to a college."] = "ليس للممثل الرئيسي كلية. عيّن ممثلاً رئيسياً آخر أولاً، فينتقل الحالي إلى كلية.",
        ["The lead cannot disable their own account."] = "لا يستطيع الممثل الرئيسي إيقاف حسابه.",
        ["You cannot disable your own account."] = "لا تستطيع إيقاف حسابك.",
        ["Choose the evaluator's college."] = "اختر كلية المقيّم.",
        ["Enter the evaluator's name."] = "اكتب اسم المقيّم.",
        ["Evaluator not found."] = "لم نجد هذا المقيّم.",
        ["Only Admins and the organization's representatives manage evaluators."] = "يدير المقيّمين ممثلو الجهة ومسؤولو المنصة فقط.",
        ["College representatives manage their own college's evaluators."] = "يدير ممثل الكلية مقيّمي كليته فقط.",
        ["This college has its own representatives; they manage its evaluators."] = "لهذه الكلية ممثلون، وهم يديرون مقيّميها.",
        ["A company's evaluators have no college."] = "ليس لمقيّمي الشركات كلية.",

        // a university's colleges, majors and students (D55, D56), and the teams that ask to represent it (D47, D66)
        ["Only Admins and the university's lead representative manage colleges."] = "يدير الكليات ممثل الجامعة الرئيسي فقط.",
        ["Only the college's representatives, the university's lead and Admins manage its majors."] = "يدير تخصصات الكلية ممثلوها وممثل الجامعة الرئيسي فقط.",
        ["This university already has a college with this name."] = "في هذه الجامعة كلية بهذا الاسم.",
        ["This university already has a major with this name."] = "في هذه الجامعة تخصص بهذا الاسم، وقد يكون في كلية أخرى.",
        ["A college name is 1 to {max} characters."] = "اكتب اسماً للكلية لا يزيد على {max} حرفاً.",
        ["A major name is 1 to {max} characters."] = "اكتب اسماً للتخصص لا يزيد على {max} حرفاً.",
        ["College not found."] = "لم نجد هذه الكلية.",
        ["Major not found in this college."] = "لم نجد هذا التخصص في الكلية. ربما حُذف قبل قليل.",
        ["Category not found."] = "لم نجد هذا المجال. اختره من القائمة من جديد.",
        ["Notification not found."] = "لم نجد هذا الإشعار. ربما حُذف بعد 90 يوماً.",
        ["Students, transfers or applications use this major. Rename it instead."] = "يرتبط بهذا التخصص طلاب أو طلبات، فلا يُحذف. يمكنك تغيير اسمه.",
        ["This representative has no college yet. The university's lead representative places them in one."] = "لست في كلية بعد. يضعك فيها ممثل الجامعة الرئيسي.",
        ["You see your own college's students only."] = "ترى طلاب كليتك فقط.",
        ["No student of this college has that email."] = "لا طالب في كليتك بهذا البريد.",
        ["Student not found at this university."] = "لم نجد هذا الطالب في الجامعة.",
        ["The student already has this major."] = "هذا تخصص الطالب الآن.",
        ["This student already has a pending transfer."] = "لهذا الطالب طلب نقل ينتظر الرد.",
        ["Transfer not found."] = "لم نجد طلب النقل هذا.",
        ["This transfer has already been decided."] = "رُدّ على طلب النقل هذا أو أُلغي قبلك.",
        ["The receiving college's representatives decide on a transfer."] = "يرد على النقل ممثلو الكلية التي ينتقل إليها الطالب.",
        ["Only the requesting college's representatives cancel a transfer."] = "يلغي الطلب ممثلو الكلية التي طلبت النقل.",
        ["This major is in another college. Request a transfer; that college's representatives accept it."] = "هذا التخصص في كلية أخرى. اطلب نقل الطالب، ويقبله ممثلو تلك الكلية.",
        ["This major is in your college. Change it directly instead."] = "هذا التخصص في كليتك. غيّره مباشرة دون طلب.",
        ["The lead and Admins change a student's major directly."] = "يغيّر الممثل الرئيسي ومسؤولو المنصة تخصص الطالب مباشرة، دون طلب نقل.",
        ["Representation request not found."] = "لم نجد هذا الطلب. ربما سحبه الفريق.",
        ["This request was already decided."] = "رُدّ على هذا الطلب قبلك.",
        ["The team is closed."] = "انتهى عمل الفريق في هذا التحدي، فلم يعد الرد ممكناً.",

        // accounts (UC39, D86)
        ["Account not found."] = "لا يوجد حساب بهذا البريد.",
        ["You cannot disable or enable your own account."] = "لا تستطيع إيقاف حسابك أو تفعيله.",
        ["You cannot archive or delete your own account."] = "لا تستطيع أرشفة حسابك أو حذفه.",
        ["This account is archived. Restore it first."] = "هذا الحساب مؤرشف. استعده أولاً.",
        ["This is the last Admin who can sign in. Add another Admin first."] = "هذا آخر مسؤول يستطيع الدخول. أضف مسؤولاً آخر أولاً.",
        ["This is the only lead of a university. Appoint another lead first."] = "هذا الممثل الرئيسي الوحيد لجامعة. عيّن غيره أولاً.",
        ["You cannot reset your own two-factor authentication."] = "لا تستطيع إلغاء التحقق بخطوتين لحسابك أنت.",
        // the rest of an Admin's work (D118)
        ["One or more categories do not exist."] = "أحد هذه المجالات لم يعد موجوداً.",
        ["A category with this name already exists."] = "يوجد مجال بهذا الاسم.",
        ["Only a university has a lead representative."] = "للجامعات وحدها ممثل رئيسي.",
        ["Representative not found at this university."] = "لم نجد هذا الممثل في الجامعة.",
        ["This representative is already the lead."] = "هذا هو الممثل الرئيسي أصلاً.",
        ["Choose the college the current lead moves to, or remove them (not both)."] = "اختر الكلية التي ينتقل إليها الممثل الرئيسي الحالي، أو أنه غادر الجامعة.",
        ["Another lead was appointed at the same time. Try again."] = "عُيّن ممثل رئيسي آخر في اللحظة نفسها. حاول مرة أخرى.",
        ["Reward not found."] = "لم نجد هذه الجائزة، وربما حُذفت.",
        ["A reward needs a description."] = "اكتب وصفاً للجائزة.",
        ["A cash reward needs an amount above zero."] = "تحتاج الجائزة النقدية إلى مبلغ أكبر من صفر.",
        ["A prize's amount, if given, must be above zero."] = "مبلغ الجائزة، إن كتبته، يجب أن يكون أكبر من صفر.",
        ["A {type} reward has no amount."] = "لا مبلغ لجائزة من هذا النوع.",
        ["Only TalentBridge staff can change a reward."] = "يعدّل الجوائز مسؤولو المنصة فقط.",

        // job offers
        ["Only a company's representatives and evaluators send job offers."] = "ترسل عروض العمل حسابات الشركات فقط: ممثلوها ومقيّموها.",
        ["A job offer needs a position title."] = "اكتب الوظيفة المعروضة.",
        ["Recipient emails cannot be blank."] = "اكتب بريد كل مستلم.",
        ["To attach the offer to a win, give both the submission and the reward; to send it on its own, give neither."] = "لربط العرض بفوز اختر الحل والجائزة معاً، ولإرساله مستقلاً لا تختر أياً منهما.",
        ["The reward does not belong to that submission."] = "لم تعد هذه الجائزة لهذا الحل، وربما حُذفت. اختر غيرها أو أرسل العرض مستقلاً.",
        ["The win must be on one of your company's challenges."] = "يجب أن يكون الفوز في أحد تحديات شركتكم.",
        ["No student with these emails: {missing}."] = "لا طالب بهذا البريد: {missing}.",
        ["An offer attached to a win goes only to that team's members. Not in the team: {outside}."] = "يصل عرض الفوز إلى أعضاء الفريق الفائز فقط. ليس في الفريق: {outside}.",
        ["Job offer not found."] = "لم نجد هذا العرض.",
        ["This offer has already been answered or withdrawn."] = "سُحب هذا العرض أو رددت عليه من قبل.",
        ["Only the company's representatives and Admins can withdraw an offer."] = "يسحب العرض ممثلو الشركة أو مسؤول المنصة فقط.",
        ["Every recipient has already answered; there is nothing to withdraw."] = "رد الجميع على العرض، فلا شيء يُسحب.",

        // support conversations
        ["A thread needs a subject and a first message."] = "اكتب الموضوع والرسالة.",
        ["Choose the representative to talk to."] = "اختر الممثل الذي تكتب إليه.",
        ["Only representatives and Admins use support threads."] = "الدعم للممثلين ومسؤولي المنصة فقط.",
        ["Thread not found."] = "لم نجد هذه المحادثة، أو لم تعد تراها.",
        ["A message cannot be empty."] = "اكتب رسالة أولاً.",
        ["A message can be at most {max} characters."] = "أقصى طول للرسالة {max} حرفاً.",
        ["Representatives open threads for themselves."] = "يفتح الممثل المحادثة باسمه هو.",
        ["Choose a college or university-wide, not both."] = "اختر كلية أو الجامعة كلها، لا الاثنتين.",
        ["A college representative opens threads for their own college or university-wide."] = "يفتح ممثل الكلية المحادثات لكليته أو للجامعة كلها.",
        ["Only a university's threads belong to colleges."] = "المحادثات مع الجامعات وحدها ترتبط بكليات.",
        ["Only a university's threads can report a student."] = "الإبلاغ عن طالب متاح في محادثات الجامعات فقط.",
        ["A company's threads have no college."] = "محادثات الشركات لا ترتبط بكلية.",
        ["This thread is closed. An Admin can reopen it."] = "أُغلقت المحادثة، فلم تُرسل رسالتك. يستطيع فريق TalentBridge إعادة فتحها.",
        ["Only TalentBridge staff assign threads."] = "يستلم المحادثات مسؤولو المنصة فقط.",
        ["No active Admin with that id."] = "حساب هذا المسؤول موقوف أو لم يعد موجوداً.",
        ["This thread is already university-wide."] = "المحادثة للجامعة كلها أصلاً.",
        ["This thread is already in that college."] = "المحادثة في هذه الكلية أصلاً.",
        ["Only the university's lead representative or an Admin moves a thread to a college."] = "ينقل المحادثة إلى كلية ممثل الجامعة الرئيسي أو مسؤول المنصة فقط.",
        ["This thread is already closed."] = "أُغلقت هذه المحادثة قبلك.",
        ["This thread is not closed."] = "أُعيد فتح هذه المحادثة قبلك.",
        ["Enter a valid student email."] = "اكتب بريداً صحيحاً للطالب.",
        ["No student of this university has that email."] = "لا طالب في الجامعة بهذا البريد.",
        ["A thread about a student belongs to the student's college."] = "المحادثة عن طالب تكون لكلية الطالب.",

        // the own password and two-factor authentication (D86, D92)
        [WrongPassword] = "كلمة المرور الحالية غير صحيحة.",
        [CodeMissing] = "أدخل الرمز من تطبيق المصادقة.",
        ["The current password or the code is not valid."] = "كلمة المرور الحالية أو الرمز غير صحيح. لا يُقبل الرمز نفسه مرتين.",
        [PersonalPassword] = "يجب ألا تحتوي كلمة المرور الجديدة على اسم صاحبها أو بريده.",
        ["The new password must be different from the current one."] = "اختر كلمة مرور غير الحالية.",
        ["The password or the code is not valid."] = "كلمة المرور أو الرمز غير صحيح. لا يُقبل الرمز نفسه مرتين.",
        ["Two-factor authentication is not on."] = "التحقق بخطوتين غير مفعّل.",
        ["Enter your password to set up two-factor authentication."] = "أدخل كلمة مرورك لتفعيل التحقق بخطوتين.",
        ["Two-factor authentication is required for your role and cannot be turned off."] = "يتطلب حسابك التحقق بخطوتين، فلا يمكن إيقافه.",
        ["Too many wrong passwords or codes for this account."] = "أُدخلت كلمة مرور أو رموز خاطئة كثيرة في هذا الحساب.",
        ["Too many password resets from this network."] = "طلبات كثيرة لكلمة مرور جديدة من هذه الشبكة.",
        ["Too many password changes from this network."] = "محاولات كثيرة لتغيير كلمة المرور من هذه الشبكة.",

        // asked by a monitoring tool, not by a page
        ["Too many health checks from this address."] = "طلبات فحص كثيرة من هذا العنوان.",
    };

    private static readonly FilledTexts Texts = new(Arabic);

    /// <summary>The titles that have an Arabic text.</summary>
    public static IEnumerable<string> Known => Arabic.Keys;

    /// <summary>The title in Arabic, or null when it is not known.</summary>
    public static string? InArabic(string? title) =>
        title is null ? null : Texts.Find(title, Part) ?? Texts.Find(WithoutWait(title), Part);

    // What a title fills in can be a text of the backend itself: a part of the challenge, or what is wrong with a reward.
    private static string Part(string value) => Texts.Find(value) ?? ReviewReasons.Section(value);

    /// <summary>True for a title that needs no message by status above it.</summary>
    public static bool SaysItAll(string? title) => title is not null && EmailCodes.ContainsKey(WithoutWait(title));

    /// <summary>True for a title that says no more than the message by status, such as "Not Found": the page leaves it out (D110).</summary>
    public static bool OnlyNamesTheStatus(string title, int status) =>
        title is ServerError or "One or more validation errors occurred." or "An error occurred while processing your request."
        || title == ReasonPhrases.GetReasonPhrase(status);

    /// <summary>The title without "Try again in 4 minutes." or "Try again later."</summary>
    public static string WithoutWait(string title)
    {
        var wait = Waits.Max(text => title.IndexOf(text, StringComparison.Ordinal));
        return wait > 0 ? title[..wait] : title;
    }
}
