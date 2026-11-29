// Veteriner listeleme, hizmet/gün filtreleme ve müsait saat sorgulama sözleşmesi ile DTO'su.
using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Services;

public class VeterinarianDto
{
    public int Id { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? Specialties { get; set; }
    public int ClinicId { get; set; }
    public string ClinicName { get; set; } = string.Empty;
    public IReadOnlyList<string> Services { get; set; } = Array.Empty<string>();
}

public interface IVeterinarianService
{
    // Aktif veterinerleri klinik ve sundukları hizmetlerle birlikte döndürür.
    List<VeterinarianDto> GetAll();
    // Hizmeti veren, o gün müsait ve boş saati olan veterinerleri listeler.
    List<VeterinarianDto> GetByServiceAndDate(int serviceId, DateTime date);
    // Uygun slotların yalnızca başlangıç saatlerini döndürür.
    List<DateTime> GetAvailableTimes(int veterinarianId, int serviceId, DateTime date);
    // Id'ye göre veterineri klinik/hizmet bilgileriyle döndürür; yoksa null döner.
    VeterinarianDto? GetById(int id);
}