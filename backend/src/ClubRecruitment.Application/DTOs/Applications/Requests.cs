using System.ComponentModel.DataAnnotations;

namespace ClubRecruitment.Application.DTOs.Applications;

public sealed record SubmitApplicationAnswerRequest(
    [Required] Guid QuestionId,
    string? TextAnswer = null,
    IReadOnlyList<string>? SelectedOptionValues = null);

public sealed record SubmitApplicationRequest(
    [Required] Guid CampaignId,
    [Required][MaxLength(200)] string FullName,
    [Required][MaxLength(50)] string StudentCode,
    [Required][MaxLength(200)] string Major,
    [Required][MaxLength(100)] string Semester,
    [Required][EmailAddress][MaxLength(256)] string Email,
    [Required][MaxLength(30)] string PhoneNumber,
    [Required][MaxLength(500)] string FacebookUrl,
    bool AcceptedTerms,
    IReadOnlyList<SubmitApplicationAnswerRequest>? Answers = null);

public sealed record LookupApplicationRequest(
    [Required] string Token);
