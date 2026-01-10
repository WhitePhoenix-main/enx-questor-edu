using Domain.Achievements;
using Domain.Attempts;
using Domain.Courses;
using Domain.Scenarios;
using Domain.Telegram;
using Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Persistence;

public sealed class AppDbContext : DbContext
{
    public DbSet<Course> Courses => Set<Course>();
    public DbSet<CourseEnrollment> CourseEnrollments => Set<CourseEnrollment>();
    public DbSet<CourseCertificate> CourseCertificates => Set<CourseCertificate>();
    public DbSet<CourseMaterial> CourseMaterials => Set<CourseMaterial>();

    public DbSet<Scenario> Scenarios => Set<Scenario>();
    public DbSet<ScenarioStep> ScenarioSteps => Set<ScenarioStep>();

    public DbSet<Attempt> Attempts => Set<Attempt>();
    public DbSet<AttemptStep> AttemptSteps => Set<AttemptStep>();

    public DbSet<Achievement> Achievements => Set<Achievement>();
    public DbSet<UserAchievement> UserAchievements => Set<UserAchievement>();

    public DbSet<UserProgress> UserProgress => Set<UserProgress>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
    public DbSet<TelegramLink> TelegramLinks => Set<TelegramLink>();
    public DbSet<BotUpdateLog> BotUpdateLogs => Set<BotUpdateLog>();

    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);
        b.HasDefaultSchema("public");

        b.Entity<Course>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Slug).HasMaxLength(200).IsRequired();
            e.HasIndex(x => x.Slug).IsUnique();
            e.Property(x => x.Tags).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(4000);
            e.Property(x => x.CoverImageUrl).HasMaxLength(500);
            e.Property(x => x.AuthorId).HasMaxLength(128).IsRequired();
        });

        b.Entity<CourseEnrollment>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.UserId, x.CourseId }).IsUnique();
            e.Property(x => x.UserId).HasMaxLength(128).IsRequired();
            e.Property(x => x.EnrolledAt).IsRequired();
        });

        b.Entity<CourseCertificate>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.UserId, x.CourseId }).IsUnique();
            e.Property(x => x.UserId).HasMaxLength(128).IsRequired();
            e.Property(x => x.CertificateNumber).HasMaxLength(64).IsRequired();
            e.Property(x => x.IssuedAt).IsRequired();
        });

        b.Entity<CourseMaterial>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.CourseId);
            e.HasIndex(x => new { x.CourseId, x.SortOrder }).IsUnique();

            e.Property(x => x.SortOrder).IsRequired();
            e.Property(x => x.Kind).HasConversion<int>();
            e.Property(x => x.Title).HasMaxLength(250).IsRequired();
            e.Property(x => x.Url).HasMaxLength(1000);
            e.Property(x => x.Content).HasMaxLength(8000);
            e.Property(x => x.IsPublished).HasDefaultValue(true);

            e.HasOne<Course>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<UserProgress>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.UserId).IsUnique();
            e.Property(x => x.UserId).HasMaxLength(128).IsRequired();
        });

        b.Entity<Scenario>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Slug).HasMaxLength(200).IsRequired();
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasIndex(x => x.CourseId);
            e.HasIndex(x => new { x.CourseId, x.CourseOrder });
            e.HasIndex(x => x.VariantOfScenarioId);

            e.Property(x => x.Tags).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(4000);

            e.Property(x => x.VariantKind).HasConversion<int>();
            e.Property(x => x.PassThresholdPercent).HasDefaultValue(80);

            e.HasOne<Course>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.SetNull);

            // self-reference: Easier -> Primary
            e.HasOne<Scenario>()
                .WithMany()
                .HasForeignKey(x => x.VariantOfScenarioId)
                .OnDelete(DeleteBehavior.Restrict);

            e.HasMany<ScenarioStep>().WithOne().HasForeignKey(x => x.ScenarioId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<ScenarioStep>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Content).HasMaxLength(4000);
            e.Property(x => x.StepType).HasConversion<int>();
        });

        b.Entity<Attempt>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Status).HasConversion<int>();
            e.HasMany<AttemptStep>().WithOne().HasForeignKey(x => x.AttemptId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<AttemptStep>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.AnswerJson).HasMaxLength(4000);
        });

        b.Entity<Achievement>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.RuleJson).HasMaxLength(2000);
        });

        b.Entity<UserAchievement>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => new { x.UserId, x.AchievementId }).IsUnique();
        });

        b.Entity<TelegramLink>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.OneTimeCode).IsUnique();
        });

        b.Entity<BotUpdateLog>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.UpdateId).IsUnique();
            e.Property(x => x.PayloadJson).HasMaxLength(4000);
        });
    }
}
