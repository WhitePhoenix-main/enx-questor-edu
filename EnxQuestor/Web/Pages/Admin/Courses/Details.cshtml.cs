using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Web.Pages.Admin.Courses;

public class DetailsModel : PageModel
{
    private readonly AppDbContext _db;
    public DetailsModel(AppDbContext db) => _db = db;

    [FromRoute] public Guid Id { get; set; }

    public Domain.Courses.Course Course { get; private set; } = default!;

    public sealed record ScenarioRow(Guid Id, string Title, string Slug, bool IsPublished);
    public List<ScenarioRow> Scenarios { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync()
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == Id);
        if (course is null) return NotFound();

        Course = course;
        Scenarios = await _db.Scenarios
            .Where(s => s.CourseId == Id)
            .OrderBy(s => s.Title)
            .Select(s => new ScenarioRow(s.Id, s.Title, s.Slug, s.IsPublished))
            .ToListAsync();

        return Page();
    }
}
