using Microsoft.EntityFrameworkCore;
using VAB.Data;
using VAB.ViewModel;

namespace VAB.Services
{
    public sealed class AgentSaisieDashboardService : IAgentSaisieDashboardService
    {
        private readonly ApplicationDbContext _context;

        public AgentSaisieDashboardService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<AgentSaisieDashboardViewModel> GetMonthlyCountsAsync(
            DateTime now,
            CancellationToken cancellationToken = default)
        {
            var startOfMonth = new DateTime(now.Year, now.Month, 1);
            var startOfNextMonth = startOfMonth.AddMonths(1);

            var offersArrivee = await _context.EtatDesOffresArrivee
                .AsNoTracking()
                .Where(e => e.DateEdition >= startOfMonth && e.DateEdition < startOfNextMonth)
                .CountAsync(cancellationToken);

            var offersDepart = await _context.EtatDesOffresDepart
                .AsNoTracking()
                .Where(e => e.DateEdition >= startOfMonth && e.DateEdition < startOfNextMonth)
                .CountAsync(cancellationToken);

            var salesArrivee = await _context.EtatDesVentesArrivee
                .AsNoTracking()
                .Where(e => e.DateEdition >= startOfMonth && e.DateEdition < startOfNextMonth)
                .CountAsync(cancellationToken);

            var salesDepart = await _context.EtatDesVentesDepart
                .AsNoTracking()
                .Where(e => e.DateEdition >= startOfMonth && e.DateEdition < startOfNextMonth)
                .CountAsync(cancellationToken);

            return new AgentSaisieDashboardViewModel
            {
                CountOffersArriveeThisMonth = offersArrivee,
                CountOffersDepartThisMonth = offersDepart,
                CountSalesArriveeThisMonth = salesArrivee,
                CountSalesDepartThisMonth = salesDepart
            };
        }
    }
}
