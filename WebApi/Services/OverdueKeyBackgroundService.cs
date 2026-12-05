using Microsoft.EntityFrameworkCore;

using WebApi.Data;
using WebApi.Models;

namespace WebApi.Services
{
    public class OverdueKeyBackgroundService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly TimeSpan _checkInterval;
        private readonly TimeSpan _gracePeriod;

        public OverdueKeyBackgroundService(IServiceProvider serviceProvider, IConfiguration configuration)
        {
            _serviceProvider = serviceProvider;
            _checkInterval = TimeSpan.FromMinutes(Math.Max(1, configuration.GetValue("OverdueKey:CheckIntervalMinutes", 2)));
            _gracePeriod = TimeSpan.FromMinutes(Math.Max(0, configuration.GetValue("OverdueKey:GraceMinutes", 0)));
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _serviceProvider.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                    await EllenorizEsJelezAsync(db, DateTime.UtcNow, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }

                await Task.Delay(_checkInterval, stoppingToken);
            }
        }

        public async Task<int> EllenorizEsJelezAsync(AppDbContext db, DateTime mostUtc, CancellationToken ct = default)
        {
            var nyitottMozgasok = await db.KulcsMozgasok
                .Include(km => km.Kulcs)
                    .ThenInclude(k => k!.Terem)
                .Include(km => km.Atvevo)
                .Where(km => km.Kulcs != null && km.Kulcs.KiadvaE && km.VisszavetelIdo == null)
                .ToListAsync(ct);

            var legutobbiNyitottak = nyitottMozgasok
                .GroupBy(km => km.KulcsID)
                .Select(g => g.OrderByDescending(x => x.Idobelyeg).First())
                .ToList();

            var uzemeltetoId = await db.Felhasznalok
                .Where(f => f.Szerepkor == "UzemeltetesiIgazgato")
                .Select(f => f.Id)
                .FirstOrDefaultAsync(ct);

            var letezoRiasztasok = await db.AuditLogok
                .Where(a => a.Muvelet == AuditLogMuveletek.KesedelmesKulcsleadas)
                .Select(a => a.Reszletek)
                .ToListAsync(ct);

            int ujRiasztasok = 0;

            foreach (var mozgas in legutobbiNyitottak)
            {
                var hatarido = mozgas.Hatarido ?? mozgas.Idobelyeg.AddHours(4);
                if (hatarido + _gracePeriod > mostUtc)
                {
                    continue;
                }

                string azonositoJel = $"[MozgasID:{mozgas.MozgasID}]";
                if (letezoRiasztasok.Any(r => r.Contains(azonositoJel, StringComparison.Ordinal)))
                {
                    continue;
                }

                string kulcsNev = mozgas.Kulcs!.MesterkulcsE
                    ? $"Mesterkulcs (#{mozgas.KulcsID})"
                    : $"{mozgas.Kulcs.Terem?.Teremszam ?? "?"} terem kulcsa";
                string atvevoNev = mozgas.Atvevo?.Nev ?? "Ismeretlen oktató";
                int kesesPercek = Math.Max(1, (int)Math.Round((mostUtc - hatarido).TotalMinutes));

                db.AuditLogok.Add(new AuditLog
                {
                    Muvelet = AuditLogMuveletek.KesedelmesKulcsleadas,
                    Reszletek = $"Automatikus jelzés {azonositoJel}: {atvevoNev} még nem adta le a(z) {kulcsNev}t. Határidő: {hatarido.ToLocalTime():yyyy.MM.dd HH:mm} ({kesesPercek} perc késés).",
                    UzemeltetesiIgazgatoID = uzemeltetoId != 0 ? uzemeltetoId : mozgas.PortasID,
                    FoglalasID = mozgas.FoglalasID,
                    Idobelyeg = mostUtc
                });

                ujRiasztasok++;
            }

            if (ujRiasztasok > 0)
            {
                await db.SaveChangesAsync(ct);
            }

            return ujRiasztasok;
        }
    }
}