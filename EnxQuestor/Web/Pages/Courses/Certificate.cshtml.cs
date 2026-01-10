using System;
using System.Linq;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using Domain.Courses;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Web.Identity;

namespace Web.Pages.Courses;

[Authorize]
public sealed class CertificateModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public CertificateModel(AppDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    public Guid CourseId { get; private set; }
    public string CourseTitle { get; private set; } = "Курс";
    public string DisplayName { get; private set; } = "Пользователь";

    public string CertificateNumber { get; private set; } = "—";
    public string IssuedAtText { get; private set; } = "—";

    public async Task<IActionResult> OnGet(Guid id, CancellationToken ct)
    {
        var uid = _userManager.GetUserId(User) ?? User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(uid)) return Challenge();

        CourseId = id;

        var cert = await _db.CourseCertificates
            .AsNoTracking()
            .FirstOrDefaultAsync(c => c.UserId == uid && c.CourseId == id, ct);
        if (cert is null) return Forbid();

        CertificateNumber = cert.CertificateNumber;
        IssuedAtText = cert.IssuedAt.ToLocalTime().ToString("dd.MM.yyyy");

        CourseTitle = await _db.Courses
            .AsNoTracking()
            .Where(c => c.Id == id)
            .Select(c => c.Title)
            .FirstOrDefaultAsync(ct) ?? "Курс";

        var user = await _userManager.GetUserAsync(User);
        DisplayName = user?.DisplayName ?? user?.UserName ?? "Пользователь";

        return Page();
    }
}
