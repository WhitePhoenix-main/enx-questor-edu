using System;
using System.Collections.Generic;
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

[Authorize(Policy = Web.Authorization.CrudPolicies.Read)]
public sealed class IndexModel : PageModel
{
    private readonly AppDbContext _db;

    public IndexModel(AppDbContext db) => _db = db;

    [FromRoute] public Guid CourseId { get; set; }

    public string CourseTitle { get; private set; } = "Курс";

    public sealed record MaterialRow(
        Guid Id,
        int SortOrder,
        CourseMaterialKind Kind,
        string Title,
        string? Url,
        int? DurationMinutes,
        bool IsPublished,
        DateTimeOffset UpdatedAt);

    public List<MaterialRow> Items { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        var course = await _db.Courses
            .AsNoTracking()
            .Where(c => c.Id == CourseId)
            .Select(c => new { c.Id, c.Title })
            .FirstOrDefaultAsync(ct);

        if (course is null) return NotFound();
        CourseTitle = course.Title;

        Items = await _db.CourseMaterials
            .AsNoTracking()
            .Where(m => m.CourseId == CourseId)
            .OrderBy(m => m.SortOrder)
            .Select(m => new MaterialRow(m.Id, m.SortOrder, m.Kind, m.Title, m.Url, m.DurationMinutes, m.IsPublished, m.UpdatedAt))
            .ToListAsync(ct);

        return Page();
    }

    public async Task<IActionResult> OnPostMoveAsync(Guid courseId, Guid id, string dir, CancellationToken ct)
    {
        CourseId = courseId;

        var items = await _db.CourseMaterials
            .Where(m => m.CourseId == courseId)
            .OrderBy(m => m.SortOrder)
            .ToListAsync(ct);

        var idx = items.FindIndex(x => x.Id == id);
        if (idx < 0) return NotFound();

        var otherIdx = string.Equals(dir, "up", StringComparison.OrdinalIgnoreCase) ? idx - 1 : idx + 1;
        if (otherIdx < 0 || otherIdx >= items.Count)
            return RedirectToPage(new { courseId });

        var a = items[idx];
        var b = items[otherIdx];

        var aOrder = a.SortOrder;
        var bOrder = b.SortOrder;

        a.Update(bOrder, a.Kind, a.Title, a.Url, a.Content, a.DurationMinutes, a.IsPublished);
        b.Update(aOrder, b.Kind, b.Title, b.Url, b.Content, b.DurationMinutes, b.IsPublished);

        await _db.SaveChangesAsync(ct);
        return RedirectToPage(new { courseId });
    }

    public async Task<IActionResult> OnPostNormalizeAsync(Guid courseId, CancellationToken ct)
    {
        CourseId = courseId;

        var items = await _db.CourseMaterials
            .Where(m => m.CourseId == courseId)
            .OrderBy(m => m.SortOrder)
            .ToListAsync(ct);

        for (var i = 0; i < items.Count; i++)
        {
            var desired = i + 1;
            if (items[i].SortOrder == desired) continue;

            var m = items[i];
            m.Update(desired, m.Kind, m.Title, m.Url, m.Content, m.DurationMinutes, m.IsPublished);
        }

        await _db.SaveChangesAsync(ct);
        return RedirectToPage(new { courseId });
    }


    public async Task<IActionResult> OnPostReorderAsync(Guid courseId, string orderedIds, CancellationToken ct)
    {
        CourseId = courseId;

        if (string.IsNullOrWhiteSpace(orderedIds))
            return RedirectToPage(new { courseId });

        var parsed = new List<Guid>();
        foreach (var raw in orderedIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (Guid.TryParse(raw, out var id) && id != Guid.Empty)
                parsed.Add(id);
        }

        var items = await _db.CourseMaterials
            .Where(m => m.CourseId == courseId)
            .OrderBy(m => m.SortOrder)
            .ToListAsync(ct);

        if (items.Count == 0)
            return RedirectToPage(new { courseId });

        var dict = items.ToDictionary(x => x.Id, x => x);

        // Normalize: keep only existing ids + keep unique order
        var seen = new HashSet<Guid>();
        var finalOrder = new List<Guid>();
        foreach (var id in parsed)
        {
            if (!dict.ContainsKey(id)) continue;
            if (!seen.Add(id)) continue;
            finalOrder.Add(id);
        }

        // Append missing items at the end preserving current sort
        foreach (var m in items)
        {
            if (seen.Add(m.Id))
                finalOrder.Add(m.Id);
        }

        for (var i = 0; i < finalOrder.Count; i++)
        {
            var desired = i + 1;
            var m = dict[finalOrder[i]];
            if (m.SortOrder == desired) continue;
            m.Update(desired, m.Kind, m.Title, m.Url, m.Content, m.DurationMinutes, m.IsPublished);
        }

        await _db.SaveChangesAsync(ct);
        return RedirectToPage(new { courseId });
    }
}
