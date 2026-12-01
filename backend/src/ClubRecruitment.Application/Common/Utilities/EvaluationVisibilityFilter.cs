using ClubRecruitment.Application.Common.Interfaces;
using ClubRecruitment.Domain.Entities.Evaluations;
using ClubRecruitment.Domain.Entities.Identity;
using ClubRecruitment.Domain.Enums;
using Microsoft.EntityFrameworkCore;

namespace ClubRecruitment.Application.Common.Utilities;

public static class EvaluationVisibilityFilter
{
    public static async Task<IReadOnlyList<InterviewEvaluation>> FilterPermittedEvaluationsAsync(
        IAppDbContext dbContext,
        AppUser actor,
        Guid clubId,
        Guid campaignId,
        IReadOnlyList<InterviewEvaluation> evaluations,
        CancellationToken cancellationToken = default)
    {
        if (evaluations.Count == 0)
        {
            return evaluations;
        }

        if (actor.IsSystemAdmin)
        {
            return evaluations;
        }

        var roles = await StaffPermissionGuard.GetActiveClubRolesAsync(dbContext, actor, clubId, cancellationToken);
        if (roles.Contains(ClubRole.CLUB_MANAGER))
        {
            return evaluations;
        }

        var grants = await dbContext.EvaluationViewPermissions
            .AsNoTracking()
            .Where(g => g.CampaignId == campaignId && g.ViewerUserId == actor.Id && g.IsActive)
            .ToListAsync(cancellationToken);

        var isInterviewer = roles.Contains(ClubRole.INTERVIEWER);

        return evaluations.Where(e =>
        {
            if (isInterviewer && e.InterviewerUserId == actor.Id)
            {
                return true;
            }

            return grants.Any(g =>
                (!g.SlotId.HasValue || g.SlotId.Value == e.SlotId)
                && (!g.EvaluationId.HasValue || g.EvaluationId.Value == e.Id));
        }).ToList();
    }
}
