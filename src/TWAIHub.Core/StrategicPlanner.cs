using System.Globalization;
using TWAIHub.Contracts;

namespace TWAIHub.Core;

// Design pattern attributed to JosipTheorem/total-war-attila-llm-ai (MIT License):
// multi-turn strategic planner with periodic reviews and same-turn event-driven replanning.
public sealed class StrategicPlanner
{
    private readonly int _reviewIntervalTurns;

    public StrategicPlanner(int reviewIntervalTurns = 5)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(reviewIntervalTurns);
        _reviewIntervalTurns = reviewIntervalTurns;
    }

    public int ReviewIntervalTurns => _reviewIntervalTurns;

    public StrategicPlan CreateInitialPlan(
        GameId game,
        string campaignId,
        string factionId,
        string stance,
        string objective,
        IReadOnlyList<string> milestones,
        int currentTurn,
        DateTimeOffset nowUtc) =>
        new(
            campaignId,
            game,
            factionId,
            stance,
            objective,
            milestones,
            currentTurn,
            currentTurn + _reviewIntervalTurns,
            NeedsReplan: false,
            ReplanReason: null,
            UpdatedUtc: nowUtc);

    public static StrategicPlan FlagReplanIfNeeded(
        StrategicPlan plan,
        int currentTurn,
        string? urgentEventReason,
        DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (!string.IsNullOrWhiteSpace(urgentEventReason))
        {
            return plan with
            {
                NeedsReplan = true,
                ReplanReason = urgentEventReason,
                UpdatedUtc = nowUtc
            };
        }

        if (currentTurn >= plan.NextReviewTurn && !plan.NeedsReplan)
        {
            return plan with
            {
                NeedsReplan = true,
                ReplanReason = $"Scheduled review at turn {currentTurn}.",
                UpdatedUtc = nowUtc
            };
        }

        return plan;
    }

    public StrategicPlan CompleteReview(
        StrategicPlan plan,
        int currentTurn,
        string updatedStance,
        string updatedObjective,
        IReadOnlyList<string> updatedMilestones,
        DateTimeOffset nowUtc)
    {
        ArgumentNullException.ThrowIfNull(plan);
        return plan with
        {
            Stance = updatedStance,
            Objective = updatedObjective,
            Milestones = updatedMilestones,
            NextReviewTurn = currentTurn + _reviewIntervalTurns,
            NeedsReplan = false,
            ReplanReason = null,
            UpdatedUtc = nowUtc
        };
    }

    public static string FormatSummary(StrategicPlan plan, ContentLanguage language)
    {
        ArgumentNullException.ThrowIfNull(plan);
        var en = language == ContentLanguage.En;
        var milestones = plan.Milestones.Count == 0 ? "-" : string.Join("; ", plan.Milestones);
        var replan = plan.NeedsReplan ? (en ? $"YES ({plan.ReplanReason})" : $"SÍ ({plan.ReplanReason})") : (en ? "No" : "No");
        return en
            ? string.Format(CultureInfo.InvariantCulture,
                "Plan [{0}/{1}] Stance={2} | NextReview=T{3} | Replan={4} | Objective: {5} | Milestones: {6}",
                plan.Game, plan.FactionId, plan.Stance, plan.NextReviewTurn, replan, plan.Objective, milestones)
            : string.Format(CultureInfo.InvariantCulture,
                "Plan [{0}/{1}] Postura={2} | Próx.Revisión=T{3} | Replan={4} | Objetivo: {5} | Hitos: {6}",
                plan.Game, plan.FactionId, plan.Stance, plan.NextReviewTurn, replan, plan.Objective, milestones);
    }
}
