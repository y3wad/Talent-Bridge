using Microsoft.EntityFrameworkCore;
using backend.Models;

namespace backend.Data;

/// <summary>
/// EF Core model for TalentBridge. Mirrors DATABASE_V2.md and DOMAIN_MODEL_V2.md.
/// Delete rules: link tables cascade from their owner; every other relationship is Restrict.
/// ON UPDATE CASCADE for email foreign keys is added in the migration SQL (EF Core cannot set it).
/// </summary>
public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    // Table names come from these DbSet names (plural PascalCase).
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<AccountPicture> AccountPictures => Set<AccountPicture>();
    public DbSet<Admin> Admins => Set<Admin>();
    public DbSet<Organization> Organizations => Set<Organization>();
    public DbSet<College> Colleges => Set<College>();
    public DbSet<Major> Majors => Set<Major>();
    public DbSet<MajorTransfer> MajorTransfers => Set<MajorTransfer>();
    public DbSet<Representative> Representatives => Set<Representative>();
    public DbSet<Evaluator> Evaluators => Set<Evaluator>();
    public DbSet<Student> Students => Set<Student>();
    public DbSet<StudentVerification> StudentVerifications => Set<StudentVerification>();
    public DbSet<Skill> Skills => Set<Skill>();
    public DbSet<StudentSkill> StudentSkills => Set<StudentSkill>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Challenge> Challenges => Set<Challenge>();
    public DbSet<ChallengeCategory> ChallengeCategories => Set<ChallengeCategory>();
    public DbSet<ChallengeSkill> ChallengeSkills => Set<ChallengeSkill>();
    public DbSet<Collaboration> Collaborations => Set<Collaboration>();
    public DbSet<Team> Teams => Set<Team>();
    public DbSet<TeamMember> TeamMembers => Set<TeamMember>();
    public DbSet<TeamInvitation> TeamInvitations => Set<TeamInvitation>();
    public DbSet<Submission> Submissions => Set<Submission>();
    public DbSet<SubmissionMember> SubmissionMembers => Set<SubmissionMember>();
    public DbSet<Evaluation> Evaluations => Set<Evaluation>();
    public DbSet<Reward> Rewards => Set<Reward>();
    public DbSet<JobOffer> JobOffers => Set<JobOffer>();
    public DbSet<JobOfferRecipient> JobOfferRecipients => Set<JobOfferRecipient>();
    public DbSet<SupportThread> SupportThreads => Set<SupportThread>();
    public DbSet<SupportMessage> SupportMessages => Set<SupportMessage>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();
    public DbSet<EmailConfirmation> EmailConfirmations => Set<EmailConfirmation>();
    public DbSet<OutgoingEmail> OutgoingEmails => Set<OutgoingEmail>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<TwoFactorRecoveryCode> TwoFactorRecoveryCodes => Set<TwoFactorRecoveryCode>();
    public DbSet<TwoFactorEvent> TwoFactorEvents => Set<TwoFactorEvent>();
    public DbSet<TwoFactorReset> TwoFactorResets => Set<TwoFactorReset>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Every enum is stored as text, same as HasConversion<string>() on each property.
        configurationBuilder.Properties<AccountRole>().HaveConversion<string>();
        configurationBuilder.Properties<EmailCodePurpose>().HaveConversion<string>();
        configurationBuilder.Properties<OutgoingEmailKind>().HaveConversion<string>();
        configurationBuilder.Properties<NotificationKind>().HaveConversion<string>();
        configurationBuilder.Properties<OrganizationType>().HaveConversion<string>();
        configurationBuilder.Properties<VerificationMethod>().HaveConversion<string>();
        configurationBuilder.Properties<VerificationStatus>().HaveConversion<string>();
        configurationBuilder.Properties<ChallengeVisibility>().HaveConversion<string>();
        configurationBuilder.Properties<ChallengeStatus>().HaveConversion<string>();
        configurationBuilder.Properties<ChallengeDifficulty>().HaveConversion<string>();
        configurationBuilder.Properties<CollaborationStatus>().HaveConversion<string>();
        configurationBuilder.Properties<MemberRole>().HaveConversion<string>();
        configurationBuilder.Properties<TeamInvitationStatus>().HaveConversion<string>();
        configurationBuilder.Properties<SubmissionStatus>().HaveConversion<string>();
        configurationBuilder.Properties<RepresentationStatus>().HaveConversion<string>();
        configurationBuilder.Properties<RewardType>().HaveConversion<string>();
        configurationBuilder.Properties<JobOfferStatus>().HaveConversion<string>();
        configurationBuilder.Properties<SupportThreadStatus>().HaveConversion<string>();
        configurationBuilder.Properties<MajorTransferStatus>().HaveConversion<string>();
        configurationBuilder.Properties<TwoFactorEventKind>().HaveConversion<string>();
        configurationBuilder.Properties<PictureKind>().HaveConversion<string>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        // ---------- Accounts (PK = Email) ----------
        modelBuilder.Entity<Account>(e =>
        {
            e.HasKey(a => a.Email);
            e.Ignore(a => a.TwoFactorEnabled);
            // Closed accounts (D130): nobody signs in with one, and a deleted one is in no list either.
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Accounts_ArchivedIsInactive", "\"ArchivedAt\" IS NULL OR NOT \"IsActive\"");
                t.HasCheckConstraint("CK_Accounts_DeletedIsArchived", "\"DeletedAt\" IS NULL OR \"ArchivedAt\" IS NOT NULL");
            });
        });

        // ---------- Two-factor authentication (D86): hashed recovery codes and the event record ----------
        modelBuilder.Entity<TwoFactorRecoveryCode>(e =>
        {
            e.HasKey(c => c.Id);
            e.HasIndex(c => c.AccountEmail);
            e.Property(c => c.CodeHash).HasMaxLength(64);
            e.HasOne(c => c.Account).WithMany().HasForeignKey(c => c.AccountEmail).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<TwoFactorEvent>(e =>
        {
            e.HasKey(v => v.Id);
            e.HasIndex(v => new { v.AccountEmail, v.At });
            e.Property(v => v.ByAdminEmail).HasMaxLength(256);
            e.HasOne(v => v.Account).WithMany().HasForeignKey(v => v.AccountEmail).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<TwoFactorReset>(e =>
        {
            e.HasKey(r => r.Id);
            e.Property(r => r.CancelTokenHash).HasMaxLength(64);
            e.HasIndex(r => r.CancelTokenHash).IsUnique();
            // At most one per account waits for its time.
            e.HasIndex(r => r.AccountEmail).IsUnique().HasFilter("\"CancelledAt\" IS NULL AND \"DoneAt\" IS NULL").HasDatabaseName("IX_TwoFactorResets_Waiting");
            e.HasOne(r => r.Account).WithMany().HasForeignKey(r => r.AccountEmail).OnDelete(DeleteBehavior.Cascade);
        });

        // ---------- EmailConfirmations (D100, D103, D108): codes sent to an address, kept 24 hours; most have no account yet ----------
        modelBuilder.Entity<EmailConfirmation>(e =>
        {
            e.HasKey(c => c.Id);
            e.Property(c => c.Id).ValueGeneratedNever();
            e.Property(c => c.Email).HasMaxLength(256);
            e.Property(c => c.CodeHash).HasMaxLength(64);
            e.Property(c => c.Purpose).HasMaxLength(20);
            e.HasIndex(c => new { c.Email, c.CreatedAt });
            e.HasIndex(c => c.CreatedAt);
        });

        // ---------- OutgoingEmails (D104): emails that may wait for their turn ----------
        modelBuilder.Entity<OutgoingEmail>(e =>
        {
            e.HasKey(m => m.Id);
            e.Property(m => m.Kind).HasMaxLength(30);
            e.Property(m => m.Email).HasMaxLength(256);
            e.Property(m => m.Language).HasMaxLength(2);
        });

        // ---------- Notifications (D104): deleted with their account, and after 90 days ----------
        modelBuilder.Entity<Notification>(e =>
        {
            e.HasKey(n => n.Id);
            e.Property(n => n.Kind).HasMaxLength(30);
            e.Property(n => n.TargetId).HasMaxLength(36);
            e.HasIndex(n => new { n.AccountEmail, n.Id });
            e.HasIndex(n => n.AccountEmail).HasFilter("\"ReadAt\" IS NULL").HasDatabaseName("IX_Notifications_Unread");
            e.HasOne(n => n.Account).WithMany().HasForeignKey(n => n.AccountEmail).OnDelete(DeleteBehavior.Cascade);
        });

        // ---------- AccountPictures (D124): at most one photo and one background per account; the images are files ----------
        modelBuilder.Entity<AccountPicture>(e =>
        {
            e.HasKey(p => p.Id);
            e.Property(p => p.Kind).HasMaxLength(20);
            e.Property(p => p.Name).HasMaxLength(32);
            e.HasIndex(p => new { p.AccountEmail, p.Kind }).IsUnique();
            e.HasIndex(p => p.Name).IsUnique();
            e.HasOne(p => p.Account).WithMany().HasForeignKey(p => p.AccountEmail).OnDelete(DeleteBehavior.Cascade);
        });

        // ---------- RefreshTokens (hashed, rotated; deleted with their account) ----------
        modelBuilder.Entity<RefreshToken>(e =>
        {
            e.HasKey(t => t.Id);
            e.HasIndex(t => t.TokenHash).IsUnique();
            e.HasIndex(t => t.AccountEmail);
            e.HasOne(t => t.Account)
             .WithMany()
             .HasForeignKey(t => t.AccountEmail)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(t => t.ReplacedByToken)
             .WithMany()
             .HasForeignKey(t => t.ReplacedByTokenId)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.SetNull);
        });

        // ---------- Admins (profile of an Admin account) ----------
        modelBuilder.Entity<Admin>(e =>
        {
            e.HasKey(a => a.Id);
            e.HasIndex(a => a.Email).IsUnique();
            e.HasOne(a => a.Account)
             .WithOne(acc => acc.Admin)
             .HasForeignKey<Admin>(a => a.Email)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- Organizations ----------
        modelBuilder.Entity<Organization>(e =>
        {
            e.HasKey(o => o.Id);
            e.ToTable(t =>
            {
                // Only a university can be a partner, and a partner needs an email domain.
                t.HasCheckConstraint("CK_Organizations_PartnerIsUniversity",
                    "NOT \"IsPartner\" OR \"Type\" = 'University'");
                t.HasCheckConstraint("CK_Organizations_PartnerHasEmailDomain",
                    "NOT \"IsPartner\" OR \"EmailDomain\" IS NOT NULL");
            });
        });

        // ---------- Representatives ----------
        modelBuilder.Entity<Representative>(e =>
        {
            e.HasKey(r => r.Id);
            e.HasIndex(r => r.Email).IsUnique();
            e.HasOne(r => r.Organization)
             .WithMany(o => o.Representatives)
             .HasForeignKey(r => r.OrganizationId)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(r => r.Account)
             .WithOne(acc => acc.Representative)
             .HasForeignKey<Representative>(r => r.Email)
             .OnDelete(DeleteBehavior.Restrict);

            // A university's representatives: one lead for the whole university, the others each in one college (D55).
            e.HasOne(r => r.College)
             .WithMany(c => c.Representatives)
             .HasForeignKey(r => r.CollegeId)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(r => r.OrganizationId, "IX_Representatives_OrganizationId");
            e.HasIndex(r => r.OrganizationId, "IX_Representatives_OneLeadPerOrganization")
             .IsUnique()
             .HasFilter("\"IsLead\"");
            e.ToTable(t => t.HasCheckConstraint("CK_Representatives_LeadHasNoCollege",
                "NOT \"IsLead\" OR \"CollegeId\" IS NULL"));
        });

        // ---------- Colleges and majors (D55) ----------
        // Names are unique ignoring case: colleges within their university, majors within their college. These are
        // expression indexes on lower("Name"), created in the UniversityColleges migration's SQL.
        modelBuilder.Entity<College>(e =>
        {
            e.HasKey(c => c.Id);
            e.Property(c => c.Name).HasMaxLength(College.MaxNameLength);
            e.HasOne(c => c.University)
             .WithMany(o => o.Colleges)
             .HasForeignKey(c => c.UniversityId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<Major>(e =>
        {
            e.HasKey(m => m.Id);
            e.Property(m => m.Name).HasMaxLength(Major.MaxNameLength);
            e.HasOne(m => m.College)
             .WithMany(c => c.Majors)
             .HasForeignKey(m => m.CollegeId)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(m => m.Category)
             .WithMany()
             .HasForeignKey(m => m.CategoryId)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.SetNull);
        });

        // ---------- MajorTransfers (D56) ----------
        // The email keys update through migration SQL (D24).
        modelBuilder.Entity<MajorTransfer>(e =>
        {
            e.HasKey(t => t.Id);
            e.Property(t => t.Note).HasMaxLength(MajorTransfer.MaxNoteLength);
            e.Property(t => t.DecisionNote).HasMaxLength(MajorTransfer.MaxNoteLength);
            // At most one pending request per student.
            e.HasIndex(t => t.StudentEmail)
             .IsUnique()
             .HasFilter("\"Status\" = 'Pending'")
             .HasDatabaseName("IX_MajorTransfers_StudentEmail_Pending");
            e.ToTable(t => t.HasCheckConstraint("CK_MajorTransfers_DifferentMajors", "\"FromMajorId\" <> \"ToMajorId\""));
            e.HasOne(t => t.Student)
             .WithMany()
             .HasForeignKey(t => t.StudentEmail)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(t => t.FromMajor)
             .WithMany()
             .HasForeignKey(t => t.FromMajorId)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(t => t.ToMajor)
             .WithMany()
             .HasForeignKey(t => t.ToMajorId)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(t => t.RequestedBy)
             .WithMany()
             .HasForeignKey(t => t.RequestedByEmail)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(t => t.DecidedBy)
             .WithMany()
             .HasForeignKey(t => t.DecidedByEmail)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- Evaluators ----------
        modelBuilder.Entity<Evaluator>(e =>
        {
            e.HasKey(ev => ev.Id);
            e.HasIndex(ev => ev.Email).IsUnique();
            e.HasOne(ev => ev.Organization)
             .WithMany(o => o.Evaluators)
             .HasForeignKey(ev => ev.OrganizationId)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(ev => ev.Account)
             .WithOne(acc => acc.Evaluator)
             .HasForeignKey<Evaluator>(ev => ev.Email)
             .OnDelete(DeleteBehavior.Restrict);
            // A university evaluator works for one of its colleges (D64)
            e.HasOne(ev => ev.College)
             .WithMany(c => c.Evaluators)
             .HasForeignKey(ev => ev.CollegeId)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- Students (PK = Email, shared with Accounts) ----------
        modelBuilder.Entity<Student>(e =>
        {
            e.HasKey(s => s.Email);
            e.HasOne(s => s.Account)
             .WithOne(acc => acc.Student)
             .HasForeignKey<Student>(s => s.Email)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(s => s.University)
             .WithMany(o => o.Students)
             .HasForeignKey(s => s.OrganizationId)
             .OnDelete(DeleteBehavior.Restrict);
            // The major, from the university's list; its college is the student's college (D55).
            e.HasOne(s => s.Major)
             .WithMany(m => m.Students)
             .HasForeignKey(s => s.MajorId)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- StudentVerifications (history and pending applications) ----------
        modelBuilder.Entity<StudentVerification>(e =>
        {
            e.HasKey(v => v.Id);
            e.Property(v => v.Language).HasMaxLength(2);

            // Email is a plain column (no account exists before approval).
            // At most one Pending application per email.
            e.HasIndex(v => v.Email)
             .IsUnique()
             .HasFilter("\"Status\" = 'Pending'")
             .HasDatabaseName("IX_StudentVerifications_Email_Pending");

            e.HasOne(v => v.University)
             .WithMany()
             .HasForeignKey(v => v.OrganizationId)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);
            // The major picked in an ID application; the Admin checks it against the ID image (D56).
            e.HasOne(v => v.Major)
             .WithMany()
             .HasForeignKey(v => v.MajorId)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);
            e.HasOne(v => v.ReviewedBy)
             .WithMany(a => a.ReviewedVerifications)
             .HasForeignKey(v => v.ReviewedByAdminId)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);

            // D53: every application names a university (from the list or typed); an ID proof application has an
            // image; a pending one keeps the password hash; a rejection always has a note for the applicant.
            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_StudentVerifications_University",
                    "\"OrganizationId\" IS NOT NULL OR \"NewUniversityName\" IS NOT NULL");
                t.HasCheckConstraint("CK_StudentVerifications_ProofForIdRoute",
                    "\"Method\" <> 'StudentIdProof' OR \"ProofReference\" IS NOT NULL");
                t.HasCheckConstraint("CK_StudentVerifications_PendingHasPassword",
                    "\"Status\" <> 'Pending' OR \"PasswordHash\" IS NOT NULL");
                t.HasCheckConstraint("CK_StudentVerifications_RejectionHasNote",
                    "\"Status\" <> 'Rejected' OR \"ReviewNote\" IS NOT NULL");
            });
        });

        // ---------- Skills and StudentSkills ----------
        modelBuilder.Entity<Skill>(e =>
        {
            e.HasKey(s => s.Id);
            e.HasIndex(s => s.Name).IsUnique();
        });

        modelBuilder.Entity<StudentSkill>(e =>
        {
            e.HasKey(ss => new { ss.StudentEmail, ss.SkillId });
            e.HasOne(ss => ss.Student)
             .WithMany(s => s.Skills)
             .HasForeignKey(ss => ss.StudentEmail)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(ss => ss.Skill)
             .WithMany()
             .HasForeignKey(ss => ss.SkillId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- Categories ----------
        modelBuilder.Entity<Category>(e =>
        {
            e.HasKey(c => c.Id);
            e.HasIndex(c => c.Name).IsUnique();
        });

        // ---------- Challenges (PK = Guid, app-generated) ----------
        modelBuilder.Entity<Challenge>(e =>
        {
            e.HasKey(c => c.Id);
            e.Property(c => c.Id).ValueGeneratedNever();

            // Organization.PostedChallenges <-> Challenge.PostedByOrganization (required)
            e.HasOne(c => c.PostedByOrganization)
             .WithMany(o => o.PostedChallenges)
             .HasForeignKey(c => c.PostedByOrganizationId)
             .IsRequired()
             .OnDelete(DeleteBehavior.Restrict);

            // Representative or evaluator who posted it
            e.HasOne(c => c.PostedBy)
             .WithMany()
             .HasForeignKey(c => c.PostedByEmail)
             .IsRequired()
             .OnDelete(DeleteBehavior.Restrict);

            // A university's challenge belongs to one of its colleges (D64)
            e.HasOne(c => c.College)
             .WithMany(col => col.Challenges)
             .HasForeignKey(c => c.CollegeId)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);

            // Organization.TargetedChallenges <-> Challenge.TargetUniversity (optional)
            e.HasOne(c => c.TargetUniversity)
             .WithMany(o => o.TargetedChallenges)
             .HasForeignKey(c => c.TargetUniversityId)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);

            // Team.CompletedChallenges <-> Challenge.CompletedByTeam (optional). Composite key so the winning team
            // is one formed for this challenge (D46); not checked while CompletedByTeamId is null.
            e.HasOne(c => c.CompletedByTeam)
             .WithMany(t => t.CompletedChallenges)
             .HasForeignKey(c => new { c.CompletedByTeamId, c.Id })
             .HasPrincipalKey(t => new { t.Id, t.ChallengeId })
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);

            // Admin who unblocked or manually checked it (optional)
            e.HasOne(c => c.ModeratedBy)
             .WithMany()
             .HasForeignKey(c => c.ModeratedByAdminId)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);

            e.Ignore(c => c.CurrentCollaboration); // one of Collaborations
            e.Property(c => c.Revision).HasDefaultValue(1);

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Challenges_TargetMatchesVisibility",
                    "(\"Visibility\" = 'University') = (\"TargetUniversityId\" IS NOT NULL)");
                // Optional team size: at least 1, and the maximum is not below the minimum (D41).
                t.HasCheckConstraint("CK_Challenges_TeamSize",
                    "(\"MinTeamSize\" IS NULL OR \"MinTeamSize\" >= 1) AND " +
                    "(\"MaxTeamSize\" IS NULL OR \"MaxTeamSize\" >= COALESCE(\"MinTeamSize\", 1))");
                t.HasCheckConstraint("CK_Challenges_EstimatedHours",
                    "\"EstimatedHours\" IS NULL OR \"EstimatedHours\" > 0");
            });
        });

        // ---------- Collaborations: a company's requests to universities (D135) ----------
        modelBuilder.Entity<Collaboration>(e =>
        {
            e.HasOne(c => c.Challenge)
             .WithMany(c => c.Collaborations)
             .HasForeignKey(c => c.ChallengeId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(c => c.University)
             .WithMany(o => o.Collaborations)
             .HasForeignKey(c => c.UniversityId)
             .OnDelete(DeleteBehavior.Restrict);
            // The lead representative or the Admin who answered
            e.HasOne(c => c.DecidedBy)
             .WithMany()
             .HasForeignKey(c => c.DecidedByEmail)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);

            // At most one request per challenge is pending or accepted.
            e.HasIndex(c => c.ChallengeId)
             .IsUnique()
             .HasFilter("\"Status\" IN ('Pending', 'Accepted')")
             .HasDatabaseName("IX_Collaborations_OneLivePerChallenge");
            e.HasIndex(c => new { c.ChallengeId, c.UniversityId });
            e.HasIndex(c => new { c.UniversityId, c.Status });

            e.ToTable(t =>
            {
                t.HasCheckConstraint("CK_Collaborations_Decision",
                    "(\"Status\" IN ('Accepted', 'Declined', 'Ended')) = (\"DecidedByEmail\" IS NOT NULL) AND " +
                    "(\"DecidedByEmail\" IS NULL) = (\"DecidedAt\" IS NULL) AND " +
                    "(\"Status\" = 'Declined') = (\"DeclineReason\" IS NOT NULL)");
                t.HasCheckConstraint("CK_Collaborations_End",
                    "(\"Status\" IN ('Cancelled', 'Ended')) = (\"EndedAt\" IS NOT NULL)");
            });
        });

        modelBuilder.Entity<ChallengeCategory>(e =>
        {
            e.HasKey(cc => new { cc.ChallengeId, cc.CategoryId });
            e.HasOne(cc => cc.Challenge)
             .WithMany(c => c.Categories)
             .HasForeignKey(cc => cc.ChallengeId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(cc => cc.Category)
             .WithMany(c => c.Challenges)
             .HasForeignKey(cc => cc.CategoryId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<ChallengeSkill>(e =>
        {
            e.HasKey(cs => new { cs.ChallengeId, cs.SkillId });
            e.HasOne(cs => cs.Challenge)
             .WithMany(c => c.RequiredSkills)
             .HasForeignKey(cs => cs.ChallengeId)
             .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(cs => cs.Skill)
             .WithMany()
             .HasForeignKey(cs => cs.SkillId)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- Teams (aggregate root, PK = Guid, app-generated) ----------
        modelBuilder.Entity<Team>(e =>
        {
            e.HasKey(t => t.Id);
            e.Property(t => t.Id).ValueGeneratedNever();

            // (Id, ChallengeId) is the target of the members' and the submission's composite foreign keys (D46),
            // so their copy of the challenge always matches the team's.
            e.HasAlternateKey(t => new { t.Id, t.ChallengeId });

            // A team belongs to one challenge (D46).
            e.HasOne(t => t.Challenge)
             .WithMany(c => c.Teams)
             .HasForeignKey(t => t.ChallengeId)
             .OnDelete(DeleteBehavior.Restrict);

            // Representative who decided the representation request (D47).
            e.HasOne(t => t.RepresentationDecidedBy)
             .WithMany()
             .HasForeignKey(t => t.RepresentationDecidedByEmail)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);

            e.ToTable(t =>
            {
                // University and request time are set exactly when there is a request; the decision fields
                // exactly when it was approved or declined (D47).
                t.HasCheckConstraint("CK_Teams_Representation",
                    "(\"RepresentationStatus\" IS NULL) = (\"UniversityId\" IS NULL) AND " +
                    "(\"RepresentationStatus\" IS NULL) = (\"RepresentationRequestedAt\" IS NULL) AND " +
                    "COALESCE(\"RepresentationStatus\" IN ('Approved', 'Declined'), FALSE) = (\"RepresentationDecidedByEmail\" IS NOT NULL) AND " +
                    "(\"RepresentationDecidedByEmail\" IS NULL) = (\"RepresentationDecidedAt\" IS NULL)");
            });

            e.HasIndex(t => new { t.UniversityId, t.RepresentationStatus });

            e.HasOne(t => t.Creator)
             .WithMany(s => s.CreatedTeams)
             .HasForeignKey(t => t.CreatedByEmail)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(t => t.University)
             .WithMany(o => o.Teams)
             .HasForeignKey(t => t.UniversityId)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);

            // Members live in the private _members field; deleted together with the team.
            // Composite key so a member's ChallengeId always equals the team's (D46).
            e.HasMany(t => t.Members)
             .WithOne(m => m.Team)
             .HasForeignKey(m => new { m.TeamId, m.ChallengeId })
             .HasPrincipalKey(t => new { t.Id, t.ChallengeId })
             .OnDelete(DeleteBehavior.Cascade);

            e.Navigation(t => t.Members)
             .HasField("_members")
             .UsePropertyAccessMode(PropertyAccessMode.Field);

            // Invitations live in the private _invitations field; deleted together with the team (D42).
            e.HasMany(t => t.Invitations)
             .WithOne(i => i.Team)
             .HasForeignKey(i => i.TeamId)
             .OnDelete(DeleteBehavior.Cascade);

            e.Navigation(t => t.Invitations)
             .HasField("_invitations")
             .UsePropertyAccessMode(PropertyAccessMode.Field);
        });

        // ---------- TeamInvitations (D42) ----------
        modelBuilder.Entity<TeamInvitation>(e =>
        {
            e.HasKey(i => i.Id);

            e.HasOne(i => i.Student)
             .WithMany()
             .HasForeignKey(i => i.StudentEmail)
             .OnDelete(DeleteBehavior.Restrict);

            // At most one pending invitation per team and student.
            e.HasIndex(i => new { i.TeamId, i.StudentEmail })
             .IsUnique()
             .HasFilter("\"Status\" = 'Pending'")
             .HasDatabaseName("IX_TeamInvitations_TeamId_StudentEmail_Pending");

            e.HasIndex(i => new { i.StudentEmail, i.Status });
        });

        // ---------- TeamMembers (composite PK) ----------
        modelBuilder.Entity<TeamMember>(e =>
        {
            e.HasKey(tm => new { tm.TeamId, tm.StudentEmail });

            e.HasOne(tm => tm.Student)
             .WithMany(s => s.TeamMemberships)
             .HasForeignKey(tm => tm.StudentEmail)
             .OnDelete(DeleteBehavior.Restrict);

            // A student is in at most one team per challenge (D46).
            e.HasIndex(tm => new { tm.ChallengeId, tm.StudentEmail }).IsUnique();
        });

        // ---------- Submissions ----------
        modelBuilder.Entity<Submission>(e =>
        {
            e.HasKey(s => s.Id);

            e.HasOne(s => s.Challenge)
             .WithMany(c => c.Submissions)
             .HasForeignKey(s => s.ChallengeId)
             .OnDelete(DeleteBehavior.Restrict);

            // Composite key so the submission's challenge is the one the team was formed for (D46).
            e.HasOne(s => s.Team)
             .WithMany(t => t.Submissions)
             .HasForeignKey(s => new { s.TeamId, s.ChallengeId })
             .HasPrincipalKey(t => new { t.Id, t.ChallengeId })
             .OnDelete(DeleteBehavior.Restrict);

            // One submission per team (D43, D46).
            e.HasIndex(s => s.TeamId).IsUnique();
            e.HasIndex(s => s.ChallengeId);
        });

        // ---------- SubmissionMembers (D46: the team's members when it submitted) ----------
        modelBuilder.Entity<SubmissionMember>(e =>
        {
            e.HasKey(sm => new { sm.SubmissionId, sm.StudentEmail });

            e.HasOne(sm => sm.Submission)
             .WithMany(s => s.Members)
             .HasForeignKey(sm => sm.SubmissionId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(sm => sm.Student)
             .WithMany()
             .HasForeignKey(sm => sm.StudentEmail)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasIndex(sm => sm.StudentEmail);
        });

        // ---------- Evaluations ----------
        modelBuilder.Entity<Evaluation>(e =>
        {
            e.HasKey(ev => ev.Id);

            e.HasOne(ev => ev.Submission)
             .WithMany(s => s.Evaluations)
             .HasForeignKey(ev => ev.SubmissionId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(ev => ev.Evaluator)
             .WithMany(x => x.Evaluations)
             .HasForeignKey(ev => ev.EvaluatorId)
             .OnDelete(DeleteBehavior.Restrict);

            // One evaluation per evaluator and submission; the score is 0 to 100 (D48).
            e.HasIndex(ev => new { ev.SubmissionId, ev.EvaluatorId }).IsUnique();
            e.ToTable(t => t.HasCheckConstraint("CK_Evaluations_Score",
                $"\"Score\" BETWEEN {Evaluation.MinScore} AND {Evaluation.MaxScore}"));
        });

        // ---------- Rewards (1 : many with Submission; deletion only by Admin override) ----------
        modelBuilder.Entity<Reward>(e =>
        {
            e.HasKey(r => r.Id);
            e.Property(r => r.Amount).HasPrecision(10, 2);

            e.HasOne(r => r.Submission)
             .WithMany(s => s.Rewards)
             .HasForeignKey(r => r.SubmissionId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(r => r.GrantedBy)
             .WithMany(ev => ev.GrantedRewards)
             .HasForeignKey(r => r.GrantedByEvaluatorId)
             .OnDelete(DeleteBehavior.Restrict);

            // The Admin who last changed the reward (D52).
            e.HasOne(r => r.UpdatedBy)
             .WithMany()
             .HasForeignKey(r => r.UpdatedByAdminId)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);

            // Both set or both empty: an Admin change records who and when.
            e.ToTable(t => t.HasCheckConstraint("CK_Rewards_UpdateRecorded",
                "(\"UpdatedAt\" IS NULL) = (\"UpdatedByAdminId\" IS NULL)"));

            // Cash needs a positive amount, Prize may have one, Certificate and Internship have none (D50).
            e.ToTable(t => t.HasCheckConstraint("CK_Rewards_Amount",
                "(\"RewardType\" = 'Cash' AND \"Amount\" > 0) OR " +
                "(\"RewardType\" = 'Prize' AND (\"Amount\" IS NULL OR \"Amount\" > 0)) OR " +
                "(\"RewardType\" IN ('Certificate', 'Internship') AND \"Amount\" IS NULL)"));
        });

        // ---------- JobOffers ----------
        modelBuilder.Entity<JobOffer>(e =>
        {
            e.HasKey(j => j.Id);

            e.HasOne(j => j.Company)
             .WithMany(o => o.JobOffers)
             .HasForeignKey(j => j.CompanyId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(j => j.SentBy)
             .WithMany()
             .HasForeignKey(j => j.SentByEmail)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(j => j.Reward)
             .WithMany(r => r.JobOffers)
             .HasForeignKey(j => j.RewardId)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(j => j.Submission)
             .WithMany(s => s.JobOffers)
             .HasForeignKey(j => j.SubmissionId)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);

            // Attached to a win (both set) or sent on its own (both empty).
            e.ToTable(t => t.HasCheckConstraint("CK_JobOffers_WinLinkComplete",
                "(\"RewardId\" IS NULL) = (\"SubmissionId\" IS NULL)"));
        });

        modelBuilder.Entity<JobOfferRecipient>(e =>
        {
            e.HasKey(r => new { r.JobOfferId, r.StudentEmail });

            e.HasOne(r => r.JobOffer)
             .WithMany(j => j.Recipients)
             .HasForeignKey(r => r.JobOfferId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(r => r.Student)
             .WithMany(s => s.JobOffers)
             .HasForeignKey(r => r.StudentEmail)
             .OnDelete(DeleteBehavior.Restrict);
        });

        // ---------- Support threads (real-time channel, stored here) ----------
        modelBuilder.Entity<SupportThread>(e =>
        {
            e.HasKey(t => t.Id);

            e.HasOne(t => t.Representative)
             .WithMany(r => r.SupportThreads)
             .HasForeignKey(t => t.RepresentativeId)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(t => t.AssignedAdmin)
             .WithMany(a => a.AssignedThreads)
             .HasForeignKey(t => t.AssignedAdminId)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);

            e.HasOne(t => t.OpenedBy)
             .WithMany()
             .HasForeignKey(t => t.OpenedByEmail)
             .OnDelete(DeleteBehavior.Restrict);

            // A reported student (UC44, D54); the email key updates through migration SQL (D24).
            e.HasOne(t => t.ReportedStudent)
             .WithMany()
             .HasForeignKey(t => t.ReportedStudentEmail)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);

            // The college the thread belongs to; null on a university thread means university-wide (D55).
            e.HasOne(t => t.College)
             .WithMany()
             .HasForeignKey(t => t.CollegeId)
             .IsRequired(false)
             .OnDelete(DeleteBehavior.Restrict);
        });

        modelBuilder.Entity<SupportMessage>(e =>
        {
            e.HasKey(m => m.Id);

            e.HasOne(m => m.Thread)
             .WithMany(t => t.Messages)
             .HasForeignKey(m => m.ThreadId)
             .OnDelete(DeleteBehavior.Cascade);

            e.HasOne(m => m.Sender)
             .WithMany()
             .HasForeignKey(m => m.SenderEmail)
             .OnDelete(DeleteBehavior.Restrict);
        });
    }
}
