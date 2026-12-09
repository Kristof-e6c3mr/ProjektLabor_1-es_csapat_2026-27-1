using System.Globalization;
using System.Text;

using Microsoft.EntityFrameworkCore;

using WebApi.Data;
using WebApi.Models;

namespace WebApi.Services
{
    public class StatisztikaService
    {
        private static readonly CultureInfo MagyarKultura = CultureInfo.GetCultureInfo("hu-HU");

        private readonly AppDbContext _context;
        private readonly double _napiNyitvatartasiOrak;

        public StatisztikaService(AppDbContext context, IConfiguration configuration)
        {
            _context = context;
            _napiNyitvatartasiOrak = configuration.GetValue("Statisztika:NapiNyitvatartasiOrak", 12.0);
        }

        public static (DateTime TolUtc, DateTime IgExclusiveUtc, DateTime IgMegjelenitendoUtc) NormalizalIdoszak(DateTime? tol, DateTime? ig)
        {
            var maUtc = DateTime.UtcNow.Date;
            DateTime tolUtc = tol.HasValue ? ToUtc(tol.Value) : maUtc.AddDays(-6);
            DateTime igMegjelenitendoUtc;
            DateTime igExclusiveUtc;

            if (ig.HasValue)
            {
                var igUtc = ToUtc(ig.Value);
                if (igUtc.TimeOfDay == TimeSpan.Zero)
                {
                    igMegjelenitendoUtc = igUtc.Date;
                    igExclusiveUtc = igUtc.Date.AddDays(1);
                }
                else
                {
                    igMegjelenitendoUtc = igUtc;
                    igExclusiveUtc = igUtc;
                }
            }
            else
            {
                igMegjelenitendoUtc = maUtc;
                igExclusiveUtc = maUtc.AddDays(1);
            }

            return (tolUtc, igExclusiveUtc, igMegjelenitendoUtc);
        }

