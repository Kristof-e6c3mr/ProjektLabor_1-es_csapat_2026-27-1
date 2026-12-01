using System.Net;
using System.Net.Http.Json;

using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

using WebApi;
using WebApi.Data;
using WebApi.Models;

using Xunit;

namespace WebApi.Tests
{
    public class LoginTests : IClassFixture<WebApplicationFactory<Program>>
    {
        private readonly WebApplicationFactory<Program> _factory;

        public LoginTests(WebApplicationFactory<Program> factory)
        {
            string dbName = "TestDb_Login_" + Guid.NewGuid();

            _factory = factory.WithWebHostBuilder(builder =>
            {
                builder.ConfigureServices(services =>
                {
                    // Törlés: minden DbContext-hez köthető beállítást kisöpörünk
                    var descriptors = services.Where(d =>
                        d.ServiceType == typeof(DbContextOptions<AppDbContext>) ||
                        d.ServiceType.Name.Contains("DbContextOptions")).ToList();

                    foreach (var descriptor in descriptors)
                    {
                        services.Remove(descriptor);
                    }

                    // Indul a memória adatbázis
                    services.AddDbContext<AppDbContext>(options =>
                        options.UseInMemoryDatabase(dbName));
                });
            });
        }

        [Fact]
        public async Task Login_ErvenytelenAdatokkal_UnauthorizedStatusztAd()
        {
            var client = _factory.CreateClient();
            var rosszAdatok = new { Username = "hibas.felhasznalo@teszt.hu", Password = "RosszJelszo123" };

            var response = await client.PostAsJsonAsync("/api/login", rosszAdatok);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        [Fact]
        public async Task Login_SikeresEsSikertelenKiserlet_AuditLogbaKerul()
        {
            using (var scope = _factory.Services.CreateScope())
            {
                var db = scope.ServiceProvider.GetRequiredService<AppDbContext>();
                DbInitializer.Initialize(db);
            }

            var client = _factory.CreateClient();
            var seedPassword = Environment.GetEnvironmentVariable("SEED_PASSWORD") ?? "Titkos123!";

            var hibasResponse = await client.PostAsJsonAsync("/api/login", new { Username = "portas@uni.hu", Password = "HibasJelszo" });
            Assert.Equal(HttpStatusCode.Unauthorized, hibasResponse.StatusCode);

            var sikeresResponse = await client.PostAsJsonAsync("/api/login", new { Username = "portas@uni.hu", Password = seedPassword });
            Assert.Equal(HttpStatusCode.OK, sikeresResponse.StatusCode);

            using (var verifyScope = _factory.Services.CreateScope())
            {
                var db = verifyScope.ServiceProvider.GetRequiredService<AppDbContext>();
                Assert.Contains(db.AuditLogok, a => a.Muvelet == AuditLogMuveletek.SikertelenBejelentkezes);
                Assert.Contains(db.AuditLogok, a => a.Muvelet == AuditLogMuveletek.SikeresBejelentkezes);
            }
        }
    }
}