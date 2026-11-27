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
            [FromQuery] string? kereses = null)
        {
            var query = _context.AuditLogok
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

            var logok = await query
                .Select(a => new
                {
                    NaploID = a.NaploID,
                    Idobelyeg = a.Idobelyeg,
                    Muvelet = a.Muvelet,
                    Reszletek = a.Reszletek,
                    FelelosNev = a.UzemeltetesiIgazgato != null ? a.UzemeltetesiIgazgato.Nev : "Rendszer"
                })
                .OrderByDescending(a => a.Idobelyeg)
                .ToListAsync();

            return Ok(logok);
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