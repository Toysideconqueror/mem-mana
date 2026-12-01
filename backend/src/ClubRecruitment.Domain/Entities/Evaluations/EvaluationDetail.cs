using ClubRecruitment.Domain.Common;

namespace ClubRecruitment.Domain.Entities.Evaluations;

public sealed class EvaluationDetail : BaseEntity
{
    public Guid EvaluationId { get; set; }
    public InterviewEvaluation? Evaluation { get; set; }

    public Guid CriterionId { get; set; }
    public EvaluationCriterion? Criterion { get; set; }

    public decimal Score { get; set; }
    public string? Comment { get; set; }
}
