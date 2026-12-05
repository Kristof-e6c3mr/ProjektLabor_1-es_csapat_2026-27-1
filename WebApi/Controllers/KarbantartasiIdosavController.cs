using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using WebApi.Data;
using WebApi.Models;

namespace WebApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Adminisztrator")]
    public class KarbantartasiIdosavController : ControllerBase
    {
        private readonly AppDbContext _context;

        public KarbantartasiIdosavController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetKarbantartasok()
        {
            var lista = await _context.KarbantartasiIdosavok
                .Include(k => k.Terem)
                .Select(k => new
                {
                    k.KarbantartasID,
                    k.TeremID,
                    Teremszam = k.Terem != null ? k.Terem.Teremszam : "-",
                    k.KezdoIdo,
                    k.ZaroIdo,
                    k.Leiras
                })
                .OrderByDescending(k => k.KezdoIdo)
                .ToListAsync();

            return Ok(lista);
        }

        [HttpPost("utkozesek")]
        public async Task<IActionResult> GetUtkozesek([FromBody] KarbantartasKeresDto dto)
        {
            var utcKezdo = dto.KezdoIdo.ToUniversalTime();
            var utcZaro = dto.ZaroIdo.ToUniversalTime();

            var utkozoFoglalasok = await _context.Foglalasok
                .Include(f => f.Oktato)
                .Include(f => f.Terem)
                .Where(f => f.TeremID == dto.TeremID &&
                            f.Allapot == "Aktiv" &&
                            f.KezdoIdo < utcZaro &&
                            f.ZaroIdo > utcKezdo)
                .Select(f => new
                {
                    f.FoglalasID,
                    Teremszam = f.Terem!.Teremszam,
                    OktatoNev = f.Oktato!.Nev,
                    f.KezdoIdo,
                    f.ZaroIdo
                })
                .ToListAsync();

            var utkozoKarbantartasok = await _context.KarbantartasiIdosavok
                .Include(k => k.Terem)
                .Where(k => k.TeremID == dto.TeremID &&
                            k.KarbantartasID != dto.KarbantartasID &&
                            k.KezdoIdo < utcZaro &&
                            k.ZaroIdo > utcKezdo)
                .Select(k => new
                {
                    k.KarbantartasID,
                    Teremszam = k.Terem!.Teremszam,
                    k.KezdoIdo,
                    k.ZaroIdo,
                    k.Leiras
                })
                .ToListAsync();

            return Ok(new { Foglalasok = utkozoFoglalasok, Karbantartasok = utkozoKarbantartasok });
        }

        [HttpPost]
        public async Task<IActionResult> UjKarbantartas([FromBody] KarbantartasKeresDto dto)
        {
            var utcKezdo = dto.KezdoIdo.ToUniversalTime();
            var utcZaro = dto.ZaroIdo.ToUniversalTime();

            var terem = await _context.Termek.FindAsync(dto.TeremID);
            string teremszam = terem?.Teremszam ?? "Ismeretlen";

            bool vanFoglalas = await _context.Foglalasok.AnyAsync(f =>
                f.TeremID == dto.TeremID && f.Allapot == "Aktiv" &&
                f.KezdoIdo < utcZaro && f.ZaroIdo > utcKezdo);

            bool vanMasKarbantartas = await _context.KarbantartasiIdosavok.AnyAsync(k =>
                k.TeremID == dto.TeremID &&
                k.KezdoIdo < utcZaro && k.ZaroIdo > utcKezdo);

            if (vanFoglalas || vanMasKarbantartas)
                return BadRequest("A megadott idősávban ütköző foglalások vagy karbantartások vannak! Előbb ürítsd ki azokat.");

            var karbantartas = new KarbantartasiIdosav
            {
                TeremID = dto.TeremID,
                KezdoIdo = utcKezdo,
                ZaroIdo = utcZaro,
                Leiras = dto.Leiras ?? "Rendszeres karbantartás"
            };

            _context.KarbantartasiIdosavok.Add(karbantartas);

            var adminId = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "1");
            _context.AuditLogok.Add(new AuditLog
            {
                Muvelet = AuditLogMuveletek.KarbantartasRogzites,
                Reszletek = $"Karbantartás rögzítve a(z) {teremszam} teremhez ({utcKezdo:yyyy.MM.dd HH:mm} - {utcZaro:HH:mm}): {karbantartas.Leiras}",
                UzemeltetesiIgazgatoID = adminId,
                KarbantartasiIdosav = karbantartas,
                Idobelyeg = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            return Ok();
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> Modositas(int id, [FromBody] KarbantartasKeresDto dto)
        {
            var karbantartas = await _context.KarbantartasiIdosavok
                .Include(k => k.Terem)
                .FirstOrDefaultAsync(k => k.KarbantartasID == id);

            if (karbantartas == null) return NotFound();

            var utcKezdo = dto.KezdoIdo.ToUniversalTime();
            var utcZaro = dto.ZaroIdo.ToUniversalTime();
            string teremszam = karbantartas.Terem?.Teremszam ?? "Ismeretlen";

            bool vanFoglalas = await _context.Foglalasok.AnyAsync(f =>
                f.TeremID == dto.TeremID && f.Allapot == "Aktiv" &&
                f.KezdoIdo < utcZaro && f.ZaroIdo > utcKezdo);

            bool vanMasKarbantartas = await _context.KarbantartasiIdosavok.AnyAsync(k =>
                k.KarbantartasID != id && k.TeremID == dto.TeremID &&
                k.KezdoIdo < utcZaro && k.ZaroIdo > utcKezdo);

            if (vanFoglalas || vanMasKarbantartas)
                return BadRequest("A módosított idősávban ütköző foglalások vagy karbantartások vannak!");

            karbantartas.TeremID = dto.TeremID;
            karbantartas.KezdoIdo = utcKezdo;
            karbantartas.ZaroIdo = utcZaro;
            karbantartas.Leiras = dto.Leiras ?? "Rendszeres karbantartás";

            var adminId = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "1");
            _context.AuditLogok.Add(new AuditLog
            {
                Muvelet = AuditLogMuveletek.KarbantartasModositas,
                Reszletek = $"Karbantartás frissítve a(z) {teremszam} teremnél ({utcKezdo:yyyy.MM.dd HH:mm} - {utcZaro:HH:mm}).",
                UzemeltetesiIgazgatoID = adminId,
                KarbantartasID = karbantartas.KarbantartasID,
                Idobelyeg = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            return Ok();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Torles(int id)
        {
            var karbantartas = await _context.KarbantartasiIdosavok
                .Include(k => k.Terem)
                .Include(k => k.AuditLogok)
                .FirstOrDefaultAsync(k => k.KarbantartasID == id);

            if (karbantartas == null) return NotFound();

            string teremszam = karbantartas.Terem?.Teremszam ?? "Ismeretlen";
            foreach (var naplo in karbantartas.AuditLogok)
            {
                naplo.KarbantartasID = null;
            }
            _context.KarbantartasiIdosavok.Remove(karbantartas);

            var adminId = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "1");
            _context.AuditLogok.Add(new AuditLog
            {
                Muvelet = AuditLogMuveletek.KarbantartasTorles,
                Reszletek = $"Karbantartás törölve a(z) {teremszam} teremből.",
                UzemeltetesiIgazgatoID = adminId,
                Idobelyeg = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            return NoContent();
        }
    }

    public class KarbantartasKeresDto
    {
        public int KarbantartasID { get; set; }
        public int TeremID { get; set; }
        public DateTime KezdoIdo { get; set; }
        public DateTime ZaroIdo { get; set; }
        public string? Leiras { get; set; }
    }
}