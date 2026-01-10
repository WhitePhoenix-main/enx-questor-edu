using System;
using Domain.Common;

namespace Domain.Courses;

/// <summary>
/// Сертификат о завершении курса (заглушка).
/// </summary>
public sealed class CourseCertificate : Entity<Guid>
{
    public string UserId { get; private set; } = default!;
    public Guid CourseId { get; private set; }
    public string CertificateNumber { get; private set; } = default!;
    public DateTimeOffset IssuedAt { get; private set; }

    private CourseCertificate() { } // EF

    public static CourseCertificate Issue(string userId, Guid courseId, string certificateNumber)
    {
        if (string.IsNullOrWhiteSpace(userId))
            throw new ArgumentException("UserId is required", nameof(userId));
        if (courseId == Guid.Empty)
            throw new ArgumentException("CourseId is required", nameof(courseId));
        if (string.IsNullOrWhiteSpace(certificateNumber))
            throw new ArgumentException("CertificateNumber is required", nameof(certificateNumber));

        return new CourseCertificate
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            CourseId = courseId,
            CertificateNumber = certificateNumber,
            IssuedAt = DateTimeOffset.UtcNow
        };
    }
}
