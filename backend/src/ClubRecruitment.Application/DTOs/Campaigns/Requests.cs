using System.ComponentModel.DataAnnotations;
using ClubRecruitment.Domain.Enums;

namespace ClubRecruitment.Application.DTOs.Campaigns;

public sealed record CreateCampaignRequest(
    [Required] Guid ClubId,
    [Required][MaxLength(250)] string Title,
    [MaxLength(4000)] string? Description,
    [MaxLength(4000)] string? Requirements,
    [Required] DateTime OpenAtUtc,
    [Required] DateTime CloseAtUtc,
    string? ScreeningDescription = null,
    string? InterviewDescription = null);

public sealed record UpdateCampaignRequest(
    [Required][MaxLength(250)] string Title,
    [MaxLength(4000)] string? Description,
    [MaxLength(4000)] string? Requirements,
    [Required] DateTime OpenAtUtc,
    [Required] DateTime CloseAtUtc,
    string? ScreeningDescription = null,
    string? InterviewDescription = null);

public sealed record CampaignQuestionOptionInput(
    [Required][MaxLength(200)] string Value,
    [Required][MaxLength(500)] string Label,
    int DisplayOrder);

public sealed record UpsertCampaignQuestionRequest(
    [Required][MaxLength(1000)] string Prompt,
    [MaxLength(1000)] string? Description,
    [Required] CampaignQuestionType QuestionType,
    bool IsRequired,
    int DisplayOrder,
    int? MaxLength,
    IReadOnlyList<CampaignQuestionOptionInput>? Options = null);
