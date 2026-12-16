// Veteriner tanımlarını, verdikleri hizmetleri ve çalışma saatlerini yönetir.
// CRUD işlemleri sadece Admin, müsaitlik saatleri işlemleri Veteriner/Admin içindir.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinigi.Data;
using VeterinerKlinigi.Models;

namespace VeterinerKlinigi.Controllers;

[Authorize(Roles = DbSeeder.RoleAdmin)]
public class VeterinariansController : Controller
{
    private readonly ApplicationDbContext _db;

    public VeterinariansController(ApplicationDbContext db) => _db = db;

    // Veterinerleri bağlı oldukları klinikle birlikte adlarına göre listeler (sadece Admin).
    public async Task<IActionResult> Index()
        => View(await _db.Veterinarians.Include(v => v.Clinic).OrderBy(v => v.FullName).ToListAsync());

    // Veteriner detayını klinik, hizmet ve müsaitlik kayıtlarıyla gösterir (sadece Admin).
    public async Task<IActionResult> Details(int id)
    {
        var v = await _db.Veterinarians
            .Include(v => v.Clinic)
            .Include(v => v.VeterinarianServices).ThenInclude(vs => vs.Service)
            .Include(v => v.Availabilities)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (v == null) return NotFound();
        return View(v);
    }

    // Klinik ve hizmet listelerini hazırlayıp yeni veteriner formunu gösterir (sadece Admin).
    public async Task<IActionResult> Create()
    {
        ViewBag.Clinics = await _db.Clinics.ToListAsync();
        ViewBag.Services = await _db.Services.ToListAsync();
        return View();
    }

    // Yeni veterineri ve seçilen hizmet eşleşmelerini kaydeder (sadece Admin).
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Veterinarian vet, int[] selectedServices)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Clinics = await _db.Clinics.ToListAsync();
            ViewBag.Services = await _db.Services.ToListAsync();
            return View(vet);
        }
        _db.Veterinarians.Add(vet);
        await _db.SaveChangesAsync();
        if (selectedServices != null)
            foreach (var sid in selectedServices)
                _db.VeterinarianServices.Add(new VeterinarianService { VeterinarianId = vet.Id, ServiceId = sid });
        await _db.SaveChangesAsync();
        TempData["Success"] = "Veteriner oluşturuldu.";
        return RedirectToAction(nameof(Index));
    }

    // Düzenlenecek veterineri mevcut hizmet eşleşmeleriyle formda hazırlar (sadece Admin).
    public async Task<IActionResult> Edit(int id)
    {
        var v = await _db.Veterinarians
            .Include(v => v.VeterinarianServices)
            .FirstOrDefaultAsync(v => v.Id == id);
        if (v == null) return NotFound();
        ViewBag.Clinics = await _db.Clinics.ToListAsync();
        ViewBag.Services = await _db.Services.ToListAsync();
        ViewBag.Selected = v.VeterinarianServices.Select(vs => vs.ServiceId).ToList();
        return View(v);
    }

    // Veteriner bilgilerini ve hizmet eşleşmelerini günceller (sadece Admin).
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Veterinarian vet, int[] selectedServices)
    {
        if (id != vet.Id) return NotFound();
        if (!ModelState.IsValid)
        {
            ViewBag.Clinics = await _db.Clinics.ToListAsync();
            ViewBag.Services = await _db.Services.ToListAsync();
            return View(vet);
        }
        _db.Update(vet);
        // Hizmet eşleşmelerini güncelle.
        var existing = _db.VeterinarianServices.Where(vs => vs.VeterinarianId == vet.Id);
        _db.VeterinarianServices.RemoveRange(existing);
        if (selectedServices != null)
            foreach (var sid in selectedServices)
                _db.VeterinarianServices.Add(new VeterinarianService { VeterinarianId = vet.Id, ServiceId = sid });
        await _db.SaveChangesAsync();
        TempData["Success"] = "Veteriner güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    // Silinecek veterineri klinik bilgisiyle onay formunda gösterir (sadece Admin).
    public async Task<IActionResult> Delete(int id)
    {
        var v = await _db.Veterinarians.Include(v => v.Clinic).FirstOrDefaultAsync(v => v.Id == id);
        if (v == null) return NotFound();
        return View(v);
    }

    // Veteriner kaydını veritabanından siler (sadece Admin).
    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var v = await _db.Veterinarians.FindAsync(id);
        if (v == null) return NotFound();

        if (await _db.Appointments.AnyAsync(a => a.VeterinarianId == id))
        {
            TempData["Error"] = "Bu veterinere bağlı randevular olduğu için silinemez.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            _db.Veterinarians.Remove(v);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Veteriner silindi.";
        }
        catch (DbUpdateException)
        {
            TempData["Error"] = "İlişkili kayıtlar nedeniyle veteriner silinemedi.";
        }
        return RedirectToAction(nameof(Index));
    }

    // Veterinerin haftalık müsaitlik saatlerini gösterir (Veteriner/Admin).
    [Authorize(Roles = DbSeeder.RoleVeteriner + "," + DbSeeder.RoleAdmin)]
    public async Task<IActionResult> Availability(int id)
    {
        var v = await _db.Veterinarians.Include(v => v.Availabilities).FirstOrDefaultAsync(v => v.Id == id);
        if (v == null) return NotFound();
        return View(v);
    }

    // Veterinere yeni bir müsaitlik saati ekler (Veteriner/Admin).
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = DbSeeder.RoleVeteriner + "," + DbSeeder.RoleAdmin)]
    public async Task<IActionResult> AddAvailability(int veterinarianId, DayOfWeek dayOfWeek, TimeSpan startTime, TimeSpan endTime)
    {
        if (!await _db.Veterinarians.AnyAsync(v => v.Id == veterinarianId))
            return NotFound();

        if (startTime >= endTime)
        {
            TempData["Error"] = "Başlangıç saati bitiş saatinden önce olmalıdır.";
            return RedirectToAction(nameof(Availability), new { id = veterinarianId });
        }

        _db.Availabilities.Add(new Availability
        {
            VeterinarianId = veterinarianId,
            DayOfWeek = dayOfWeek,
            StartTime = startTime,
            EndTime = endTime
        });
        await _db.SaveChangesAsync();
        TempData["Success"] = "Müsaitlik saati eklendi.";
        return RedirectToAction(nameof(Availability), new { id = veterinarianId });
    }

    // Veterinerin belirtilen müsaitlik saatini siler (Veteriner/Admin).
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = DbSeeder.RoleVeteriner + "," + DbSeeder.RoleAdmin)]
    public async Task<IActionResult> DeleteAvailability(int id, int veterinarianId)
    {
        var a = await _db.Availabilities.FindAsync(id);
        if (a != null)
        {
            _db.Availabilities.Remove(a);
            await _db.SaveChangesAsync();
        }
        TempData["Success"] = "Müsaitlik saati silindi.";
        return RedirectToAction(nameof(Availability), new { id = veterinarianId });
    }
}