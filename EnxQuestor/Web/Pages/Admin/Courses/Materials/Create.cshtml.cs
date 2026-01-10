using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Courses;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Web.Pages.Admin.Courses.Materials;

[Authorize(Policy = Web.Authorization.CrudPolicies.Create)]
public sealed class CreateModel : PageModel
{
    private readonly AppDbContext _db;
    public CreateModel(AppDbContext db) => _db = db;

    [FromRoute] public Guid CourseId { get; set; }

    public string CourseTitle { get; private set; } = "Курс";

    [BindProperty] public InputModel Input { get; set; } = new();

    public sealed class InputModel : IValidatableObject
    {
        [Display(Name = "Порядок")]
        public int SortOrder { get; set; } = 0; // 0 -> auto (append)

        [Display(Name = "Тип")]
        [Required]
        public CourseMaterialKind Kind { get; set; } = CourseMaterialKind.Article;

        [Display(Name = "Название")]
        [Required, MinLength(3), MaxLength(200)]
        public string Title { get; set; } = string.Empty;

        [Display(Name = "Ссылка (URL)")]
        [MaxLength(1000)]
        public string? Url { get; set; }

        [Display(Name = "Текст/контент")]
        [MaxLength(8000)]
        public string? Content { get; set; }

        [Display(Name = "Длительность (мин)")]
        [Range(1, 10000)]
        public int? DurationMinutes { get; set; }

        [Display(Name = "Опубликован")]
        public bool IsPublished { get; set; } = true;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            var urlEmpty = string.IsNullOrWhiteSpace(Url);
            var contentEmpty = string.IsNullOrWhiteSpace(Content);

            if ((Kind == CourseMaterialKind.Link || Kind == CourseMaterialKind.Video) && urlEmpty)
                yield return new ValidationResult("Для этого типа материала требуется ссылка (URL).", new[] { nameof(Url) });

            if (Kind == CourseMaterialKind.Article && contentEmpty)
                yield return new ValidationResult("Для статьи желательно заполнить контент.", new[] { nameof(Content) });

            if (Kind == CourseMaterialKind.Video && DurationMinutes is null)
                yield return new ValidationResult("Для видео желательно указать длительность.", new[] { nameof(DurationMinutes) });
        }
    }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        var course = await _db.Courses
            .AsNoTracking()
            .Where(c => c.Id == CourseId)
            .Select(c => new { c.Title })
            .FirstOrDefaultAsync(ct);

        if (course is null) return NotFound();
        CourseTitle = course.Title;

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        var course = await _db.Courses
            .AsNoTracking()
            .Where(c => c.Id == CourseId)
            .Select(c => new { c.Title })
            .FirstOrDefaultAsync(ct);

        if (course is null) return NotFound();
        CourseTitle = course.Title;

        if (!ModelState.IsValid) return Page();

        var sortOrder = Input.SortOrder;
        if (sortOrder <= 0)
        {
            var max = await _db.CourseMaterials
                .Where(m => m.CourseId == CourseId)
                .Select(m => (int?)m.SortOrder)
                .MaxAsync(ct);
            sortOrder = (max ?? 0) + 1;
        }

        var busy = await _db.CourseMaterials.AnyAsync(m => m.CourseId == CourseId && m.SortOrder == sortOrder, ct);
        if (busy)
        {
            ModelState.AddModelError("Input.SortOrder", "Этот порядок уже занят. Используйте другой или выполните нормализацию на странице списка.");
            return Page();
        }

        var entity = CourseMaterial.Create(
            courseId: CourseId,
            sortOrder: sortOrder,
            kind: Input.Kind,
            title: Input.Title,
            url: Input.Url,
            content: Input.Content,
            durationMinutes: Input.DurationMinutes,
            isPublished: Input.IsPublished);

        _db.CourseMaterials.Add(entity);
        await _db.SaveChangesAsync(ct);

        return RedirectToPage("Index", new { courseId = CourseId });
    }
}
