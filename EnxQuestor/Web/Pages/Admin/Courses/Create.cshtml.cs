using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using System.Threading.Tasks;
using Domain.Courses;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Web.Pages.Admin.Courses;

[Authorize(Policy = Web.Authorization.CrudPolicies.Create)]
public class CreateModel : PageModel
{
    private readonly AppDbContext _db;
    public CreateModel(AppDbContext db) => _db = db;

    [BindProperty]
    public InputModel Input { get; set; } = new();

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
    }

    public void OnGet() { }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid) return Page();

        if (await _db.Courses.AnyAsync(c => c.Slug == Input.Slug))
        {
            ModelState.AddModelError("Input.Slug", "Такой slug уже используется.");
            return Page();
        }

        var authorId = User.FindFirstValue(ClaimTypes.NameIdentifier)
                       ?? User.FindFirst("sub")?.Value;

        if (string.IsNullOrWhiteSpace(authorId))
            return Challenge();

        var course = Course.Create(
            title: Input.Title,
            slug: Input.Slug,
            authorId: authorId,
            description: Input.Description ?? string.Empty,
            tags: Input.Tags ?? string.Empty,
            coverImageUrl: Input.CoverImageUrl);

        course.Publish(Input.IsPublished);

        _db.Courses.Add(course);
        await _db.SaveChangesAsync();
        return RedirectToPage("Index");
    }
}
