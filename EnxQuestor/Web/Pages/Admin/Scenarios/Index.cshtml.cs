using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Domain.Scenarios;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Web.Pages.Admin.Scenarios;

[Authorize(Policy = Web.Authorization.CrudPolicies.Read)]
public sealed class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    public IndexModel(AppDbContext db) => _db = db;

    public string? Q { get; private set; }
    public Guid? CourseId { get; private set; }

    public sealed record CourseOpt(Guid Id, string Title);
    public List<CourseOpt> Courses { get; private set; } = new();

    public sealed record ScenarioRow(
        Guid Id,
        string Title,
        string Slug,
        string? CourseTitle,
        Guid? CourseId,
        int? CourseOrder,
        ScenarioVariantKind VariantKind,
        string? VariantOfTitle,
        int PassThresholdPercent,
        bool IsPublished);

    public List<ScenarioRow> Items { get; private set; } = new();

    public async Task OnGetAsync(string? q, Guid? courseId)
    {
        Q = string.IsNullOrWhiteSpace(q) ? null : q.Trim();
        CourseId = courseId;

        Courses = await _db.Courses
            .AsNoTracking()
            .OrderBy(c => c.Title)
            .Select(c => new CourseOpt(c.Id, c.Title))
            .ToListAsync();

        var query = _db.Scenarios.AsNoTracking();

        if (CourseId is Guid cid)
            query = query.Where(s => s.CourseId == cid);

        if (!string.IsNullOrWhiteSpace(Q))
            query = query.Where(s => s.Title.Contains(Q) || s.Slug.Contains(Q));

        // self-join по сценарию, чтобы показать VariantOfTitle
        Items = await (
                from s in query
                join c in _db.Courses.AsNoTracking() on s.CourseId equals c.Id into cc
                from c in cc.DefaultIfEmpty()
                join p in _db.Scenarios.AsNoTracking() on s.VariantOfScenarioId equals p.Id into pp
                from p in pp.DefaultIfEmpty()
                orderby c.Title, s.CourseOrder, s.Title
                select new ScenarioRow(
                    s.Id,
                    s.Title,
                    s.Slug,
                    c != null ? c.Title : null,
                    s.CourseId,
                    s.CourseOrder,
                    s.VariantKind,
                    p != null ? p.Title : null,
                    s.PassThresholdPercent,
                    s.IsPublished
                )
            )
            .Take(500)
            .ToListAsync();
    }
}
