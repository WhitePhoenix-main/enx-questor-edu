using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Web.Pages.Admin.Courses;

[Authorize(Policy = Web.Authorization.CrudPolicies.Update)]
public class EditModel : PageModel
{
    private readonly AppDbContext _db;
    public EditModel(AppDbContext db) => _db = db;

    [FromRoute] public Guid Id { get; set; }

    [BindProperty] public InputModel Input { get; set; } = new();

    public sealed record ScenarioRow(Guid Id, string Title, string Slug, Guid? CourseId);

    public List<ScenarioRow> AllScenarios { get; private set; } = new();

    public sealed class InputModel
    {
        [Required, MinLength(3)]
        public string Title { get; set; } = default!;

        [Required, RegularExpression("^[a-z0-9-]+$")]
        public string Slug { get; set; } = default!;

        public string? Description { get; set; }
        public string? Tags { get; set; }

        [Display(Name = "Обложка (URL)")]
        public string? CoverImageUrl { get; set; }

        [Display(Name = "Опубликован")]
        public bool IsPublished { get; set; }

        [Display(Name = "Сценарии в курсе")]
        public List<Guid> ScenarioIds { get; set; } = new();
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == Id);
        if (course is null) return NotFound();

        Input = new InputModel
        {
            Title = course.Title,
            Slug = course.Slug,
            Description = course.Description,
            Tags = course.Tags,
            CoverImageUrl = course.CoverImageUrl,
            IsPublished = course.IsPublished,
            ScenarioIds = await _db.Scenarios
                .Where(s => s.CourseId == Id)
                .OrderBy(s => s.Title)
                .Select(s => s.Id)
                .ToListAsync()
        };

        AllScenarios = await _db.Scenarios
            .OrderBy(s => s.Title)
            .Select(s => new ScenarioRow(s.Id, s.Title, s.Slug, s.CourseId))
            .ToListAsync();

        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            AllScenarios = await _db.Scenarios
                .OrderBy(s => s.Title)
                .Select(s => new ScenarioRow(s.Id, s.Title, s.Slug, s.CourseId))
                .ToListAsync();
            return Page();
        }

        var course = await _db.Courses.FirstOrDefaultAsync(c => c.Id == Id);
        if (course is null) return NotFound();

        var slugBusy = await _db.Courses.AnyAsync(c => c.Slug == Input.Slug && c.Id != Id);
        if (slugBusy)
        {
            ModelState.AddModelError("Input.Slug", "Такой slug уже используется.");
            AllScenarios = await _db.Scenarios
                .OrderBy(s => s.Title)
                .Select(s => new ScenarioRow(s.Id, s.Title, s.Slug, s.CourseId))
                .ToListAsync();
            return Page();
        }

        course.Update(
            title: Input.Title,
            slug: Input.Slug,
            description: Input.Description ?? string.Empty,
            tags: Input.Tags ?? string.Empty,
            coverImageUrl: Input.CoverImageUrl,
            isPublished: Input.IsPublished);

        // --- назначение сценариев (1 сценарий -> 1 курс) ---
        var selected = (Input.ScenarioIds ?? new List<Guid>()).Distinct().ToHashSet();

        var scenariosToTouch = await _db.Scenarios
            .Where(s => selected.Contains(s.Id) || s.CourseId == Id)
            .ToListAsync();

        foreach (var s in scenariosToTouch)
        {
            if (selected.Contains(s.Id))
                s.AssignToCourse(Id); // переназначит даже если был в другом курсе
            else if (s.CourseId == Id)
                s.RemoveFromCourse();
        }

        await _db.SaveChangesAsync();
        return RedirectToPage("Index");
    }
}
