using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Domain.Attempts;
using Domain.Courses;
using Domain.Scenarios;
using Domain.Users;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Web.Identity;

namespace Web.Pages.Courses;

[Authorize]
public sealed class CourseRoomModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public CourseRoomModel(AppDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _userManager = userManager ?? throw new ArgumentNullException(nameof(userManager));
    }

    public Guid CourseId { get; private set; }
    public string CourseTitle { get; private set; } = "Курс";

    public int TotalStages { get; private set; }
    public int CompletedStages { get; private set; }
    public int CourseProgressPercent => TotalStages <= 0 ? 0 : (int)Math.Round(CompletedStages * 100.0 / TotalStages);

    public int Level { get; private set; } = 1;
    public int TotalXp { get; private set; }
    public int XpPerLevel { get; private set; } = UserProgress.XpPerLevel;
    public int XpInLevel { get; private set; }
    public int LevelProgressPercent => XpPerLevel <= 0 ? 0 : (int)Math.Round(XpInLevel * 100.0 / XpPerLevel);

    public bool CourseCompleted { get; private set; }

    public Guid? CertificateId { get; private set; }
    public string? CertificateNumber { get; private set; }

    public sealed record MaterialVm(
        int SortOrder,
        CourseMaterialKind Kind,
        string Title,
        string? Url,
        string? Content,
        int? DurationMinutes);

    public List<MaterialVm> Materials { get; private set; } = new();

    public sealed record VariantVm(
        Guid ScenarioId,
        int ThresholdPercent,
        int MaxScore,
        int BestScore,
        int PassScore,
        bool Passed,
        int ProgressPercent);

    public sealed record StageVm(
        int Order,
        string Title,
        bool IsLocked,
        string? LockReason,
        bool IsPassed,
        int FailedAttempts,
        int AttemptsLeftToEasier,
        VariantVm Primary,
        VariantVm? Easier,
        bool EasierUnlocked);

    public List<StageVm> Stages { get; private set; } = new();

    public async Task<IActionResult> OnGet(string id, CancellationToken ct)
    {
        var uid = _userManager.GetUserId(User) ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(uid)) return Challenge();

        if (!Guid.TryParse(id, out var courseId)) return NotFound();
        CourseId = courseId;

        // Пользователь должен быть записан
        var enrollment = await _db.CourseEnrollments
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.UserId == uid && e.CourseId == courseId, ct);
        if (enrollment is null) return Forbid();

        CourseCompleted = enrollment.CompletedAt is not null;

        var course = await _db.Courses
            .AsNoTracking()
            .Where(c => c.Id == courseId && c.IsPublished)
            .Select(c => new { c.Id, c.Title })
            .FirstOrDefaultAsync(ct);
        if (course is null) return NotFound();

        CourseTitle = course.Title;

        // Прогресс пользователя
        var progress = await _db.UserProgress.FirstOrDefaultAsync(x => x.UserId == uid, ct);
        if (progress is not null)
        {
            TotalXp = progress.Experience;
            Level = progress.Level;
        }
        XpPerLevel = UserProgress.XpPerLevel;
        XpInLevel = TotalXp % XpPerLevel;

        // Сертификат (если выдан)
        var cert = await _db.CourseCertificates
            .AsNoTracking()
            .Where(c => c.UserId == uid && c.CourseId == courseId)
            .Select(c => new { c.Id, c.CertificateNumber })
            .FirstOrDefaultAsync(ct);
        if (cert is not null)
        {
            CertificateId = cert.Id;
            CertificateNumber = cert.CertificateNumber;
        }

        // Материалы курса
        Materials = await _db.CourseMaterials
            .AsNoTracking()
            .Where(m => m.CourseId == courseId && m.IsPublished)
            .OrderBy(m => m.SortOrder)
            .Select(m => new MaterialVm(m.SortOrder, m.Kind, m.Title, m.Url, m.Content, m.DurationMinutes))
            .ToListAsync(ct);
        // Основные (Primary) сценарии курса — этапы
        var primariesRaw = await _db.Scenarios
            .AsNoTracking()
            .Where(s => s.CourseId == courseId && s.VariantKind == ScenarioVariantKind.Primary)
            .OrderBy(s => s.CourseOrder == null) // сначала с порядком
            .ThenBy(s => s.CourseOrder)
            .ThenBy(s => s.Title)
            .Select(s => new
            {
                s.Id,
                s.CourseOrder,
                s.Title,
                s.PassThresholdPercent
            })
            .ToListAsync(ct);

        // Если у части сценариев не задан CourseOrder — подставим его после последнего этапа (чтобы их можно было проходить)
        var maxOrder = primariesRaw.Where(p => p.CourseOrder != null)
            .Select(p => p.CourseOrder!.Value)
            .DefaultIfEmpty(0)
            .Max();
        var nextOrder = maxOrder;

        var primaries = primariesRaw
            .Select(p => new
            {
                p.Id,
                Order = p.CourseOrder ?? (++nextOrder),
                p.Title,
                p.PassThresholdPercent
            })
            .OrderBy(p => p.Order)
            .ToList();

        TotalStages = primaries.Count;
        if (TotalStages == 0)
        {
            Stages = new List<StageVm>();
            return Page();
        }

        var primaryIds = primaries.Select(p => p.Id).ToList();

        // Easier варианты для этапов (берём по VariantOfScenarioId, даже если CourseId у Easier не проставлен)
        var easierByPrimary = await _db.Scenarios
            .AsNoTracking()
            .Where(s => s.VariantKind == ScenarioVariantKind.Easier && s.VariantOfScenarioId != null)
            .Where(s => primaryIds.Contains(s.VariantOfScenarioId!.Value))
            .Select(s => new { s.Id, PrimaryId = s.VariantOfScenarioId!.Value, s.PassThresholdPercent })
            .ToListAsync(ct);

        var easierMap = easierByPrimary
            .GroupBy(x => x.PrimaryId)
            .ToDictionary(g => g.Key, g => g.First().Id);

        // Подтягиваем maxScore по каждому сценарию (primary + easier)
        var allScenarioIds = primaryIds.Concat(easierByPrimary.Select(x => x.Id)).Distinct().ToList();

        var maxScores = await _db.ScenarioSteps
            .AsNoTracking()
            .Where(st => allScenarioIds.Contains(st.ScenarioId))
            .GroupBy(st => st.ScenarioId)
            .Select(g => new { ScenarioId = g.Key, Max = g.Sum(x => x.MaxScore) })
            .ToDictionaryAsync(x => x.ScenarioId, x => x.Max, ct);

        // Threshold для каждого сценария
        var thresholds = await _db.Scenarios
            .AsNoTracking()
            .Where(s => allScenarioIds.Contains(s.Id))
            .Select(s => new { s.Id, s.PassThresholdPercent })
            .ToDictionaryAsync(x => x.Id, x => x.PassThresholdPercent, ct);

        // Все завершённые попытки пользователя по этим сценариям
        var attempts = await _db.Attempts
            .AsNoTracking()
            .Where(a => a.UserId == uid && allScenarioIds.Contains(a.ScenarioId) && a.Status == AttemptStatus.Completed)
            .Select(a => new { a.ScenarioId, a.Score })
            .ToListAsync(ct);

        var bestScores = attempts
            .GroupBy(a => a.ScenarioId)
            .ToDictionary(g => g.Key, g => g.Max(x => x.Score));

        int PassScore(Guid sid)
        {
            var max = maxScores.TryGetValue(sid, out var m) ? m : 0;
            if (max <= 0) return 1;
            var pct = thresholds.TryGetValue(sid, out var t) ? t : 80;
            return Math.Max(1, (int)Math.Ceiling(max * (pct / 100.0)));
        }

        int FailedAttempts(Guid sid)
        {
            var pass = PassScore(sid);
            return attempts.Count(a => a.ScenarioId == sid && a.Score < pass);
        }

        VariantVm BuildVariant(Guid sid)
        {
            var max = maxScores.TryGetValue(sid, out var m) ? m : 0;
            var best = bestScores.TryGetValue(sid, out var b) ? b : 0;
            var pct = thresholds.TryGetValue(sid, out var t) ? t : 80;
            var pass = PassScore(sid);
            var passed = best >= pass;
            var progressPct = max <= 0 ? 0 : (int)Math.Round(Math.Min(100.0, (best * 100.0) / max));
            return new VariantVm(sid, pct, max, best, pass, passed, progressPct);
        }

        // Формируем этапы с блокировкой по порядку
        var stages = new List<StageVm>(primaries.Count);
        bool prevPassed = true;

        foreach (var p in primaries.OrderBy(x => x.Order))
        {
            easierMap.TryGetValue(p.Id, out var easierId);

            var primaryVar = BuildVariant(p.Id);
            VariantVm? easierVar = null;

            if (easierId != Guid.Empty)
                easierVar = BuildVariant(easierId);

            var stagePassed = primaryVar.Passed || (easierVar?.Passed ?? false);
            var failed = FailedAttempts(p.Id);

            var hasEasier = easierVar is not null;
            var attemptsLeft = hasEasier && !stagePassed ? Math.Max(0, 3 - failed) : 0;
            var easierUnlocked = hasEasier && !stagePassed && failed >= 3;

            var locked = !prevPassed;
            string? reason = locked ? "Сначала пройдите предыдущий этап." : null;

            stages.Add(new StageVm(
                Order: p.Order,
                Title: p.Title,
                IsLocked: locked,
                LockReason: reason,
                IsPassed: stagePassed,
                FailedAttempts: failed,
                AttemptsLeftToEasier: attemptsLeft,
                Primary: primaryVar,
                Easier: hasEasier ? easierVar : null,
                EasierUnlocked: easierUnlocked));

            prevPassed = stagePassed;
        }

        Stages = stages;
        CompletedStages = stages.Count(x => x.IsPassed);

        return Page();
    }
}
