using System.Security.Claims;

using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using WebApi.Data;
using WebApi.Models;

namespace WebApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Oktato,Adminisztrator")]
    public class FoglalasokController : ControllerBase
    {
        private readonly AppDbContext _context;

        public FoglalasokController(AppDbContext context)
        {
            _context = context;
        }

        [HttpGet]
        public async Task<IActionResult> GetFoglalasok()
        {
            var foglalasok = await _context.Foglalasok
                .Include(f => f.Terem)
                .Include(f => f.Oktato)
                .Where(f => f.Allapot != "Torolve")
                .Select(f => new
                {
                    f.FoglalasID,
                    Teremszam = f.Terem != null ? f.Terem.Teremszam : "-",
                    OktatoNev = f.Oktato != null ? f.Oktato.Nev : "-",
                    f.KezdoIdo,
                    f.ZaroIdo,
                    f.Allapot
                })
                .OrderBy(f => f.KezdoIdo)
                .ToListAsync();

            return Ok(foglalasok);
        }

        [HttpGet("sajat/{oktatoId}")]
        public async Task<IActionResult> GetSajatFoglalasok(int oktatoId)
        {
            if (NincsHozzafereseOktatonak(oktatoId))
                return Forbid();

            var foglalasok = await _context.Foglalasok
                .Include(f => f.Terem)
                .Include(f => f.Oktato)
                .Where(f => f.OktatoID == oktatoId && f.Allapot != "Torolve")
                .Select(f => new
                {
                    f.FoglalasID,
                    Teremszam = f.Terem != null ? f.Terem.Teremszam : "-",
                    OktatoNev = f.Oktato != null ? f.Oktato.Nev : "-",
                    f.KezdoIdo,
                    f.ZaroIdo,
                    f.Allapot
                })
                .OrderByDescending(f => f.KezdoIdo)
                .ToListAsync();

            return Ok(foglalasok);
        }

        [HttpPost]
        public async Task<IActionResult> UjFoglalas([FromBody] UjFoglalasDto dto)
        {
            if (NincsHozzafereseOktatonak(dto.OktatoID))
                return Forbid();

            if (dto.KezdoIdo >= dto.ZaroIdo)
                return BadRequest("A foglalás vége nem lehet korábban, mint a kezdete!");

            var utcKezdo = dto.KezdoIdo.ToUniversalTime();
            var utcZaro = dto.ZaroIdo.ToUniversalTime();

            bool utkozik = await _context.Foglalasok.AnyAsync(f =>
                f.TeremID == dto.TeremID &&
                f.Allapot == "Aktiv" &&
                f.KezdoIdo < utcZaro &&
                f.ZaroIdo > utcKezdo);

            bool karbantartasUtkozik = await _context.KarbantartasiIdosavok.AnyAsync(k =>
                k.TeremID == dto.TeremID &&
                k.KezdoIdo < utcZaro &&
                k.ZaroIdo > utcKezdo);

            if (utkozik) return BadRequest("Ütközés! A megadott időpontban a terem már foglalt.");
            if (karbantartasUtkozik) return BadRequest("A megadott időpontban a terem karbantartás alatt áll!");

            var terem = await _context.Termek.FindAsync(dto.TeremID);
            var oktato = await _context.Felhasznalok.FindAsync(dto.OktatoID);

            string teremszam = terem?.Teremszam ?? "Ismeretlen";
            string oktatoNev = oktato?.Nev ?? "Ismeretlen oktató";

            var foglalas = new Foglalas
            {
                TeremID = dto.TeremID,
                OktatoID = dto.OktatoID,
                KezdoIdo = utcKezdo,
                ZaroIdo = utcZaro,
                Allapot = "Aktiv"
            };

            if (dto.FelszereltsegIDs != null && dto.FelszereltsegIDs.Any())
            {
                foglalas.IgenyeltFelszereltsegek = await _context.Set<Felszereltseg>()
                    .Where(f => dto.FelszereltsegIDs.Contains(f.FelszereltsegID))
                    .ToListAsync();
            }

            _context.Foglalasok.Add(foglalas);

            _context.AuditLogok.Add(new AuditLog
            {
                Muvelet = AuditLogMuveletek.TeremFoglalas,
                Reszletek = $"Új foglalás rögzítve: {oktatoNev} lefoglalta a(z) {teremszam} termet {utcKezdo:yyyy.MM.dd HH:mm} és {utcZaro:HH:mm} között.",
                UzemeltetesiIgazgatoID = dto.OktatoID,
                Foglalas = foglalas,
                Idobelyeg = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            return Ok();
        }

        [HttpPut("{id}")]
        public async Task<IActionResult> FoglalasModositas(int id, [FromBody] UjFoglalasDto dto)
        {
            var foglalas = await _context.Foglalasok
                .Include(f => f.Terem)
                .Include(f => f.Oktato)
                .FirstOrDefaultAsync(f => f.FoglalasID == id);

            if (foglalas == null) return NotFound();

            if (NincsHozzafereseOktatonak(foglalas.OktatoID))
                return Forbid();

            if (dto.KezdoIdo >= dto.ZaroIdo)
                return BadRequest("A foglalás vége nem lehet korábban, mint a kezdete!");

            var utcKezdo = dto.KezdoIdo.ToUniversalTime();
            var utcZaro = dto.ZaroIdo.ToUniversalTime();

            bool utkozik = await _context.Foglalasok.AnyAsync(f =>
                f.FoglalasID != id &&
                f.TeremID == dto.TeremID &&
                f.Allapot == "Aktiv" &&
                f.KezdoIdo < utcZaro &&
                f.ZaroIdo > utcKezdo);

            bool karbUtkozik = await _context.KarbantartasiIdosavok.AnyAsync(k =>
                k.TeremID == dto.TeremID &&
                k.KezdoIdo < utcZaro &&
                k.ZaroIdo > utcKezdo);

            if (utkozik || karbUtkozik)
                return BadRequest("Az új időpont/terem ütközik egy másik foglalással vagy karbantartással!");

            var ujTerem = await _context.Termek.FindAsync(dto.TeremID);
            string teremszam = ujTerem?.Teremszam ?? foglalas.Terem?.Teremszam ?? "Ismeretlen";

            foglalas.TeremID = dto.TeremID;
            foglalas.KezdoIdo = utcKezdo;
            foglalas.ZaroIdo = utcZaro;

            _context.AuditLogok.Add(new AuditLog
            {
                Muvelet = AuditLogMuveletek.FoglalasModositas,
                Reszletek = $"Foglalás módosítva (ID: {id}): átkerült a(z) {teremszam} teremre ({utcKezdo:yyyy.MM.dd HH:mm} - {utcZaro:HH:mm}).",
                UzemeltetesiIgazgatoID = dto.OktatoID > 0 ? dto.OktatoID : 1,
                FoglalasID = foglalas.FoglalasID,
                Idobelyeg = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            return Ok();
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> Torles(int id)
        {
            var foglalas = await _context.Foglalasok
                .Include(f => f.Terem)
                .Include(f => f.Oktato)
                .FirstOrDefaultAsync(f => f.FoglalasID == id);

            if (foglalas == null || foglalas.Allapot == "Torolve") return NotFound();

            if (NincsHozzafereseOktatonak(foglalas.OktatoID))
                return Forbid();

            string teremszam = foglalas.Terem?.Teremszam ?? "Ismeretlen";
            string oktatoNev = foglalas.Oktato?.Nev ?? "Ismeretlen";
            string idoszak = $"{foglalas.KezdoIdo:yyyy.MM.dd HH:mm}-{foglalas.ZaroIdo:HH:mm}";

            foglalas.Allapot = "Torolve";

            var userId = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "1");
            _context.AuditLogok.Add(new AuditLog
            {
                Muvelet = AuditLogMuveletek.FoglalasTorles,
                Reszletek = $"Foglalás törölve (ID: {id}): {oktatoNev} által a(z) {teremszam} teremre rögzített ({idoszak}) idősávú foglalás.",
                UzemeltetesiIgazgatoID = userId,
                FoglalasID = foglalas.FoglalasID,
                Idobelyeg = DateTime.UtcNow
            });

            await _context.SaveChangesAsync();
            return NoContent();
        }

        private bool NincsHozzafereseOktatonak(int erintettOktatoId)
        {
            if (User.IsInRole("Adminisztrator"))
            {
                return false;
            }

            var idErtek = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            return !int.TryParse(idErtek, out int bejelentkezettId) || bejelentkezettId != erintettOktatoId;
        }
    }

    public class UjFoglalasDto
    {
        public int TeremID { get; set; }
        public int OktatoID { get; set; }
        public DateTime KezdoIdo { get; set; }
        public DateTime ZaroIdo { get; set; }
        public List<int>? FelszereltsegIDs { get; set; }
    }
}