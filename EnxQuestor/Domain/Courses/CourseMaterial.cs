using System;
using Domain.Common;

namespace Domain.Courses;

/// <summary>
/// Материал курса (статья/видео/ссылка). Используется для блока "Материалы" в кабинете курса.
/// </summary>
public sealed class CourseMaterial : Entity<Guid>
{
    public Guid CourseId { get; private set; }

    /// <summary>
    /// Порядок отображения (1..). Уникален в рамках курса.
    /// </summary>
    public int SortOrder { get; private set; }

    public CourseMaterialKind Kind { get; private set; }

    public string Title { get; private set; } = default!;

    /// <summary>
    /// Внешняя ссылка (для Link/Video) — опционально.
    /// </summary>
    public string? Url { get; private set; }

    /// <summary>
    /// Контент (markdown/текст) — опционально.
    /// </summary>
    public string? Content { get; private set; }

    /// <summary>
    /// Длительность в минутах (чаще для видео).
    /// </summary>
    public int? DurationMinutes { get; private set; }

    public bool IsPublished { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private CourseMaterial() { } // EF

    public static CourseMaterial Create(
        Guid courseId,
        int sortOrder,
        CourseMaterialKind kind,
        string title,
        string? url = null,
        string? content = null,
        int? durationMinutes = null,
        bool isPublished = true)
    {
        if (courseId == Guid.Empty)
            throw new ArgumentException("CourseId is required", nameof(courseId));
        if (sortOrder < 1)
            throw new ArgumentOutOfRangeException(nameof(sortOrder), "SortOrder must be >= 1.");
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title is required", nameof(title));

        var m = new CourseMaterial
        {
            Id = Guid.NewGuid(),
            CourseId = courseId,
            SortOrder = sortOrder,
            Kind = kind,
            Title = title.Trim(),
            Url = string.IsNullOrWhiteSpace(url) ? null : url.Trim(),
            Content = string.IsNullOrWhiteSpace(content) ? null : content.Trim(),
            DurationMinutes = durationMinutes,
            IsPublished = isPublished,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
        };

        return m;
    }

    public void Update(
        int sortOrder,
        CourseMaterialKind kind,
        string title,
        string? url,
        string? content,
        int? durationMinutes,
        bool isPublished)
    {
        if (sortOrder < 1)
            throw new ArgumentOutOfRangeException(nameof(sortOrder), "SortOrder must be >= 1.");
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title is required", nameof(title));

        SortOrder = sortOrder;
        Kind = kind;
        Title = title.Trim();
        Url = string.IsNullOrWhiteSpace(url) ? null : url.Trim();
        Content = string.IsNullOrWhiteSpace(content) ? null : content.Trim();
        DurationMinutes = durationMinutes;
        IsPublished = isPublished;
        Touch();
    }

    public void Publish(bool value)
    {
        IsPublished = value;
        Touch();
    }

    void Touch() => UpdatedAt = DateTimeOffset.UtcNow;
}
