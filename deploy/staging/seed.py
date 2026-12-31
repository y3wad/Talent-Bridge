#!/usr/bin/env python3
"""Test data for the staging site (D99) and for the real site while it is a showcase (D133), made through the API.
staging.sh and production.sh run it; it needs only Python itself.

    seed.py first-start     prints the settings that make the backend create the script's Admin on its first start
    seed.py seed            makes what is missing and writes the accounts file
    seed.py account         prints the email and password that the browser check signs in with
    seed.py forget          forgets what was made, but keeps the passwords that meet the standard (part of a reset)

Every person, organization and ID picture here is invented; no real address can end in .test.

test-data.json (chmod 600) keeps the passwords, the authenticator secret of the script's own Admin, and what was made
already, so a second run only adds what is missing. To add test data for a new page, add it to make_test_data(). Never
change an address below: the installed site has the accounts with these.
"""
import argparse
import base64
import hashlib
import hmac
import json
import os
import pathlib
import re
import secrets
import struct
import subprocess
import sys
import time
import urllib.error
import urllib.request
import uuid
from datetime import datetime, timedelta, timezone

HERE = pathlib.Path(__file__).resolve().parent

ADMIN = "admin@tb.test"
SCRIPT_ADMIN = "script@tb.test"
REPRESENTATIVE = "rep@company.test"
EVALUATOR = "evaluator@company.test"
LEAD = "lead@uni.test"
COLLEGE_REPRESENTATIVE = "college@uni.test"
UNIVERSITY_EVALUATOR = "evaluator@uni.test"
STUDENT_1 = "student1@uni.test"
STUDENT_2 = "student2@uni.test"
CHECK_STUDENT = "check@uni.test"
APPLICANT = "applicant@mail.test"

# For the accounts file: role, email, who it is.
FOR_TESTING = [
    ("Admin", ADMIN, "Yours: the script never signs in with it. Asks you to set up two-factor authentication."),
    ("Representative", REPRESENTATIVE, "Rania Example, Example Company. The company has asked Test University about a challenge and waits for the answer. The dashboard suggests two-factor authentication."),
    ("Evaluator", EVALUATOR, "Omar Sample, Example Company. Posted the two challenges for all students."),
    ("Representative", LEAD, "Layla Example, lead of Test University. One request of the company waits for an answer, another one was accepted."),
    ("Representative", COLLEGE_REPRESENTATIVE, "Yousef Sample, Test University, Information Technology only."),
    ("Evaluator", UNIVERSITY_EVALUATOR, "ريم تجربة, Test University, Information Technology."),
    ("Student", STUDENT_1, "Sara Example, Test University, Software Engineering."),
    ("Student", STUDENT_2, "آدم تجربة, Test University, Computer Science."),
    ("Applicant", APPLICANT, "Hana Saleh, Trial University. Her ID application waits for an Admin, so signing in shows its status."),
]
FOR_THE_SCRIPT = [
    ("Admin", SCRIPT_ADMIN, "Makes the test data. Only the script can make its authenticator codes."),
    ("Student", CHECK_STUDENT, "Signs in after every update, to check the site."),
]


class ApiError(Exception):
    pass


class Api:
    """The backend on this VM: through its port on 127.0.0.1, or at its container's own address."""

    def __init__(self, address, host):
        self.address, self.host = address.rstrip("/"), host

    def call(self, method, path, body=None, token=None, form=None):
        headers = {"Host": self.host, "Accept": "application/json"}
        data = None
        if token:
            headers["Authorization"] = f"Bearer {token}"
        if form is not None:
            data, headers["Content-Type"] = multipart(form)
        elif body is not None:
            data, headers["Content-Type"] = json.dumps(body).encode(), "application/json"
        for _ in range(3):
            request = urllib.request.Request(self.address + path, data=data, headers=headers, method=method)
            try:
                with urllib.request.urlopen(request, timeout=120) as answer:
                    text = answer.read()
                    return json.loads(text) if text else None
            except urllib.error.HTTPError as error:
                text = error.read().decode(errors="replace")
                if error.code != 429:
                    raise ApiError(f"{method} {path} answered {error.code}: {text[:600]}") from None
                wait = int(error.headers.get("Retry-After") or 60)
                print(f"The API's limit is reached; waiting {wait} seconds.", flush=True)
                time.sleep(wait + 1)
        raise ApiError(f"{method} {path} is still over the limit")

    def sign_in(self, email, password):
        return self.call("POST", "/api/auth/login", {"email": email, "password": password})


