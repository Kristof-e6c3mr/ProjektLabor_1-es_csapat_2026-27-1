namespace WebApi.Models
{
    public class StatisztikaOsszesitoDto
    {
        public DateTime Tol { get; set; }
        public DateTime Ig { get; set; }
        public int OsszesFoglalas { get; set; }
        public int AktivFoglalasok { get; set; }
        public int NoShowFoglalasok { get; set; }
        public int ToroltFoglalasok { get; set; }
        public double NoShowAranySzazalek { get; set; }
        public double LefoglaltOrak { get; set; }
        public double AtlagosKihasznaltsagSzazalek { get; set; }
        public int KulcsKiadasokSzama { get; set; }
        public int KulcsVisszavetelekSzama { get; set; }
        public int AktivKesoKulcsokSzama { get; set; }
        public int HistorikusKesoLeadasokSzama { get; set; }
        public int NyitottHibajegyekSzama { get; set; }
        public int IdoszakHibajegyekSzama { get; set; }
        public int LezartHibajegyekSzama { get; set; }
        public double KarbantartasiOrak { get; set; }
    }

    public class ForgalmiKimutatasDto
    {
        public string Tipus { get; set; } = string.Empty;
        public DateTime Tol { get; set; }
        public DateTime Ig { get; set; }
        public int OsszesFoglalas { get; set; }
        public int OsszesNoShow { get; set; }
        public int OsszesToroltFoglalas { get; set; }
        public int OsszesKulcsKiadas { get; set; }
        public int OsszesKulcsVisszavetel { get; set; }
        public int OsszesKesoLeadas { get; set; }
        public int OsszesHibajegy { get; set; }
        public List<ForgalmiIdoszakPontDto> Pontok { get; set; } = new();
    }

    public class ForgalmiIdoszakPontDto
    {
        public string Cimke { get; set; } = string.Empty;
        public DateTime Idopont { get; set; }
        public int FoglalasokSzama { get; set; }
        public int NoShowSzama { get; set; }
        public int ToroltFoglalasokSzama { get; set; }
        public int KulcsKiadasokSzama { get; set; }
        public int KulcsVisszavetelekSzama { get; set; }
        public int KesoLeadasokSzama { get; set; }
        public int HibajegyekSzama { get; set; }
    }

    public class TeremKihasznaltsagDto
    {
        public int TeremID { get; set; }
        public string Teremszam { get; set; } = string.Empty;
        public int Ferohely { get; set; }
        public bool Allapot { get; set; }
        public int FoglalasokSzama { get; set; }
        public int NoShowSzama { get; set; }
        public int ToroltFoglalasokSzama { get; set; }
        public double LefoglaltOrak { get; set; }
        public double KarbantartasiOrak { get; set; }
        public double ElerhetoOrak { get; set; }
        public double KihasznaltsagSzazalek { get; set; }
        public double NoShowAranySzazalek { get; set; }
        public int HibajegyekSzama { get; set; }
        public int NyitottHibajegyekSzama { get; set; }
    }

    public class KesoKulcsokRiportDto
    {
        public DateTime LekerdezesIdeje { get; set; }
        public List<AktivKesoKulcsDto> AktivKesoKulcsok { get; set; } = new();
        public List<HistorikusKesoLeadasDto> HistorikusKesoLeadasok { get; set; } = new();
    }

    public class AktivKesoKulcsDto
    {
        public int MozgasID { get; set; }
        public int KulcsID { get; set; }
        public string Megnevezes { get; set; } = string.Empty;
        public bool MesterkulcsE { get; set; }
        public string AtvevoNev { get; set; } = string.Empty;
        public string AtvevoEmail { get; set; } = string.Empty;
        public string PortasNev { get; set; } = string.Empty;
        public DateTime KiadasIdo { get; set; }
        public DateTime Hatarido { get; set; }
        public int KesesPercek { get; set; }
    }

    public class HistorikusKesoLeadasDto
    {
        public int MozgasID { get; set; }
        public int KulcsID { get; set; }
        public string Megnevezes { get; set; } = string.Empty;
        public bool MesterkulcsE { get; set; }
        public string AtvevoNev { get; set; } = string.Empty;
        public DateTime KiadasIdo { get; set; }
        public DateTime Hatarido { get; set; }
        public DateTime VisszavetelIdo { get; set; }
        public int KesesPercek { get; set; }
    }
}