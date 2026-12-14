// Veteriner ile hizmet arasındaki çoktan çoğa ilişkiyi kuran eşleme (join) modeli.
// Böylece her hekimin hangi hizmetleri verebileceği tutulur.
namespace VeterinerKlinigi.Models;

/// <summary>Bir veterinerin verebildiği hizmetleri eşler.</summary>
public class VeterinarianService
{
    // Eşleşen veteriner ve hizmet kayıtları
    public int VeterinarianId { get; set; }
    public Veterinarian? Veterinarian { get; set; }

    public int ServiceId { get; set; }
    public Service? Service { get; set; }
}