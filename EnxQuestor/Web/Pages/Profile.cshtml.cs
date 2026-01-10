using System;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Domain.Attempts;
using Domain.Users;
using Web.Identity;

namespace Web.Pages.Me;

[Authorize]
public sealed class ProfileModel : PageModel
{
    private readonly AppDbContext _db;                      // доменная БД
    private readonly UserManager<ApplicationUser> _um;      // ASP.NET Identity

    public string DisplayName { get; private set; } = "";
    public string? Email { get; private set; }
    public string? AvatarUrl { get; private set; }
    public string Bio { get; private set; } = "";

    public int CoursesCount { get; private set; }
    public int CompletedScenariosCount { get; private set; }
    public int TotalScore { get; private set; }
    public int AchievementsCount { get; private set; }

    public string? TelegramId { get; private set; }
    public string? TelegramUsername { get; private set; }

    public string? OneTimeCode { get; private set; }
    public DateTimeOffset? OneTimeCodeExpiresAt { get; private set; }

    public ProfileModel(AppDbContext db, UserManager<ApplicationUser> um)
    {
        _db = db;
        _um = um;
    }

    public async Task<IActionResult> OnGetAsync()
    {
        var user = await _um.GetUserAsync(User);
        if (user is null) return Challenge();

        DisplayName = string.IsNullOrWhiteSpace(user.DisplayName) ? (user.UserName ?? "Пользователь") : user.DisplayName;
        Email = user.Email;

        TelegramId = user.TelegramId;
        TelegramUsername = user.TelegramUsername;

        var profile = await _db.UserProfiles.FirstOrDefaultAsync(p => p.Id == user.Id);
        if (profile is null)
        {
            profile = UserProfile.Create(user.Id);
            _db.UserProfiles.Add(profile);
            await _db.SaveChangesAsync();
        }

        AvatarUrl = profile.AvatarUrl;
        Bio = profile.Bio;

        CoursesCount = await _db.CourseEnrollments.CountAsync(e => e.UserId == user.Id);
        CompletedScenariosCount = await _db.Attempts
            .CountAsync(a => a.UserId == user.Id && (a.Status == AttemptStatus.Completed || a.Status == AttemptStatus.Reviewed));
        TotalScore = await _db.Attempts
            .Where(a => a.UserId == user.Id && (a.Status == AttemptStatus.Completed || a.Status == AttemptStatus.Reviewed))
            .SumAsync(a => (int?)a.Score) ?? 0;
        AchievementsCount = await _db.UserAchievements.CountAsync(a => a.UserId == user.Id);

        // Telegram: показываем уже активный код (если есть)
        var now = DateTimeOffset.UtcNow;
        var active = await _db.TelegramLinks
            .Where(t => t.UserId == user.Id && t.ConsumedAt == null && t.ExpiresAt > now)
            .OrderByDescending(t => t.ExpiresAt)
            .FirstOrDefaultAsync();

        OneTimeCode = active?.OneTimeCode;
        OneTimeCodeExpiresAt = active?.ExpiresAt;

        return Page();
    }

    public async Task<IActionResult> OnPostGenerateAsync()
    {
        var user = await _um.GetUserAsync(User);
        if (user is null) return Challenge();

        if (!string.IsNullOrWhiteSpace(user.TelegramId))
            return RedirectToPage();

        var now = DateTimeOffset.UtcNow;
        var existing = await _db.TelegramLinks
            .Where(t => t.UserId == user.Id && t.ConsumedAt == null && t.ExpiresAt > now)
            .OrderByDescending(t => t.ExpiresAt)
            .FirstOrDefaultAsync();

        if (existing is not null)
        {
            OneTimeCode = existing.OneTimeCode;
            OneTimeCodeExpiresAt = existing.ExpiresAt;
            return await OnGetAsync();
        }

        // Генерируем новый код. Вероятность коллизии минимальная, но индекс на OneTimeCode всё равно ловит.
        string code;
        do
        {
            code = Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        } while (await _db.TelegramLinks.AnyAsync(t => t.OneTimeCode == code));

        var expires = DateTimeOffset.UtcNow.AddMinutes(15);
        var link = Domain.Telegram.TelegramLink.Create(user.Id, code, expires);
        _db.TelegramLinks.Add(link);
        await _db.SaveChangesAsync();

        OneTimeCode = code;
        OneTimeCodeExpiresAt = expires;
        return await OnGetAsync();
    }
}