using System;
using Domain.Common;

namespace Domain.Users;

/// <summary>
/// Прогресс пользователя для геймификации: опыт и уровень.
/// </summary>
public sealed class UserProgress : Entity<Guid>
{
    public string UserId { get; private set; } = default!;

    public int Experience { get; private set; }

    /// <summary>
    /// Количество XP на один уровень.
    /// </summary>
    public const int XpPerLevel = 250;

    /// <summary>
    /// Текущий уровень (1..).
    /// </summary>
    public int Level => 1 + (Experience / XpPerLevel);

    private UserProgress() { } // EF

    public static UserProgress Create(string userId)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("UserId is required", nameof(userId));

        return new UserProgress
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Experience = 0
        };
    }

    public int AddExperience(int delta)
    {
        if (delta <= 0) return 0;
        Experience += delta;
        return delta;
    }
}
