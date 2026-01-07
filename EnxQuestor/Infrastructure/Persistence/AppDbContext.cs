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
    public DbSet<Scenario> Scenarios => Set<Scenario>();
    public DbSet<ScenarioStep> ScenarioSteps => Set<ScenarioStep>();
    public DbSet<Attempt> Attempts => Set<Attempt>();
    public DbSet<AttemptStep> AttemptSteps => Set<AttemptStep>();
    public DbSet<Achievement> Achievements => Set<Achievement>();
    public DbSet<Domain.Achievements.UserAchievement> UserAchievements => Set<Domain.Achievements.UserAchievement>();
    public DbSet<TelegramLink> TelegramLinks => Set<TelegramLink>();
    public DbSet<BotUpdateLog> BotUpdateLogs => Set<BotUpdateLog>();
    public DbSet<UserProfile> UserProfiles => Set<UserProfile>();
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

        base.OnModelCreating(b);

        b.Entity<UserProfile>(e =>
        {
            e.ToTable("UserProfiles");
            e.HasKey(x => x.Id);

            e.Property(x => x.AvatarUrl).HasMaxLength(500);
            e.Property(x => x.Bio).HasMaxLength(2000);
        });
    
        b.Entity<CourseEnrollment>(e =>
        {
            e.HasKey(x => x.Id);
            e.HasIndex(x => x.CourseId);
            e.HasIndex(x => x.UserId);
            e.HasIndex(x => new { x.CourseId, x.UserId }).IsUnique();

            e.Property(x => x.UserId).HasMaxLength(128).IsRequired();
            e.Property(x => x.EnrolledAt).IsRequired();

            e.HasOne<Course>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Scenario>(e =>
        {
            e.HasKey(x => x.Id);
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Slug).HasMaxLength(200).IsRequired();
            e.HasIndex(x => x.Slug).IsUnique();
            e.HasIndex(x => x.CourseId);
            e.Property(x => x.Tags).HasMaxLength(200);
            e.Property(x => x.Description).HasMaxLength(4000);
            e.HasOne<Course>().WithMany().HasForeignKey(x => x.CourseId).OnDelete(DeleteBehavior.SetNull);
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
        b.Entity<Domain.Achievements.UserAchievement>(e =>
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