def multipart(form):
    boundary = uuid.uuid4().hex
    parts = []
    for name, value in form.items():
        if isinstance(value, pathlib.Path):
            head = f'name="{name}"; filename="{value.name}"\r\nContent-Type: image/png'
            content = value.read_bytes()
        else:
            head, content = f'name="{name}"', str(value).encode()
        parts.append(f"--{boundary}\r\nContent-Disposition: form-data; {head}\r\n\r\n".encode() + content + b"\r\n")
    return b"".join(parts) + f"--{boundary}--\r\n".encode(), f"multipart/form-data; boundary={boundary}"


def meets_the_standard(password):
    """The part of the backend's password standard (D129) that a random password can miss."""
    return all(any(map(kind, password)) for kind in (str.isupper, str.islower, str.isdigit))


class Notes:
    """test-data.json: passwords, the script's authenticator secret, and what was made already."""

    def __init__(self, path):
        self.path = path
        self.data = json.loads(path.read_text()) if path.exists() else {"passwords": {}, "made": {}}

    def save(self):
        new = self.path.with_suffix(".new")
        with open(os.open(new, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600), "w") as file:
            json.dump(self.data, file, indent=2)
        new.replace(self.path)

    def password(self, email):
        """A random password that is easy to type: no letters or digits that look alike, and no vowels, so no name is in it."""
        while email not in self.data["passwords"]:
            letters = "bcdfghjkmnpqrstvwxyzBCDFGHJKMNPQRSTVWXYZ23456789"
            password = "-".join("".join(secrets.choice(letters) for _ in range(5)) for _ in range(3))
            if meets_the_standard(password):
                self.data["passwords"][email] = password
                self.save()
        return self.data["passwords"][email]

    def renew_passwords(self, keep=()):
        """Forgets the passwords from before the password standard (D129): those accounts are about to be made again."""
        self.data["passwords"] = {email: password for email, password in self.data["passwords"].items()
                                  if email in keep or meets_the_standard(password)}
        self.save()

    def once(self, name, make):
        """Makes something once and remembers its ID, so an interrupted run goes on where it stopped."""
        if name not in self.data["made"]:
            self.data["made"][name] = make()
            self.save()
            print(f"Made: {name}", flush=True)
        return self.data["made"][name]


