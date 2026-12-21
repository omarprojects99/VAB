using VAB.ViewModel;

namespace VAB.Services
{
    public interface IAgentSaisieDashboardService
    {
        Task<AgentSaisieDashboardViewModel> GetMonthlyCountsAsync(DateTime now, CancellationToken cancellationToken = default);
    }
}
