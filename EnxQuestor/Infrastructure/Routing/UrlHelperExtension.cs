using System;
using Microsoft.AspNetCore.Mvc;

namespace Infrastructure.Routing;

public static class UrlHelperExtensions
{
    // Razor Pages "verbs"
    private static readonly string[] Verbs =
    [
        "Get", "Post", "Put", "Delete", "Patch", "Head", "Options"
    ];

    /// <summary>
    /// Генерирует URL на Razor Page и опциональный handler.
    /// handlerMethodName обычно передаётся как nameof(PageModel.OnPostXxxAsync).
    /// </summary>
    public static string PageUrl(
        this IUrlHelper url,
        string pageName,
        string? handlerMethodName,
        object? routeValues = null,
        string? protocol = null,
        string? host = null,
        string? fragment = null)
    {
        if (url is null) throw new ArgumentNullException(nameof(url));
        if (string.IsNullOrWhiteSpace(pageName))
            throw new ArgumentException("pageName is required.", nameof(pageName));

        var handler = ToPageHandler(handlerMethodName);

        // Встроенный Url.Page умеет сам добавлять ?handler=...
        var result = url.Page(pageName, handler, routeValues, protocol, host, fragment);

        return result ?? throw new InvalidOperationException(
            $"Failed to generate URL for page '{pageName}' (handler: '{handler ?? "<none>"}').");
    }

    /// <summary>
    /// Преобразует имя метода PageModel (OnPostToggleDateAsync) в pageHandler (ToggleDate).
    /// OnGet/OnPost без суффикса handler -> null (handler не нужен).
    /// </summary>
    public static string? ToPageHandler(string? handlerMethodName)
    {
        if (string.IsNullOrWhiteSpace(handlerMethodName))
            return null;

        var name = handlerMethodName.Trim();

        // Если передали уже готовый handler ("ToggleDate") — оставляем как есть
        if (!name.StartsWith("On", StringComparison.Ordinal))
            return name;

        // Убираем Async
        if (name.EndsWith("Async", StringComparison.Ordinal))
            name = name[..^5];

        // Убираем On
        name = name.Length >= 2 ? name[2..] : "";

        // Ищем префикс-verb: Get/Post/...
        foreach (var verb in Verbs)
        {
            // OnGet / OnGetAsync, OnPost / OnPostAsync -> handler не нужен
            if (name.Equals(verb, StringComparison.Ordinal))
                return null;

            // OnPostToggleDate -> ToggleDate
            if (name.StartsWith(verb, StringComparison.Ordinal))
            {
                var rest = name.Substring(verb.Length);
                return string.IsNullOrEmpty(rest) ? null : rest;
            }
        }

        // Неожиданный паттерн: OnSomething -> Something
        return string.IsNullOrEmpty(name) ? null : name;
    }
}
