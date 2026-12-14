// Randevuların durum değerlerini sabit sayılarla tanımlayan enum dosyası.
namespace VeterinerKlinigi.Models;

/// <summary>
/// Randevu durumları.
/// </summary>
public enum AppointmentStatus
{
    // Randevu yaşam döngüsü: bekleme, onay/red, tamamlama ve iptal
    Bekliyor = 0,
    Onaylandi = 1,
    Reddedildi = 2,
    Tamamlandi = 3,
    Iptal = 4
}