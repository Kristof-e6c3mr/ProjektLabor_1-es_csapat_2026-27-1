using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

using WebApi.Services;

namespace WebApi.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "UzemeltetesiIgazgato")]
    public class StatisztikakController : ControllerBase
    {
        private readonly StatisztikaService _statisztikaService;

        public StatisztikakController(StatisztikaService statisztikaService)
        {
            _statisztikaService = statisztikaService;
        }

        [HttpGet("osszesito")]
        public async Task<IActionResult> GetOsszesito([FromQuery] DateTime? tol = null, [FromQuery] DateTime? ig = null)
        {
            if (tol.HasValue && ig.HasValue && ig.Value < tol.Value)
            {
                return BadRequest("A záró dátum nem lehet korábbi a kezdő dátumnál.");
            }

            var osszesito = await _statisztikaService.GetOsszesitoAsync(tol, ig);
            return Ok(osszesito);
        }

        [HttpGet("forgalom")]
        public async Task<IActionResult> GetForgalmiKimutatas(
            [FromQuery] string tipus = "heti",
            [FromQuery] DateTime? datum = null,
            [FromQuery] int? teremId = null)
        {
            string normalizalt = (tipus ?? string.Empty).Trim().ToLowerInvariant();
            if (normalizalt != "napi" && normalizalt != "heti" && normalizalt != "havi")
            {
                return BadRequest("A 'tipus' paraméter csak 'napi', 'heti' vagy 'havi' lehet.");
            }

            var kimutatas = await _statisztikaService.GetForgalmiKimutatasAsync(normalizalt, datum, teremId);
            return Ok(kimutatas);
        }

        [HttpGet("teremkihasznaltsag")]
        public async Task<IActionResult> GetTeremKihasznaltsag(
            [FromQuery] DateTime? tol = null,
            [FromQuery] DateTime? ig = null,
            [FromQuery] int? teremId = null)
        {
            if (tol.HasValue && ig.HasValue && ig.Value < tol.Value)
            {
                return BadRequest("A záró dátum nem lehet korábbi a kezdő dátumnál.");
            }

            var lista = await _statisztikaService.GetTeremKihasznaltsagAsync(tol, ig, teremId);
            return Ok(lista);
        }

        [HttpGet("keso-kulcsok")]
        public async Task<IActionResult> GetKesoKulcsok([FromQuery] DateTime? tol = null, [FromQuery] DateTime? ig = null)
        {
            if (tol.HasValue && ig.HasValue && ig.Value < tol.Value)
            {
                return BadRequest("A záró dátum nem lehet korábbi a kezdő dátumnál.");
            }

            var riport = await _statisztikaService.GetKesoKulcsokAsync(tol, ig);
            return Ok(riport);
        }

        [HttpGet("export")]
        public async Task<IActionResult> ExportCsv(
            [FromQuery] string tipus = "teremkihasznaltsag",
            [FromQuery] DateTime? tol = null,
            [FromQuery] DateTime? ig = null,
            [FromQuery] DateTime? datum = null,
            [FromQuery] int? teremId = null)
        {
            if (tol.HasValue && ig.HasValue && ig.Value < tol.Value)
            {
                return BadRequest("A záró dátum nem lehet korábbi a kezdő dátumnál.");
            }

            var (fileName, content) = await _statisztikaService.ExportCsvAsync(tipus, tol, ig, datum, teremId);
            return File(content, "text/csv; charset=utf-8", fileName);
        }
    }
}