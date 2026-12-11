// Ana sayfa ve genel sayfaları yöneten controller.
// Ana sayfa, gizlilik ve hata sayfalarını sunar.
// Ana sayfada veritabanından genel sayılar ve yaklaşan aşılar gösterilir.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinigi.Data;
using VeterinerKlinigi.Models;

namespace VeterinerKlinigi.Controllers;

public class HomeController : Controller
{
    private readonly ApplicationDbContext _db;

    public HomeController(ApplicationDbContext db) => _db = db;

    // Klinik, hizmet, veteriner sayıları ve yaklaşan aşıları hesaplayıp ana sayfayı gösterir.
    public async Task<IActionResult> Index()
    {
        ViewBag.ClinicCount = await _db.Clinics.CountAsync();
        ViewBag.ServiceCount = await _db.Services.CountAsync();
        ViewBag.VeterinarianCount = await _db.Veterinarians.CountAsync();
        ViewBag.UpcomingVaccines = await _db.VaccineRecords
            .CountAsync(v => v.NextDueDate != null && v.NextDueDate <= DateTime.Today.AddDays(30));
        return View();
    }

    // Gizlilik politikası sayfasını gösterir.
    public IActionResult Privacy() => View();

    // Hata sayfasını gösterir ve yanıtın önbelleğe alınmasını engeller.
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() => View();
}