        public async Task<StatisztikaOsszesitoDto> GetOsszesitoAsync(DateTime? tol, DateTime? ig)
        {
            var (tolUtc, igExclusiveUtc, igMegjelenitendo) = NormalizalIdoszak(tol, ig);
            var mostUtc = DateTime.UtcNow;

            var foglalasok = await _context.Foglalasok
                .Where(f => f.KezdoIdo < igExclusiveUtc && f.ZaroIdo > tolUtc)
                .ToListAsync();

            var aktivFoglalasok = foglalasok.Where(f => f.Allapot == "Aktiv").ToList();
            var noShowFoglalasok = foglalasok.Where(f => f.Allapot == "MegNemJelent").ToList();
            var toroltFoglalasok = foglalasok.Where(f => f.Allapot == "Torolve").ToList();

            double lefoglaltOrak = Math.Round(
                aktivFoglalasok.Sum(f => AtfedesOrakban(f.KezdoIdo, f.ZaroIdo, tolUtc, igExclusiveUtc)),
                2);

            int ervenyesOsszes = aktivFoglalasok.Count + noShowFoglalasok.Count;
            double noShowArany = ervenyesOsszes > 0
                ? Math.Round((double)noShowFoglalasok.Count / ervenyesOsszes * 100.0, 1)
                : 0.0;

            var kulcsKiadasokSzama = await _context.KulcsMozgasok
                .CountAsync(km => km.Idobelyeg >= tolUtc && km.Idobelyeg < igExclusiveUtc);

            var kulcsVisszavetelek = await _context.KulcsMozgasok
                .Where(km => km.VisszavetelIdo.HasValue &&
                             km.VisszavetelIdo.Value >= tolUtc &&
                             km.VisszavetelIdo.Value < igExclusiveUtc)
                .ToListAsync();

            int historikusKeso = kulcsVisszavetelek.Count(km =>
                km.Hatarido.HasValue && km.VisszavetelIdo!.Value > km.Hatarido.Value);

            var aktivNyitottMozgasok = await _context.KulcsMozgasok
                .Include(km => km.Kulcs)
                .Where(km => km.Kulcs != null && km.Kulcs.KiadvaE && km.VisszavetelIdo == null)
                .ToListAsync();

            int aktivKeso = aktivNyitottMozgasok
                .GroupBy(km => km.KulcsID)
                .Select(g => g.OrderByDescending(x => x.Idobelyeg).First())
                .Count(km => (km.Hatarido ?? km.Idobelyeg.AddHours(4)) < mostUtc);

            var nyitottHibak = await _context.Hibak.CountAsync(h => !h.Allapot);
            var idoszakHibak = await _context.Hibak
                .Where(h => h.LetrehozasDatuma >= tolUtc && h.LetrehozasDatuma < igExclusiveUtc)
                .ToListAsync();

            var karbantartasok = await _context.KarbantartasiIdosavok
                .Where(k => k.KezdoIdo < igExclusiveUtc && k.ZaroIdo > tolUtc)
                .ToListAsync();

            double karbantartasiOrak = Math.Round(
                karbantartasok.Sum(k => AtfedesOrakban(k.KezdoIdo, k.ZaroIdo, tolUtc, igExclusiveUtc)),
                2);

            var teremKihasznaltsag = await GetTeremKihasznaltsagAsync(tol, ig, null);
            double atlagosKihasznaltsag = teremKihasznaltsag.Count > 0
                ? Math.Round(teremKihasznaltsag.Average(t => t.KihasznaltsagSzazalek), 1)
                : 0.0;

            return new StatisztikaOsszesitoDto
            {
                Tol = tolUtc,
                Ig = igMegjelenitendo,
                OsszesFoglalas = foglalasok.Count,
                AktivFoglalasok = aktivFoglalasok.Count,
                NoShowFoglalasok = noShowFoglalasok.Count,
                ToroltFoglalasok = toroltFoglalasok.Count,
                NoShowAranySzazalek = noShowArany,
                LefoglaltOrak = lefoglaltOrak,
                AtlagosKihasznaltsagSzazalek = atlagosKihasznaltsag,
                KulcsKiadasokSzama = kulcsKiadasokSzama,
                KulcsVisszavetelekSzama = kulcsVisszavetelek.Count,
                AktivKesoKulcsokSzama = aktivKeso,
                HistorikusKesoLeadasokSzama = historikusKeso,
                NyitottHibajegyekSzama = nyitottHibak,
                IdoszakHibajegyekSzama = idoszakHibak.Count,
                LezartHibajegyekSzama = idoszakHibak.Count(h => h.Allapot),
                KarbantartasiOrak = karbantartasiOrak
            };
        }

