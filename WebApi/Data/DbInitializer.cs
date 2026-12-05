using System;
using System.Collections.Generic;
using System.Linq;

using Microsoft.EntityFrameworkCore;

using WebApi.Models;

namespace WebApi.Data
{
    public static class DbInitializer
    {
        public static void Initialize(AppDbContext context)
        {
            if (!context.Database.IsRelational())
            {
                context.Database.EnsureCreated();
            }
            // --------------------------------

            if (context.Felhasznalok.Any()) return;

            var rnd = new Random();
            string GeneratePin() => rnd.Next(100000, 999999).ToString();

            // 1. Jelszó beolvasása környezeti változóból (NEM HARDCODE!)
            var rawPassword = Environment.GetEnvironmentVariable("SEED_PASSWORD") ?? "Titkos123!";

            // 2. Jelszó titkosítása (Hash-elés)
            var hashedPassword = BCrypt.Net.BCrypt.HashPassword(rawPassword);

            // 3. FELHASZNÁLÓK (Mindenki a titkosított jelszót kapja)
            var admin = new Felhasznalo { Nev = "Rendszer Admin", Email = "admin@uni.hu", Jelszo = hashedPassword, Szerepkor = "Adminisztrator", PinKod = null };
            var uzemelteto = new Felhasznalo { Nev = "Kovács Üzemeltető", Email = "uzemeltetes@uni.hu", Jelszo = hashedPassword, Szerepkor = "UzemeltetesiIgazgato", PinKod = null };
            var portas = new Felhasznalo { Nev = "Nagy Portás", Email = "portas@uni.hu", Jelszo = hashedPassword, Szerepkor = "Portas", PinKod = null };

            var oktato1 = new Felhasznalo { Nev = "Dr. Kiss Oktató", Email = "kiss.o@uni.hu", Jelszo = hashedPassword, Szerepkor = "Oktato", PinKod = GeneratePin() };
            var oktato2 = new Felhasznalo { Nev = "Dr. Szabó Oktató", Email = "szabo.o@uni.hu", Jelszo = hashedPassword, Szerepkor = "Oktato", PinKod = GeneratePin() };
            var oktato3 = new Felhasznalo { Nev = "Dr. Tóth Oktató", Email = "toth.o@uni.hu", Jelszo = hashedPassword, Szerepkor = "Oktato", PinKod = GeneratePin() };

            context.Felhasznalok.AddRange(admin, uzemelteto, portas, oktato1, oktato2, oktato3);

            // 2. FELSZERELTSÉGEK
            var projektor = new Felszereltseg { Nev = "Projektor" };
            var okostabla = new Felszereltseg { Nev = "Okostábla" };
            var filctabla = new Felszereltseg { Nev = "Filctábla" };
            var szamitogepek = new Felszereltseg { Nev = "Számítógépek" };
            var labor = new Felszereltseg { Nev = "Labor" };

            context.AddRange(projektor, okostabla, filctabla, szamitogepek, labor);

            // 3. TERMEK ÉS KULCSOK GENERÁLÁSA
            var termek = new List<Terem>();
            var kulcsok = new List<Kulcs>();

            void CreateTerem(string nev, bool isPcRoom)
            {
                var terem = new Terem
                {
                    Teremszam = nev,
                    Ferohely = rnd.Next(20, 51),
                    Adminisztrator = admin,
                    Felszereltsegek = new List<Felszereltseg> { filctabla }
                };

                if (isPcRoom) terem.Felszereltsegek.Add(szamitogepek);
                if (rnd.NextDouble() > 0.5) terem.Felszereltsegek.Add(projektor);
                if (rnd.NextDouble() > 0.8) terem.Felszereltsegek.Add(okostabla);

                termek.Add(terem);
                kulcsok.Add(new Kulcs { Terem = terem, MesterkulcsE = false, KiadvaE = false });
            }

            CreateTerem("I1", false);
            CreateTerem("I2", false);
            CreateTerem("I3", false);
            CreateTerem("PC0", true);

            for (int emelet = 1; emelet <= 9; emelet++)
            {
                for (int szoba = 1; szoba <= 20; szoba++)
                {
                    string teremNev = $"I{emelet}{szoba:D2}";
                    CreateTerem(teremNev, szoba % 5 == 0);
                }
            }
            context.Termek.AddRange(termek);
            context.Kulcsok.AddRange(kulcsok);

            // 4. MESTERKULCSOK
            context.Kulcsok.Add(new Kulcs { MesterkulcsE = true, KiadvaE = false, Terem = null });
            context.Kulcsok.Add(new Kulcs { MesterkulcsE = true, KiadvaE = false, Terem = null });

            context.SaveChanges();

            // 5. HIBÁK BEJELENTÉSE ÉS NAPLÓZÁSA
            var mostUtc = DateTime.UtcNow;
            var maUtc = mostUtc.Date;

            var i1Terem = context.Termek.First(t => t.Teremszam == "I1");
            var i2Terem = context.Termek.First(t => t.Teremszam == "I2");
            var i3Terem = context.Termek.First(t => t.Teremszam == "I3");
            var pc0Terem = context.Termek.First(t => t.Teremszam == "PC0");
            var i101Terem = context.Termek.First(t => t.Teremszam == "I101");
            var i102Terem = context.Termek.First(t => t.Teremszam == "I102");

            context.Hibak.AddRange(
                new Hiba { Terem = i1Terem, Portas = portas, Leiras = "Kiégett a lámpa.", LetrehozasDatuma = mostUtc.AddDays(-2), Allapot = false },
                new Hiba { Terem = pc0Terem, Portas = portas, Leiras = "Nem működik az egyik gép.", LetrehozasDatuma = mostUtc.AddDays(-1), Allapot = false },
                new Hiba { Terem = i2Terem, Portas = portas, Leiras = "Projektor kábel kontakthibás volt.", LetrehozasDatuma = mostUtc.AddDays(-4), Allapot = true }
            );

            context.AuditLogok.AddRange(
                new AuditLog { Muvelet = AuditLogMuveletek.HibajegyBejelentes, Reszletek = "Hiba bejelentve (I1): Kiégett a lámpa.", UzemeltetesiIgazgato = portas, Idobelyeg = mostUtc.AddDays(-2) },
                new AuditLog { Muvelet = AuditLogMuveletek.HibajegyBejelentes, Reszletek = "Hiba bejelentve (PC0): Nem működik az egyik gép.", UzemeltetesiIgazgato = portas, Idobelyeg = mostUtc.AddDays(-1) },
                new AuditLog { Muvelet = AuditLogMuveletek.HibajegyBejelentes, Reszletek = "Hiba bejelentve (I2): Projektor kábel kontakthibás volt.", UzemeltetesiIgazgato = portas, Idobelyeg = mostUtc.AddDays(-4) },
                new AuditLog { Muvelet = AuditLogMuveletek.HibajegyStatuszModositas, Reszletek = "A(z) I2 terembe bejelentett hibajegy állapota megváltozott: Javítva.", UzemeltetesiIgazgato = admin, Idobelyeg = mostUtc.AddDays(-3) }
            );

            // 6. KARBANTARTÁSI IDŐSÁV (múltbeli minta a kihasználtsági statisztikához)
            var multbeliKarbantartas = new KarbantartasiIdosav
            {
                Terem = pc0Terem,
                KezdoIdo = maUtc.AddDays(-2).AddHours(14),
                ZaroIdo = maUtc.AddDays(-2).AddHours(16),
                Leiras = "Szoftverfrissítés és hálózati karbantartás"
            };
            context.KarbantartasiIdosavok.Add(multbeliKarbantartas);
            context.AuditLogok.Add(new AuditLog
            {
                KarbantartasiIdosav = multbeliKarbantartas,
                Muvelet = AuditLogMuveletek.KarbantartasRogzites,
                Reszletek = $"Karbantartás rögzítve a(z) PC0 teremhez ({multbeliKarbantartas.KezdoIdo:yyyy.MM.dd HH:mm} - {multbeliKarbantartas.ZaroIdo:HH:mm}): {multbeliKarbantartas.Leiras}",
                UzemeltetesiIgazgato = admin,
                Idobelyeg = maUtc.AddDays(-3).AddHours(9)
            });

            // 7. FOGLALÁSOK ÉS NAPLÓZÁS (múltbeli, no-show, törölt és holnapi)
            var holnapDel = maUtc.AddDays(1).AddHours(12);
            var holnapiFoglalas = new Foglalas
            {
                Oktato = oktato1,
                Terem = i1Terem,
                KezdoIdo = holnapDel,
                ZaroIdo = holnapDel.AddHours(1.5),
                Allapot = "Aktiv",
                IgenyeltFelszereltsegek = new List<Felszereltseg> { projektor }
            };

            var multFoglalas1 = new Foglalas
            {
                Oktato = oktato1,
                Terem = i1Terem,
                KezdoIdo = maUtc.AddDays(-1).AddHours(8),
                ZaroIdo = maUtc.AddDays(-1).AddHours(9.5),
                Allapot = "Aktiv",
                IgenyeltFelszereltsegek = new List<Felszereltseg> { projektor }
            };

            var multFoglalas2 = new Foglalas
            {
                Oktato = oktato2,
                Terem = pc0Terem,
                KezdoIdo = maUtc.AddDays(-1).AddHours(10),
                ZaroIdo = maUtc.AddDays(-1).AddHours(11.5),
                Allapot = "Aktiv",
                IgenyeltFelszereltsegek = new List<Felszereltseg> { szamitogepek }
            };

            var multFoglalas3 = new Foglalas
            {
                Oktato = oktato2,
                Terem = i2Terem,
                KezdoIdo = maUtc.AddDays(-3).AddHours(10),
                ZaroIdo = maUtc.AddDays(-3).AddHours(11.5),
                Allapot = "Aktiv",
                IgenyeltFelszereltsegek = new List<Felszereltseg> { filctabla }
            };

            var multFoglalas4 = new Foglalas
            {
                Oktato = oktato3,
                Terem = i102Terem,
                KezdoIdo = maUtc.AddDays(-4).AddHours(13),
                ZaroIdo = maUtc.AddDays(-4).AddHours(15.25),
                Allapot = "Aktiv",
                IgenyeltFelszereltsegek = new List<Felszereltseg> { filctabla }
            };

            var noShowFoglalas1 = new Foglalas
            {
                Oktato = oktato2,
                Terem = i3Terem,
                KezdoIdo = maUtc.AddDays(-2).AddHours(8),
                ZaroIdo = maUtc.AddDays(-2).AddHours(9.5),
                Allapot = "MegNemJelent"
            };

            var noShowFoglalas2 = new Foglalas
            {
                Oktato = oktato3,
                Terem = i1Terem,
                KezdoIdo = maUtc.AddDays(-5).AddHours(14),
                ZaroIdo = maUtc.AddDays(-5).AddHours(15.5),
                Allapot = "MegNemJelent"
            };

            var toroltFoglalas = new Foglalas
            {
                Oktato = oktato2,
                Terem = i102Terem,
                KezdoIdo = maUtc.AddDays(-2).AddHours(10),
                ZaroIdo = maUtc.AddDays(-2).AddHours(11.5),
                Allapot = "Torolve"
            };

            var maiKesoFoglalas = new Foglalas
            {
                Oktato = oktato3,
                Terem = i101Terem,
                KezdoIdo = mostUtc.AddHours(-3),
                ZaroIdo = mostUtc.AddHours(-1),
                Allapot = "Aktiv"
            };

            context.Foglalasok.AddRange(
                holnapiFoglalas,
                multFoglalas1,
                multFoglalas2,
                multFoglalas3,
                multFoglalas4,
                noShowFoglalas1,
                noShowFoglalas2,
                toroltFoglalas,
                maiKesoFoglalas
            );

            context.AuditLogok.AddRange(
                new AuditLog { Foglalas = holnapiFoglalas, Muvelet = AuditLogMuveletek.TeremFoglalas, Reszletek = $"Új foglalás rögzítve: {oktato1.Nev} lefoglalta a(z) I1 termet holnap 12:00-13:30-ig.", UzemeltetesiIgazgato = oktato1, Idobelyeg = mostUtc.AddHours(-4) },
                new AuditLog { Foglalas = multFoglalas1, Muvelet = AuditLogMuveletek.TeremFoglalas, Reszletek = $"Új foglalás rögzítve: {oktato1.Nev} lefoglalta a(z) I1 termet.", UzemeltetesiIgazgato = oktato1, Idobelyeg = maUtc.AddDays(-2).AddHours(10) },
                new AuditLog { Foglalas = multFoglalas2, Muvelet = AuditLogMuveletek.TeremFoglalas, Reszletek = $"Új foglalás rögzítve: {oktato2.Nev} lefoglalta a(z) PC0 termet.", UzemeltetesiIgazgato = oktato2, Idobelyeg = maUtc.AddDays(-2).AddHours(11) },
                new AuditLog { Foglalas = noShowFoglalas1, Muvelet = AuditLogMuveletek.NoShowFoglalas, Reszletek = $"No-show: {oktato2.Nev} nem vette fel a kulcsot a(z) I3 teremre. A foglalás 'MegNemJelent' státuszba került.", UzemeltetesiIgazgato = uzemelteto, Idobelyeg = noShowFoglalas1.KezdoIdo.AddMinutes(12) },
                new AuditLog { Foglalas = noShowFoglalas2, Muvelet = AuditLogMuveletek.NoShowFoglalas, Reszletek = $"No-show: {oktato3.Nev} nem vette fel a kulcsot a(z) I1 teremre. A foglalás 'MegNemJelent' státuszba került.", UzemeltetesiIgazgato = uzemelteto, Idobelyeg = noShowFoglalas2.KezdoIdo.AddMinutes(12) },
                new AuditLog { Foglalas = toroltFoglalas, Muvelet = AuditLogMuveletek.FoglalasTorles, Reszletek = $"Foglalás törölve: {oktato2.Nev} lemondta a(z) I102 terem foglalását.", UzemeltetesiIgazgato = oktato2, Idobelyeg = maUtc.AddDays(-3).AddHours(15) }
            );

            // 8. KULCSMOZGÁSOK (lezárt pontos, lezárt késedelmes, valamint 1 aktívan késő kulcs)
            var i1Kulcs = context.Kulcsok.First(k => k.TeremID == i1Terem.TeremID);
            var pc0Kulcs = context.Kulcsok.First(k => k.TeremID == pc0Terem.TeremID);
            var i2Kulcs = context.Kulcsok.First(k => k.TeremID == i2Terem.TeremID);
            var i101Kulcs = context.Kulcsok.First(k => k.TeremID == i101Terem.TeremID);
            var i102Kulcs = context.Kulcsok.First(k => k.TeremID == i102Terem.TeremID);

            var kiadasLog1 = new AuditLog { Foglalas = multFoglalas1, Muvelet = AuditLogMuveletek.KulcsKiadas, Reszletek = $"I1 terem kulcsa kiadva az alábbi oktatónak: {oktato1.Nev} ({portas.Nev} portás által).", UzemeltetesiIgazgato = portas, Idobelyeg = multFoglalas1.KezdoIdo.AddMinutes(-5) };
            var mozgas1 = new KulcsMozgas
            {
                Kulcs = i1Kulcs,
                Atvevo = oktato1,
                Portas = portas,
                VisszavevoPortas = portas,
                Foglalas = multFoglalas1,
                Idobelyeg = multFoglalas1.KezdoIdo.AddMinutes(-5),
                Hatarido = multFoglalas1.ZaroIdo,
                VisszavetelIdo = multFoglalas1.ZaroIdo.AddMinutes(-2),
                AuditLog = kiadasLog1
            };

            var kiadasLog2 = new AuditLog { Foglalas = multFoglalas2, Muvelet = AuditLogMuveletek.KulcsKiadas, Reszletek = $"PC0 terem kulcsa kiadva az alábbi oktatónak: {oktato2.Nev} ({portas.Nev} portás által).", UzemeltetesiIgazgato = portas, Idobelyeg = multFoglalas2.KezdoIdo.AddMinutes(-3) };
            var mozgas2 = new KulcsMozgas
            {
                Kulcs = pc0Kulcs,
                Atvevo = oktato2,
                Portas = portas,
                VisszavevoPortas = portas,
                Foglalas = multFoglalas2,
                Idobelyeg = multFoglalas2.KezdoIdo.AddMinutes(-3),
                Hatarido = multFoglalas2.ZaroIdo,
                VisszavetelIdo = multFoglalas2.ZaroIdo.AddMinutes(25), // Historikus késedelmes leadás
                AuditLog = kiadasLog2
            };

            var kiadasLog3 = new AuditLog { Foglalas = multFoglalas3, Muvelet = AuditLogMuveletek.KulcsKiadas, Reszletek = $"I2 terem kulcsa kiadva az alábbi oktatónak: {oktato2.Nev} ({portas.Nev} portás által).", UzemeltetesiIgazgato = portas, Idobelyeg = multFoglalas3.KezdoIdo.AddMinutes(-5) };
            var mozgas3 = new KulcsMozgas
            {
                Kulcs = i2Kulcs,
                Atvevo = oktato2,
                Portas = portas,
                VisszavevoPortas = portas,
                Foglalas = multFoglalas3,
                Idobelyeg = multFoglalas3.KezdoIdo.AddMinutes(-5),
                Hatarido = multFoglalas3.ZaroIdo,
                VisszavetelIdo = multFoglalas3.ZaroIdo,
                AuditLog = kiadasLog3
            };

            var kiadasLog4 = new AuditLog { Foglalas = multFoglalas4, Muvelet = AuditLogMuveletek.KulcsKiadas, Reszletek = $"I102 terem kulcsa kiadva az alábbi oktatónak: {oktato3.Nev} ({portas.Nev} portás által).", UzemeltetesiIgazgato = portas, Idobelyeg = multFoglalas4.KezdoIdo.AddMinutes(-4) };
            var mozgas4 = new KulcsMozgas
            {
                Kulcs = i102Kulcs,
                Atvevo = oktato3,
                Portas = portas,
                VisszavevoPortas = portas,
                Foglalas = multFoglalas4,
                Idobelyeg = multFoglalas4.KezdoIdo.AddMinutes(-4),
                Hatarido = multFoglalas4.ZaroIdo,
                VisszavetelIdo = multFoglalas4.ZaroIdo.AddMinutes(-3),
                AuditLog = kiadasLog4
            };

            // Aktívan kint lévő, határidőn túli kulcs (I101 - Dr. Tóth Oktató)
            i101Kulcs.KiadvaE = true;
            var kiadasLogKeso = new AuditLog { Foglalas = maiKesoFoglalas, Muvelet = AuditLogMuveletek.KulcsKiadas, Reszletek = $"I101 terem kulcsa kiadva az alábbi oktatónak: {oktato3.Nev} ({portas.Nev} portás által).", UzemeltetesiIgazgato = portas, Idobelyeg = maiKesoFoglalas.KezdoIdo };
            var mozgasKeso = new KulcsMozgas
            {
                Kulcs = i101Kulcs,
                Atvevo = oktato3,
                Portas = portas,
                Foglalas = maiKesoFoglalas,
                Idobelyeg = maiKesoFoglalas.KezdoIdo,
                Hatarido = maiKesoFoglalas.ZaroIdo,
                VisszavetelIdo = null,
                AuditLog = kiadasLogKeso
            };

            context.KulcsMozgasok.AddRange(mozgas1, mozgas2, mozgas3, mozgas4, mozgasKeso);

            context.AuditLogok.AddRange(
                new AuditLog { Foglalas = multFoglalas1, Muvelet = AuditLogMuveletek.KulcsVisszavetel, Reszletek = $"I1 terem kulcsának visszavétele megtörtént a portára ({portas.Nev} által).", UzemeltetesiIgazgato = portas, Idobelyeg = mozgas1.VisszavetelIdo!.Value },
                new AuditLog { Foglalas = multFoglalas2, Muvelet = AuditLogMuveletek.KesedelmesKulcsleadas, Reszletek = $"PC0 terem kulcsának visszavétele megtörtént a portára ({portas.Nev} által). Határidőn túli leadás (25 perc késés).", UzemeltetesiIgazgato = portas, Idobelyeg = mozgas2.VisszavetelIdo!.Value },
                new AuditLog { Foglalas = multFoglalas3, Muvelet = AuditLogMuveletek.KulcsVisszavetel, Reszletek = $"I2 terem kulcsának visszavétele megtörtént a portára ({portas.Nev} által).", UzemeltetesiIgazgato = portas, Idobelyeg = mozgas3.VisszavetelIdo!.Value },
                new AuditLog { Foglalas = multFoglalas4, Muvelet = AuditLogMuveletek.KulcsVisszavetel, Reszletek = $"I102 terem kulcsának visszavétele megtörtént a portára ({portas.Nev} által).", UzemeltetesiIgazgato = portas, Idobelyeg = mozgas4.VisszavetelIdo!.Value }
            );

            context.SaveChanges();
        }
    }
}