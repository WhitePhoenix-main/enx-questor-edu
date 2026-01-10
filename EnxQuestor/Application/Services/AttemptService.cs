using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Application.Abstractions;
using Application.DTO;
using Domain.Achievements;
using Domain.Attempts;
using Domain.Attempts.Events;
using Domain.Common;
using Domain.Courses;
using Domain.Scenarios;
using Domain.Users;
using Microsoft.EntityFrameworkCore;

namespace Application.Services;

public sealed class AttemptService : IAttemptService
{
    private const int MaxFailuresBeforeEasier = 3;
    private const int ScenarioCompletionBonusXp = 25;
    private const int CourseCompletionBonusXp = 200;

    private readonly DbContext _db;
    private readonly IDomainEventPublisher _events;

    public AttemptService(DbContext db, IDomainEventPublisher events)
    {
        _db = db;
        _events = events;
    }

    public async Task<StartAttemptResponse> StartAsync(string userId, StartAttemptRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(userId)) throw new ArgumentException("UserId is required", nameof(userId));
        if (req.ScenarioId == Guid.Empty) throw new ArgumentException("ScenarioId is required", nameof(req));

        // 1) Разрешаем сценарий с учётом вариативности (Primary/Easier) и ограничений курса
        var scenarioId = await ResolveScenarioForStartAsync(userId, req.ScenarioId, ct);

        // 2) Идемпотентность: если уже есть активная попытка — вернём её
        var existing = await _db.Set<Attempt>()
            .Where(a => a.UserId == userId && a.ScenarioId == scenarioId && a.Status == AttemptStatus.InProgress)
            .Select(a => a.Id)
            .FirstOrDefaultAsync(ct);

        if (existing != Guid.Empty)
            return new StartAttemptResponse(existing);

        // 3) Шаги сценария в порядке
        var stepIds = await _db.Set<ScenarioStep>()
            .Where(s => s.ScenarioId == scenarioId)
            .OrderBy(s => s.Order)
            .Select(s => s.Id)
            .ToListAsync(ct);

        if (stepIds.Count == 0)
            throw new InvalidOperationException("У сценария нет шагов.");

        // 4) Доменная фабрика
        var attempt = Attempt.Start(scenarioId, userId, stepIds);

        _db.Add(attempt);
        await _db.SaveChangesAsync(ct);

