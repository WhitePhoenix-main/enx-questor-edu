using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Courses;
using Infrastructure.Persistence;
using Infrastructure.Routing;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Web.Identity;
using Web.Pages.Auth;

namespace Web.Pages.Courses;

public static class CalendarPageUrls
{
    public static string CoursesIndex(this IUrlHelper url)
        => url.PageUrl("/Courses/CoursesIndex", nameof(CoursesIndexModel.OnGetAsync));
}

public sealed class CoursesIndexModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public IReadOnlyList<CourseListItem> Courses { get; private set; } = Array.Empty<CourseListItem>();

    public CoursesIndexModel(AppDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db ?? throw new ArgumentNullException(nameof(db));
        _userManager = userManager ?? throw new ArgumentNullException(nameof(userManager));
    }

    public async Task OnGetAsync(CancellationToken ct)
    {
        var courses = await _db.Courses
            .AsNoTracking()
            .Where(c => c.IsPublished)
            .OrderByDescending(c => c.CreatedAt)
            .Select(c => new { c.Id, c.Title })
            .ToListAsync(ct);

        var uid = _userManager.GetUserId(User);
        HashSet<Guid> enrolled = new();

        if (!string.IsNullOrWhiteSpace(uid))
        {
            var enrolledIds = await _db.CourseEnrollments
                .AsNoTracking()
                .Where(e => e.UserId == uid)
                .Select(e => e.CourseId)
                .ToListAsync(ct);
            enrolled = enrolledIds.ToHashSet();
        }

        Courses = courses
            .Select(c => new CourseListItem(c.Id, c.Title, enrolled.Contains(c.Id)))
            .ToList();
    }

    public async Task<IActionResult> OnPostEnrollAsync(Guid courseId, CancellationToken ct)
    {
        var uid = _userManager.GetUserId(User);
        if (string.IsNullOrWhiteSpace(uid))
            return RedirectToPage(Url.SignInUrl());
        if (courseId == Guid.Empty) 
            return BadRequest();
        var courseExists = await _db.Courses
            .AsNoTracking()
            .AnyAsync(c => c.Id == courseId && c.IsPublished, ct);
        if (!courseExists) 
            return NotFound();
        var exists = await _db.CourseEnrollments
            .AnyAsync(e => e.UserId == uid && e.CourseId == courseId, ct);
        if (!exists)
        {
            _db.CourseEnrollments.Add(CourseEnrollment.Create(uid, courseId));
            await _db.SaveChangesAsync(ct);
        }
        // CourseRoom пока может быть заглушкой (полная реализация будет следующим шагом).
        return RedirectToPage("/Courses/CourseRoom", new { id = courseId.ToString() });
    }

    public sealed record CourseListItem(Guid Id, string Title, bool IsEnrolled);
}