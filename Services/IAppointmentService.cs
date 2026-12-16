// Randevu iş kurallarının MVC, REST API ve MCP tarafından ortak kullanılan sözleşmesi.
// Müsaitlik/çakışma kontrolü, durum geçişleri ve randevu listelemeyi tanımlar.
using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Services;

/// <summary>
/// Randevu iş kuralları. MVC, REST API ve MCP aynı bu servisi kullanır.
/// </summary>
public interface IAppointmentService
{
    // Hizmet süresine sığan, çakışmayan ve geçmemiş başlangıç saatlerini hesaplar.
    /// <summary>Seçilen veteriner için verilen tarihte uygun saatleri döndürür.</summary>
    List<AvailableSlot> GetAvailableSlots(int veterinarianId, int serviceId, DateTime date, int? excludeAppointmentId = null);

    // Veteriner aktifliği, hizmet sunumu, çalışma saati ve çakışma kontrollerini yapar.
    /// <summary>Tek bir randevu zamanının uygun olup olmadığını kontrol eder.</summary>
    AppointmentResult CheckSlot(int veterinarianId, int serviceId, DateTime appointmentDate, int? excludeAppointmentId = null);

    // Uygunluk kontrolünden sonra randevuyu "Bekliyor" durumunda oluşturur.
    /// <summary>Uygunluk kontrolünden sonra randevu oluşturur (durum: Bekliyor).</summary>
    AppointmentResult CreateAppointment(int petId, CreateAppointmentRequest request);

    // Var olan randevuyu günceller; saat/hekim/hizmet değişirse randevuyu yeniden onaya düşürür.
    /// <summary>Var olan randevuyu günceller.</summary>
    AppointmentResult UpdateAppointment(int appointmentId, CreateAppointmentRequest request);

    // Randevuyu siler.
    /// <summary>Randevuyu siler.</summary>
    AppointmentResult DeleteAppointment(int appointmentId);

    // Yalnızca bekleyen randevuyu onay durumuna geçirir.
    /// <summary>Bekleyen randevuyu onaylar.</summary>
    AppointmentResult Approve(int appointmentId);

    // Yalnızca bekleyen randevuyu gerekçesini kaydederek reddeder.
    /// <summary>Bekleyen randevuyu gerekçesiyle reddeder.</summary>
    AppointmentResult Reject(int appointmentId, string reason);

    // Yalnızca onaylanmış randevuyu tamamlandı olarak işaretler.
    /// <summary>Randevuyu tamamlanmış işaretler.</summary>
    AppointmentResult Complete(int appointmentId);

    // Veterinerin randevularını entity yerine DTO listesi olarak döndürür.
    /// <summary>Mevcut randevuyu durumda günceller (onay/ret).</summary>
    List<AppointmentDto> GetAppointmentsForVeterinarian(int veterinarianId);
}