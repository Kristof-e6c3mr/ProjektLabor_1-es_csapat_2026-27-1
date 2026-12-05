using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Text.Json.Serialization;

namespace WebApi.Models
{
    public class KulcsMozgas
    {
        [Key]
        public int MozgasID { get; set; }

        public DateTime Idobelyeg { get; set; } = DateTime.UtcNow;

        public DateTime? Hatarido { get; set; }

        public DateTime? VisszavetelIdo { get; set; }

        // Idegen kulcsok
        public int KulcsID { get; set; }

        [ForeignKey("KulcsID")]
        [JsonIgnore]
        public Kulcs? Kulcs { get; set; }

        public int AtvevoID { get; set; }

        [ForeignKey("AtvevoID")]
        [JsonIgnore]
        public Felhasznalo? Atvevo { get; set; }

        public int PortasID { get; set; }

        [ForeignKey("PortasID")]
        [JsonIgnore]
        public Felhasznalo? Portas { get; set; }

        public int? VisszavevoPortasID { get; set; }

        [ForeignKey("VisszavevoPortasID")]
        [JsonIgnore]
        public Felhasznalo? VisszavevoPortas { get; set; }

        public int? FoglalasID { get; set; }

        [ForeignKey("FoglalasID")]
        [JsonIgnore]
        public Foglalas? Foglalas { get; set; }

        public int AuditLogID { get; set; }

        [ForeignKey("AuditLogID")]
        [JsonIgnore]
        public AuditLog? AuditLog { get; set; }
    }
}