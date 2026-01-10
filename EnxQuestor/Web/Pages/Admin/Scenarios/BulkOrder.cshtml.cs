using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Domain.Scenarios;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Web.Pages.Admin.Scenarios;

[Authorize(Policy = Web.Authorization.CrudPolicies.Update)]
public sealed class BulkOrderModel : PageModel
{
    private readonly AppDbContext _db;
    public BulkOrderModel(AppDbContext db) => _db = db;

    public sealed record CourseOpt(Guid Id, string Title);

    public List<CourseOpt> Courses { get; private set; } = new();

    public Guid? CourseId { get; private set; }
    public string? CourseTitle { get; private set; }

    public string? WarningText { get; private set; }

    // Comma-separated Guid list reflecting the visual order after drag & drop.
    // Used by the Reorder handler to assign CourseOrder = 1..N without manual inputs.
    [BindProperty]
    public string? OrderedScenarioIds { get; set; }

    [BindProperty]
    public List<ItemInput> Items { get; set; } = new();

    public sealed class ItemInput
    {
        public Guid ScenarioId { get; set; }
        public string Title { get; set; } = "";

        [Display(Name = "CourseOrder")]
        public int? CourseOrder { get; set; }
    }

    public async Task OnGetAsync(Guid? courseId, CancellationToken ct)
    {
        await LoadPageAsync(courseId, ct);
    }

    public async Task<IActionResult> OnPostReorderAsync(Guid courseId, CancellationToken ct)
    {
        await LoadPageAsync(courseId, ct);

        if (CourseTitle is null) return NotFound();

        if (string.IsNullOrWhiteSpace(OrderedScenarioIds))
        {
            ModelState.AddModelError(string.Empty, "Не удалось определить порядок строк. Попробуйте ещё раз.");
            WarningText = BuildWarning(Items);
            return Page();
        }

        var raw = OrderedScenarioIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var ids = new List<Guid>(raw.Length);

        foreach (var s in raw)
        {
            if (!Guid.TryParse(s, out var id))
            {
                ModelState.AddModelError(string.Empty, "Некорректные данные порядка. Попробуйте ещё раз.");
                WarningText = BuildWarning(Items);
                return Page();
            }
            ids.Add(id);
        }

        // Unique order and only items from this course
        ids = ids.Distinct().ToList();

        var primaries = await _db.Scenarios
            .Where(s => s.CourseId == courseId && s.VariantKind == ScenarioVariantKind.Primary)
            .ToListAsync(ct);

        var primaryIds = primaries.Select(x => x.Id).ToHashSet();
        if (ids.Any(id => !primaryIds.Contains(id)))
        {
            ModelState.AddModelError(string.Empty, "Порядок содержит сценарии, которые не относятся к выбранному курсу.");
            WarningText = BuildWarning(Items);
            return Page();
        }

        // Assign order by the visual sequence
        var order = 1;
        foreach (var id in ids)
        {
            var scenario = primaries.FirstOrDefault(s => s.Id == id);
            if (scenario is null) continue;
            scenario.SetCourseOrder(order);
            order++;
        }

        // Any remaining primaries not present in ids get appended (shouldn't happen, but safe)
        foreach (var s in primaries.Where(s => !ids.Contains(s.Id)).OrderBy(s => s.Title))
        {
            s.SetCourseOrder(order);
            order++;
        }

        await _db.SaveChangesAsync(ct);
        return RedirectToPage(new { courseId });
    }