        public async Task<ForgalmiKimutatasDto> GetForgalmiKimutatasAsync(string tipus, DateTime? datum, int? teremId = null)
        {
            string normalizaltTipus = tipus.Trim().ToLowerInvariant();
            DateTime hivatkozasiNapUtc = datum.HasValue ? ToUtc(datum.Value).Date : DateTime.UtcNow.Date;

            DateTime tolUtc;
            DateTime igExclusiveUtc;
            var pontok = new List<ForgalmiIdoszakPontDto>();

            if (normalizaltTipus == "napi")
            {
                tolUtc = hivatkozasiNapUtc;
                igExclusiveUtc = hivatkozasiNapUtc.AddDays(1);

                for (int ora = 0; ora < 24; ora++)
                {
                    var pontIdo = tolUtc.AddHours(ora);
                    pontok.Add(new ForgalmiIdoszakPontDto
                    {
                        Cimke = $"{ora:D2}:00",
                        Idopont = pontIdo
                    });
                }
            }
            else if (normalizaltTipus == "havi")
            {
                tolUtc = hivatkozasiNapUtc.AddDays(-29);
                igExclusiveUtc = hivatkozasiNapUtc.AddDays(1);

                for (int nap = 0; nap < 30; nap++)
                {
                    var napDatum = tolUtc.AddDays(nap);
                    pontok.Add(new ForgalmiIdoszakPontDto
                    {
                        Cimke = $"{napDatum:MM.dd}",
                        Idopont = napDatum
                    });
                }
            }
            else
            {
                normalizaltTipus = "heti";
                tolUtc = hivatkozasiNapUtc.AddDays(-6);
                igExclusiveUtc = hivatkozasiNapUtc.AddDays(1);

                for (int nap = 0; nap < 7; nap++)
                {
                    var napDatum = tolUtc.AddDays(nap);
                    pontok.Add(new ForgalmiIdoszakPontDto
                    {
                        Cimke = $"{napDatum:MM.dd} ({NapRovidites(napDatum.DayOfWeek)})",
                        Idopont = napDatum
                    });
                }
            }

            var foglalasokQuery = _context.Foglalasok
                .Where(f => f.KezdoIdo >= tolUtc && f.KezdoIdo < igExclusiveUtc);

            var kiadasokQuery = _context.KulcsMozgasok
                .Where(km => km.Idobelyeg >= tolUtc && km.Idobelyeg < igExclusiveUtc);

            var visszavetelekQuery = _context.KulcsMozgasok
                .Where(km => km.VisszavetelIdo.HasValue &&
                             km.VisszavetelIdo.Value >= tolUtc &&
                             km.VisszavetelIdo.Value < igExclusiveUtc);

            var hibakQuery = _context.Hibak
                .Where(h => h.LetrehozasDatuma >= tolUtc && h.LetrehozasDatuma < igExclusiveUtc);

            if (teremId.HasValue)
            {
                foglalasokQuery = foglalasokQuery.Where(f => f.TeremID == teremId.Value);
                kiadasokQuery = kiadasokQuery.Where(km =>
                    (km.Kulcs != null && km.Kulcs.TeremID == teremId.Value) ||
                    (km.Foglalas != null && km.Foglalas.TeremID == teremId.Value));
                visszavetelekQuery = visszavetelekQuery.Where(km =>
                    (km.Kulcs != null && km.Kulcs.TeremID == teremId.Value) ||
                    (km.Foglalas != null && km.Foglalas.TeremID == teremId.Value));
                hibakQuery = hibakQuery.Where(h => h.TeremID == teremId.Value);
            }

            var foglalasok = await foglalasokQuery.ToListAsync();
            var kiadasok = await kiadasokQuery.ToListAsync();
            var visszavetelek = await visszavetelekQuery.ToListAsync();
            var hibak = await hibakQuery.ToListAsync();

            int GetBucketIndex(DateTime idopont)
            {
                if (normalizaltTipus == "napi")
                {
                    return Math.Clamp((int)(idopont - tolUtc).TotalHours, 0, 23);
                }

                return Math.Clamp((int)(idopont.Date - tolUtc).TotalDays, 0, pontok.Count - 1);
            }

            foreach (var f in foglalasok)
            {
                var pont = pontok[GetBucketIndex(f.KezdoIdo)];
                if (f.Allapot == "Aktiv")
                {
                    pont.FoglalasokSzama++;
                }
                else if (f.Allapot == "MegNemJelent")
                {
                    pont.NoShowSzama++;
                }
                else if (f.Allapot == "Torolve")
                {
                    pont.ToroltFoglalasokSzama++;
                }
            }

            foreach (var k in kiadasok)
            {
                pontok[GetBucketIndex(k.Idobelyeg)].KulcsKiadasokSzama++;
            }

            foreach (var v in visszavetelek)
            {
                var pont = pontok[GetBucketIndex(v.VisszavetelIdo!.Value)];
                pont.KulcsVisszavetelekSzama++;
                if (v.Hatarido.HasValue && v.VisszavetelIdo.Value > v.Hatarido.Value)
                {
                    pont.KesoLeadasokSzama++;
                }
            }

            foreach (var h in hibak)
            {
                pontok[GetBucketIndex(h.LetrehozasDatuma)].HibajegyekSzama++;
            }

            return new ForgalmiKimutatasDto
            {
                Tipus = normalizaltTipus,
                Tol = tolUtc,
                Ig = igExclusiveUtc.AddTicks(-1),
                OsszesFoglalas = pontok.Sum(p => p.FoglalasokSzama),
                OsszesNoShow = pontok.Sum(p => p.NoShowSzama),
                OsszesToroltFoglalas = pontok.Sum(p => p.ToroltFoglalasokSzama),
                OsszesKulcsKiadas = pontok.Sum(p => p.KulcsKiadasokSzama),
                OsszesKulcsVisszavetel = pontok.Sum(p => p.KulcsVisszavetelekSzama),
                OsszesKesoLeadas = pontok.Sum(p => p.KesoLeadasokSzama),
                OsszesHibajegy = pontok.Sum(p => p.HibajegyekSzama),
                Pontok = pontok
            };
        }

