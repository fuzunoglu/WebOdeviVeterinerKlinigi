// Klinik hizmetlerinin (işlemlerin) ekleme/düzenleme/silme işlemlerini yürütür.
// Controller genelinde yalnızca Admin rolü erişimlidir.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinigi.Data;
using VeterinerKlinigi.Models;

namespace VeterinerKlinigi.Controllers;

[Authorize(Roles = DbSeeder.RoleAdmin)]
public class ServicesController : Controller
{
    private readonly ApplicationDbContext _db;

    public ServicesController(ApplicationDbContext db) => _db = db;

    // Hizmetleri bağlı klinikleriyle birlikte adlarına göre listeler (sadece Admin).
    public async Task<IActionResult> Index()
        => View(await _db.Services.Include(s => s.Clinic).OrderBy(s => s.Name).ToListAsync());

    // Klinik listesini hazırlayıp yeni hizmet formunu gösterir (sadece Admin).
    public async Task<IActionResult> Create()
    {
        ViewBag.Clinics = await _db.Clinics.ToListAsync();
        return View();
    }

    // Yeni hizmeti kaydeder; doğrulama hatasında formu tekrar gösterir (sadece Admin).
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Service service)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Clinics = await _db.Clinics.ToListAsync();
            return View(service);
        }
        _db.Services.Add(service);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Hizmet oluşturuldu.";
        return RedirectToAction(nameof(Index));
    }

    // Düzenlenecek hizmeti ve klinik seçeneklerini hazırlar (sadece Admin).
    public async Task<IActionResult> Edit(int id)
    {
        var s = await _db.Services.FindAsync(id);
        if (s == null) return NotFound();
        ViewBag.Clinics = await _db.Clinics.ToListAsync();
        return View(s);
    }

    // Hizmet bilgilerini doğrulayıp günceller (sadece Admin).
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Service service)
    {
        if (id != service.Id) return NotFound();
        if (!ModelState.IsValid)
        {
            ViewBag.Clinics = await _db.Clinics.ToListAsync();
            return View(service);
        }
        _db.Update(service);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Hizmet güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    // Silinecek hizmeti klinik bilgisiyle onay formunda gösterir (sadece Admin).
    public async Task<IActionResult> Delete(int id)
    {
        var s = await _db.Services.Include(s => s.Clinic).FirstOrDefaultAsync(s => s.Id == id);
        if (s == null) return NotFound();
        return View(s);
    }

    // Hizmet kaydını siler ve listeye döner (sadece Admin).
    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var s = await _db.Services.FindAsync(id);
        if (s == null) return NotFound();

        if (await _db.Appointments.AnyAsync(a => a.ServiceId == id))
        {
            TempData["Error"] = "Bu hizmete bağlı randevular olduğu için silinemez.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            _db.Services.Remove(s);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Hizmet silindi.";
        }
        catch (DbUpdateException)
        {
            TempData["Error"] = "İlişkili kayıtlar nedeniyle hizmet silinemedi.";
        }
        return RedirectToAction(nameof(Index));
    }
}