// Hata sayfasında gösterilecek istek kimliğini (RequestId) taşıyan basit görünüm modeli.
namespace VeterinerKlinigi.Models;

// Hata görünümü modeli; RequestId varsa ekranda gösterilmesini sağlar.
public class ErrorViewModel
{
    public string? RequestId { get; set; }

    public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
}
