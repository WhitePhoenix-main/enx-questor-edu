using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Web.Pages.Admin.Courses.Materials;

[Authorize(Policy = Web.Authorization.CrudPolicies.Delete)]
public sealed class DeleteModel : PageModel
{
    private readonly AppDbContext _db;
    public DeleteModel(AppDbContext db) => _db = db;

    [FromRoute] public Guid CourseId { get; set; }
    [FromRoute] public Guid Id { get; set; }

    public string CourseTitle { get; private set; } = "Курс";

    public string Title { get; private set; } = "Материал";
    public string? Url { get; private set; }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        var course = await _db.Courses
            .AsNoTracking()
            .Where(c => c.Id == CourseId)
            .Select(c => new { c.Title })
            .FirstOrDefaultAsync(ct);
        if (course is null) return NotFound();
        CourseTitle = course.Title;

        var entity = await _db.CourseMaterials
            .AsNoTracking()
            .FirstOrDefaultAsync(m => m.Id == Id && m.CourseId == CourseId, ct);
        if (entity is null) return NotFound();

        Title = entity.Title;
        Url = entity.Url;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        var entity = await _db.CourseMaterials
            .FirstOrDefaultAsync(m => m.Id == Id && m.CourseId == CourseId, ct);
        if (entity is null) return NotFound();

        _db.CourseMaterials.Remove(entity);
        await _db.SaveChangesAsync(ct);

        return RedirectToPage("Index", new { courseId = CourseId });
    }
}
