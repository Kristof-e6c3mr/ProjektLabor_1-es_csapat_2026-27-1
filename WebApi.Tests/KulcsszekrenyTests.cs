using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using WebApi;
using WebApi.Data;
using WebApi.Services;

using Xunit;

namespace WebApi.Tests
{
    public class KulcsSzekrenyTests : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly WebApplicationFactory<Program> _factory;
        private static readonly string SeedPassword = Environment.GetEnvironmentVariable("SEED_PASSWORD") ?? "Titkos123!";

        private const string AdminEmail = "admin@uni.hu";
        private const string PortasEmail = "portas@uni.hu";
        private const string OktatoEmail = "kiss.o@uni.hu";

        public KulcsSzekrenyTests(WebApplicationFactory<Program> factory)
        {
            string dbName = "TestDb_Szekreny_" + Guid.NewGuid();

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
        public async Task SzekrenyLekerdezese_TokenNelkul_401esValasztAd()
        {
            var client = _factory.CreateClient();

            var response = await client.GetAsync("/api/kulcsmozgas/virtualis-szekreny");

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task SzekrenyLekerdezese_OktatoSzerepkorrel_403asValasztAd()
        {
            var client = _factory.CreateClient();
            var token = await BejelentkezesAsync(client, OktatoEmail, SeedPassword);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await client.GetAsync("/api/kulcsmozgas/virtualis-szekreny");

            Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
        }

        [Fact]
        public async Task SzekrenyLekerdezese_PortasSzerepkorrel_SikeresVisszateresEsLista()
        {
            var client = _factory.CreateClient();
            var token = await BejelentkezesAsync(client, PortasEmail, SeedPassword);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await client.GetAsync("/api/kulcsmozgas/virtualis-szekreny");

            Assert.True(response.IsSuccessStatusCode);
            var szekreny = await response.Content.ReadFromJsonAsync<List<VirtualisKulcsDto>>();

            Assert.NotNull(szekreny);
            Assert.NotEmpty(szekreny);
        }

        [Fact]
        public async Task SzekrenyLekerdezese_AdminSzerepkorrel_SikeresVisszateresEsLista()
        {
            var client = _factory.CreateClient();
            var token = await BejelentkezesAsync(client, AdminEmail, SeedPassword);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            var response = await client.GetAsync("/api/kulcsmozgas/virtualis-szekreny");

            Assert.True(response.IsSuccessStatusCode);
            var szekreny = await response.Content.ReadFromJsonAsync<List<VirtualisKulcsDto>>();

            Assert.NotNull(szekreny);
            Assert.NotEmpty(szekreny);
        }

        [Fact]
        public async Task Szekreny_KiadasEsVisszavetelUtan_KiemeliAzErintettKulcsot()
        {
            var client = _factory.CreateClient();
            var token = await BejelentkezesAsync(client, PortasEmail, SeedPassword);
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);

            using var scope = _factory.Services.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            var oktato = await db.Felhasznalok.FirstAsync(f => f.Email == OktatoEmail);
            var portas = await db.Felhasznalok.FirstAsync(f => f.Email == PortasEmail);
            var i2Terem = await db.Termek.FirstAsync(t => t.Teremszam == "I2");
            var i2Kulcs = await db.Kulcsok.FirstAsync(k => k.TeremID == i2Terem.TeremID);

            var kiadasResponse = await client.PostAsJsonAsync("/api/kulcsmozgas/kiadas", new
            {
                KulcsID = i2Kulcs.KulcsID,
                OktatoID = oktato.Id,
                PortasID = portas.Id
            });
            Assert.True(kiadasResponse.IsSuccessStatusCode);

            var szekrenyKiadasUtan = await client.GetFromJsonAsync<List<VirtualisKulcsDto>>("/api/kulcsmozgas/virtualis-szekreny");
            var kiadottElem = szekrenyKiadasUtan!.First(k => k.KulcsID == i2Kulcs.KulcsID);
            Assert.True(kiadottElem.KiemeltE);
            Assert.NotNull(kiadottElem.KiemelesVegeUtc);

            var visszavetelResponse = await client.PostAsync($"/api/kulcsmozgas/visszavetel/{i2Kulcs.KulcsID}", null);
            Assert.True(visszavetelResponse.IsSuccessStatusCode);

            var szekrenyVisszaUtan = await client.GetFromJsonAsync<List<VirtualisKulcsDto>>("/api/kulcsmozgas/virtualis-szekreny");
            var visszavettElem = szekrenyVisszaUtan!.First(k => k.KulcsID == i2Kulcs.KulcsID);
            Assert.True(visszavettElem.KiemeltE);
            Assert.NotNull(visszavettElem.KiemelesVegeUtc);
            Assert.Contains(szekrenyVisszaUtan!, k => k.KulcsID != i2Kulcs.KulcsID && !k.KiemeltE);
        }

        [Fact]
        public void KulcsKiemelesService_EgyPercUtanLejar()
        {
            var fakeTime = new FakeTimeProvider(new DateTimeOffset(2026, 11, 28, 12, 0, 0, TimeSpan.Zero));
            var service = new KulcsKiemelesService(fakeTime);

            service.Kiemel(42, TimeSpan.FromMinutes(1));
            Assert.NotNull(service.GetLejaratUtc(42));

            fakeTime.Advance(TimeSpan.FromSeconds(59));
            Assert.NotNull(service.GetLejaratUtc(42));

            fakeTime.Advance(TimeSpan.FromSeconds(2));
            Assert.Null(service.GetLejaratUtc(42));
        }

        private sealed class FakeTimeProvider : TimeProvider
        {
            private DateTimeOffset _utcNow;

            public FakeTimeProvider(DateTimeOffset startUtc)
            {
                _utcNow = startUtc;
            }

            public override DateTimeOffset GetUtcNow() => _utcNow;

            public void Advance(TimeSpan delta) => _utcNow = _utcNow.Add(delta);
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
            public string Token { get; set; } = "";
        }

        private sealed class VirtualisKulcsDto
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
}