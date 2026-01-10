using System;
using Domain.Common;

namespace Domain.Courses;

/// <summary>
/// Факт записи пользователя на курс.
/// </summary>
public sealed class CourseEnrollment : Entity<Guid>
{
    public string UserId { get; private set; } = default!;
    public Guid CourseId { get; private set; }
    public DateTimeOffset EnrolledAt { get; private set; }
    public DateTimeOffset? CompletedAt { get; private set; }
    
    public DateTimeOffset? LastActivityAt { get; private set; }

    private CourseEnrollment() { } // EF

    public static CourseEnrollment Create(string userId, Guid courseId)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("UserId is required", nameof(userId));
        if (courseId == Guid.Empty)
            throw new ArgumentException("CourseId is required", nameof(courseId));

        return new CourseEnrollment
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CourseId = courseId,
            EnrolledAt = DateTimeOffset.UtcNow
        };
    }

    public void Complete()
    {
        if (CompletedAt is not null) return;
        CompletedAt = DateTimeOffset.UtcNow;
    }
}
