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
public sealed class SetupModel : PageModel
{
    private readonly AppDbContext _db;
    public SetupModel(AppDbContext db) => _db = db;

    [FromRoute] public Guid Id { get; set; }

    public string ScenarioTitle { get; private set; } = "Сценарий";

    public sealed record CourseOpt(Guid Id, string Title);
    public sealed record PrimaryOpt(Guid Id, string Title, Guid CourseId, int? CourseOrder);

    public List<CourseOpt> Courses { get; private set; } = new();
    public List<PrimaryOpt> PrimaryOptions { get; private set; } = new();

    [BindProperty] public InputModel Input { get; set; } = new();

    public sealed class InputModel
    {
        [Display(Name = "Курс")] public Guid? CourseId { get; set; }

        [Display(Name = "Порядок в курсе")] public int? CourseOrder { get; set; }

        [Display(Name = "Вариант")] public ScenarioVariantKind VariantKind { get; set; } = ScenarioVariantKind.Primary;

        [Display(Name = "Упрощение для (Primary)")] public Guid? VariantOfScenarioId { get; set; }

        [Display(Name = "Порог прохождения (%)")]
        [Range(1, 100)]
        public int PassThresholdPercent { get; set; } = 80;
    }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        var s = await _db.Scenarios.FirstOrDefaultAsync(x => x.Id == Id, ct);
        if (s is null) return NotFound();

        ScenarioTitle = s.Title;

        Input = new InputModel
        {
            CourseId = s.CourseId,
            CourseOrder = s.CourseOrder,
            VariantKind = s.VariantKind,
            VariantOfScenarioId = s.VariantOfScenarioId,
            PassThresholdPercent = s.PassThresholdPercent
        };

        await LoadOptionsAsync(ct, Input.CourseId);

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        var s = await _db.Scenarios.FirstOrDefaultAsync(x => x.Id == Id, ct);
        if (s is null) return NotFound();

        ScenarioTitle = s.Title;

        if (!ModelState.IsValid)
        {
            await LoadOptionsAsync(ct, Input.CourseId);
            return Page();
        }

        // нормализация: если курс не выбран — order тоже должен быть null
        if (Input.CourseId is null)
            Input.CourseOrder = null;

        if (Input.CourseOrder is not null && Input.CourseOrder < 1)
        {
            ModelState.AddModelError("Input.CourseOrder", "Порядок должен быть >= 1.");
            await LoadOptionsAsync(ct, Input.CourseId);
            return Page();
        }

        // --- Variant rules ---
        if (Input.VariantKind == ScenarioVariantKind.Primary)
        {
            Input.VariantOfScenarioId = null;
            s.SetVariantPrimary();
        }
        else
        {
            if (Input.VariantOfScenarioId is null)
            {
                ModelState.AddModelError("Input.VariantOfScenarioId", "Для Easier нужно выбрать основной сценарий.");
                await LoadOptionsAsync(ct, Input.CourseId);
                return Page();
            }

            var primary = await _db.Scenarios.FirstOrDefaultAsync(x => x.Id == Input.VariantOfScenarioId.Value, ct);
            if (primary is null || primary.VariantKind != ScenarioVariantKind.Primary)
            {
                ModelState.AddModelError("Input.VariantOfScenarioId", "Выберите сценарий Primary.");
                await LoadOptionsAsync(ct, Input.CourseId);
                return Page();
            }

            // Один Easier на Primary
            var easierBusy = await _db.Scenarios
                .AnyAsync(x => x.Id != s.Id && x.VariantKind == ScenarioVariantKind.Easier && x.VariantOfScenarioId == primary.Id, ct);
            if (easierBusy)
            {
                ModelState.AddModelError("Input.VariantOfScenarioId", "Для этого Primary уже существует Easier-вариант.");
                await LoadOptionsAsync(ct, Input.CourseId);
                return Page();
            }

            // Автоподстановка CourseId / CourseOrder из Primary (как ты хотел)
            Input.CourseId = primary.CourseId;
            Input.CourseOrder = primary.CourseOrder;

            s.SetVariantEasierOf(primary.Id);
        }

        // --- Course placement ---
        if (Input.CourseId is null)
        {
            s.RemoveFromCourse();
        }
        else
        {
            s.AssignToCourse(Input.CourseId.Value, Input.CourseOrder);
        }

        // --- Threshold ---
        s.SetPassThresholdPercent(Input.PassThresholdPercent);

        // Уникальность CourseOrder для Primary внутри курса
        if (s.CourseId is Guid cid && s.VariantKind == ScenarioVariantKind.Primary && s.CourseOrder is int ord)
        {
            var orderBusy = await _db.Scenarios
                .AnyAsync(x => x.Id != s.Id && x.CourseId == cid && x.VariantKind == ScenarioVariantKind.Primary && x.CourseOrder == ord, ct);

            if (orderBusy)
            {
                ModelState.AddModelError("Input.CourseOrder", "Этот порядок уже занят другим Primary-сценарием в курсе.");
                await LoadOptionsAsync(ct, Input.CourseId);
                return Page();
            }
        }

        await _db.SaveChangesAsync(ct);

        return RedirectToPage("Index");
    }

    private async Task LoadOptionsAsync(CancellationToken ct, Guid? selectedCourseId)
    {
        Courses = await _db.Courses
            .AsNoTracking()
            .OrderBy(c => c.Title)
            .Select(c => new CourseOpt(c.Id, c.Title))
            .ToListAsync(ct);

        // Primary options: либо по выбранному курсу, либо вообще все Primary в курсах
        var primaryQuery = _db.Scenarios.AsNoTracking()
            .Where(s => s.VariantKind == ScenarioVariantKind.Primary && s.CourseId != null);

        if (selectedCourseId is Guid cid)
            primaryQuery = primaryQuery.Where(s => s.CourseId == cid);

        PrimaryOptions = await primaryQuery
            .OrderBy(s => s.CourseOrder)
            .ThenBy(s => s.Title)
            .Select(s => new PrimaryOpt(s.Id, s.Title, s.CourseId!.Value, s.CourseOrder))
            .ToListAsync(ct);
    }
}