        public async Task<List<TeremKihasznaltsagDto>> GetTeremKihasznaltsagAsync(DateTime? tol, DateTime? ig, int? teremId)
        {
            var (tolUtc, igExclusiveUtc, _) = NormalizalIdoszak(tol, ig);
            double napokSzama = Math.Max(1.0, (igExclusiveUtc - tolUtc).TotalDays);

            var teremQuery = _context.Termek.AsQueryable();
            if (teremId.HasValue)
            {
                teremQuery = teremQuery.Where(t => t.TeremID == teremId.Value);
            }

            var termek = await teremQuery.ToListAsync();
            var teremIdLista = termek.Select(t => t.TeremID).ToList();

            var foglalasok = await _context.Foglalasok
                .Where(f => teremIdLista.Contains(f.TeremID) &&
                            f.KezdoIdo < igExclusiveUtc &&
                            f.ZaroIdo > tolUtc)
                .ToListAsync();

            var karbantartasok = await _context.KarbantartasiIdosavok
                .Where(k => teremIdLista.Contains(k.TeremID) &&
                            k.KezdoIdo < igExclusiveUtc &&
                            k.ZaroIdo > tolUtc)
                .ToListAsync();

            var hibak = await _context.Hibak
                .Where(h => teremIdLista.Contains(h.TeremID))
                .ToListAsync();

            var foglalasokByTerem = foglalasok.GroupBy(f => f.TeremID).ToDictionary(g => g.Key, g => g.ToList());
            var karbByTerem = karbantartasok.GroupBy(k => k.TeremID).ToDictionary(g => g.Key, g => g.ToList());
            var hibakByTerem = hibak.GroupBy(h => h.TeremID).ToDictionary(g => g.Key, g => g.ToList());

            var eredmeny = new List<TeremKihasznaltsagDto>();

            foreach (var terem in termek)
            {
                foglalasokByTerem.TryGetValue(terem.TeremID, out var tFoglalasok);
                karbByTerem.TryGetValue(terem.TeremID, out var tKarb);
                hibakByTerem.TryGetValue(terem.TeremID, out var tHibak);

                tFoglalasok ??= new List<Foglalas>();
                tKarb ??= new List<KarbantartasiIdosav>();
                tHibak ??= new List<Hiba>();

                var aktivak = tFoglalasok.Where(f => f.Allapot == "Aktiv").ToList();
                int noShowDb = tFoglalasok.Count(f => f.Allapot == "MegNemJelent");
                int toroltDb = tFoglalasok.Count(f => f.Allapot == "Torolve");

                double lefoglaltOrak = Math.Round(
                    aktivak.Sum(f => AtfedesOrakban(f.KezdoIdo, f.ZaroIdo, tolUtc, igExclusiveUtc)),
                    2);

                double karbOrak = Math.Round(
                    tKarb.Sum(k => AtfedesOrakban(k.KezdoIdo, k.ZaroIdo, tolUtc, igExclusiveUtc)),
                    2);

                double elerhetoOrak = Math.Round(Math.Max(0.0, (napokSzama * _napiNyitvatartasiOrak) - karbOrak), 2);
                double kihasznaltsag = elerhetoOrak > 0.0
                    ? Math.Min(100.0, Math.Round(lefoglaltOrak / elerhetoOrak * 100.0, 1))
                    : 0.0;

                int ervenyesDb = aktivak.Count + noShowDb;
                double noShowArany = ervenyesDb > 0
                    ? Math.Round((double)noShowDb / ervenyesDb * 100.0, 1)
                    : 0.0;

                int idoszakHibakDb = tHibak.Count(h => h.LetrehozasDatuma >= tolUtc && h.LetrehozasDatuma < igExclusiveUtc);
                int nyitottHibakDb = tHibak.Count(h => !h.Allapot);

                eredmeny.Add(new TeremKihasznaltsagDto
                {
                    TeremID = terem.TeremID,
                    Teremszam = terem.Teremszam,
                    Ferohely = terem.Ferohely,
                    Allapot = terem.Allapot,
                    FoglalasokSzama = aktivak.Count,
                    NoShowSzama = noShowDb,
                    ToroltFoglalasokSzama = toroltDb,
                    LefoglaltOrak = lefoglaltOrak,
                    KarbantartasiOrak = karbOrak,
                    ElerhetoOrak = elerhetoOrak,
                    KihasznaltsagSzazalek = kihasznaltsag,
                    NoShowAranySzazalek = noShowArany,
                    HibajegyekSzama = idoszakHibakDb,
                    NyitottHibajegyekSzama = nyitottHibakDb
                });
            }

            return eredmeny
                .OrderByDescending(e => e.KihasznaltsagSzazalek)
                .ThenByDescending(e => e.LefoglaltOrak)
                .ThenBy(e => e.Teremszam)
                .ToList();
        }

