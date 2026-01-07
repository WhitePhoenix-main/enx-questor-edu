using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Domain.Courses;
using Infrastructure.Persistence;
using Infrastructure.Routing;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Web.Pages.Courses;

public static class CalendarPageUrls
{
    public static string CoursesIndex(this IUrlHelper url)
        => url.PageUrl("/Courses/CoursesIndex", nameof(CoursesIndexModel.OnGet));

    public static string CaourseIndex(this IUrlHelper url, string id)
        => url.PageUrl("/Courses/Course", nameof(CourseModel.OnGet), new { id });
}

public class CoursesIndexModel : PageModel
{
    private readonly AppDbContext _db;

    public CoursesIndexModel(AppDbContext db) => _db = db;

    [TempData] public string? EnrollSuccess { get; set; }
    [TempData] public string? EnrollError { get; set; }

    public void OnGet() { }

    public async Task<IActionResult> OnPostEnrollAsync(Guid courseId, CancellationToken ct)
    {
        var returnUrl = $"{Request.Path}{Request.QueryString}";

        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            // Вариант В: редирект на логин
            return RedirectToPage("/Auth/SignIn", new { returnUrl });
        }

        // записываем только на опубликованные курсы
        var courseExists = await _db.Courses.AnyAsync(c => c.Id == courseId && c.IsPublished, ct);
        if (!courseExists)
        {
            EnrollError = "Курс не найден или недоступен.";
            return RedirectToPage();
        }

        var already = await _db.CourseEnrollments
            .AnyAsync(x => x.CourseId == courseId && x.UserId == userId, ct);

        if (!already)
        {
            _db.CourseEnrollments.Add(CourseEnrollment.Create(courseId, userId));
            await _db.SaveChangesAsync(ct);
        }

        EnrollSuccess = "Вы успешно записались на курс.";
        return RedirectToPage();
    }
}
