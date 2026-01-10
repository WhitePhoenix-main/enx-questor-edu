using System;
using System.Linq;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Domain.Achievements;
using Domain.Courses;
using Domain.Scenarios;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Infrastructure.Persistence;

public static class DataSeeder
{
    /// <summary>
    /// Сидит доменные данные. Identity-юзеров/ролей НЕ трогаем.
    /// teacherId — Id пользователя-преподавателя, которому будут принадлежать сценарии.
    /// </summary>
    public static async Task SeedAsync(IServiceProvider sp, string teacherId, CancellationToken ct = default)
    {
        using var scope = sp.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

        // ----- Courses -----
        var hasCourses = await db.Courses.AnyAsync(ct);
        Course? demoCourse = null;

        if (!hasCourses)
        {
            demoCourse = Course.Create(
                title: "Демо-курс: основы разработки",
                slug: "demo-dev-basics",
                authorId: teacherId,
                description: "Небольшой демонстрационный курс, который объединяет несколько сценариев.",
                tags: "demo,dev",
                coverImageUrl: null);
            demoCourse.Publish(true);
            db.Courses.Add(demoCourse);
            await db.SaveChangesAsync(ct);
        }

        var courseId = demoCourse?.Id
                      ?? await db.Courses.AsNoTracking().Select(c => (Guid?)c.Id).FirstOrDefaultAsync(ct);

        // ----- Scenarios (Primary + Easier) -----
        var hasScenarios = await db.Scenarios.AnyAsync(ct);
        if (!hasScenarios && courseId is Guid cid)
        {
            // Primary #1
            var sc1 = Scenario.Create(
                "Введение в SOLID", "solid-intro", teacherId, 1,
                "Теория + проверка ключевых принципов.", "oop,solid",
                courseId: cid);
            sc1.AssignToCourse(cid, 1);
            sc1.SetVariantPrimary();
            sc1.SetPassThresholdPercent(80);

            var sc1_s1 = JsonSerializer.Serialize(new { md = "## Принципы SOLID" });
            var sc1_s2 = JsonSerializer.Serialize(new
            {
                question = "Что означает S?",
                options = new[] { "Single", "Simple", "Solid" },
                correct = "Single"
            });
            var sc1_s3 = JsonSerializer.Serialize(new
            {
                prompt = "Опишите SRP",
                keywords = new[] { "responsibility", "ответственность" }
            });
            var sc1_s4 = JsonSerializer.Serialize(new
            {
                question = "Выберите принципы",
                options = new[] { "SRP", "DRY", "LSP" },
                correct = new[] { "SRP", "LSP" }
            });

            sc1.SetSteps(new[]
            {
                ScenarioStep.Create(sc1.Id, 1, ScenarioStepType.Text,        sc1_s1, 0, "Теория"),
                ScenarioStep.Create(sc1.Id, 2, ScenarioStepType.Single,      sc1_s2, 5, "Single"),
                ScenarioStep.Create(sc1.Id, 3, ScenarioStepType.ShortAnswer, sc1_s3, 5, "SRP"),
                ScenarioStep.Create(sc1.Id, 4, ScenarioStepType.Multi,       sc1_s4, 5, "Принципы"),
            });
            sc1.Publish(true);

            // Easier for #1 (открывается после 3 провалов)
            var sc1Easy = Scenario.Create(
                "Введение в SOLID (упрощённо)", "solid-intro-easy", teacherId, 1,
                "Упрощённая версия для закрепления ключевых идей.", "oop,solid",
                courseId: cid);
            sc1Easy.AssignToCourse(cid, 1);
            sc1Easy.SetVariantEasierOf(sc1.Id);
            sc1Easy.SetPassThresholdPercent(60);

            var sc1e_s1 = JsonSerializer.Serialize(new { md = "### SOLID — 5 принципов" });
            var sc1e_s2 = JsonSerializer.Serialize(new
            {
                question = "S — это...",
                options = new[] { "Single Responsibility", "Simple", "Solid" },
                correct = "Single Responsibility"
            });
            var sc1e_s3 = JsonSerializer.Serialize(new
            {
                question = "LSP относится к...",
                options = new[] { "наследованию", "логированию", "архитектуре MVC" },
                correct = "наследованию"
            });

            sc1Easy.SetSteps(new[]
            {
                ScenarioStep.Create(sc1Easy.Id, 1, ScenarioStepType.Text,   sc1e_s1, 0, "Теория"),
                ScenarioStep.Create(sc1Easy.Id, 2, ScenarioStepType.Single, sc1e_s2, 5, "S"),
                ScenarioStep.Create(sc1Easy.Id, 3, ScenarioStepType.Single, sc1e_s3, 5, "LSP"),
            });
            sc1Easy.Publish(true);

            // Primary #2
            var sc2 = Scenario.Create(
                "Тест по Git", "git-quiz", teacherId, 1,
                "Быстрый квиз по Git.", "git",
                courseId: cid);
            sc2.AssignToCourse(cid, 2);
            sc2.SetVariantPrimary();
            sc2.SetPassThresholdPercent(70);

            var sc2_s1 = JsonSerializer.Serialize(new
            {
                question = "Команда для коммита?",
                options = new[] { "git push", "git commit", "git log" },
                correct = "git commit"
            });
            var sc2_s2 = JsonSerializer.Serialize(new
            {
                prompt = "Как создать ветку?",
                keywords = new[] { "git", "branch" }
            });

            sc2.SetSteps(new[]
            {
                ScenarioStep.Create(sc2.Id, 1, ScenarioStepType.Single,      sc2_s1, 5, "Commit"),
                ScenarioStep.Create(sc2.Id, 2, ScenarioStepType.ShortAnswer, sc2_s2, 5, "Branch"),
            });
            sc2.Publish(true);

            db.Scenarios.AddRange(sc1, sc1Easy, sc2);
            await db.SaveChangesAsync(ct);
        }

        // ----- Course materials -----
        if (courseId is Guid mcid)
        {
            var hasMaterials = await db.CourseMaterials.AnyAsync(m => m.CourseId == mcid, ct);
            if (!hasMaterials)
            {
                var m1 = CourseMaterial.Create(
                    mcid,
                    sortOrder: 1,
                    kind: CourseMaterialKind.Article,
                    title: "Шпаргалка по SOLID",
                    url: null,
                    content: "Короткая шпаргалка по принципам SOLID с примерами и типичными ошибками.");

                var m2 = CourseMaterial.Create(
                    mcid,
                    sortOrder: 2,
                    kind: CourseMaterialKind.Video,
                    title: "SOLID за 15 минут",
                    url: "https://www.youtube.com/",
                    content: "Подборка: посмотрите любой ролик по SOLID и отметьте для себя 3 инсайта.",
                    durationMinutes: 15);

                var m3 = CourseMaterial.Create(
                    mcid,
                    sortOrder: 3,
                    kind: CourseMaterialKind.Link,
                    title: "Документация Git",
                    url: "https://git-scm.com/docs",
                    content: "Официальная документация Git — полезно при прохождении этапа #2.");

                db.CourseMaterials.AddRange(m1, m2, m3);
                await db.SaveChangesAsync(ct);
            }
        }

        // ----- Achievements (upsert) -----
        await EnsureAchievementAsync(
            db,
            code: "first_complete",
            title: "Первый шаг",
            rule: new { type = "FirstCompletion" },
            desc: "Первое завершение сценария",
            ct);

        await EnsureAchievementAsync(
            db,
            code: "three_completes",
            title: "Три в ряд",
            rule: new { type = "CompleteScenarios", count = 3 },
            desc: "Завершите 3 сценария",
            ct);

        await EnsureAchievementAsync(
            db,
            code: "perfect_test",
            title: "Идеал",
            rule: new { type = "PerfectTest" },
            desc: "Пройдите тест без ошибок",
            ct);

        await EnsureAchievementAsync(
            db,
            code: "first_course_complete",
            title: "Первый курс",
            rule: new { type = "Manual" },
            desc: "Завершите первый курс",
            ct);
    }

    private static async Task EnsureAchievementAsync(
        AppDbContext db,
        string code,
        string title,
        object rule,
        string desc,
        CancellationToken ct)
    {
        var exists = await db.Achievements.AnyAsync(a => a.Code == code, ct);
        if (exists) return;

        db.Achievements.Add(
            Achievement.Create(
                code,
                title,
                JsonSerializer.Serialize(rule),
                iconUrl: null,
                desc: desc));

        await db.SaveChangesAsync(ct);
    }
}