        public async Task<KesoKulcsokRiportDto> GetKesoKulcsokAsync(DateTime? tol, DateTime? ig)
        {
            var (tolUtc, igExclusiveUtc, _) = NormalizalIdoszak(tol, ig);
            var mostUtc = DateTime.UtcNow;

            var nyitottMozgasok = await _context.KulcsMozgasok
                .Include(km => km.Kulcs)
                    .ThenInclude(k => k!.Terem)
                .Include(km => km.Atvevo)
                .Include(km => km.Portas)
                .Where(km => km.Kulcs != null && km.Kulcs.KiadvaE && km.VisszavetelIdo == null)
                .ToListAsync();

            var aktivKesoKulcsok = nyitottMozgasok
                .GroupBy(km => km.KulcsID)
                .Select(g => g.OrderByDescending(x => x.Idobelyeg).First())
                .Select(km =>
                {
                    var hatarido = km.Hatarido ?? km.Idobelyeg.AddHours(4);
                    return new { Mozgas = km, Hatarido = hatarido };
                })
                .Where(x => x.Hatarido < mostUtc)
                .Select(x => new AktivKesoKulcsDto
                {
                    MozgasID = x.Mozgas.MozgasID,
                    KulcsID = x.Mozgas.KulcsID,
                    Megnevezes = x.Mozgas.Kulcs!.MesterkulcsE
                        ? $"Mesterkulcs (#{x.Mozgas.KulcsID})"
                        : (x.Mozgas.Kulcs.Terem?.Teremszam ?? $"Kulcs #{x.Mozgas.KulcsID}"),
                    MesterkulcsE = x.Mozgas.Kulcs.MesterkulcsE,
                    AtvevoNev = x.Mozgas.Atvevo?.Nev ?? "Ismeretlen",
                    AtvevoEmail = x.Mozgas.Atvevo?.Email ?? "-",
                    PortasNev = x.Mozgas.Portas?.Nev ?? "Ismeretlen",
                    KiadasIdo = x.Mozgas.Idobelyeg,
                    Hatarido = x.Hatarido,
                    KesesPercek = Math.Max(1, (int)Math.Round((mostUtc - x.Hatarido).TotalMinutes))
                })
                .OrderByDescending(x => x.KesesPercek)
                .ToList();

            var lezartKesoMozgasok = await _context.KulcsMozgasok
                .Include(km => km.Kulcs)
                    .ThenInclude(k => k!.Terem)
                .Include(km => km.Atvevo)
                .Where(km => km.VisszavetelIdo.HasValue &&
                             km.Hatarido.HasValue &&
                             km.VisszavetelIdo.Value > km.Hatarido.Value &&
                             km.VisszavetelIdo.Value >= tolUtc &&
                             km.VisszavetelIdo.Value < igExclusiveUtc)
                .OrderByDescending(km => km.VisszavetelIdo)
                .ToListAsync();

            var historikus = lezartKesoMozgasok
                .Select(km => new HistorikusKesoLeadasDto
                {
                    MozgasID = km.MozgasID,
                    KulcsID = km.KulcsID,
                    Megnevezes = km.Kulcs != null && km.Kulcs.MesterkulcsE
                        ? $"Mesterkulcs (#{km.KulcsID})"
                        : (km.Kulcs?.Terem?.Teremszam ?? $"Kulcs #{km.KulcsID}"),
                    MesterkulcsE = km.Kulcs?.MesterkulcsE ?? false,
                    AtvevoNev = km.Atvevo?.Nev ?? "Ismeretlen",
                    KiadasIdo = km.Idobelyeg,
                    Hatarido = km.Hatarido!.Value,
                    VisszavetelIdo = km.VisszavetelIdo!.Value,
                    KesesPercek = Math.Max(1, (int)Math.Round((km.VisszavetelIdo.Value - km.Hatarido.Value).TotalMinutes))
                })
                .ToList();

            return new KesoKulcsokRiportDto
            {
                LekerdezesIdeje = mostUtc,
                AktivKesoKulcsok = aktivKesoKulcsok,
                HistorikusKesoLeadasok = historikus
            };
        }