def authenticator_code(notes):
    """The next code of the script's Admin. A code works once, so it waits when this one was used already."""
    key = base64.b32decode(notes.data["authenticator"]["secret"])
    while (step := int(time.time()) // 30) <= notes.data["authenticator"]["last_step"]:
        time.sleep(1)
    notes.data["authenticator"]["last_step"] = step
    notes.save()
    digest = hmac.new(key, struct.pack(">Q", step), hashlib.sha1).digest()
    start = digest[-1] & 15
    return f"{(struct.unpack('>I', digest[start:start + 4])[0] & 0x7FFFFFFF) % 1_000_000:06d}"


def email_code(address):
    """The code in the newest email to an invented student. The backend writes those emails to a folder (D100)."""
    newest = 'cd /data/test-emails && file=$(grep -lxF -- "To: $1" *.txt | tail -1) && cat -- "$file"'
    text = subprocess.run(["docker", "compose", "exec", "-T", "backend", "sh", "-c", newest, "sh", address],
                          stdout=subprocess.PIPE, encoding="utf-8", check=True).stdout
    # Below the address and the subject: an address may have six digits too.
    return re.search(r"(?<!\d)\d{6}(?!\d)", text.partition("\n\n")[2]).group()


def email_proof(api, address, university):
    """Confirms the address like a student: asks for a code and gives it back."""
    sent = api.call("POST", "/api/auth/email-code", {"email": address, "universityId": university, "language": "ar"})
    confirmed = api.call("POST", "/api/auth/email-code/confirm", {"attemptId": sent["attemptId"], "code": email_code(address)})
    return confirmed["emailProof"]


def script_admin_token(api, notes):
    """Signs in as the script's Admin; the first time it sets up two-factor authentication."""
    answer = api.sign_in(SCRIPT_ADMIN, notes.password(SCRIPT_ADMIN))
    token = answer["twoFactorToken"]
    if answer["twoFactor"] == "SetupRequired":
        setup = api.call("POST", "/api/auth/2fa/setup", token=token)
        notes.data["authenticator"] = {"secret": setup["manualKey"].replace(" ", ""), "last_step": 0}
        notes.save()
        answer = api.call("POST", "/api/auth/2fa/confirm", {"code": authenticator_code(notes)}, token)
        return answer["tokens"]["accessToken"]
    return api.call("POST", "/api/auth/2fa/verify", {"code": authenticator_code(notes)}, token)["accessToken"]


def make_test_data(api, notes, real_domain):
    admin = None

    def as_admin(method, path, body=None):
        nonlocal admin
        admin = admin or script_admin_token(api, notes)  # only when there is something to make
        return api.call(method, path, body, admin)

    def token(email):
        answer = api.sign_in(email, notes.password(email))
        if not answer.get("accessToken"):
            raise ApiError(f"{email} has two-factor authentication now")
        return answer["accessToken"]

    def add(method, path, body):
        return lambda: as_admin(method, path, body)["id"]

    def major(college, name, category):
        def make():
            categories = {c["name"]: c["id"] for c in as_admin("GET", "/api/categories")}
            return as_admin("POST", f"/api/colleges/{college}/majors", {"name": name, "categoryId": categories[category]})["id"]
        return notes.once(f"major {name}", make)

    # ---- The Admin account of the person who tests ----
    notes.once("Admin account", add("POST", "/api/admin/staff", {
        "email": ADMIN, "password": notes.password(ADMIN), "name": "مدير الاختبار", "jobTitle": "Administrator"}))

    # ---- A partner university: its students register with their university email ----
    partner = notes.once("partner university", add("POST", "/api/organizations", {
        "name": "جامعة الاختبار - Test University", "type": "University", "city": "عمّان", "isPartner": True, "emailDomain": "uni.test"}))
    technology = notes.once("its college", add("POST", f"/api/universities/{partner}/colleges", {
        "name": "كلية تكنولوجيا المعلومات - Information Technology"}))
    software = major(technology, "هندسة البرمجيات - Software Engineering", "Software Engineering")
    computer = major(technology, "علم الحاسوب - Computer Science", "Computer Science")
    major(technology, "الأمن السيبراني - Cybersecurity", "Cybersecurity")
    # A second college, so that a student can be moved to a major of another college.
    engineering = notes.once("its second college", add("POST", f"/api/universities/{partner}/colleges", {
        "name": "كلية الهندسة - Engineering"}))
    major(engineering, "الهندسة المدنية - Civil Engineering", "Civil Engineering")
    for made, email, name, more in (("university's lead", LEAD, "Layla Example", {"isLead": True}),
                                    ("college representative", COLLEGE_REPRESENTATIVE, "Yousef Sample", {"collegeId": technology})):
        notes.once(made, add("POST", f"/api/organizations/{partner}/representatives", {
            "email": email, "password": notes.password(email), "name": name} | more))
    notes.once("university's evaluator", add("POST", f"/api/organizations/{partner}/evaluators", {
        "email": UNIVERSITY_EVALUATOR, "password": notes.password(UNIVERSITY_EVALUATOR), "name": "ريم تجربة", "collegeId": technology}))

    # ---- A university that is not a partner: its students apply with a picture of their student card ----
    other = notes.once("non-partner university", add("POST", "/api/organizations", {
        "name": "جامعة التجربة - Trial University", "type": "University", "city": "إربد", "isPartner": False, "emailDomain": None}))
    science = notes.once("the other university's college", add("POST", f"/api/universities/{other}/colleges", {
        "name": "كلية العلوم - Science"}))
    biology = major(science, "الأحياء - Biology", "Biology")
    major(science, "الكيمياء - Chemistry", "Chemistry")

    # ---- A partner university for the tester's own address, to try a registration with a real email ----
    if real_domain:
        real = notes.once(f"partner university for {real_domain}", add("POST", "/api/organizations", {
            "name": "جامعة البريد الحقيقي - Real Email University", "type": "University", "city": "عمّان", "isPartner": True,
            "emailDomain": real_domain}))
        sciences = notes.once("the real-email university's college", add("POST", f"/api/universities/{real}/colleges", {
            "name": "كلية تكنولوجيا المعلومات - Information Technology"}))
        major(sciences, "علم البيانات - Data Science", "Data Science and Artificial Intelligence")

    # ---- A company ----
    company = notes.once("company", add("POST", "/api/organizations", {
        "name": "شركة المثال - Example Company", "type": "Company", "city": "عمّان", "isPartner": False, "emailDomain": None}))
    notes.once("representative", add("POST", f"/api/organizations/{company}/representatives", {
        "email": REPRESENTATIVE, "password": notes.password(REPRESENTATIVE), "name": "Rania Example"}))
    notes.once("evaluator", add("POST", f"/api/organizations/{company}/evaluators", {
        "email": EVALUATOR, "password": notes.password(EVALUATOR), "name": "Omar Sample"}))

    # ---- Students ----
    def student(email, name, major_id):
        def register():
            api.call("POST", "/api/auth/register", {"email": email, "password": notes.password(email), "fullName": name,
                                                    "organizationId": partner, "majorId": major_id,
                                                    "emailProof": email_proof(api, email, partner)})
            return email
        notes.once(f"student {email}", register)

    student(STUDENT_1, "Sara Example", software)
    student(STUDENT_2, "آدم تجربة", computer)
    student(CHECK_STUDENT, "Update Check", computer)

    # The first student has finished the setup; the second one still gets the reminder on the dashboard.
    def set_up():
        own = token(STUDENT_1)
        api.call("PUT", "/api/students/me/skills", {"skills": ["Python", "SQL", "Data analysis"]}, own)
        api.call("POST", "/api/students/me/setup/finish", token=own)
        return STUDENT_1
    notes.once("skills of the first student", set_up)
    notes.once("ID application", lambda: api.call("POST", "/api/verifications", form={
        "Email": APPLICANT, "Password": notes.password(APPLICANT), "FullName": "Hana Saleh", "UniversityId": other,
        "EmailProof": email_proof(api, APPLICANT, other), "MajorId": biology, "Proof": HERE / "id-card.png"})["id"])

    # ---- Challenges, posted by the evaluator for all students, or by the representative for one university ----
    def challenge(text, days, university=None):
        def make():
            deadline = (datetime.now(timezone.utc) + timedelta(days=days)).replace(hour=20, minute=0, second=0, microsecond=0)
            audience = {"visibility": "University", "targetUniversityId": university} if university else {"visibility": "Public"}
            posted = api.call("POST", "/api/challenges", text | audience | {"deadline": deadline.isoformat()},
                              token(REPRESENTATIVE if university else EVALUATOR))
            # The AI service decides. When it didn't approve the challenge, the Admin does.
            if posted["status"] == "PendingReview":
                print("The text AI didn't check the challenge; the Admin opens it.")
                as_admin("PUT", f"/api/challenges/{posted['id']}/manual-review", {"approve": True})
            elif posted["status"] == "Blocked":
                print(f"The AI blocked the challenge ({posted['moderation']['qualityReasons']}); the Admin opens it.")
                as_admin("POST", f"/api/challenges/{posted['id']}/unblock")
            return posted["id"]
        return make

    notes.once("open challenge", challenge(BUS_CHALLENGE, days=90))
    closed = notes.once("challenge to evaluate", challenge(ENERGY_CHALLENGE, days=30))
    for email, team_name, link in ((STUDENT_1, "Team North", "https://example.com/energy-north"),
                                   (STUDENT_2, "فريق الجنوب", "https://example.org/energy-south")):
        team = notes.once(f"team of {email}", lambda: api.call(
            "POST", f"/api/challenges/{closed}/teams", {"name": team_name}, token(email))["id"])
        notes.once(f"submission of {email}", lambda: api.call(
            "POST", f"/api/challenges/{closed}/submissions", {"teamId": team, "solutionUrl": link}, token(email))["id"])
    # Closing it early starts the evaluation (D48).
    notes.once("close the challenge to evaluate", lambda: api.call(
        "POST", f"/api/challenges/{closed}/close", token=token(EVALUATOR))["id"])

    # ---- The company together with the partner university (D135): one request waits, the other one was accepted ----
    def accept():
        lead = token(LEAD)
        read = api.call("GET", f"/api/challenges/{together}", token=lead)
        return api.call("POST", f"/api/challenges/{together}/collaboration/accept", {"revision": read["revision"]}, lead)["request"]["challengeId"]

    try:
        notes.once("request to the university", challenge(FOOD_CHALLENGE, days=60, university=partner))
        together = notes.once("challenge with the university", challenge(PATHS_CHALLENGE, days=45, university=partner))
        notes.once("answer of the university", accept)
        teams = [notes.once(f"team of {email} with the university", lambda: api.call(
            "POST", f"/api/challenges/{together}/teams", {"name": name}, token(email))["id"])
            for email, name in ((STUDENT_1, "Team Compass"), (STUDENT_2, "فريق المنارة"))]
        notes.once("submission with the university", lambda: api.call(
            "POST", f"/api/challenges/{together}/submissions", {"teamId": teams[0], "solutionUrl": "https://example.com/campus-paths"}, token(STUDENT_1))["id"])
    except ApiError as problem:
        # On a site that has been in use, one of these accounts may have another password or two-factor authentication by now.
        print(f"The rest of the test data for the university was left out: {problem}", flush=True)


BUS_CHALLENGE = {
    "title": "تطبيق لمعرفة موعد وصول حافلات الجامعة",
    "description": (
        "ينتظر طلبة الجامعة الحافلات كل صباح من دون أن يعرفوا متى تصل أو كم مقعداً بقي فيها، فيصل كثير منهم متأخرين إلى "
        "محاضراتهم الأولى. ترسل كل حافلة موقعها كل عشر ثوانٍ إلى خادم الشركة، لكن أحداً لا يستفيد من هذه البيانات اليوم. "
        "نبحث عن تطبيق ويب يعرض موقع كل حافلة على الخريطة، ويقدّر وقت وصولها إلى كل موقف، وينبّه الطالب قبل وصول حافلته "
        "بخمس دقائق. سنوفر بيانات مسجّلة لثلاثة أسابيع من خمسة خطوط، مع وصف كامل لواجهة الخادم."),
    "goals": (
        "تقليل وقت انتظار الطلبة عند المواقف، ومساعدة قسم النقل على معرفة الخطوط التي تتأخر كثيراً وساعات الازدحام، "
        "وبناء نموذج يمكن تجربته في الفصل القادم على خطين حقيقيين."),
    "objectives": [
        "عرض مواقع الحافلات على الخريطة وتحديثها كل عشر ثوانٍ",
        "تقدير وقت الوصول إلى كل موقف بخطأ لا يزيد على دقيقتين",
        "إرسال تنبيه إلى الطالب قبل وصول حافلته بخمس دقائق"],
    "deliverables": [
        "نموذج يعمل على الويب مع شيفرته المصدرية",
        "تقرير قصير يشرح طريقة تقدير وقت الوصول ونتائج قياس دقتها"],
    "evaluationCriteria": [
        "دقة تقدير وقت الوصول على البيانات المسجّلة",
        "سهولة استخدام التطبيق على الهاتف",
        "وضوح الشيفرة والتوثيق"],
    "skills": ["C#", "JavaScript", "Maps"],
    "difficulty": "Intermediate",
    "estimatedHours": 60,
    "minTeamSize": 1,
    "maxTeamSize": 4,
}

ENERGY_CHALLENGE = {
    "title": "Find wasted electricity in office buildings",
    "description": (
        "Our company manages twelve office buildings, and every floor has a meter that records its electricity use every "
        "fifteen minutes. Nobody looks at these numbers until the monthly bill arrives, so lights and cooling that run all "
        "night go unnoticed for weeks. We want a tool that reads the meter files, learns what a normal day looks like for "
        "each floor, and shows the building manager where and when electricity is probably being wasted. We will give the "
        "teams one year of anonymous readings from three buildings and a list of the public holidays."),
    "goals": (
        "Help building managers notice waste within a day instead of a month, lower the electricity use at night by at "
        "least ten percent, and show which floors deserve a visit first."),
    "objectives": [
        "Import one year of meter readings from three buildings",
        "Learn the usual daily pattern of every floor",
        "Report unusual use within one day, with an estimate of its cost"],
    "deliverables": [
        "A working web dashboard with its source code",
        "A report of two pages about the method and its mistakes"],
    "evaluationCriteria": [
        "How many of the known waste events the tool finds",
        "How few false alarms it raises on normal days",
        "How quickly a building manager understands the dashboard"],
    "skills": ["Python", "SQL", "Data Analysis"],
    "difficulty": "Intermediate",
    "estimatedHours": 80,
    "minTeamSize": 1,
    "maxTeamSize": 3,
}


FOOD_CHALLENGE = {
    "title": "تقليل الطعام المهدور في مطاعم الجامعة",
    "description": (
        "تشغّل شركتنا ثلاثة مطاعم داخل الجامعة، وترمي في نهاية كل يوم وجبات كثيرة لم تُبَع، بينما تنفد وجبات أخرى قبل الظهر. "
        "يقرر الطهاة الكميات بالخبرة وحدها، ولا يعرفون كيف يتغير الطلب في أيام الامتحانات أو في الطقس الحار. لدينا سجل "
        "المبيعات لكل وجبة وساعة خلال سنتين، ومعه أوزان الطعام المهدور كل يوم. نريد أداة تقترح كمية كل وجبة لليوم التالي، "
        "وتوضح للطاهي سبب اقتراحها. سيزور الفريق المطاعم مرتين ويتحدث مع الطهاة."),
    "goals": (
        "خفض الطعام المهدور بمقدار الربع خلال فصل واحد من دون أن تنفد الوجبات مبكراً، ومساعدة الطهاة على فهم ما يغيّر الطلب "
        "بين يوم وآخر."),
    "objectives": [
        "توقع الطلب على كل وجبة لليوم التالي بحسب التقويم والطقس",
        "اقتراح كمية لكل مطعم مع شرح قصير لسبب الاقتراح",
        "قياس الكمية التي كانت ستُوفَّر لو استُخدمت الأداة في السنة الماضية"],
    "deliverables": [
        "أداة تعمل على الويب مع شيفرتها المصدرية",
        "تقرير من صفحتين عن طريقة التوقع وحدودها"],
    "evaluationCriteria": [
        "قرب التوقعات من المبيعات الفعلية في الأشهر الثلاثة الأخيرة",
        "سهولة فهم الاقتراحات لطاهٍ لا يعرف الإحصاء",
        "واقعية خطة التجربة في المطاعم"],
    "skills": ["Python", "Data Analysis", "Statistics"],
    "difficulty": "Intermediate",
    "estimatedHours": 70,
    "minTeamSize": 1,
    "maxTeamSize": 4,
}

PATHS_CHALLENGE = {
    "title": "Safer walking routes across the campus in the evening",
    "description": (
        "Many students leave the library and the laboratories after sunset and walk to the bus stops through paths that are "
        "badly lit or empty. The university has a list of its lamps with their positions, the times when buildings close, and "
        "the reports of the security office from the last three years. Our company wants to turn this into a simple map that "
        "suggests the best lit route to a gate or a bus stop, and that shows the university where one more lamp would help "
        "the most people. The team will walk the paths once with us in the evening and check the data."),
    "goals": (
        "Let every student find a well lit route within a few seconds, and give the university a short list of the places "
        "where better lighting helps the largest number of people."),
    "objectives": [
        "Combine the lamps, the opening times and the reports in one map",
        "Suggest a route that prefers bright paths and stays short",
        "Rank the ten places where another lamp would help most"],
    "deliverables": [
        "A web map that works on a phone, with its source code",
        "A list of ten places with the reasons for each"],
    "evaluationCriteria": [
        "How well the suggested routes match what we saw on the walk",
        "How quickly a new student finds a route on a phone",
        "How convincing the reasons for the ten places are"],
    "skills": ["JavaScript", "Maps", "Data Analysis"],
    "difficulty": "Beginner",
    "estimatedHours": 50,
    "minTeamSize": 1,
    "maxTeamSize": 4,
}


def write_accounts(path, notes, title, site, fingerprint, real_domain):
    def rows(accounts):
        for role, email, who in accounts:
            yield f"  {role:<15} {email:<26} {notes.password(email)}"
            yield f"  {'':<15} {who}"
            yield ""

    text = "\n".join([
        f"{title}: test accounts",
        "",
        f"Address: {site}",
        *(["The browser warns about the certificate, because it was made on this VM. Its SHA-256 fingerprint must be:",
           f"  {fingerprint}"] if fingerprint else []),
        "",
        "FOR TESTING (role, email, password)",
        "",
        *rows(FOR_TESTING),
        *([f"TO REGISTER WITH YOUR OWN EMAIL: choose the university 'Real Email University'. It takes addresses at {real_domain}.",
           "The code arrives there. The site sends at most 20 codes in 24 hours.", ""] if real_domain else []),
        "FOR THE SCRIPT (leave these as they are)",
        "",
        *rows(FOR_THE_SCRIPT),
        "A reset makes all of them again, except the Admin accounts, which stay as they are. The passwords stay the same;",
        "only those from before the password standard (a capital letter, a small letter and a number) are replaced.",
        "",
    ])
    with open(os.open(path, os.O_WRONLY | os.O_CREAT | os.O_TRUNC, 0o600), "w", encoding="utf-8") as file:
        file.write(text)
    os.chmod(path, 0o600)


def main():
    options = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    options.add_argument("command", choices=["first-start", "seed", "account", "forget"])
    options.add_argument("--notes", type=pathlib.Path, required=True, help="test-data.json")
    options.add_argument("--api", help="the backend's address on this VM")
    options.add_argument("--host", help="the API's public host name")
    options.add_argument("--accounts", type=pathlib.Path, help="the accounts file to write")
    options.add_argument("--site", help="the website's address, for the accounts file")
    options.add_argument("--title", default="TalentBridge staging site", help="the accounts file's title")
    options.add_argument("--fingerprint", help="the certificate's fingerprint, for the accounts file; none for a certificate that browsers accept")
    options.add_argument("--real-domain", help="the email domain of the partner university for real addresses, or empty")
    given = options.parse_args()
    notes = Notes(given.notes)

    if given.command == "first-start":
        notes.renew_passwords()
        print(f"SEED_ADMIN_EMAIL={SCRIPT_ADMIN}\nSEED_ADMIN_PASSWORD={notes.password(SCRIPT_ADMIN)}\nSEED_ADMIN_NAME=Test data script")
    elif given.command == "account":
        if f"student {CHECK_STUDENT}" not in notes.data["made"]:
            sys.exit(f"seed.py: {CHECK_STUDENT} was not made on this site, so the check cannot sign in.")
        print(CHECK_STUDENT, notes.password(CHECK_STUDENT))
    elif given.command == "forget":
        kept = {name: made for name, made in notes.data["made"].items() if name == "Admin account"}
        notes.data["made"] = kept
        notes.renew_passwords(keep=(ADMIN, SCRIPT_ADMIN))
    else:
        make_test_data(Api(given.api, given.host), notes, given.real_domain)
        write_accounts(given.accounts, notes, given.title, given.site, given.fingerprint, given.real_domain)
        print("The test data is complete.")


if __name__ == "__main__":
    try:
        main()
    except (ApiError, OSError, subprocess.CalledProcessError) as problem:
        sys.exit(f"seed.py: {problem}")
