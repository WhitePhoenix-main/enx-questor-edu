using System;
using Domain.Common;

namespace Domain.Users;

/// <summary>
/// Расширенный профиль пользователя (аватар/о себе).
/// Identity остаётся в отдельном контексте, поэтому базовые поля (email и т.п.) — там.
/// </summary>
public sealed class UserProfile : Entity<string>
{
    /// <summary>
    /// Id = UserId из ASP.NET Identity.
    /// </summary>
    public string UserId => Id;

    public string? AvatarUrl { get; private set; }
    public string Bio { get; private set; } = "";
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private UserProfile() { } // EF

    public static UserProfile Create(string userId, string? avatarUrl = null, string bio = "")
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("UserId is required", nameof(userId));

        var now = DateTimeOffset.UtcNow;

        var p = new UserProfile
        {
            Id = userId,
            CreatedAt = now,
            UpdatedAt = now,
        };

        p.SetAvatarUrl(avatarUrl);
        p.SetBio(bio);
        return p;
    }

    public void Update(string? avatarUrl, string? bio)
    {
        SetAvatarUrl(avatarUrl);
        SetBio(bio ?? "");
        UpdatedAt = DateTimeOffset.UtcNow;
    }

    void SetAvatarUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            AvatarUrl = null;
            return;
        }

        AvatarUrl = url.Trim();
    }

    void SetBio(string bio)
    {
        Bio = (bio ?? string.Empty).Trim();
        if (Bio.Length > 1000)
            Bio = Bio[..1000];
    }
}
