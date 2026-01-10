using System;
using System.Linq;
using System.Threading.Tasks;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Web.Pages.Admin.Courses;

[Authorize(Policy = Web.Authorization.CrudPolicies.Delete)]
public class DeleteModel : PageModel
{
    private readonly AppDbContext _db;
    public DeleteModel(AppDbContext db) => _db = db;

    [FromRoute] public Guid Id { get; set; }

    public Domain.Courses.Course Course { get; private set; } = default!;

    public async Task<IActionResult> OnGetAsync()
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == Id);
        if (course is null) return NotFound();

        Course = course;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == Id);
        if (course is null) return NotFound();

        // Отвязываем сценарии заранее (на случай если ещё нет миграции с OnDelete(SetNull) или иные ограничения)
        var scenarios = await _db.Scenarios.Where(s => s.CourseId == Id).ToListAsync();
        foreach (var s in scenarios)
            s.RemoveFromCourse();

        _db.Courses.Remove(course);
        await _db.SaveChangesAsync();
        return RedirectToPage("Index");
    }
}