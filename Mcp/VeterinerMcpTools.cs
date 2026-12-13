// MCP araçları: yapay zeka buradan uygun saat, aşı takvimi ve randevu işlemlerini yapabilir.
// Aynı servisleri kullanıyorum, böylece kurallar aynı kalıyor.
using System.ComponentModel;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ModelContextProtocol.Server;
using VeterinerKlinigi.Data;
using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services;
using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Mcp;

// MCP araçlarının bulunduğu sınıf. Sadece giriş yapmış kullanıcının verilerini gösterir.
[McpServerToolType]
public class VeterinerMcpTools
{
    private readonly IAppointmentService _appointmentService;
    private readonly IVeterinarianService _veterinarianService;
    private readonly IPetService _petService;
    private readonly ApplicationDbContext _db;
    private readonly IHttpContextAccessor _http;
    private readonly UserManager<ApplicationUser> _userManager;

    public VeterinerMcpTools(
        IAppointmentService appointmentService,
        IVeterinarianService veterinarianService,
        IPetService petService,
        ApplicationDbContext db,
        IHttpContextAccessor http,
        UserManager<ApplicationUser> userManager)
    {
        _appointmentService = appointmentService;
        _veterinarianService = veterinarianService;
        _petService = petService;
        _db = db;
        _http = http;
        _userManager = userManager;
    }

    // Giriş yapan kullanıcının id'sini alıyorum.
    private string? GetUserId()
    {
        var httpUser = _http.HttpContext?.User;
        if (httpUser == null) return null;
        if (httpUser.Identity == null || !httpUser.Identity.IsAuthenticated) return null;
        return _userManager.GetUserId(httpUser);
    }

    // Uygun veteriner ve saatleri döndürür.
    [McpServerTool(Name = "uygun_saatler")]
    [Description("Belirli bir hizmet ve tarih için boşta olan veteriner hekimleri ve müsait saatleri listeler.")]
    public Task<string> UygunSaatler(
        [Description("Hizmet ID'si (örn. 1=Genel Muayene).")] int hizmetId,
        [Description("Tarih (yyyy-MM-dd).")] string tarih)
    {
        if (!DateTime.TryParse(tarih, out var date))
            return Task.FromResult($"Geçersiz tarih: '{tarih}'. Lütfen yyyy-MM-dd biçiminde girin.");

        var vets = _veterinarianService.GetByServiceAndDate(hizmetId, date.Date);
        if (vets.Count == 0)
            return Task.FromResult($"{date:dd.MM.yyyy} tarihi için bu hizmeti verebilecek uygun veteriner bulunamadı.");

        var cevap = $"{date:dd.MM.yyyy} için uygun veterinerler ve saatler:\n";
        foreach (var v in vets)
        {
            var slots = _appointmentService.GetAvailableSlots(v.Id, hizmetId, date.Date);
            var saatler = new List<string>();
            foreach (var s in slots)
            {
                saatler.Add(s.Start.ToString("HH:mm"));
            }
            cevap += $"- {v.FullName} ({v.ClinicName}): {string.Join(", ", saatler)}\n";
        }

        return Task.FromResult(cevap.TrimEnd());
    }

    // Hayvanın aşı takvimini verir.
    [McpServerTool(Name = "asi_takvimi")]
    [Description("Oturum açmış kullanıcının belirttiği evcil hayvanın aşı geçmişini ve yaklaşan aşılarını döndürür.")]
    public async Task<string> AsiTakvimi([Description("Evcil hayvanın adı (örn. Pamuk).")] string hayvanAdi)
    {
        var userId = GetUserId();
        if (userId == null)
            return "Bu aracı kullanmak için oturum açmalısınız (yetkilendirme gerekli).";

        var pet = await _db.Pets
            .Include(p => p.VaccineRecords)
            .FirstOrDefaultAsync(p => p.OwnerId == userId && p.Name.ToLower() == hayvanAdi.ToLower());

        if (pet == null)
            return $"'{hayvanAdi}' adında size ait bir evcil hayvan bulunamadı.";

        var history = _petService.GetWithVaccineHistory(pet.Id);
        if (history == null)
            return "Evcil hayvan bulunamadı.";

        var text = pet.Name + " (" + pet.Species;
        if (!string.IsNullOrEmpty(pet.Breed)) text += " - " + pet.Breed;
        text += ") aşı takvimi:\n";

        if (history.Vaccines.Count == 0)
        {
            text += "- Kayıtlı aşı yok.\n";
        }
        else
        {
            foreach (var v in history.Vaccines)
            {
                text += "- " + v.VaccineName + " (Yapıldı: " + v.AdministeredDate.ToString("dd.MM.yyyy") + ")";
                if (v.NextDueDate != null)
                    text += " -> Sonraki: " + v.NextDueDate.Value.ToString("dd.MM.yyyy");
                text += "\n";
            }
        }

        if (history.UpcomingVaccines.Count > 0)
        {
            text += "\nYaklaşan aşılar:\n";
            foreach (var v in history.UpcomingVaccines)
            {
                text += "* " + v.VaccineName + " - " + v.NextDueDate!.Value.ToString("dd.MM.yyyy") + " (" + v.DaysUntilDue + " gün kaldı)\n";
            }
        }

        return text.TrimEnd();
    }

    // Randevu oluşturur.
    [McpServerTool(Name = "randevu_olustur")]
    [Description("Oturum açmış kullanıcı için 'Bekliyor' durumunda yeni bir randevu oluşturur. Uygun değilse nedenini açıklar.")]
    public async Task<string> RandevuOlustur(
        [Description("Evcil hayvanın adı (örn. Pamuk).")] string hayvanAdi,
        [Description("Hizmet ID'si.")] int hizmetId,
        [Description("Veteriner ID'si.")] int veterinerId,
        [Description("Randevu tarihi ve saati (yyyy-MM-ddTHH:mm).")] string tarih)
    {
        var userId = GetUserId();
        if (userId == null)
            return "Randevu oluşturmak için oturum açmalısınız (yetkilendirme gerekli).";

        if (!DateTime.TryParse(tarih, out var date))
            return $"Geçersiz tarih: '{tarih}'. Lütfen yyyy-MM-ddTHH:mm biçiminde girin.";

        var pet = await _db.Pets.FirstOrDefaultAsync(p => p.OwnerId == userId && p.Name.ToLower() == hayvanAdi.ToLower());
        if (pet == null)
            return $"'{hayvanAdi}' adında size ait bir evcil hayvan bulunamadı.";

        var result = _appointmentService.CreateAppointment(pet.Id, new CreateAppointmentRequest
        {
            PetId = pet.Id,
            ServiceId = hizmetId,
            VeterinarianId = veterinerId,
            AppointmentDate = date
        });

        if (result.Success)
            return $"Randevu oluşturuldu (Durum: Bekliyor). Randevu ID: {result.AppointmentId}. {date:dd.MM.yyyy HH:mm}";
        return "Randevu oluşturulamadı: " + result.Message;
    }
}