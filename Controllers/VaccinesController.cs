// Aşı kayıtlarını yönetir; üyeler sadece kendi hayvanlarının aşılarını, Admin/Veteriner tümünü görür.
// Hayvan erişimi UserManager kimliği ve rol kontrolüyle sınırlandırılır.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinigi.Data;
using VeterinerKlinigi.Models;

namespace VeterinerKlinigi.Controllers;

[Authorize]
public class VaccinesController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public VaccinesController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    private string UserId => _userManager.GetUserId(User)!;
    private bool IsPrivileged => User.IsInRole(DbSeeder.RoleAdmin) || User.IsInRole(DbSeeder.RoleVeteriner);

    // Aşı kayıtlarını listeler; petId verilirse o hayvana filtreler, üye sadece kendi kayıtlarını görür.
    public async Task<IActionResult> Index(int? petId)
    {
        var query = _db.VaccineRecords.Include(v => v.Pet).ThenInclude(p => p!.Owner).AsQueryable();
        if (!IsPrivileged)
            query = query.Where(v => v.Pet!.OwnerId == UserId);
        if (petId.HasValue)
            query = query.Where(v => v.PetId == petId.Value);
        return View(await query.OrderByDescending(v => v.AdministeredDate).ToListAsync());
    }

    // Erişilebilir hayvanlarla yeni aşı kayıt formunu hazırlar.
    public async Task<IActionResult> Create(int? petId)
    {
        var pets = await GetAccessiblePetsAsync();
        ViewBag.Pets = pets;
        var model = new VaccineRecord { PetId = petId ?? 0, AdministeredDate = DateTime.Today };
        return View(model);
    }

    // Yeni aşı kaydını ekler; seçilen hayvanın yetkisi doğrulanır.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(VaccineRecord record)
    {
        var pet = await _db.Pets.FindAsync(record.PetId);
        if (pet == null || (!IsPrivileged && pet.OwnerId != UserId))
        {
            ModelState.AddModelError("", "Geçersiz evcil hayvan seçimi.");
        }
        if (!ModelState.IsValid)
        {
            ViewBag.Pets = await GetAccessiblePetsAsync();
            return View(record);
        }
        _db.VaccineRecords.Add(record);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Aşı kaydı eklendi.";
        return RedirectToAction(nameof(Index), new { petId = record.PetId });
    }

    // Düzenlenecek aşı kaydını ve hayvan listesini hazırlar; üye sadece kendi kaydını düzenler.
    public async Task<IActionResult> Edit(int id)
    {
        var record = await _db.VaccineRecords.Include(v => v.Pet).FirstOrDefaultAsync(v => v.Id == id);
        if (record == null) return NotFound();
        if (!IsPrivileged && record.Pet!.OwnerId != UserId) return Forbid();
        ViewBag.Pets = await GetAccessiblePetsAsync();
        return View(record);
    }

    // Aşı kaydını günceller; yetkisiz üye erişimi engellenir.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, VaccineRecord record)
    {
        if (id != record.Id) return NotFound();
        var existing = await _db.VaccineRecords.Include(v => v.Pet).FirstOrDefaultAsync(v => v.Id == id);
        if (existing == null) return NotFound();
        if (!IsPrivileged && existing.Pet!.OwnerId != UserId) return Forbid();
        if (!ModelState.IsValid)
        {
            ViewBag.Pets = await GetAccessiblePetsAsync();
            return View(record);
        }
        _db.Entry(existing).CurrentValues.SetValues(record);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Aşı kaydı güncellendi.";
        return RedirectToAction(nameof(Index), new { petId = record.PetId });
    }

    // Silinecek aşı kaydını onay formuyla gösterir; üye sadece kendi kaydını görür.
    public async Task<IActionResult> Delete(int id)
    {
        var record = await _db.VaccineRecords.Include(v => v.Pet).FirstOrDefaultAsync(v => v.Id == id);
        if (record == null) return NotFound();
        if (!IsPrivileged && record.Pet!.OwnerId != UserId) return Forbid();
        return View(record);
    }

    // Aşı kaydını siler ve ilgili hayvanın kayıt listesine döner.
    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var record = await _db.VaccineRecords.Include(v => v.Pet).FirstOrDefaultAsync(v => v.Id == id);
        if (record == null) return NotFound();
        if (!IsPrivileged && record.Pet!.OwnerId != UserId) return Forbid();
        var petId = record.PetId;
        _db.VaccineRecords.Remove(record);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Aşı kaydı silindi.";
        return RedirectToAction(nameof(Index), new { petId });
    }

    private async Task<List<Pet>> GetAccessiblePetsAsync()
    {
        var query = _db.Pets.AsQueryable();
        if (!IsPrivileged)
            query = query.Where(p => p.OwnerId == UserId);
        return await query.OrderBy(p => p.Name).ToListAsync();
    }
}