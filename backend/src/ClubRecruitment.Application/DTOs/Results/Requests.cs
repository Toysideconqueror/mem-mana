namespace ClubRecruitment.Application.DTOs.Results;

public sealed record Round1DecisionRequest(
    bool Passed);

public sealed record FinalDecisionRequest(
    bool Accepted);
