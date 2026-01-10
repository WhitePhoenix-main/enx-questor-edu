using System;
using System.Collections.Generic;

namespace Application.DTO;

public record StartAttemptRequest(Guid ScenarioId);

public record StartAttemptResponse(Guid AttemptId);

public record AnswerRequest(Guid AttemptId, Guid StepId, string AnswerJson);

/// <summary>
/// Ответ на шаг. Дополнительные поля (XP/Level) имеют дефолты, чтобы не ломать существующие вызовы.
/// </summary>
public record AnswerResponse(
    bool IsCorrect,
    int ScoreAwarded,
    int XpAwarded = 0,
    int TotalXp = 0,
    int Level = 1);

public record FinishAttemptRequest(Guid AttemptId);

/// <summary>
/// Завершение попытки. Новые поля имеют дефолтные значения для обратной совместимости.
/// </summary>
public record FinishAttemptResponse(
    Guid AttemptId,
    int TotalScore,
    bool Passed = false,
    int XpAwarded = 0,
    Guid? CourseId = null,
    bool CourseCompleted = false,
    Guid? CertificateId = null,
    string? CertificateNumber = null);

public record AttemptViewDto(
    Guid Id,
    string Status,
    int Score,
    DateTimeOffset StartedAt,
    DateTimeOffset? FinishedAt,
    IReadOnlyList<AttemptStepViewDto> Steps);

public record AttemptStepViewDto(Guid StepId, string AnswerJson, bool? IsCorrect, int ScoreAwarded);