    public async Task<IActionResult> OnPostSaveAsync(Guid courseId, CancellationToken ct)
    {
        CourseId = courseId;

        Courses = await _db.Courses
            .AsNoTracking()
            .OrderBy(c => c.Title)
            .Select(c => new CourseOpt(c.Id, c.Title))
            .ToListAsync(ct);

        CourseTitle = Courses.FirstOrDefault(x => x.Id == courseId)?.Title
                     ?? await _db.Courses.AsNoTracking().Where(c => c.Id == courseId).Select(c => c.Title)
                         .FirstOrDefaultAsync(ct);

        if (CourseTitle is null) return NotFound();

        // validation
        foreach (var item in Items)
        {
            if (item.CourseOrder is not null && item.CourseOrder < 1)
                ModelState.AddModelError(string.Empty, $"Неверный CourseOrder для '{item.Title}'. Порядок должен быть >= 1.");
        }

        var duplicates = Items
            .Where(i => i.CourseOrder is not null)
            .GroupBy(i => i.CourseOrder!.Value)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .OrderBy(x => x)
            .ToList();

        if (duplicates.Count > 0)
            ModelState.AddModelError(string.Empty, $"Повторяющиеся значения CourseOrder: {string.Join(", ", duplicates)}.");

        if (!ModelState.IsValid)
        {
            WarningText = BuildWarning(Items);
            return Page();
        }

        var ids = Items.Select(x => x.ScenarioId).ToList();
        var scenarios = await _db.Scenarios
            .Where(s => s.CourseId == courseId && s.VariantKind == ScenarioVariantKind.Primary && ids.Contains(s.Id))
            .ToListAsync(ct);

        foreach (var s in scenarios)
        {
            var input = Items.FirstOrDefault(x => x.ScenarioId == s.Id);
            if (input is null) continue;
            s.SetCourseOrder(input.CourseOrder);
        }

        await _db.SaveChangesAsync(ct);

        return RedirectToPage(new { courseId });
    }

    public async Task<IActionResult> OnPostNormalizeAsync(Guid courseId, CancellationToken ct)
    {
        var primaries = await _db.Scenarios
            .Where(s => s.CourseId == courseId && s.VariantKind == ScenarioVariantKind.Primary)
            .OrderBy(s => s.CourseOrder)
            .ThenBy(s => s.Title)
            .ToListAsync(ct);

        var i = 1;
        foreach (var s in primaries)
        {
            s.SetCourseOrder(i);
            i++;
        }

        await _db.SaveChangesAsync(ct);
        return RedirectToPage(new { courseId });
    }

    private async Task LoadPageAsync(Guid? courseId, CancellationToken ct)
    {
        Courses = await _db.Courses
            .AsNoTracking()
            .OrderBy(c => c.Title)
            .Select(c => new CourseOpt(c.Id, c.Title))
            .ToListAsync(ct);

        CourseId = courseId;
        if (courseId is null) return;

        CourseTitle = Courses.FirstOrDefault(x => x.Id == courseId)?.Title
                     ?? await _db.Courses.AsNoTracking().Where(c => c.Id == courseId).Select(c => c.Title)
                         .FirstOrDefaultAsync(ct);

        Items = await LoadItemsAsync(courseId.Value, ct);
        WarningText = BuildWarning(Items);
    }

    private async Task<List<ItemInput>> LoadItemsAsync(Guid courseId, CancellationToken ct)
    {
        return await _db.Scenarios
            .AsNoTracking()
            .Where(s => s.CourseId == courseId && s.VariantKind == ScenarioVariantKind.Primary)
            .OrderBy(s => s.CourseOrder == null ? 9999 : s.CourseOrder)
            .ThenBy(s => s.Title)
            .Select(s => new ItemInput
            {
                ScenarioId = s.Id,
                Title = s.Title,
                CourseOrder = s.CourseOrder
            })
            .ToListAsync(ct);
    }

    private static string? BuildWarning(List<ItemInput> items)
    {
        if (items.Count == 0) return null;

        var nonNull = items.Where(x => x.CourseOrder is not null).Select(x => x.CourseOrder!.Value).ToList();
        if (nonNull.Count == 0)
            return "У сценариев не выставлен CourseOrder — они не будут отображаться как этапы курса.";

        var dups = nonNull.GroupBy(x => x).Where(g => g.Count() > 1).Select(g => g.Key).OrderBy(x => x).ToList();
        if (dups.Count > 0)
            return $"Есть дубликаты CourseOrder: {string.Join(", ", dups)}. Лучше исправить, иначе этапы могут работать непредсказуемо.";

        var ordered = nonNull.Distinct().OrderBy(x => x).ToList();
        if (ordered.First() != 1)
            return "Нумерация CourseOrder начинается не с 1 — рекомендуется нормализовать.";

        for (var i = 0; i < ordered.Count; i++)
        {
            if (ordered[i] != i + 1)
                return "В CourseOrder есть пропуски (например 1,2,4...). Это не ошибка, но чаще удобнее нормализовать 1..N.";
        }

        if (items.Any(x => x.CourseOrder is null))
            return "Часть сценариев без CourseOrder — они не будут отображаться как этапы курса.";

        return null;
    }
}
