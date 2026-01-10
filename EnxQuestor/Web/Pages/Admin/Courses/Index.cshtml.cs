using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Web.Authorization;

namespace Web.Pages.Admin.Courses;

public class IndexModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly IAuthorizationService _auth;

    public IndexModel(AppDbContext db, IAuthorizationService auth)
    {
        _db = db;
        _auth = auth;
    }

    public sealed record Row(Guid Id, string Title, string Slug, bool IsPublished, int ScenariosCount);

    public List<Row> Items { get; private set; } = new();

    [Display(Name = "Поиск")]
    public string? Q { get; private set; }

    public bool CanCreate { get; private set; }
    public bool CanUpdate { get; private set; }
    public bool CanDelete { get; private set; }

    public async Task OnGetAsync(string? q)
    {
        Q = q;

        var query = _db.Courses.AsQueryable();

        if (!string.IsNullOrWhiteSpace(q))
        {
            var like = $"%{q.Trim()}%";
            query = query.Where(c =>
                EF.Functions.ILike(c.Title, like) ||
                EF.Functions.ILike(c.Description, like) ||
                EF.Functions.ILike(c.Tags, like));
        }

        Items = await query
            .OrderByDescending(c => c.IsPublished)
            .ThenBy(c => c.Title)
            .Select(c => new Row(
                c.Id,
                c.Title,
                c.Slug,
                c.IsPublished,
                _db.Scenarios.Count(s => s.CourseId == c.Id)
            ))
            .ToListAsync();

        /*CanCreate = (await _auth.AuthorizeAsync(User, null, CrudPolicies.Create)).Succeeded;
        CanUpdate = (await _auth.AuthorizeAsync(User, null, CrudPolicies.Update)).Succeeded;
        CanDelete = (await _auth.AuthorizeAsync(User, null, CrudPolicies.Delete)).Succeeded;*/
    }
}
