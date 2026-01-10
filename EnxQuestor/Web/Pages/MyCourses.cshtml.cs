using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Attempts;
using Domain.Courses;
using Domain.Scenarios;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Web.Identity;

namespace Web.Pages;

[Authorize]
public sealed class MyCoursesModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _um;

    public sealed record CourseProgressCard(
        Guid CourseId,
        string Title,
        string Description,
        string? CoverImageUrl,
        int TotalScenarios,
        int CompletedScenarios,
        int ProgressPercent,
        DateTimeOffset EnrolledAt,
        DateTimeOffset? LastActivityAt);

    public List<CourseProgressCard> Items { get; private set; } = new();

    public MyCoursesModel(AppDbContext db, UserManager<ApplicationUser> um)
    {
        _db = db;
        _um = um;
    }

    public async Task OnGetAsync(CancellationToken ct)
    {
        var user = await _um.GetUserAsync(User);
        if (user is null) return;

        var enrollments = await _db.CourseEnrollments
            .Where(e => e.UserId == user.Id)
            .OrderByDescending(e => e.LastActivityAt ?? e.EnrolledAt)
            .ToListAsync(ct);

        if (enrollments.Count == 0)
        {
            Items = new List<CourseProgressCard>();
            return;
        }

        var courseIds = enrollments.Select(e => e.CourseId).Distinct().ToList();

        var courses = await _db.Courses
            .Where(c => courseIds.Contains(c.Id))
            .ToListAsync(ct);

        var scenarios = await _db.Scenarios
            .Where(s => s.IsPublished && s.CourseId != null && courseIds.Contains(s.CourseId.Value))
            .Select(s => new { s.Id, CourseId = s.CourseId!.Value })
            .ToListAsync(ct);

        var completedScenarioIds = await _db.Attempts
            .Where(a => a.UserId == user.Id && (a.Status == AttemptStatus.Completed || a.Status == AttemptStatus.Reviewed))
            .Select(a => a.ScenarioId)
            .Distinct()
            .ToListAsync(ct);

        var completedSet = completedScenarioIds.ToHashSet();

        var scenarioByCourse = scenarios
            .GroupBy(s => s.CourseId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Id).ToList());

        Items = enrollments
            .Select(e =>
            {
                var course = courses.FirstOrDefault(c => c.Id == e.CourseId);
                var scenarioIds = scenarioByCourse.TryGetValue(e.CourseId, out var list) ? list : new List<Guid>();
                var total = scenarioIds.Count;
                var done = total == 0 ? 0 : scenarioIds.Count(id => completedSet.Contains(id));
                var pct = total == 0 ? 0 : (int)Math.Round(done * 100.0 / total);
                return new CourseProgressCard(
                    e.CourseId,
                    course?.Title ?? "Курс",
                    course?.Description ?? "",
                    course?.CoverImageUrl,
                    total,
                    done,
                    pct,
                    e.EnrolledAt,
                    e.LastActivityAt);
            })
            .ToList();
    }
}
