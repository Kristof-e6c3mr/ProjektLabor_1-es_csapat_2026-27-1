using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

using WebApi;
using WebApi.Data;
using WebApi.Models;
using WebApi.Services;

using Xunit;

namespace WebApi.Tests
{
    public class StatisztikaTests : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly WebApplicationFactory<Program> _factory;
        private static readonly string SeedPassword = Environment.GetEnvironmentVariable("SEED_PASSWORD") ?? "Titkos123!";

        private const string IgazgatoEmail = "uzemeltetes@uni.hu";
        private const string AdminEmail = "admin@uni.hu";
        private const string PortasEmail = "portas@uni.hu";
        private const string OktatoEmail = "kiss.o@uni.hu";

        public StatisztikaTests(WebApplicationFactory<Program> factory)
        {
            string dbName = "TestDb_Statisztika_" + Guid.NewGuid();

            _factory = factory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureServices(services =>
                {
                    var descriptors = services.Where(d =>
                        d.ServiceType == typeof(DbContextOptions<AppDbContext>) ||
                        d.ServiceType.Name.Contains("DbContextOptions")).ToList();

                    foreach (var descriptor in descriptors)
                    {
                        services.Remove(descriptor);
                    }

                    services.AddDbContext<AppDbContext>(options =>
                        options.UseInMemoryDatabase(dbName));

                    var sp = services.BuildServiceProvider();
                    using var scope = sp.CreateScope();
                    var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();

                    DbInitializer.Initialize(db);
                });
            });
        }

        [Fact]
        public async Task StatisztikaVegpontok_TokenNelkul_401esValasztAdnak()
        {
            var client = _factory.CreateClient();

            var response = await client.GetAsync("/api/statisztikak/osszesito");

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Theory]
        [InlineData(OktatoEmail)]
        [InlineData(PortasEmail)]
        [InlineData(AdminEmail)]
        public async Task StatisztikaVegpontok_MasSzerepkorrel_403asValasztAdnak(string email)
        {
            var client = _factory.CreateClient();
            var token = await BejelentkezesAsync(client, email, SeedPassword);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await client.GetAsync("/api/statisztikak/osszesito");

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task Osszesito_UzemeltetesiIgazgatokent_ValosAdatokatAdVissza()
        {
            var client = _factory.CreateClient();
            var token = await BejelentkezesAsync(client, IgazgatoEmail, SeedPassword);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await client.GetAsync("/api/statisztikak/osszesito");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var osszesito = await response.Content.ReadFromJsonAsync<StatisztikaOsszesitoDto>();
            Assert.NotNull(osszesito);
            Assert.True(osszesito.AktivFoglalasok >= 4);
            Assert.True(osszesito.NoShowFoglalasok >= 2);
            Assert.True(osszesito.ToroltFoglalasok >= 1);
            Assert.True(osszesito.NoShowAranySzazalek > 0);
            Assert.True(osszesito.AktivKesoKulcsokSzama >= 1);
            Assert.True(osszesito.HistorikusKesoLeadasokSzama >= 1);
            Assert.True(osszesito.KarbantartasiOrak >= 2.0);
        }

        [Fact]
        public async Task Osszesito_ErvenytelenDatumTartomannyal_400asValasztAd()
        {
            var client = _factory.CreateClient();
            var token = await BejelentkezesAsync(client, IgazgatoEmail, SeedPassword);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await client.GetAsync("/api/statisztikak/osszesito?tol=2026-11-27&ig=2026-11-20");

            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        }

        [Fact]
        public async Task ForgalmiKimutatas_NapiEsHetiBontasban_HelyesPontokatAdVissza()
        {
            var client = _factory.CreateClient();
            var token = await BejelentkezesAsync(client, IgazgatoEmail, SeedPassword);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var napiResponse = await client.GetAsync("/api/statisztikak/forgalom?tipus=napi");
            Assert.Equal(HttpStatusCode.OK, napiResponse.StatusCode);
            var napi = await napiResponse.Content.ReadFromJsonAsync<ForgalmiKimutatasDto>();
            Assert.NotNull(napi);
            Assert.Equal("napi", napi.Tipus);
            Assert.Equal(24, napi.Pontok.Count);

            var hetiResponse = await client.GetAsync("/api/statisztikak/forgalom?tipus=heti");
            Assert.Equal(HttpStatusCode.OK, hetiResponse.StatusCode);
            var heti = await hetiResponse.Content.ReadFromJsonAsync<ForgalmiKimutatasDto>();
            Assert.NotNull(heti);
            Assert.Equal("heti", heti.Tipus);
            Assert.Equal(7, heti.Pontok.Count);
            Assert.True(heti.OsszesFoglalas >= 4);
            Assert.True(heti.OsszesNoShow >= 2);
            Assert.True(heti.OsszesKulcsKiadas >= 4);

            var haviResponse = await client.GetAsync("/api/statisztikak/forgalom?tipus=havi");
            Assert.Equal(HttpStatusCode.OK, haviResponse.StatusCode);
            var havi = await haviResponse.Content.ReadFromJsonAsync<ForgalmiKimutatasDto>();
            Assert.NotNull(havi);
            Assert.Equal("havi", havi.Tipus);
            Assert.Equal(30, havi.Pontok.Count);
            Assert.True(havi.OsszesFoglalas >= heti.OsszesFoglalas);
            Assert.True(havi.OsszesKulcsKiadas >= heti.OsszesKulcsKiadas);

            var hibasTipus = await client.GetAsync("/api/statisztikak/forgalom?tipus=eves");
            Assert.Equal(HttpStatusCode.BadRequest, hibasTipus.StatusCode);
        }

        [Fact]
        public async Task ForgalmiKimutatas_TeremSzuresevel_CsakAKivalasztottTeremAdataitAdjaVissza()
        {
            var client = _factory.CreateClient();
            var token = await BejelentkezesAsync(client, IgazgatoEmail, SeedPassword);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            int pc0Id;
            int i1Id;
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                pc0Id = await db.Termek.Where(t => t.Teremszam == "PC0").Select(t => t.TeremID).FirstAsync();
                i1Id = await db.Termek.Where(t => t.Teremszam == "I1").Select(t => t.TeremID).FirstAsync();
            }

            var osszes = await client.GetFromJsonAsync<ForgalmiKimutatasDto>("/api/statisztikak/forgalom?tipus=havi");
            Assert.NotNull(osszes);

            var pc0 = await client.GetFromJsonAsync<ForgalmiKimutatasDto>($"/api/statisztikak/forgalom?tipus=havi&teremId={pc0Id}");
            Assert.NotNull(pc0);
            Assert.Equal(30, pc0.Pontok.Count);
            Assert.Equal(1, pc0.OsszesFoglalas);
            Assert.Equal(1, pc0.OsszesKulcsKiadas);
            Assert.Equal(0, pc0.OsszesNoShow);
            Assert.Equal(1, pc0.OsszesKesoLeadas);
            Assert.Equal(1, pc0.OsszesHibajegy);
            Assert.True(pc0.OsszesFoglalas < osszes.OsszesFoglalas);
            Assert.True(osszes.OsszesKesoLeadas >= 1);

            var i1 = await client.GetFromJsonAsync<ForgalmiKimutatasDto>($"/api/statisztikak/forgalom?tipus=havi&teremId={i1Id}");
            Assert.NotNull(i1);
            Assert.Equal(1, i1.OsszesFoglalas);
            Assert.Equal(1, i1.OsszesNoShow);
            Assert.Equal(1, i1.OsszesKulcsKiadas);
            Assert.Equal(0, i1.OsszesKesoLeadas);
            Assert.Equal(1, i1.OsszesHibajegy);
        }

        [Fact]
        public async Task TeremKihasznaltsag_KarbantartasLevonasavalEsTeremSzuresevel_PontosSzazalekotSzamol()
        {
            var client = _factory.CreateClient();
            var token = await BejelentkezesAsync(client, IgazgatoEmail, SeedPassword);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            int pc0Id;
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                pc0Id = await db.Termek.Where(t => t.Teremszam == "PC0").Select(t => t.TeremID).FirstAsync();
            }

            var response = await client.GetAsync($"/api/statisztikak/teremkihasznaltsag?teremId={pc0Id}");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);

            var lista = await response.Content.ReadFromJsonAsync<List<TeremKihasznaltsagDto>>();
            Assert.NotNull(lista);
            var pc0 = Assert.Single(lista);
            Assert.Equal("PC0", pc0.Teremszam);
            Assert.Equal(1.5, pc0.LefoglaltOrak);
            Assert.Equal(2.0, pc0.KarbantartasiOrak);
            Assert.Equal(82.0, pc0.ElerhetoOrak); // 7 nap * 12 óra - 2 óra karbantartás
            Assert.Equal(1.8, pc0.KihasznaltsagSzazalek); // 1.5 / 82 * 100 = 1.8%
        }

        [Fact]
        public async Task KesoKulcsok_VisszavetelUtan_AtkerulAktisbolHistorikusba()
        {
            var igazgatoClient = _factory.CreateClient();
            var igazgatoToken = await BejelentkezesAsync(igazgatoClient, IgazgatoEmail, SeedPassword);
            igazgatoClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", igazgatoToken);

            var kezdeti = await igazgatoClient.GetFromJsonAsync<KesoKulcsokRiportDto>("/api/statisztikak/keso-kulcsok");
            Assert.NotNull(kezdeti);
            var i101Aktiv = Assert.Single(kezdeti.AktivKesoKulcsok, k => k.Megnevezes == "I101");
            Assert.True(i101Aktiv.KesesPercek > 0);
            Assert.Contains(kezdeti.HistorikusKesoLeadasok, h => h.Megnevezes == "PC0");

            // Portás visszaveszi a késő I101 kulcsot
            var portasClient = _factory.CreateClient();
            var portasToken = await BejelentkezesAsync(portasClient, PortasEmail, SeedPassword);
            portasClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", portasToken);

            var visszaResp = await portasClient.PostAsync($"/api/kulcsmozgas/visszavetel/{i101Aktiv.KulcsID}", null);
            Assert.True(visszaResp.IsSuccessStatusCode);

            var frissitett = await igazgatoClient.GetFromJsonAsync<KesoKulcsokRiportDto>("/api/statisztikak/keso-kulcsok");
            Assert.NotNull(frissitett);
            Assert.DoesNotContain(frissitett.AktivKesoKulcsok, k => k.Megnevezes == "I101");
            Assert.Contains(frissitett.HistorikusKesoLeadasok, h => h.Megnevezes == "I101");
        }

        [Fact]
        public async Task CsvExport_TeremkihasznaltsagEsForgalom_ErvenyesCsvTartalmatAd()
        {
            var client = _factory.CreateClient();
            var token = await BejelentkezesAsync(client, IgazgatoEmail, SeedPassword);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await client.GetAsync("/api/statisztikak/export?tipus=teremkihasznaltsag");
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            Assert.Equal("text/csv", response.Content.Headers.ContentType?.MediaType);

            var csv = await response.Content.ReadAsStringAsync();
            Assert.Contains("Teremszam;Ferohely;Foglalasok", csv);
            Assert.Contains("PC0;", csv);
            Assert.Contains(";1,5;2;82;1,8;", csv);
            Assert.DoesNotContain(";1.5;", csv);

            var haviCsvResponse = await client.GetAsync("/api/statisztikak/export?tipus=forgalom-havi");
            Assert.Equal(HttpStatusCode.OK, haviCsvResponse.StatusCode);
            var haviCsv = await haviCsvResponse.Content.ReadAsStringAsync();
            var sorok = haviCsv.Split(new[] { "\r\n", "\n" }, StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(31, sorok.Length); // 1 fejléc + 30 napi sor
        }

        [Fact]
        public async Task OverdueKeyBackgroundService_AutomatikusanJelezEsNemDuplikal()
        {
            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var config = new ConfigurationBuilder().Build();
            var service = new OverdueKeyBackgroundService(_factory.Services, config);

            // Esetleges korábbi automatikus jelzéseket töröljük, hogy determinisztikus legyen
            var korabbi = await db.AuditLogok
                .Where(a => a.Muvelet == AuditLogMuveletek.KesedelmesKulcsleadas && a.Reszletek.Contains("[MozgasID:"))
                .ToListAsync();
            db.AuditLogok.RemoveRange(korabbi);
            await db.SaveChangesAsync();

            var elsoFutas = await service.EllenorizEsJelezAsync(db, DateTime.UtcNow);
            var masodikFutas = await service.EllenorizEsJelezAsync(db, DateTime.UtcNow.AddMinutes(2));

            Assert.True(elsoFutas >= 1);
            Assert.Equal(0, masodikFutas);
        }

        [Fact]
        public async Task AuditLog_SzuresEsMuveletOsszesites_Mukodik()
        {
            var client = _factory.CreateClient();
            var token = await BejelentkezesAsync(client, IgazgatoEmail, SeedPassword);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var muveletParam = Uri.EscapeDataString(AuditLogMuveletek.NoShowFoglalas);
            var szurtLogok = await client.GetFromJsonAsync<List<AuditLogListaDto>>($"/api/auditlog?muvelet={muveletParam}");
            Assert.NotNull(szurtLogok);
            Assert.NotEmpty(szurtLogok);
            Assert.All(szurtLogok, l => Assert.Equal(AuditLogMuveletek.NoShowFoglalas, l.Muvelet));

            var osszesites = await client.GetFromJsonAsync<List<MuveletOsszesitesDto>>("/api/auditlog/muveletek");
            Assert.NotNull(osszesites);
            Assert.Contains(osszesites, o => o.Muvelet == AuditLogMuveletek.NoShowFoglalas && o.Darab >= 2);
        }

        [Fact]
        public async Task AuditLog_Lapozas_HelyesOldalakatEsDarabszamotAdVissza()
        {
            var client = _factory.CreateClient();
            var token = await BejelentkezesAsync(client, IgazgatoEmail, SeedPassword);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var osszes = await client.GetFromJsonAsync<List<AuditLogListaDto>>("/api/auditlog");
            Assert.NotNull(osszes);
            Assert.True(osszes.Count >= 4);

            var oldal1 = await client.GetFromJsonAsync<AuditLogLapozottDto>("/api/auditlog/lapozott?oldal=1&oldalMeret=2");
            var oldal2 = await client.GetFromJsonAsync<AuditLogLapozottDto>("/api/auditlog/lapozott?oldal=2&oldalMeret=2");
            Assert.NotNull(oldal1);
            Assert.NotNull(oldal2);
            Assert.Equal(osszes.Count, oldal1.OsszesDarab);
            Assert.Equal(1, oldal1.Oldal);
            Assert.Equal(2, oldal1.Elemek.Count);
            Assert.Equal(2, oldal2.Oldal);
            Assert.Equal(2, oldal2.Elemek.Count);
            Assert.Equal((int)Math.Ceiling(osszes.Count / 2.0), oldal1.OsszesOldal);
            Assert.NotEqual(oldal1.Elemek[0].NaploID, oldal2.Elemek[0].NaploID);
            Assert.Equal(osszes[0].NaploID, oldal1.Elemek[0].NaploID);
            Assert.Equal(osszes[2].NaploID, oldal2.Elemek[0].NaploID);

            var tulNagyOldal = await client.GetFromJsonAsync<AuditLogLapozottDto>("/api/auditlog/lapozott?oldal=999&oldalMeret=2");
            Assert.NotNull(tulNagyOldal);
            Assert.Equal(oldal1.OsszesOldal, tulNagyOldal.Oldal);

            var headerResponse = await client.GetAsync("/api/auditlog?oldal=1&oldalMeret=2");
            headerResponse.EnsureSuccessStatusCode();
            Assert.True(headerResponse.Headers.TryGetValues("X-Total-Count", out var totalValues));
            Assert.Equal(osszes.Count.ToString(), totalValues!.First());
            var headerLista = await headerResponse.Content.ReadFromJsonAsync<List<AuditLogListaDto>>();
            Assert.NotNull(headerLista);
            Assert.Equal(2, headerLista.Count);
        }

        private static async Task<string> BejelentkezesAsync(HttpClient client, string username, string password)
        {
            var loginResponse = await client.PostAsJsonAsync("/api/login", new { Username = username, Password = password });
            loginResponse.EnsureSuccessStatusCode();
            var result = await loginResponse.Content.ReadFromJsonAsync<LoginResponse>();
            Assert.False(string.IsNullOrWhiteSpace(result?.Token));
            return result!.Token;
        }

        private sealed class LoginResponse
        {
            public string Token { get; set; } = string.Empty;
        }

        private sealed class AuditLogListaDto
        {
            public int NaploID { get; set; }
            public DateTime Idobelyeg { get; set; }
            public string Muvelet { get; set; } = string.Empty;
            public string Reszletek { get; set; } = string.Empty;
            public string FelelosNev { get; set; } = string.Empty;
        }

        private sealed class MuveletOsszesitesDto
        {
            public string Muvelet { get; set; } = string.Empty;
            public int Darab { get; set; }
        }

        private sealed class AuditLogLapozottDto
        {
            public List<AuditLogListaDto> Elemek { get; set; } = new();
            public int OsszesDarab { get; set; }
            public int Oldal { get; set; }
            public int OldalMeret { get; set; }
            public int OsszesOldal { get; set; }
        }
    }
}