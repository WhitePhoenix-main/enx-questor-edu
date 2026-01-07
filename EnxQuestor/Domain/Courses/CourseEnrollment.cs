using System;
using Domain.Common;

namespace Domain.Courses;

/// <summary>
/// Связь «пользователь записан на курс».
/// Данные хранятся в AppDbContext (доменная БД). UserId — из Identity.
/// </summary>
public sealed class CourseEnrollment : Entity<Guid>
{
    public Guid CourseId { get; private set; }
    public string UserId { get; private set; } = default!;
    public DateTimeOffset EnrolledAt { get; private set; }
    public DateTimeOffset? LastActivityAt { get; private set; }

    public void TouchActivity()
    {
        LastActivityAt = DateTimeOffset.UtcNow;
    }

    private CourseEnrollment() { } // EF

    public static CourseEnrollment Create(Guid courseId, string userId)
    {
        if (courseId == Guid.Empty) throw new ArgumentException("CourseId is required", nameof(courseId));
        if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("UserId is required", nameof(userId));

        return new CourseEnrollment
        {
            Id = Guid.NewGuid(),
            CourseId = courseId,
            UserId = userId.Trim(),
            EnrolledAt = DateTimeOffset.UtcNow
        };
    }
}
