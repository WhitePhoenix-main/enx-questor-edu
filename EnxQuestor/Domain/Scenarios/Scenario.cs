using System;
using System.Collections.Generic;
using System.Linq;
using Domain.Common;

namespace Domain.Scenarios;

public sealed class Scenario : Entity<Guid>
{
    public Guid? CourseId { get; private set; }

    /// <summary>
    /// Порядок сценария в курсе (этап). Используется для последовательного открытия.
    /// null — сценарий не участвует в порядковой логике курса.
    /// </summary>
    public int? CourseOrder { get; private set; }

    /// <summary>
    /// Вариант сценария: основной (Primary) или упрощённый (Easier).
    /// </summary>
    public ScenarioVariantKind VariantKind { get; private set; } = ScenarioVariantKind.Primary;

    /// <summary>
    /// Для Easier-варианта указывает на основной сценарий (Primary).
    /// </summary>
    public Guid? VariantOfScenarioId { get; private set; }

    /// <summary>
    /// Порог прохождения сценария в процентах от максимального балла (1..100).
    /// </summary>
    public int PassThresholdPercent { get; private set; } = 80;

    public string Title { get; private set; } = default!;
    public string Slug { get; private set; } = default!;
    public string Description { get; private set; } = "";
    public string Tags { get; private set; } = "";
    public int Difficulty { get; private set; }                    // <-- int вместо string
    public bool IsPublished { get; private set; }
    public string AuthorId { get; private set; } = default!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private readonly List<ScenarioStep> _steps = new();
    public IReadOnlyList<ScenarioStep> Steps => _steps;            // EF-friendly

    private Scenario() { } // для EF

    public static Scenario Create(
        string title,
        string slug,
        string authorId,
        int difficulty,
        string description = "",
        string tags = "",
        Guid? courseId = null)
    {
        var s = new Scenario
        {
            Id = Guid.NewGuid(),
            CourseId = courseId,
            CourseOrder = null,
            VariantKind = ScenarioVariantKind.Primary,
            VariantOfScenarioId = null,
            PassThresholdPercent = 80,
            AuthorId = GuardAuthor(authorId),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            IsPublished = false
        };
        s.SetTitle(title);
        s.SetSlug(slug);
        s.SetDifficulty(difficulty);
        s.SetDescription(description);
        s.SetTags(tags);
        return s;
    }

    public void Update(
        string title,
        string slug,
        int difficulty,
        string description,
        string tags,
        bool isPublished)
    {
        SetTitle(title);
        SetSlug(slug);
        SetDifficulty(difficulty);
        SetDescription(description);
        SetTags(tags);
        IsPublished = isPublished;
        Touch();
    }

    public void Publish(bool value)
    {
        IsPublished = value;
        Touch();
    }

    public void AssignToCourse(Guid courseId)
        => AssignToCourse(courseId, courseOrder: null);

    public void AssignToCourse(Guid courseId, int? courseOrder)
    {
        if (courseId == Guid.Empty)
            throw new ArgumentException("CourseId is required", nameof(courseId));

        CourseId = courseId;
        CourseOrder = courseOrder;
        Touch();
    }

    public void RemoveFromCourse()
    {
        CourseId = null;
        CourseOrder = null;
        Touch();
    }

    public void SetCourseOrder(int? courseOrder)
    {
        if (courseOrder is not null && courseOrder < 1)
            throw new ArgumentOutOfRangeException(nameof(courseOrder), "CourseOrder must be >= 1.");
        CourseOrder = courseOrder;
        Touch();
    }

    public void SetVariantPrimary()
    {
        VariantKind = ScenarioVariantKind.Primary;
        VariantOfScenarioId = null;
        Touch();
    }

    public void SetVariantEasierOf(Guid primaryScenarioId)
    {
        if (primaryScenarioId == Guid.Empty)
            throw new ArgumentException("Primary scenario id is required", nameof(primaryScenarioId));

        VariantKind = ScenarioVariantKind.Easier;
        VariantOfScenarioId = primaryScenarioId;
        Touch();
    }

    public void SetPassThresholdPercent(int percent)
    {
        if (percent < 1 || percent > 100)
            throw new ArgumentOutOfRangeException(nameof(percent), "PassThresholdPercent must be 1..100.");
        PassThresholdPercent = percent;
        Touch();
    }

    public void SetSteps(IEnumerable<ScenarioStep> steps)
    {
        _steps.Clear();
        _steps.AddRange(steps.OrderBy(s => s.Order));
        Touch();
    }

    // ----- инварианты / нормализация -----

    void SetTitle(string title)
    {
        if (string.IsNullOrWhiteSpace(title))
            throw new ArgumentException("Title is required", nameof(title));
        Title = title.Trim();
    }

    void SetSlug(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug))
            throw new ArgumentException("Slug is required", nameof(slug));
        Slug = slug.Trim().ToLowerInvariant();
    }

    void SetDescription(string description) => Description = (description ?? string.Empty).Trim();

    void SetTags(string tags)
    {
        if (string.IsNullOrWhiteSpace(tags)) { Tags = ""; return; }
        Tags = string.Join(",",
            tags.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(t => t.ToLowerInvariant())
                .Distinct());
    }

    void SetDifficulty(int difficulty)
    {
        // при желании поменяй допустимый диапазон
        if (difficulty < 1 || difficulty > 5)
            throw new ArgumentOutOfRangeException(nameof(difficulty), "Difficulty must be in range 1..5.");
        Difficulty = difficulty;
    }

    static string GuardAuthor(string authorId)
    {
        if (string.IsNullOrWhiteSpace(authorId))
            throw new ArgumentException("AuthorId is required", nameof(authorId));
        return authorId;
    }

    void Touch() => UpdatedAt = DateTimeOffset.UtcNow;
}
