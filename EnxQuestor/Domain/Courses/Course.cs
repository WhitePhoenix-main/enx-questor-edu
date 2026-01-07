using System;
using System.Linq;
using Domain.Common;

namespace Domain.Courses;

public sealed class Course : Entity<Guid>
{
    public string Title { get; private set; } = default!;
    public string Slug { get; private set; } = default!;
    public string Description { get; private set; } = "";
    public string Tags { get; private set; } = "";
    public string? CoverImageUrl { get; private set; }
    
    public string? Category { get; private set; }
    
    public int Price { get; private set; }
    
    public int Rating { get; private set; }
    
    public int Level { get; private set; }
    public bool IsPublished { get; private set; }
    public string AuthorId { get; private set; } = default!;
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset UpdatedAt { get; private set; }

    private Course() { } // EF

    public static Course Create(
        string title,
        string slug,
        string authorId,
        string description = "",
        string tags = "",
        string? coverImageUrl = null)
    {
        var c = new Course
        {
            Id = Guid.NewGuid(),
            AuthorId = GuardAuthor(authorId),
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow,
            IsPublished = false
            
        };

        c.SetTitle(title);
        c.SetSlug(slug);
        c.SetDescription(description);
        c.SetTags(tags);
        c.SetCoverImageUrl(coverImageUrl);

        return c;
    }

    public void Update(
        string title,
        string slug,
        string description,
        string tags,
        string? coverImageUrl,
        bool isPublished)
    {
        SetTitle(title);
        SetSlug(slug);
        SetDescription(description);
        SetTags(tags);
        SetCoverImageUrl(coverImageUrl);
        IsPublished = isPublished;
        Touch();
    }

    public void Publish(bool value)
    {
        IsPublished = value;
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

    void SetCoverImageUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            CoverImageUrl = null;
            return;
        }

        CoverImageUrl = url.Trim();
    }

    static string GuardAuthor(string authorId)
    {
        if (string.IsNullOrWhiteSpace(authorId))
            throw new ArgumentException("AuthorId is required", nameof(authorId));
        return authorId;
    }

    void Touch() => UpdatedAt = DateTimeOffset.UtcNow;
}
