// Klinik kayıtlarının listelenmesi ve ekleme/düzenleme/silme (CRUD) işlemlerini yürütür.
// Controller genelinde yalnızca Admin rolü erişimlidir.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinigi.Data;
using VeterinerKlinigi.Models;

namespace VeterinerKlinigi.Controllers;

[Authorize(Roles = DbSeeder.RoleAdmin)]
public class ClinicsController : Controller
{
    private readonly ApplicationDbContext _db;

    public ClinicsController(ApplicationDbContext db) => _db = db;

    // Klinikleri adlarına göre sıralayıp listeler (sadece Admin).
    public async Task<IActionResult> Index()
        => View(await _db.Clinics.OrderBy(c => c.Name).ToListAsync());

    // Klinik detayını hizmet ve veterinerleriyle birlikte gösterir (sadece Admin).
    public async Task<IActionResult> Details(int id)
    {
        var clinic = await _db.Clinics
            .Include(c => c.Services)
            .Include(c => c.Veterinarians)
            .FirstOrDefaultAsync(c => c.Id == id);
        if (clinic == null) return NotFound();
        return View(clinic);
    }

    // Yeni klinik oluşturma formunu gösterir (sadece Admin).
    public IActionResult Create() => View();

    // Form verileriyle yeni kliniği veritabanına kaydeder (sadece Admin).
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Clinic clinic)
    {
        if (!ModelState.IsValid) return View(clinic);
        _db.Clinics.Add(clinic);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Klinik oluşturuldu.";
        return RedirectToAction(nameof(Index));
    }

    // Düzenlenecek kliniği bulup düzenleme formunu gösterir (sadece Admin).
    public async Task<IActionResult> Edit(int id)
    {
        var clinic = await _db.Clinics.FindAsync(id);
        if (clinic == null) return NotFound();
        return View(clinic);
    }

    // Klinik bilgilerini doğrulayıp günceller (sadece Admin).
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Clinic clinic)
    {
        if (id != clinic.Id) return NotFound();
        if (!ModelState.IsValid) return View(clinic);
        _db.Update(clinic);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Klinik güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    // Silinecek kliniği onay formuyla gösterir (sadece Admin).
    public async Task<IActionResult> Delete(int id)
    {
        var clinic = await _db.Clinics.FindAsync(id);
        if (clinic == null) return NotFound();
        return View(clinic);
    }

    // Kliniği veritabanından siler ve listeye döner (sadece Admin).
    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var clinic = await _db.Clinics.FindAsync(id);
        if (clinic == null) return NotFound();

        if (await _db.Services.AnyAsync(s => s.ClinicId == id)
            || await _db.Veterinarians.AnyAsync(v => v.ClinicId == id))
        {
            TempData["Error"] = "Bu kliniğe bağlı hizmet veya veteriner bulunduğu için silinemez.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            _db.Clinics.Remove(clinic);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Klinik silindi.";
        }
        catch (DbUpdateException)
        {
            TempData["Error"] = "İlişkili kayıtlar nedeniyle klinik silinemedi.";
        }
        return RedirectToAction(nameof(Index));
    }
}