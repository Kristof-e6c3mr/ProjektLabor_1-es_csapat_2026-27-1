using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using WebApi.Data;

namespace WebApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "UzemeltetesiIgazgato")]
    public class AuditLogController : ControllerBase
    {
        private readonly AppDbContext _context;

        public AuditLogController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetAuditLogok(
            [FromQuery] DateTime? tol = null,
            [FromQuery] DateTime? ig = null,
            [FromQuery] string? muvelet = null,
            [FromQuery] string? kereses = null,
            [FromQuery] int? oldal = null,
            [FromQuery] int? oldalMeret = null)
        {
            var query = BuildAuditLogQuery(tol, ig, muvelet, kereses);

            if (oldal.HasValue || oldalMeret.HasValue)
            {
                int aktualisOldal = Math.Max(1, oldal ?? 1);
                int meret = Math.Clamp(oldalMeret ?? 25, 1, 200);
                int osszesDarab = await query.CountAsync();
                Response.Headers["X-Total-Count"] = osszesDarab.ToString();

                var lapozott = await ProjectAuditLog(query)
                    .Skip((aktualisOldal - 1) * meret)
                    .Take(meret)
                    .ToListAsync();

                return Ok(lapozott);
            }

            var logok = await ProjectAuditLog(query).ToListAsync();
            return Ok(logok);
        }

        [HttpGet("lapozott")]
        public async Task<IActionResult> GetLapozottAuditLogok(
            [FromQuery] DateTime? tol = null,
            [FromQuery] DateTime? ig = null,
            [FromQuery] string? muvelet = null,
            [FromQuery] string? kereses = null,
            [FromQuery] int oldal = 1,
            [FromQuery] int oldalMeret = 25)
        {
            int meret = Math.Clamp(oldalMeret, 1, 200);
            var query = BuildAuditLogQuery(tol, ig, muvelet, kereses);
            int osszesDarab = await query.CountAsync();
            int osszesOldal = Math.Max(1, (int)Math.Ceiling(osszesDarab / (double)meret));
            int aktualisOldal = Math.Clamp(oldal, 1, osszesOldal);

            var elemek = await ProjectAuditLog(query)
                .Skip((aktualisOldal - 1) * meret)
                .Take(meret)
                .ToListAsync();

            return Ok(new
            {
                Elemek = elemek,
                OsszesDarab = osszesDarab,
                Oldal = aktualisOldal,
                OldalMeret = meret,
                OsszesOldal = osszesOldal
            });
        }

        private IQueryable<Models.AuditLog> BuildAuditLogQuery(
            DateTime? tol,
            DateTime? ig,
            string? muvelet,
            string? kereses)
        {
            var query = _context.AuditLogok
                .AsNoTracking()
                .Include(a => a.UzemeltetesiIgazgato)
                .AsQueryable();

            if (tol.HasValue)
            {
                var tolUtc = tol.Value.Kind == DateTimeKind.Unspecified
                    ? DateTime.SpecifyKind(tol.Value, DateTimeKind.Utc)
                    : tol.Value.ToUniversalTime();
                query = query.Where(a => a.Idobelyeg >= tolUtc);
            }

            if (ig.HasValue)
            {
                var igUtc = ig.Value.Kind == DateTimeKind.Unspecified
                    ? DateTime.SpecifyKind(ig.Value, DateTimeKind.Utc)
                    : ig.Value.ToUniversalTime();

                var igExclusive = igUtc.TimeOfDay == TimeSpan.Zero ? igUtc.Date.AddDays(1) : igUtc;
                query = query.Where(a => a.Idobelyeg < igExclusive);
            }

            if (!string.IsNullOrWhiteSpace(muvelet))
            {
                var muveletTrim = muvelet.Trim();
                query = query.Where(a => a.Muvelet == muveletTrim);
            }

            if (!string.IsNullOrWhiteSpace(kereses))
            {
                var minta = kereses.Trim().ToLower();
                query = query.Where(a =>
                    a.Reszletek.ToLower().Contains(minta) ||
                    a.Muvelet.ToLower().Contains(minta) ||
                    (a.UzemeltetesiIgazgato != null && a.UzemeltetesiIgazgato.Nev.ToLower().Contains(minta)));
            }

            return query
                .OrderByDescending(a => a.Idobelyeg)
                .ThenByDescending(a => a.NaploID);
        }

        private static IQueryable<object> ProjectAuditLog(IQueryable<Models.AuditLog> query)
        {
            return query.Select(a => new
            {
                NaploID = a.NaploID,
                Idobelyeg = a.Idobelyeg,
                Muvelet = a.Muvelet,
                Reszletek = a.Reszletek,
                FelelosNev = a.UzemeltetesiIgazgato != null ? a.UzemeltetesiIgazgato.Nev : "Rendszer"
            });
        }

        [HttpGet("muveletek")]
        public async Task<IActionResult> GetMuveletOsszesites()
        {
            var osszesites = await _context.AuditLogok
                .GroupBy(a => a.Muvelet)
                .Select(g => new
                {
                    Muvelet = g.Key,
                    Darab = g.Count()
                })
                .OrderByDescending(x => x.Darab)
                .ThenBy(x => x.Muvelet)
                .ToListAsync();

            return Ok(osszesites);
        }
    }
}