        public async Task<(string FileName, byte[] Content)> ExportCsvAsync(string riportTipus, DateTime? tol, DateTime? ig, DateTime? datum, int? teremId = null)
        {
            var sb = new StringBuilder();
            string tipus = riportTipus.Trim().ToLowerInvariant();
            string fajlNev;

            if (tipus == "forgalom-napi" || tipus == "forgalom-heti" || tipus == "forgalom-havi")
            {
                string forgalomTipus = tipus switch
                {
                    "forgalom-napi" => "napi",
                    "forgalom-havi" => "havi",
                    _ => "heti"
                };
                var riport = await GetForgalmiKimutatasAsync(forgalomTipus, datum ?? ig, teremId);
                fajlNev = $"forgalmi_kimutatas_{forgalomTipus}_{DateTime.UtcNow:yyyyMMdd_HHmm}.csv";

                sb.AppendLine("Idoszak;Foglalasok;NoShow;Torolt;KulcsKiadasok;KulcsVisszavetelek;KesoLeadasok;Hibajegyek");
                foreach (var p in riport.Pontok)
                {
                    string idoszakCimke = forgalomTipus == "havi"
                        ? p.Idopont.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                        : p.Cimke;

                    sb.AppendLine(string.Join(";",
                        CsvMezo(idoszakCimke),
                        p.FoglalasokSzama,
                        p.NoShowSzama,
                        p.ToroltFoglalasokSzama,
                        p.KulcsKiadasokSzama,
                        p.KulcsVisszavetelekSzama,
                        p.KesoLeadasokSzama,
                        p.HibajegyekSzama));
                }
            }
            else if (tipus == "keso-kulcsok")
            {
                var riport = await GetKesoKulcsokAsync(tol, ig);
                fajlNev = $"keso_kulcsleadasok_{DateTime.UtcNow:yyyyMMdd_HHmm}.csv";

                sb.AppendLine("Statusz;Kulcs;Atvevo;KiadasIdoUtc;HataridoUtc;VisszavetelIdoUtc;KesesPercek");
                foreach (var a in riport.AktivKesoKulcsok)
                {
                    sb.AppendLine(string.Join(";",
                        "Aktiv keses",
                        CsvMezo(a.Megnevezes),
                        CsvMezo(a.AtvevoNev),
                        a.KiadasIdo.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                        a.Hatarido.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                        "-",
                        a.KesesPercek));
                }

                foreach (var h in riport.HistorikusKesoLeadasok)
                {
                    sb.AppendLine(string.Join(";",
                        "Kesve leadva",
                        CsvMezo(h.Megnevezes),
                        CsvMezo(h.AtvevoNev),
                        h.KiadasIdo.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                        h.Hatarido.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                        h.VisszavetelIdo.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
                        h.KesesPercek));
                }
            }
            else
            {
                var lista = await GetTeremKihasznaltsagAsync(tol, ig, teremId);
                fajlNev = $"teremkihasznaltsag_{DateTime.UtcNow:yyyyMMdd_HHmm}.csv";

                sb.AppendLine("Teremszam;Ferohely;Foglalasok;NoShow;Torolt;LefoglaltOrak;KarbantartasiOrak;ElerhetoOrak;KihasznaltsagSzazalek;NoShowAranySzazalek;Hibajegyek");
                foreach (var t in lista)
                {
                    sb.AppendLine(string.Join(";",
                        CsvMezo(t.Teremszam),
                        t.Ferohely,
                        t.FoglalasokSzama,
                        t.NoShowSzama,
                        t.ToroltFoglalasokSzama,
                        t.LefoglaltOrak.ToString("0.##", MagyarKultura),
                        t.KarbantartasiOrak.ToString("0.##", MagyarKultura),
                        t.ElerhetoOrak.ToString("0.##", MagyarKultura),
                        t.KihasznaltsagSzazalek.ToString("0.#", MagyarKultura),
                        t.NoShowAranySzazalek.ToString("0.#", MagyarKultura),
                        t.HibajegyekSzama));
                }
            }

            var preamble = Encoding.UTF8.GetPreamble();
            var body = Encoding.UTF8.GetBytes(sb.ToString());
            var content = new byte[preamble.Length + body.Length];
            Buffer.BlockCopy(preamble, 0, content, 0, preamble.Length);
            Buffer.BlockCopy(body, 0, content, preamble.Length, body.Length);

            return (fajlNev, content);
        }