        return new StartAttemptResponse(attempt.Id);
    }

    public async Task<AnswerResponse> AnswerAsync(string userId, AnswerRequest req, CancellationToken ct)
    {
        if (req.AttemptId == Guid.Empty || req.StepId == Guid.Empty)
            throw new ArgumentException("Invalid ids");
        if (string.IsNullOrWhiteSpace(req.AnswerJson) || req.AnswerJson.Length > 4000)
            throw new ArgumentException("Invalid answer payload");

        var attempt = await _db.Set<Attempt>()
                          .Include(a => a.Steps)
                          .FirstOrDefaultAsync(a => a.Id == req.AttemptId && a.UserId == userId, ct)
                      ?? throw new InvalidOperationException("Попытка не найдена.");

        if (attempt.Status != AttemptStatus.InProgress)
            throw new InvalidOperationException("Попытка уже завершена.");

        var step = attempt.Steps.FirstOrDefault(s => s.StepId == req.StepId)
                   ?? throw new InvalidOperationException("Шаг не принадлежит попытке.");

        var oldScore = step.ScoreAwarded;
        var oldCorrect = step.IsCorrect == true;

        var scenarioStep = await _db.Set<ScenarioStep>().FirstAsync(x => x.Id == step.StepId, ct);
        (bool isAuto, bool isCorrect, int newScore) = AutoCheck(scenarioStep, req.AnswerJson);

        // clamp score just in case
        if (newScore < 0) newScore = 0;
        if (newScore > scenarioStep.MaxScore) newScore = scenarioStep.MaxScore;

        int deltaScore = 0;
        int xpAwarded = 0;

        if (isAuto)
        {
            step.SaveAutoCheck(req.AnswerJson, isCorrect, newScore);

            // анти-фарм: начисляем только дельту
            deltaScore = Math.Max(0, newScore - oldScore);
            if (deltaScore > 0)
                attempt.AwardScore(deltaScore);

            // XP только за верный шаг впервые
            if (isCorrect && !oldCorrect && deltaScore > 0)
            {
                xpAwarded = deltaScore;
                await AddUserXpAsync(userId, xpAwarded, ct);
            }

            await _db.SaveChangesAsync(ct);
        }
        else
        {
            // Ручная проверка: сохраняем ответ, но не трогаем очки
            step.SaveAutoCheck(req.AnswerJson, step.IsCorrect ?? false, step.ScoreAwarded);
            await _db.SaveChangesAsync(ct);
        }

        var progress = await GetOrCreateUserProgressAsync(userId, ct);
        return new AnswerResponse(step.IsCorrect ?? false, deltaScore, xpAwarded, progress.Experience, progress.Level);
    }

    public async Task<FinishAttemptResponse> FinishAsync(string userId, FinishAttemptRequest req, CancellationToken ct)
    {
        var attempt = await _db.Set<Attempt>()
                          .FirstOrDefaultAsync(a => a.Id == req.AttemptId && a.UserId == userId, ct)
                      ?? throw new InvalidOperationException("Попытка не найдена.");

        if (attempt.Status != AttemptStatus.InProgress)
            throw new InvalidOperationException("Попытка уже завершена.");

        var scenario = await _db.Set<Scenario>()
                          .AsNoTracking()
                          .FirstOrDefaultAsync(s => s.Id == attempt.ScenarioId, ct)
                      ?? throw new InvalidOperationException("Сценарий не найден.");

        var passScore = await GetScenarioPassScoreAsync(scenario, ct);
        var passed = attempt.Score >= passScore;

        attempt.Finish();
        await _db.SaveChangesAsync(ct);

        // событие завершения попытки (как раньше)
        await _events.PublishAsync(
            new AttemptCompletedEvent(attempt.Id, attempt.UserId, attempt.ScenarioId, attempt.Score), ct);

        int xpAwarded = 0;
        if (passed)
        {
            xpAwarded += ScenarioCompletionBonusXp;
        }

        Guid? courseId = scenario.CourseId;
        bool courseCompleted = false;
        CourseCertificate? cert = null;

        if (passed && courseId is Guid cid)
        {
            // если по какой-то причине записи нет — создадим (на всякий случай)
            var enrollment = await _db.Set<CourseEnrollment>()
                .FirstOrDefaultAsync(e => e.UserId == userId && e.CourseId == cid, ct);
            if (enrollment is null)
            {
                enrollment = CourseEnrollment.Create(userId, cid);
                _db.Add(enrollment);
                await _db.SaveChangesAsync(ct);
            }

            if (enrollment.CompletedAt is null)
            {
                courseCompleted = await IsCourseCompletedAsync(userId, cid, ct);
                if (courseCompleted)
                {
                    enrollment.Complete();

                    // сертификат
                    cert = await _db.Set<CourseCertificate>()
                        .FirstOrDefaultAsync(c => c.UserId == userId && c.CourseId == cid, ct);

                    if (cert is null)
                    {
                        var number = GenerateCertificateNumber(cid, userId);
                        cert = CourseCertificate.Issue(userId, cid, number);
                        _db.Add(cert);
                    }

                    // бонус XP за курс
                    xpAwarded += CourseCompletionBonusXp;

                    // достижение (если добавлено)
                    await AwardAchievementIfExistsAsync(userId, "first_course_complete", ct);

                    await _db.SaveChangesAsync(ct);
                }
            }
        }

        if (xpAwarded > 0)
            await AddUserXpAsync(userId, xpAwarded, ct);

        var progress = await GetOrCreateUserProgressAsync(userId, ct);

        return new FinishAttemptResponse(
            attempt.Id,
            attempt.Score,
            passed,
            xpAwarded,
            courseId,
            courseCompleted,
            cert?.Id,
            cert?.CertificateNumber);
    }

    public async Task<AttemptViewDto> GetAsync(string userId, Guid attemptId, CancellationToken ct)
    {
        var attempt = await _db.Set<Attempt>()
                          .Include(a => a.Steps)
                          .FirstOrDefaultAsync(a => a.Id == attemptId && a.UserId == userId, ct)
                      ?? throw new InvalidOperationException("Попытка не найдена.");

        return new AttemptViewDto(
            attempt.Id,
            attempt.Status.ToString(),
            attempt.Score,
            attempt.StartedAt,
            attempt.FinishedAt,
            attempt.Steps.Select(s => new AttemptStepViewDto(s.StepId, s.AnswerJson, s.IsCorrect, s.ScoreAwarded))
                .ToList());
    }

    // ---------------------------
    // Course gating + variants
    // ---------------------------

    private async Task<Guid> ResolveScenarioForStartAsync(string userId, Guid requestedScenarioId, CancellationToken ct)
    {
        var scenario = await _db.Set<Scenario>().AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == requestedScenarioId, ct)
            ?? throw new InvalidOperationException("Сценарий не найден.");

        // Для курсовых сценариев: пользователь должен быть записан
        await EnsureEnrolledIfCourseAsync(userId, scenario.CourseId, ct);

        // Если запросили Easier напрямую — проверим, что он разблокирован
        if (scenario.VariantKind == ScenarioVariantKind.Easier)
        {
            if (scenario.VariantOfScenarioId is null)
                throw new InvalidOperationException("Easier-сценарий не привязан к основному.");

            var primary = await _db.Set<Scenario>().AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == scenario.VariantOfScenarioId.Value, ct)
                ?? throw new InvalidOperationException("Основной сценарий для Easier не найден.");

            // Гейтинг по основному сценарию (порядок курса)
            await EnsureCourseGateAsync(userId, primary, ct);

            var failed = await CountFailedAttemptsAsync(userId, primary, ct);
            if (failed < MaxFailuresBeforeEasier)
                throw new InvalidOperationException("Упрощённый сценарий доступен только после 3 неудачных попыток основного.");

            return scenario.Id;
        }

        // Primary (или старый сценарий): проверяем порядок курса
        await EnsureCourseGateAsync(userId, scenario, ct);

        // Если этап уже пройден (Primary или Easier) — не переключаем
        var alreadyPassed = await HasPassedPrimaryOrEasierAsync(userId, scenario.Id, ct);
        if (!alreadyPassed)
        {
            // Если после 3 провалов — переключаем на Easier (если он есть)
            var easierId = await _db.Set<Scenario>()
                .AsNoTracking()
                .Where(s => s.VariantOfScenarioId == scenario.Id && s.VariantKind == ScenarioVariantKind.Easier)
                .Select(s => (Guid?)s.Id)
                .FirstOrDefaultAsync(ct);

            if (easierId is Guid eid)
            {
                var failed = await CountFailedAttemptsAsync(userId, scenario, ct);
                if (failed >= MaxFailuresBeforeEasier)
                    return eid;
            }
        }

        return scenario.Id;
    }

    private async Task EnsureEnrolledIfCourseAsync(string userId, Guid? courseId, CancellationToken ct)
    {
        if (courseId is not Guid cid) return;

        var enrolled = await _db.Set<CourseEnrollment>()
            .AnyAsync(e => e.UserId == userId && e.CourseId == cid, ct);

        if (!enrolled)
            throw new InvalidOperationException("Пользователь не записан на курс.");
    }

    private async Task EnsureCourseGateAsync(string userId, Scenario scenario, CancellationToken ct)
    {
        if (scenario.CourseId is not Guid cid) return;
        if (scenario.CourseOrder is null || scenario.CourseOrder <= 1) return;

        // предыдущий этап: берём Primary этого этапа
        var currentOrder = scenario.CourseOrder.Value;

        // предыдущий этап: берём Primary с максимальным CourseOrder, который меньше текущего
        var prevPrimary = await _db.Set<Scenario>()
            .AsNoTracking()
            .Where(s => s.CourseId == cid && s.VariantKind == ScenarioVariantKind.Primary && s.CourseOrder != null && s.CourseOrder < currentOrder)
            .OrderByDescending(s => s.CourseOrder)
            .FirstOrDefaultAsync(ct);

        if (prevPrimary is null) return; // нет предыдущего — не блокируем

        var passed = await HasPassedPrimaryOrEasierAsync(userId, prevPrimary.Id, ct);
        if (!passed)
            throw new InvalidOperationException("Сценарий пока недоступен. Сначала пройдите предыдущий этап курса.");
    }

    private async Task<bool> HasPassedPrimaryOrEasierAsync(string userId, Guid primaryScenarioId, CancellationToken ct)
    {
        var ids = await _db.Set<Scenario>()
            .AsNoTracking()
            .Where(s => s.Id == primaryScenarioId ||
                        (s.VariantOfScenarioId == primaryScenarioId && s.VariantKind == ScenarioVariantKind.Easier))
            .Select(s => s.Id)
            .ToListAsync(ct);

        if (ids.Count == 0) return false;

        foreach (var sid in ids)
        {
            var s = await _db.Set<Scenario>().AsNoTracking().FirstAsync(x => x.Id == sid, ct);
            var passScore = await GetScenarioPassScoreAsync(s, ct);

            var ok = await _db.Set<Attempt>()
                .AnyAsync(a => a.UserId == userId && a.ScenarioId == sid && a.Status == AttemptStatus.Completed &&
                               a.Score >= passScore, ct);
            if (ok) return true;
        }

        return false;
    }

    private async Task<int> CountFailedAttemptsAsync(string userId, Scenario primaryScenario, CancellationToken ct)
    {
        var passScore = await GetScenarioPassScoreAsync(primaryScenario, ct);

        return await _db.Set<Attempt>()
            .Where(a => a.UserId == userId && a.ScenarioId == primaryScenario.Id && a.Status == AttemptStatus.Completed)
            .CountAsync(a => a.Score < passScore, ct);
    }

    private async Task<int> GetScenarioPassScoreAsync(Scenario scenario, CancellationToken ct)
    {
        var maxScore = await _db.Set<ScenarioStep>()
            .Where(s => s.ScenarioId == scenario.Id)
            .SumAsync(s => (int?)s.MaxScore, ct) ?? 0;

        if (maxScore <= 0) return 1;

        var pass = (int)Math.Ceiling(maxScore * (scenario.PassThresholdPercent / 100.0));
        return Math.Max(1, pass);
    }

    private async Task<bool> IsCourseCompletedAsync(string userId, Guid courseId, CancellationToken ct)
    {
        var primaries = await _db.Set<Scenario>()
            .AsNoTracking()
            .Where(s => s.CourseId == courseId && s.VariantKind == ScenarioVariantKind.Primary && s.CourseOrder != null)
            .OrderBy(s => s.CourseOrder)
            .Select(s => s.Id)
            .ToListAsync(ct);

        if (primaries.Count == 0) return false;

        foreach (var p in primaries)
        {
            var ok = await HasPassedPrimaryOrEasierAsync(userId, p, ct);
            if (!ok) return false;
        }

        return true;
    }

    private async Task<UserProgress> GetOrCreateUserProgressAsync(string userId, CancellationToken ct)
    {
        var progress = await _db.Set<UserProgress>().FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (progress is not null) return progress;

        progress = UserProgress.Create(userId);
        _db.Add(progress);
        await _db.SaveChangesAsync(ct);
        return progress;
    }

    private async Task AddUserXpAsync(string userId, int xp, CancellationToken ct)
    {
        if (xp <= 0) return;

        var progress = await _db.Set<UserProgress>().FirstOrDefaultAsync(x => x.UserId == userId, ct);
        if (progress is null)
        {
            progress = UserProgress.Create(userId);
            _db.Add(progress);
        }

        progress.AddExperience(xp);
        await _db.SaveChangesAsync(ct);
    }

    private async Task AwardAchievementIfExistsAsync(string userId, string code, CancellationToken ct)
    {
        var achievement = await _db.Set<Achievement>().AsNoTracking()
            .FirstOrDefaultAsync(a => a.Code == code, ct);

        if (achievement is null) return;

        var already = await _db.Set<UserAchievement>()
            .AnyAsync(ua => ua.UserId == userId && ua.AchievementId == achievement.Id, ct);

        if (already) return;

        _db.Add(UserAchievement.Award(userId, achievement.Id));
    }

    private static string GenerateCertificateNumber(Guid courseId, string userId)
    {
        // простая, но уникальная по времени строка (заглушка)
        var coursePart = courseId.ToString("N")[..8].ToUpperInvariant();
        var userPart = (userId.Length >= 4 ? userId[^4..] : userId).ToUpperInvariant();
        var ts = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        return $"ENX-{coursePart}-{userPart}-{ts}";
    }

    // ---------------------------
    // Auto-check helpers
    // ---------------------------
    private static (bool isAuto, bool isCorrect, int score) AutoCheck(ScenarioStep step, string answerJson)
    {
        try
        {
            var max = step.MaxScore;

            using var contentDoc = System.Text.Json.JsonDocument.Parse(step.Content ?? "{}");
            using var answerDoc = System.Text.Json.JsonDocument.Parse(answerJson ?? "{}");

            static bool TryGetProp(System.Text.Json.JsonElement el, string name, out System.Text.Json.JsonElement val)
            {
                if (el.ValueKind != System.Text.Json.JsonValueKind.Object)
                {
                    val = default;
                    return false;
                }

                foreach (var p in el.EnumerateObject())
                {
                    if (string.Equals(p.Name, name, StringComparison.OrdinalIgnoreCase))
                    {
                        val = p.Value;
                        return true;
                    }
                }

                val = default;
                return false;
            }

            static string? AsString(System.Text.Json.JsonElement v)
                => v.ValueKind switch
                {
                    System.Text.Json.JsonValueKind.String => v.GetString(),
                    System.Text.Json.JsonValueKind.Number => v.TryGetInt32(out var i) ? i.ToString() : v.GetRawText(),
                    System.Text.Json.JsonValueKind.True => "true",
                    System.Text.Json.JsonValueKind.False => "false",
                    _ => null
                };

            static System.Collections.Generic.List<string> ReadStringArray(System.Text.Json.JsonElement arr)
            {
                var list = new System.Collections.Generic.List<string>();
                if (arr.ValueKind != System.Text.Json.JsonValueKind.Array) return list;

                foreach (var it in arr.EnumerateArray())
                {
                    var s = AsString(it);
                    if (!string.IsNullOrWhiteSpace(s)) list.Add(s);
                }

                return list;
            }

            static System.Collections.Generic.List<string> ReadOptions(System.Text.Json.JsonElement root)
            {
                // поддержка нескольких алиасов
                if (!TryGetProp(root, "options", out var optEl) &&
                    !TryGetProp(root, "choices", out optEl) &&
                    !TryGetProp(root, "answers", out optEl))
                {
                    return new System.Collections.Generic.List<string>();
                }

                var list = new System.Collections.Generic.List<string>();
                if (optEl.ValueKind != System.Text.Json.JsonValueKind.Array) return list;

                foreach (var o in optEl.EnumerateArray())
                {
                    if (o.ValueKind == System.Text.Json.JsonValueKind.String)
                    {
                        var s = o.GetString();
                        if (!string.IsNullOrWhiteSpace(s)) list.Add(s);
                        continue;
                    }

                    if (o.ValueKind == System.Text.Json.JsonValueKind.Object)
                    {
                        // value → text/label/title
                        if (TryGetProp(o, "value", out var v) || TryGetProp(o, "Value", out v))
                        {
                            var s = AsString(v);
                            if (!string.IsNullOrWhiteSpace(s)) { list.Add(s); continue; }
                        }

                        if (TryGetProp(o, "text", out v) || TryGetProp(o, "label", out v) || TryGetProp(o, "title", out v))
                        {
                            var s = AsString(v);
                            if (!string.IsNullOrWhiteSpace(s)) { list.Add(s); continue; }
                        }
                    }

                    if (o.ValueKind == System.Text.Json.JsonValueKind.Number && o.TryGetInt32(out var n))
                        list.Add(n.ToString());
                }

                return list;
            }

            static System.Collections.Generic.HashSet<string> NormalizeSet(System.Collections.Generic.IEnumerable<string> items)
            {
                var set = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase);
                foreach (var x in items)
                {
                    var s = (x ?? string.Empty).Trim();
                    if (!string.IsNullOrWhiteSpace(s)) set.Add(s);
                }
                return set;
            }

            static System.Collections.Generic.List<string> MapIndicesToOptions(System.Collections.Generic.List<string> values, System.Collections.Generic.List<string> options)
            {
                if (options.Count == 0) return values;

                var mapped = new System.Collections.Generic.List<string>();
                foreach (var v in values)
                {
                    if (int.TryParse(v, out var idx) && idx >= 0 && idx < options.Count)
                        mapped.Add(options[idx]);
                    else
                        mapped.Add(v);
                }
                return mapped;
            }

            var root = contentDoc.RootElement;
            var ansRoot = answerDoc.RootElement;

            switch (step.StepType)
            {
                case ScenarioStepType.Single:
                {
                    if (!TryGetProp(root, "correct", out var correctEl) && !TryGetProp(root, "answer", out correctEl))
                        return (false, false, 0); // не можем проверить автоматически

                    var options = ReadOptions(root);
                    var correct = AsString(correctEl);
                    if (correctEl.ValueKind == System.Text.Json.JsonValueKind.Number && correctEl.TryGetInt32(out var idx) && idx >= 0 && idx < options.Count)
                        correct = options[idx];

                    if (!TryGetProp(ansRoot, "choice", out var givenEl))
                        return (true, false, 0);

                    var given = AsString(givenEl);
                    var ok = !string.IsNullOrWhiteSpace(correct) && !string.IsNullOrWhiteSpace(given) &&
                             string.Equals(correct.Trim(), given.Trim(), StringComparison.OrdinalIgnoreCase);

                    return (true, ok, ok ? max : 0);
                }

                case ScenarioStepType.Multi:
                {
                    if (!TryGetProp(root, "correct", out var correctEl) && !TryGetProp(root, "answers", out correctEl))
                        return (false, false, 0);

                    var options = ReadOptions(root);

                    var correctList = correctEl.ValueKind == System.Text.Json.JsonValueKind.Array
                        ? ReadStringArray(correctEl)
                        : new System.Collections.Generic.List<string>();

                    // поддержка correct как число (индекс)
                    if (correctEl.ValueKind == System.Text.Json.JsonValueKind.Number && correctEl.TryGetInt32(out var oneIdx) && oneIdx >= 0 && oneIdx < options.Count)
                        correctList = new System.Collections.Generic.List<string> { options[oneIdx] };

                    correctList = MapIndicesToOptions(correctList, options);

                    if (!TryGetProp(ansRoot, "choices", out var givenEl))
                        return (true, false, 0);

                    var givenList = givenEl.ValueKind == System.Text.Json.JsonValueKind.Array
                        ? ReadStringArray(givenEl)
                        : new System.Collections.Generic.List<string>();

                    givenList = MapIndicesToOptions(givenList, options);

                    var ok = NormalizeSet(correctList).SetEquals(NormalizeSet(givenList));
                    return (true, ok, ok ? max : 0);
                }

                case ScenarioStepType.ShortAnswer:
                {
                    if (!TryGetProp(root, "keywords", out var kwEl))
                        return (false, false, 0);

                    var keys = ReadStringArray(kwEl)
                        .Select(x => (x ?? string.Empty).ToLowerInvariant())
                        .Where(x => !string.IsNullOrWhiteSpace(x))
                        .ToList();

                    if (keys.Count == 0) return (false, false, 0);

                    if (!TryGetProp(ansRoot, "text", out var textEl))
                        return (true, false, 0);

                    var text = (AsString(textEl) ?? string.Empty).ToLowerInvariant();
                    var ok = keys.All(k => text.Contains(k));
                    var score = ok ? max : System.Math.Max(0, max / 3);

                    return (true, ok, score);
                }

                default:
                    return (false, false, 0);
            }
        }
        catch
        {
            // Любая ошибка в JSON/формате не должна ронять прохождение.
            return (false, false, 0);
        }
    }
}
