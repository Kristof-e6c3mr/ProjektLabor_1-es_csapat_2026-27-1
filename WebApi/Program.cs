using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;

using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Identity.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

using Npgsql;

using Scalar.AspNetCore;

using WebApi.Data;    // AppDbContext
using WebApi.Models;  // Tables

namespace WebApi
{
    public class Program
    {
        public static void Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            //configure DBcontext to use Postgre SQL
            builder.Services.AddDbContext<AppDbContext>(options =>
                options.UseNpgsql(builder.Configuration.GetConnectionString("DefaultConnection")));

            // Add services to the container.
            builder.Services.AddControllers().AddJsonOptions(options =>
            {
                options.JsonSerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
            });
            builder.Services.AddEndpointsApiExplorer();

            builder.Services.ConfigureHttpJsonOptions(options =>
            {
                options.SerializerOptions.ReferenceHandler = System.Text.Json.Serialization.ReferenceHandler.IgnoreCycles;
            });

            // Learn more about configuring OpenAPI at https://aka.ms/aspnet/openapi
            builder.Services.AddOpenApi();

            // --- JWT HITELESÍTÉS BEÁLLÍTÁSA ---
            // A kulcsnak pontosan egyeznie kell a LoginControllerben lévővel!
            var key = Encoding.ASCII.GetBytes("NagyonTitkosKulcsAmiLegalabb32KarakterHosszu!");

            builder.Services.AddAuthentication(x =>
            {
                x.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                x.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
                x.DefaultForbidScheme = JwtBearerDefaults.AuthenticationScheme;
            })
            .AddJwtBearer(x =>
            {
                x.RequireHttpsMetadata = false; // Docker hálózaton HTTP van
                x.SaveToken = true;
                x.MapInboundClaims = true;
                x.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(key),
                    ValidateIssuer = false, // Fejlesztéshez kikapcsolva
                    ValidateAudience = false, // Fejlesztéshez kikapcsolva
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.Zero,
                    RoleClaimType = ClaimTypes.Role,
                    NameClaimType = ClaimTypes.Name
                };
                x.Events = new JwtBearerEvents
                {
                    OnChallenge = async context =>
                    {
                        context.HandleResponse();
                        context.Response.StatusCode = StatusCodes.Status401Unauthorized;
                        context.Response.ContentType = "application/json";
                        await context.Response.WriteAsync("""{"error":"Nincs érvényes bejelentkezés."}""");
                    },
                    OnForbidden = async context =>
                    {
                        context.Response.StatusCode = StatusCodes.Status403Forbidden;
                        context.Response.ContentType = "application/json";
                        await context.Response.WriteAsync("""{"error":"Nincs jogosultság a kért művelethez."}""");
                    }
                };
            });

            // Autorizáció regisztrálása
            builder.Services.AddAuthorization();

            // Statisztika szolgáltatás, kulcsszekrény kiemelés és háttérszolgáltatások regisztrálása
            builder.Services.AddSingleton<WebApi.Services.KulcsKiemelesService>();
            builder.Services.AddScoped<WebApi.Services.StatisztikaService>();
            builder.Services.AddHostedService<WebApi.Services.NoShowBackgroundService>();
            builder.Services.AddHostedService<WebApi.Services.OverdueKeyBackgroundService>();

            var app = builder.Build();

            // Configure the HTTP request pipeline.
            if (app.Environment.IsDevelopment())
            {
                app.MapOpenApi();
                app.MapScalarApiReference();
            }
            if (!app.Environment.IsDevelopment())
            {
                app.UseHttpsRedirection();
            }

            // --- A SORREND KRITIKUS: A UseAuthentication-nek a UseAuthorization ELŐTT kell lennie ---
            app.UseAuthentication();
            app.UseAuthorization();

            // Hibás bemenet (pl. nem létező FK azonosító) ne 500-at, hanem 4xx-et adjon vissza
            app.Use(async (context, next) =>
            {
                try
                {
                    await next();
                }
                catch (Exception ex) when (ex is DbUpdateException or PostgresException)
                {
                    context.Response.StatusCode = StatusCodes.Status400BadRequest;
                    context.Response.ContentType = "application/json";
                    await context.Response.WriteAsync("""{"error":"Hibás bemenet: az adatok érvénytelenek vagy ütköznek az adatbázis korlátaival."}""");
                }
            });

            app.MapControllers();

            // --- ADATBÁZIS INICIALIZÁLÁSA ÉS TESZTADATOK FELTÖLTÉSE ---
            using (var scope = app.Services.CreateScope())
            {
                var context = scope.ServiceProvider.GetRequiredService<WebApi.Data.AppDbContext>();
                // Relációs adatbázisnál migrációkkal frissítjük a sémát, InMemory teszteknél EnsureCreated-del
                if (context.Database.IsRelational())
                {
                    context.Database.Migrate();
                }
                else
                {
                    context.Database.EnsureCreated();
                }
                // Feltölti a tesztadatokkal
                WebApi.Data.DbInitializer.Initialize(context);
            }

            // TÖRÖLTÜK a Minimal API MapGet("/api/login") részt. 
            // A bejelentkezést mostantól a valós adatbázist használó LoginController kezeli!

            // Szolgáltatás állapotjelző (Health Check) végpont
            app.MapGet("/api/health", () => Results.Ok(new { status = "Healthy", timestamp = DateTime.UtcNow })).WithName("HealthCheck").RequireAuthorization();

            // Alapvető adat-lekérdező végpont (felhasználók listázása)
            app.MapGet("/api/felhasznalok", async (AppDbContext db) =>
            {
                return await db.Felhasznalok
                    .Select(f => new { f.Id, f.Nev, f.Email, f.Szerepkor })
                    .ToListAsync();
            }).WithName("GetFelhasznalok").RequireAuthorization();

            app.Run();
        }
    }
}