        private static DateTime ToUtc(DateTime dt) => dt.Kind switch
        {
            DateTimeKind.Utc => dt,
            DateTimeKind.Local => dt.ToUniversalTime(),
            _ => DateTime.SpecifyKind(dt, DateTimeKind.Utc)
        };

        private static double AtfedesOrakban(DateTime kezdet, DateTime veg, DateTime ablakKezdet, DateTime ablakVeg)
        {
            var effektKezdet = kezdet > ablakKezdet ? kezdet : ablakKezdet;
            var effektVeg = veg < ablakVeg ? veg : ablakVeg;
            return effektVeg > effektKezdet ? (effektVeg - effektKezdet).TotalHours : 0.0;
        }

        private static string NapRovidites(DayOfWeek nap) => nap switch
        {
            DayOfWeek.Monday => "H",
            DayOfWeek.Tuesday => "K",
            DayOfWeek.Wednesday => "Sze",
            DayOfWeek.Thursday => "Cs",
            DayOfWeek.Friday => "P",
            DayOfWeek.Saturday => "Szo",
            DayOfWeek.Sunday => "V",
            _ => ""
        };

        private static string CsvMezo(string ertek)
        {
            if (ertek.Contains(';') || ertek.Contains('"') || ertek.Contains('\n'))
            {
                return $"\"{ertek.Replace("\"", "\"\"")}\"";
            }

            return ertek;
        }
    }
}