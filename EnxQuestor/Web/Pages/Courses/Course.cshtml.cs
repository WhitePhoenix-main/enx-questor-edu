using System;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Application.Abstractions;
using Domain.Courses;
using Domain.Scenarios;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Web.Identity;

namespace Web.Pages.Courses;

public class CourseModel : PageModel
{
    public AppDbContext _context { get; set; }
    public IAttemptService _attempts { get; set; }
    public UserManager<ApplicationUser> _userManager { get; set; }
    public Domain.Courses.Course? course { get; set; }

    public bool IsEnrolled { get; private set; }

    [TempData] public string? EnrollSuccess { get; set; }
    [TempData] public string? EnrollError { get; set; }
    
    public CourseModel(
        AppDbContext db,
        IAttemptService attempts,
        UserManager<ApplicationUser> userManager)
    {
        _context = db;
        _attempts = attempts;
        _userManager = userManager;
    }
    public async Task<IActionResult> OnGet(string id, CancellationToken ct)
    {
        course = await _context.Courses
            .Where(s => s.IsPublished && s.Id.ToString() == id)
            .FirstOrDefaultAsync(ct);

        if (course is null)
            return NotFound();

        var userId = _userManager.GetUserId(User) ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (!string.IsNullOrWhiteSpace(userId))
        {
            IsEnrolled = await _context.CourseEnrollments
                .AnyAsync(x => x.CourseId == course.Id && x.UserId == userId, ct);

            // Если пользователь уже записан — ведём в "кабинет курса"
            if (IsEnrolled)
                return RedirectToPage("/Courses/CourseRoom", new { id = course.Id.ToString() });
        }

        return Page();
    }

    public async Task<IActionResult> OnPostEnrollAsync(string id, CancellationToken ct)
    {
        if (!Guid.TryParse(id, out var courseId))
            return BadRequest();

        var returnUrl = Url.Page("/Courses/Course", null, new { id }, null) ?? "/";

        var userId = _userManager.GetUserId(User) ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userId))
        {
            // Вариант В: редирект на логин
            return RedirectToPage("/Auth/SignIn", new { returnUrl });
        }

        var exists = await _context.Courses.AnyAsync(c => c.Id == courseId && c.IsPublished, ct);
        if (!exists)
        {
            EnrollError = "Курс не найден или недоступен.";
            return RedirectToPage(new { id });
        }

        var already = await _context.CourseEnrollments
            .AnyAsync(x => x.CourseId == courseId && x.UserId == userId, ct);

        if (!already)
        {
            _context.CourseEnrollments.Add(CourseEnrollment.Create(userId, courseId));
            await _context.SaveChangesAsync(ct);
        }

        EnrollSuccess = "Вы успешно записались на курс.";
        return RedirectToPage("/Courses/CourseRoom", new { id = courseId.ToString() });
    }
}