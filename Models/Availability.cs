// Veteriner hekimin haftalık çalışma aralıklarını tanımlar; randevu saatleri buna göre seçilir.
// Her kayıt bir gün ve o gün için geçerli başlangıç-bitiş saatini tutar.
using System.ComponentModel.DataAnnotations;

namespace VeterinerKlinigi.Models;

/// <summary>Veteriner hekimin haftalık müsaitlik aralığı.</summary>
public class Availability
{
    public int Id { get; set; }

    // Müsaitliğin ait olduğu veteriner
    public int VeterinarianId { get; set; }
    public Veterinarian? Veterinarian { get; set; }

    // Çalışma günü ve saat aralığı
    [Display(Name = "Gün")]
    public DayOfWeek DayOfWeek { get; set; }

    [Display(Name = "Başlangıç")]
    public TimeSpan StartTime { get; set; }

    [Display(Name = "Bitiş")]
    public TimeSpan EndTime { get; set; }
}