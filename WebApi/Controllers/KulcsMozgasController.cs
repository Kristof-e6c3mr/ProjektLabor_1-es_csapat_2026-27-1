using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using WebApi.Data;
using WebApi.Models;
using WebApi.Services;

namespace WebApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class KulcsMozgasController : ControllerBase
    {
        private readonly AppDbContext _context;
        private readonly KulcsKiemelesService _kiemelesService;

        public KulcsMozgasController(AppDbContext context, KulcsKiemelesService kiemelesService)
        {
            _context = context;
            _kiemelesService = kiemelesService;
        }

        [HttpGet("oktatok")]
        [Authorize(Roles = "Portas")]
        public async Task<IActionResult> GetOktatok()
        {
            var oktatok = await _context.Felhasznalok
                .Select(f => new { f.Id, f.Nev })
                .ToListAsync();

            return Ok(oktatok);
        }

        [HttpPost("azonositas")]
        [Authorize(Roles = "Portas")]
        public async Task<IActionResult> AzonositasPinAlapjan([FromBody] PinKeresDto dto)
        {
            if (dto == null || string.IsNullOrWhiteSpace(dto.PinKod))
                return BadRequest("A PIN kód megadása kötelező!");

            var oktato = await _context.Felhasznalok
                .FirstOrDefaultAsync(f => f.PinKod == dto.PinKod);

            if (oktato == null)
                return NotFound("Érvénytelen PIN kód!");

            return Ok(new { oktato.Id, oktato.Nev });
        }

        [HttpGet("tartozas/{oktatoId}")]
        [Authorize(Roles = "Portas")]
        public async Task<IActionResult> GetTartozas(int oktatoId)
        {
            var mostUtc = DateTime.UtcNow;

            var aktivMozgasok = await _context.KulcsMozgasok
                .Include(km => km.Kulcs)
                .ThenInclude(k => k!.Terem)
                .Where(km => km.Kulcs != null && km.Kulcs.KiadvaE && km.VisszavetelIdo == null)
                .ToListAsync();

            var tartozasok = aktivMozgasok
                .GroupBy(km => km.KulcsID)
                .Select(g => g.OrderByDescending(x => x.Idobelyeg).First())
                .Where(km => km.AtvevoID == oktatoId)
                .Select(km => new TartozasDto
                {
                    KulcsID = km.KulcsID,
                    Megnevezes = km.Kulcs!.MesterkulcsE ? "Mesterkulcs" : $"Terem: {km.Kulcs.Terem?.Teremszam}",
                    Kiadva = km.Idobelyeg,
                    Hatarido = km.Hatarido,
                    KesikE = km.Hatarido.HasValue && km.Hatarido.Value < mostUtc
                })
                .ToList();

            return Ok(tartozasok);
        }

        [HttpGet("kiadhato-kulcsok/{oktatoId}")]
        [Authorize(Roles = "Portas")]
        public async Task<IActionResult> GetKiadhatoKulcsok(int oktatoId)
        {
            var maUtcKezdet = DateTime.UtcNow.Date;
            var maUtcVeg = maUtcKezdet.AddDays(1);
            var mostUtc = DateTime.UtcNow;

            var elerhetoKulcsok = new List<KiadhatoKulcsDto>();

            var maiFoglalasok = await _context.Foglalasok
                .Include(f => f.Terem)
                .Where(f => f.OktatoID == oktatoId &&
                            f.Allapot == "Aktiv" &&
                            f.KezdoIdo >= maUtcKezdet &&
                            f.KezdoIdo < maUtcVeg)
                .OrderBy(f => f.KezdoIdo)
                .ToListAsync();

            foreach (var foglalas in maiFoglalasok)
            {
                var teremKulcs = await _context.Kulcsok
                    .FirstOrDefaultAsync(k => k.TeremID == foglalas.TeremID && !k.KiadvaE && !k.MesterkulcsE);

                if (teremKulcs != null)
                {
                    elerhetoKulcsok.Add(new KiadhatoKulcsDto
                    {
                        KulcsID = teremKulcs.KulcsID,
                        Megnevezes = $"Terem: {foglalas.Terem?.Teremszam}",
                        Tipus = "Terem",
                        Idopont = $"{foglalas.KezdoIdo:HH:mm} - {foglalas.ZaroIdo:HH:mm}"
                    });
                }
            }

            var mesterkulcsJogosultsagok = await _context.MesterkulcsJogosultsagok
                .Include(m => m.Kulcs)
                .Where(m => m.FelhasznaloID == oktatoId &&
                            m.ErvenyessegKezdete <= mostUtc &&
                            m.ErvenyessegVege >= mostUtc)
                .ToListAsync();

            foreach (var jog in mesterkulcsJogosultsagok)
            {
                if (jog.Kulcs != null && !jog.Kulcs.KiadvaE)
                {
                    elerhetoKulcsok.Add(new KiadhatoKulcsDto
                    {
                        KulcsID = jog.Kulcs.KulcsID,
                        Megnevezes = "Mesterkulcs",
                        Tipus = "Mesterkulcs",
                        Idopont = "Egész napos"
                    });
                }
            }

            return Ok(elerhetoKulcsok);
        }

        [HttpPost("kiadas")]
        [Authorize(Roles = "Portas")]
        public async Task<IActionResult> KulcsKiadas([FromBody] KulcsKiadasKeresDto dto)
        {
            var kulcs = await _context.Kulcsok
                .Include(k => k.Terem)
                .FirstOrDefaultAsync(k => k.KulcsID == dto.KulcsID);

            if (kulcs == null || kulcs.KiadvaE)
                return BadRequest("A kulcs nem található vagy már ki van adva.");

            var mostUtc = DateTime.UtcNow;
            var maUtcKezdet = mostUtc.Date;
            var maUtcVeg = maUtcKezdet.AddDays(1);

            var oktato = await _context.Felhasznalok.FindAsync(dto.OktatoID);
            var portas = await _context.Felhasznalok.FindAsync(dto.PortasID);

            string kulcsMegnevezes = kulcs.MesterkulcsE ? "Mesterkulcs" : $"{kulcs.Terem?.Teremszam} terem kulcsa";
            string oktatoNev = oktato?.Nev ?? "Ismeretlen oktató";
            string portasNev = portas?.Nev ?? "Ismeretlen portás";

            int? kapcsolodoFoglalasId = null;
            DateTime hatarido = mostUtc.AddHours(4);

            if (!kulcs.MesterkulcsE && kulcs.TeremID.HasValue)
            {
                var maiFoglalasok = await _context.Foglalasok
                    .Where(f => f.OktatoID == dto.OktatoID &&
                                f.TeremID == kulcs.TeremID.Value &&
                                f.Allapot == "Aktiv" &&
                                f.KezdoIdo >= maUtcKezdet &&
                                f.KezdoIdo < maUtcVeg)
                    .OrderBy(f => f.KezdoIdo)
                    .ToListAsync();

                var aktivFoglalas = maiFoglalasok.FirstOrDefault(f => f.KezdoIdo <= mostUtc && mostUtc <= f.ZaroIdo)
                    ?? maiFoglalasok.FirstOrDefault(f => f.KezdoIdo > mostUtc)
                    ?? maiFoglalasok.LastOrDefault(f => f.ZaroIdo < mostUtc);

                if (aktivFoglalas != null)
                {
                    kapcsolodoFoglalasId = aktivFoglalas.FoglalasID;
                    hatarido = aktivFoglalas.ZaroIdo;
                }
            }
            else if (kulcs.MesterkulcsE)
            {
                var aktivJog = await _context.MesterkulcsJogosultsagok
                    .Where(m => m.FelhasznaloID == dto.OktatoID &&
                                m.KulcsID == dto.KulcsID &&
                                m.ErvenyessegKezdete <= mostUtc &&
                                m.ErvenyessegVege >= mostUtc)
                    .OrderByDescending(m => m.ErvenyessegVege)
                    .FirstOrDefaultAsync();

                if (aktivJog != null)
                {
                    hatarido = aktivJog.ErvenyessegVege;
                }
            }

            var ujAuditLog = new AuditLog
            {
                Muvelet = AuditLogMuveletek.KulcsKiadas,
                Reszletek = $"{kulcsMegnevezes} kiadva az alábbi oktatónak: {oktatoNev} ({portasNev} portás által).",
                UzemeltetesiIgazgatoID = dto.PortasID > 0 ? dto.PortasID : 1,
                FoglalasID = kapcsolodoFoglalasId,
                Idobelyeg = mostUtc
            };

            var mozgas = new KulcsMozgas
            {
                KulcsID = dto.KulcsID,
                AtvevoID = dto.OktatoID,
                PortasID = dto.PortasID,
                FoglalasID = kapcsolodoFoglalasId,
                Hatarido = hatarido,
                VisszavetelIdo = null,
                AuditLog = ujAuditLog,
                Idobelyeg = mostUtc
            };

            kulcs.KiadvaE = true;
            _context.KulcsMozgasok.Add(mozgas);
            await _context.SaveChangesAsync();

            _kiemelesService.Kiemel(kulcs.KulcsID, TimeSpan.FromMinutes(1));

            return Ok();
        }

        [HttpPost("visszavetel/{kulcsId}")]
        [Authorize(Roles = "Portas")]
        public async Task<IActionResult> KulcsVisszavetel(int kulcsId)
        {
            var kulcs = await _context.Kulcsok
                .Include(k => k.Terem)
                .FirstOrDefaultAsync(k => k.KulcsID == kulcsId);

            if (kulcs == null || !kulcs.KiadvaE)
                return BadRequest("A kulcs nem található vagy már a portán van.");

            var mostUtc = DateTime.UtcNow;
            kulcs.KiadvaE = false;

            string kulcsMegnevezes = kulcs.MesterkulcsE ? "Mesterkulcs" : $"{kulcs.Terem?.Teremszam} terem kulcsának";

            var portasId = int.Parse(User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value ?? "1");
            var portas = await _context.Felhasznalok.FindAsync(portasId);
            string portasNev = portas?.Nev ?? "Portás";

            var nyitottMozgas = await _context.KulcsMozgasok
                .Where(km => km.KulcsID == kulcsId && km.VisszavetelIdo == null)
                .OrderByDescending(km => km.Idobelyeg)
                .FirstOrDefaultAsync();

            bool kesett = false;
            int kesesPercek = 0;

            if (nyitottMozgas != null)
            {
                nyitottMozgas.VisszavetelIdo = mostUtc;
                nyitottMozgas.VisszavevoPortasID = portasId;

                if (nyitottMozgas.Hatarido.HasValue && mostUtc > nyitottMozgas.Hatarido.Value)
                {
                    kesett = true;
                    kesesPercek = (int)Math.Round((mostUtc - nyitottMozgas.Hatarido.Value).TotalMinutes);
                }
            }

            string kesesSzoveg = kesett ? $" Határidőn túli leadás ({kesesPercek} perc késés)." : string.Empty;

            _context.AuditLogok.Add(new AuditLog
            {
                Muvelet = kesett ? AuditLogMuveletek.KesedelmesKulcsleadas : AuditLogMuveletek.KulcsVisszavetel,
                Reszletek = $"{kulcsMegnevezes} visszavétele megtörtént a portára ({portasNev} által).{kesesSzoveg}",
                UzemeltetesiIgazgatoID = portasId,
                FoglalasID = nyitottMozgas?.FoglalasID,
                Idobelyeg = mostUtc
            });

            await _context.SaveChangesAsync();

            _kiemelesService.Kiemel(kulcs.KulcsID, TimeSpan.FromMinutes(1));

            return Ok();
        }

        [HttpGet("virtualis-szekreny")]
        [Authorize(Roles = "Portas,Adminisztrator")]
        public async Task<IActionResult> GetVirtualisSzekreny()
        {
            var mostUtc = DateTime.UtcNow;
            var maKezdet = mostUtc.Date;
            var maVeg = maKezdet.AddDays(1);

            var kulcsok = await _context.Kulcsok
                .Include(k => k.Terem)
                .ToListAsync();

            var aktivMozgasok = await _context.KulcsMozgasok
                .Include(km => km.Atvevo)
                .Where(km => km.Kulcs != null && km.Kulcs.KiadvaE && km.VisszavetelIdo == null)
                .ToListAsync();

            var maiFoglalasok = await _context.Foglalasok
                .Where(f => f.KezdoIdo >= maKezdet && f.KezdoIdo < maVeg && f.Allapot != "Torolve")
                .ToListAsync();

            var szekrenyLista = new List<VirtualisKulcsDto>();

            foreach (var k in kulcsok)
            {
                var aktivMozgas = aktivMozgasok
                    .Where(km => km.KulcsID == k.KulcsID)
                    .OrderByDescending(km => km.Idobelyeg)
                    .FirstOrDefault();
                string statusz = "Bent";
                string atvevoNev = "-";

                if (k.KiadvaE && aktivMozgas != null)
                {
                    statusz = "Kiadva";
                    atvevoNev = aktivMozgas.Atvevo?.Nev ?? "Ismeretlen";

                    var kiadasIdo = aktivMozgas.Idobelyeg;
                    var aktivFoglalasok = maiFoglalasok
                        .Where(f => f.TeremID == k.TeremID && f.OktatoID == aktivMozgas.AtvevoID && f.Allapot == "Aktiv")
                        .OrderBy(f => f.KezdoIdo)
                        .ToList();

                    var kapcsolodoFoglalas = aktivFoglalasok.FirstOrDefault(f => f.KezdoIdo <= kiadasIdo && kiadasIdo <= f.ZaroIdo)
                        ?? aktivFoglalasok.FirstOrDefault(f => f.KezdoIdo > kiadasIdo)
                        ?? aktivFoglalasok.LastOrDefault(f => f.ZaroIdo < kiadasIdo);

                    if ((aktivMozgas.Hatarido.HasValue && aktivMozgas.Hatarido.Value < mostUtc) ||
                        (kapcsolodoFoglalas != null && kapcsolodoFoglalas.ZaroIdo < mostUtc) ||
                        kiadasIdo.AddHours(4) < mostUtc)
                    {
                        statusz = "Késik";
                    }
                }
                else if (!k.KiadvaE && !k.MesterkulcsE)
                {
                    var teremFoglalasok = maiFoglalasok.Where(f => f.TeremID == k.TeremID && f.Allapot == "Aktiv").OrderBy(f => f.KezdoIdo).ToList();

                    var keso = teremFoglalasok.FirstOrDefault(f => f.KezdoIdo <= mostUtc && f.ZaroIdo > mostUtc);
                    if (keso != null)
                    {
                        statusz = "Késő felvétel";
                    }
                    else
                    {
                        var kozeli = teremFoglalasok.FirstOrDefault(f => f.KezdoIdo > mostUtc && f.KezdoIdo <= mostUtc.AddMinutes(30));
                        if (kozeli != null)
                        {
                            statusz = "Közeli foglalás";
                        }
                    }
                }

                string teremszam = k.Terem?.Teremszam ?? "";
                DateTime? kiemelesVege = _kiemelesService.GetLejaratUtc(k.KulcsID);
                szekrenyLista.Add(new VirtualisKulcsDto
                {
                    KulcsID = k.KulcsID,
                    Megnevezes = k.MesterkulcsE ? "Mesterkulcs" : teremszam,
                    Statusz = statusz,
                    AtvevoNev = atvevoNev,
                    Teremszam = teremszam,
                    MesterkulcsE = k.MesterkulcsE,
                    KiemeltE = kiemelesVege.HasValue,
                    KiemelesVegeUtc = kiemelesVege
                });
            }

            return Ok(szekrenyLista);
        }
    }

    public class PinKeresDto
    {
        public string PinKod { get; set; } = "";
    }

    public class KiadhatoKulcsDto
    {
        public int KulcsID { get; set; }
        public string Megnevezes { get; set; } = "";
        public string Tipus { get; set; } = "";
        public string Idopont { get; set; } = "";
    }

    public class KulcsKiadasKeresDto
    {
        public int KulcsID { get; set; }
        public int OktatoID { get; set; }
        public int PortasID { get; set; }
    }

    public class TartozasDto
    {
        public int KulcsID { get; set; }
        public string Megnevezes { get; set; } = "";
        public DateTime Kiadva { get; set; }
        public DateTime? Hatarido { get; set; }
        public bool KesikE { get; set; }
    }

    public class VirtualisKulcsDto
    {
        public int KulcsID { get; set; }
        public string Megnevezes { get; set; } = "";
        public string Statusz { get; set; } = "";
        public string AtvevoNev { get; set; } = "";
        public string Teremszam { get; set; } = "";
        public bool MesterkulcsE { get; set; }
        public bool KiemeltE { get; set; }
        public DateTime? KiemelesVegeUtc { get; set; }
    }
}