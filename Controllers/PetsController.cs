// Evcil hayvan kayıtlarını yönetir: üyeler yalnızca kendi hayvanlarını görür, Admin/Veteriner tümünü görür.
// Sahip kontrolü UserManager ve oturumdaki kullanıcı kimliğiyle yapılır.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinigi.Data;
using VeterinerKlinigi.Models;

namespace VeterinerKlinigi.Controllers;

[Authorize]
public class PetsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public PetsController(ApplicationDbContext db, UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _userManager = userManager;
    }

    private string UserId => _userManager.GetUserId(User)!;
    private bool IsPrivileged => User.IsInRole(DbSeeder.RoleAdmin) || User.IsInRole(DbSeeder.RoleVeteriner);

    // Hayvanları listeler; üye sadece kendi, yetkili roller tüm kayıtları görür.
    public async Task<IActionResult> Index()
    {
        var query = _db.Pets.Include(p => p.Owner).AsQueryable();
        if (!IsPrivileged)
            query = query.Where(p => p.OwnerId == UserId);
        return View(await query.OrderBy(p => p.Name).ToListAsync());
    }

    // Hayvan detayını aşı ve randevu kayıtlarıyla gösterir; üye sadece kendi hayvanına erişir.
    public async Task<IActionResult> Details(int id)
    {
        var pet = await _db.Pets
            .Include(p => p.VaccineRecords)
            .Include(p => p.Appointments).ThenInclude(a => a.Service)
            .Include(p => p.Appointments).ThenInclude(a => a.Veterinarian)
            .FirstOrDefaultAsync(p => p.Id == id);
        if (pet == null) return NotFound();
        if (!IsPrivileged && pet.OwnerId != UserId) return Forbid();
        return View(pet);
    }

    // Yeni evcil hayvan kayıt formunu gösterir (giriş yapmış kullanıcılar).
    public IActionResult Create() => View();

    // Yeni hayvanı oturumdaki kullanıcıya sahip olarak kaydeder.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(Pet pet)
    {
        pet.OwnerId = UserId;
        if (!ModelState.IsValid) return View(pet);
        _db.Pets.Add(pet);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Evcil hayvan kaydedildi.";
        return RedirectToAction(nameof(Index));
    }

    // Düzenlenecek hayvanı getirir; üye sadece kendi hayvanını düzenleyebilir.
    public async Task<IActionResult> Edit(int id)
    {
        var pet = await _db.Pets.FindAsync(id);
        if (pet == null) return NotFound();
        if (!IsPrivileged && pet.OwnerId != UserId) return Forbid();
        return View(pet);
    }

    // Hayvan bilgilerini günceller, mevcut sahibi değiştirmeden korur.
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, Pet pet)
    {
        if (id != pet.Id) return NotFound();
        var existing = await _db.Pets.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id);
        if (existing == null) return NotFound();
        if (!IsPrivileged && existing.OwnerId != UserId) return Forbid();

        pet.OwnerId = existing.OwnerId; // sahipliği değiştirilemez.
        if (!ModelState.IsValid) return View(pet);
        _db.Update(pet);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Evcil hayvan güncellendi.";
        return RedirectToAction(nameof(Index));
    }

    // Silinecek hayvanı onay formuyla gösterir; üye sadece kendi hayvanını görebilir.
    public async Task<IActionResult> Delete(int id)
    {
        var pet = await _db.Pets.Include(p => p.Owner).FirstOrDefaultAsync(p => p.Id == id);
        if (pet == null) return NotFound();
        if (!IsPrivileged && pet.OwnerId != UserId) return Forbid();
        return View(pet);
    }

    // Hayvan kaydını siler; üyenin kendi hayvanı olduğu doğrulanır.
    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var pet = await _db.Pets.FindAsync(id);
        if (pet == null) return NotFound();
        if (!IsPrivileged && pet.OwnerId != UserId) return Forbid();

        if (await _db.Appointments.AnyAsync(a => a.PetId == id))
        {
            TempData["Error"] = "Bu evcil hayvana bağlı randevular olduğu için silinemez.";
            return RedirectToAction(nameof(Index));
        }

        try
        {
            _db.Pets.Remove(pet);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Evcil hayvan silindi.";
        }
        catch (DbUpdateException)
        {
            TempData["Error"] = "İlişkili kayıtlar nedeniyle evcil hayvan silinemedi.";
        }
        return RedirectToAction(nameof(Index));
    }
}