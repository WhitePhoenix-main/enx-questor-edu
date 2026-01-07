using System;
using System.ComponentModel.DataAnnotations;
using System.Threading;
using System.Threading.Tasks;
using Domain.Users;
using Infrastructure.Persistence;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Web.Identity;

namespace Web.Pages;

[Authorize]
public sealed class ProfileSettingsModel : PageModel
{
    private readonly AppDbContext _db;
    private readonly UserManager<ApplicationUser> _um;

    [BindProperty]
    public InputModel Input { get; set; } = new();

    [TempData]
    public string? Toast { get; set; }

    public string? CurrentAvatarUrl { get; private set; }

    public sealed class InputModel
    {
        [Display(Name = "Имя отображения")]
        [StringLength(80)]
        public string? DisplayName { get; set; }

        [Display(Name = "Ссылка на аватар")]
        [StringLength(500)]
        public string? AvatarUrl { get; set; }

        [Display(Name = "О себе")]
        [StringLength(1000)]
        public string? Bio { get; set; }
    }

    public ProfileSettingsModel(AppDbContext db, UserManager<ApplicationUser> um)
    {
        _db = db;
        _um = um;
    }

    public async Task<IActionResult> OnGetAsync(CancellationToken ct)
    {
        var user = await _um.GetUserAsync(User);
        if (user is null) return Challenge();

        var profile = await _db.UserProfiles.FirstOrDefaultAsync(p => p.Id == user.Id, ct);
        if (profile is null)
        {
            profile = UserProfile.Create(user.Id);
            _db.UserProfiles.Add(profile);
            await _db.SaveChangesAsync(ct);
        }

        Input = new InputModel
        {
            DisplayName = user.DisplayName,
            AvatarUrl = profile.AvatarUrl,
            Bio = profile.Bio
        };

        CurrentAvatarUrl = profile.AvatarUrl;

        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        var user = await _um.GetUserAsync(User);
        if (user is null) return Challenge();

        if (!ModelState.IsValid)
        {
            // Подтянем текущий аватар для превью
            var p = await _db.UserProfiles.FirstOrDefaultAsync(x => x.Id == user.Id, ct);
            CurrentAvatarUrl = p?.AvatarUrl;
            return Page();
        }

        user.DisplayName = string.IsNullOrWhiteSpace(Input.DisplayName) ? null : Input.DisplayName.Trim();
        user.Touch();
        await _um.UpdateAsync(user);

        var profile = await _db.UserProfiles.FirstOrDefaultAsync(p => p.Id == user.Id, ct);
        if (profile is null)
        {
            profile = UserProfile.Create(user.Id, Input.AvatarUrl, Input.Bio ?? "");
            _db.UserProfiles.Add(profile);
        }
        else
        {
            profile.Update(Input.AvatarUrl, Input.Bio);
        }

        await _db.SaveChangesAsync(ct);
        Toast = "Профиль обновлён";

        return RedirectToPage();
    }
}
