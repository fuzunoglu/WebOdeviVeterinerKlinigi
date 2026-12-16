// Randevu sayfası işlemleri burada.
// Listeleme, ekleme, düzenleme, silme ve onay/red gibi işleri bu controller yapıyor.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinigi.Data;
using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services;
using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Controllers;

[Authorize]
public class AppointmentsController : Controller
{
    private readonly ApplicationDbContext _db;
    private readonly IAppointmentService _appointmentService;
    private readonly IVeterinarianService _vetService;
    private readonly UserManager<ApplicationUser> _userManager;

    public AppointmentsController(
        ApplicationDbContext db,
        IAppointmentService appointmentService,
        IVeterinarianService vetService,
        UserManager<ApplicationUser> userManager)
    {
        _db = db;
        _appointmentService = appointmentService;
        _vetService = vetService;
        _userManager = userManager;
    }

    private string UserId => _userManager.GetUserId(User)!;
    private bool IsAdmin => User.IsInRole(DbSeeder.RoleAdmin);
    private bool IsPrivileged => IsAdmin || User.IsInRole(DbSeeder.RoleVeteriner);

    // Randevuyu yöneten kişi admin mi veya randevunun kendi veterineri mi kontrol ediyorum.
    private async Task<bool> CanManageAppointmentAsync(Appointment appointment)
    {
        if (IsAdmin) return true;
        if (!User.IsInRole(DbSeeder.RoleVeteriner)) return false;

        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == UserId);
        if (user == null || user.VeterinarianId == null) return false;
        return user.VeterinarianId == appointment.VeterinarianId;
    }

    // Formlarda kullanılacak listeyi hazırlıyorum.
    private async Task PopulateAppointmentFormAsync(int? selectedVeterinarianId = null)
    {
        ViewBag.Pets = await GetAccessiblePetsAsync();
        ViewBag.Services = await _db.Services.OrderBy(s => s.Name).ToListAsync();
        ViewBag.Veterinarians = await _db.Veterinarians
            .Where(v => v.IsActive || v.Id == selectedVeterinarianId)
            .OrderBy(v => v.FullName)
            .ToListAsync();
    }

    // ---- Randevu listesi ----
    // Rolüne göre filtrelenmiş randevuları listeler (üye kendi, veteriner kendi, admin tümü).
    public async Task<IActionResult> Index()
    {
        var query = _db.Appointments
            .Include(a => a.Pet).Include(a => a.Service)
            .Include(a => a.Veterinarian).Include(a => a.ExaminationNote)
            .AsQueryable();

        if (User.IsInRole(DbSeeder.RoleUye))
            query = query.Where(a => a.Pet!.OwnerId == UserId);
        else if (User.IsInRole(DbSeeder.RoleVeteriner))
        {
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == UserId);
            if (user?.VeterinarianId != null)
                query = query.Where(a => a.VeterinarianId == user.VeterinarianId);
        }

        var list = await query.OrderBy(a => a.AppointmentDate).ToListAsync();
        return View(list);
    }

    // ---- Randevu oluşturma (üye) ----
    // Form için erişilebilir hayvan, hizmet ve aktif veteriner seçeneklerini hazırlar (Üye/Admin).
    [Authorize(Roles = DbSeeder.RoleUye + "," + DbSeeder.RoleAdmin)]
    public async Task<IActionResult> Create(int? petId = null)
    {
        ViewBag.Pets = await GetAccessiblePetsAsync();
        ViewBag.Services = await _db.Services.OrderBy(s => s.Name).ToListAsync();
        ViewBag.Veterinarians = await _db.Veterinarians.Where(v => v.IsActive).OrderBy(v => v.FullName).ToListAsync();
        ViewBag.SelectedPetId = petId;
        return View();
    }

    // Randevu ekranından hızlıca yeni evcil hayvan ekler; hayvan oturumdaki kullanıcıya bağlanır.
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = DbSeeder.RoleUye + "," + DbSeeder.RoleAdmin)]
    public async Task<IActionResult> CreatePet(Pet pet)
    {
        pet.Id = 0;
        pet.OwnerId = UserId;
        pet.Owner = null;
        pet.PhotoPath = null;
        pet.Breed = string.IsNullOrWhiteSpace(pet.Breed) ? null : pet.Breed.Trim();
        pet.Name = pet.Name?.Trim() ?? string.Empty;
        pet.Species = pet.Species?.Trim() ?? string.Empty;

        if (!ModelState.IsValid)
        {
            var errors = ModelState.Values
                .SelectMany(v => v.Errors)
                .Select(e => e.ErrorMessage)
                .Where(m => !string.IsNullOrWhiteSpace(m));
            TempData["Error"] = string.Join(" ", errors);
            return RedirectToAction(nameof(Create));
        }

        _db.Pets.Add(pet);
        await _db.SaveChangesAsync();
        TempData["Success"] = $"{pet.Name} kaydedildi. Şimdi hizmet seçebilirsiniz.";
        return RedirectToAction(nameof(Create), new { petId = pet.Id });
    }

    // IAppointmentService ile yeni randevu oluşturur; hata olursa formu tekrar gösterir (Üye/Admin).
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = DbSeeder.RoleUye + "," + DbSeeder.RoleAdmin)]
    public async Task<IActionResult> Create(int petId, int serviceId, int veterinarianId, DateTime appointmentDate, string? notes)
    {
        var result = _appointmentService.CreateAppointment(petId, new CreateAppointmentRequest
        {
            PetId = petId,
            ServiceId = serviceId,
            VeterinarianId = veterinarianId,
            AppointmentDate = appointmentDate,
            Notes = notes
        });

        if (!result.Success)
        {
            TempData["Error"] = result.Message;
            ViewBag.Pets = await GetAccessiblePetsAsync();
            ViewBag.Services = await _db.Services.OrderBy(s => s.Name).ToListAsync();
            ViewBag.Veterinarians = await _db.Veterinarians.Where(v => v.IsActive).OrderBy(v => v.FullName).ToListAsync();
            ViewBag.SelectedPetId = petId;
            ViewBag.SelectedServiceId = serviceId;
            return View();
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    // ---- Randevu düzenleme ----
    // Düzenleme formunu mevcut randevu bilgileriyle hazırlar (Admin veya randevunun sahibi üye).
    [Authorize(Roles = DbSeeder.RoleAdmin + "," + DbSeeder.RoleUye)]
    public async Task<IActionResult> Edit(int id)
    {
        var appointment = await _db.Appointments
            .Include(a => a.Pet)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (appointment == null) return NotFound();

        if (!IsAdmin && appointment.Pet?.OwnerId != UserId) return Forbid();
        if (!IsAdmin && (appointment.Status == AppointmentStatus.Tamamlandi || appointment.Status == AppointmentStatus.Iptal))
        {
            TempData["Error"] = "Tamamlanmış veya iptal edilmiş randevu düzenlenemez.";
            return RedirectToAction(nameof(Details), new { id });
        }

        await PopulateAppointmentFormAsync(appointment.VeterinarianId);
        return View(appointment);
    }

    // Randevu bilgilerini günceller; saat değişirse servis katmanı randevuyu yeniden onaya düşürür.
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = DbSeeder.RoleAdmin + "," + DbSeeder.RoleUye)]
    public async Task<IActionResult> Edit(int id, int petId, int serviceId, int veterinarianId, DateTime appointmentDate, string? notes)
    {
        var appointment = await _db.Appointments
            .Include(a => a.Pet)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (appointment == null) return NotFound();

        if (!IsAdmin && appointment.Pet?.OwnerId != UserId) return Forbid();
        if (!IsAdmin && (appointment.Status == AppointmentStatus.Tamamlandi || appointment.Status == AppointmentStatus.Iptal))
        {
            TempData["Error"] = "Tamamlanmış veya iptal edilmiş randevu düzenlenemez.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // Üye yalnızca kendi hayvanını seçebilir; admin tüm hayvanları seçebilir.
        var petQuery = _db.Pets.Where(p => p.Id == petId);
        if (!IsAdmin) petQuery = petQuery.Where(p => p.OwnerId == UserId);
        if (!await petQuery.AnyAsync())
        {
            TempData["Error"] = "Seçilen evcil hayvan için yetkiniz yok.";
            await PopulateAppointmentFormAsync(appointment.VeterinarianId);
            return View(appointment);
        }

        var result = _appointmentService.UpdateAppointment(id, new CreateAppointmentRequest
        {
            PetId = petId,
            ServiceId = serviceId,
            VeterinarianId = veterinarianId,
            AppointmentDate = appointmentDate,
            Notes = notes
        });

        if (!result.Success)
        {
            TempData["Error"] = result.Message;
            // Formda kullanıcının girdiği değerler korunsun diye görünüm modeli güncellenir.
            appointment.PetId = petId;
            appointment.ServiceId = serviceId;
            appointment.VeterinarianId = veterinarianId;
            appointment.AppointmentDate = appointmentDate;
            appointment.Notes = notes;
            await PopulateAppointmentFormAsync(veterinarianId);
            return View(appointment);
        }

        TempData["Success"] = result.Message;
        return RedirectToAction(nameof(Details), new { id });
    }

    // ---- Randevu silme ----
    // Silme onay sayfasını gösterir (Admin veya randevunun sahibi üye).
    [Authorize(Roles = DbSeeder.RoleAdmin + "," + DbSeeder.RoleUye)]
    public async Task<IActionResult> Delete(int id)
    {
        var appointment = await _db.Appointments
            .Include(a => a.Pet)
            .Include(a => a.Service)
            .Include(a => a.Veterinarian)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (appointment == null) return NotFound();
        if (!IsAdmin && appointment.Pet?.OwnerId != UserId) return Forbid();
        return View(appointment);
    }

    // Randevuyu siler; üye yalnızca kendi randevusunu, admin tüm randevuları silebilir.
    [HttpPost, ActionName("Delete"), ValidateAntiForgeryToken]
    [Authorize(Roles = DbSeeder.RoleAdmin + "," + DbSeeder.RoleUye)]
    public async Task<IActionResult> DeleteConfirmed(int id)
    {
        var appointment = await _db.Appointments
            .Include(a => a.Pet)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (appointment == null) return NotFound();
        if (!IsAdmin && appointment.Pet?.OwnerId != UserId) return Forbid();

        var result = _appointmentService.DeleteAppointment(id);
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    // ---- Randevu detayı ----
    // Randevu detayını gösterir; üye kendi, veteriner kendi randevusuna erişebilir.
    public async Task<IActionResult> Details(int id)
    {
        var a = await _db.Appointments
            .Include(a => a.Pet).ThenInclude(p => p!.Owner)
            .Include(a => a.Service).Include(a => a.Veterinarian)
            .Include(a => a.ExaminationNote)
            .FirstOrDefaultAsync(a => a.Id == id);
        if (a == null) return NotFound();
        if (User.IsInRole(DbSeeder.RoleUye) && a.Pet!.OwnerId != UserId) return Forbid();
        if (User.IsInRole(DbSeeder.RoleVeteriner))
        {
            var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == UserId);
            if (user?.VeterinarianId != a.VeterinarianId) return Forbid();
        }
        return View(a);
    }

    // ---- Onay / Red (veteriner, admin) ----
    // Bekleyen randevuyu onaylar; IAppointmentService kullanır (Veteriner/Admin).
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = DbSeeder.RoleVeteriner + "," + DbSeeder.RoleAdmin)]
    public async Task<IActionResult> Approve(int id)
    {
        var appointment = await _db.Appointments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        if (appointment == null) return NotFound();
        if (!await CanManageAppointmentAsync(appointment)) return Forbid();

        var result = _appointmentService.Approve(id);
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    // Randevuyu verilen gerekçeyle reddeder; IAppointmentService kullanır (Veteriner/Admin).
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = DbSeeder.RoleVeteriner + "," + DbSeeder.RoleAdmin)]
    public async Task<IActionResult> Reject(int id, string reason)
    {
        var appointment = await _db.Appointments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        if (appointment == null) return NotFound();
        if (!await CanManageAppointmentAsync(appointment)) return Forbid();

        var result = _appointmentService.Reject(id, reason);
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    // Randevuyu tamamlandı olarak işaretler; IAppointmentService kullanır (Veteriner/Admin).
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = DbSeeder.RoleVeteriner + "," + DbSeeder.RoleAdmin)]
    public async Task<IActionResult> Complete(int id)
    {
        var appointment = await _db.Appointments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        if (appointment == null) return NotFound();
        if (!await CanManageAppointmentAsync(appointment)) return Forbid();

        var result = _appointmentService.Complete(id);
        TempData[result.Success ? "Success" : "Error"] = result.Message;
        return RedirectToAction(nameof(Index));
    }

    // ---- Muayene notu ----
    // Onaylanmış veya tamamlanmış randevuya muayene notu ekler (Veteriner/Admin).
    [HttpPost, ValidateAntiForgeryToken]
    [Authorize(Roles = DbSeeder.RoleVeteriner + "," + DbSeeder.RoleAdmin)]
    public async Task<IActionResult> AddNote(int appointmentId, string content)
    {
        var appt = await _db.Appointments.FirstOrDefaultAsync(a => a.Id == appointmentId);
        if (appt == null) return NotFound();
        if (!await CanManageAppointmentAsync(appt)) return Forbid();
        if (appt.Status != AppointmentStatus.Tamamlandi && appt.Status != AppointmentStatus.Onaylandi)
        {
            TempData["Error"] = "Yalnızca onaylanmış/tamamlanmış randevulara not eklenebilir.";
            return RedirectToAction(nameof(Details), new { id = appointmentId });
        }

        if (string.IsNullOrWhiteSpace(content) || content.Trim().Length < 3 || content.Length > 2000)
        {
            TempData["Error"] = "Muayene notu 3-2000 karakter arasında olmalıdır.";
            return RedirectToAction(nameof(Details), new { id = appointmentId });
        }

        if (await _db.ExaminationNotes.AnyAsync(n => n.AppointmentId == appointmentId))
        {
            TempData["Error"] = "Bu randevu için zaten bir muayene notu bulunuyor.";
            return RedirectToAction(nameof(Details), new { id = appointmentId });
        }

        try
        {
            var note = new ExaminationNote
            {
                AppointmentId = appointmentId,
                Content = content.Trim(),
                CreatedAt = DateTime.UtcNow
            };
            _db.ExaminationNotes.Add(note);
            await _db.SaveChangesAsync();
            TempData["Success"] = "Muayene notu eklendi.";
        }
        catch (DbUpdateException)
        {
            TempData["Error"] = "Bu randevu için zaten bir muayene notu bulunuyor.";
        }
        return RedirectToAction(nameof(Details), new { id = appointmentId });
    }

    // ---- JSON: müsait saatler (AJAX için) ----
    // Seçilen veteriner/hizmet/tarih için boş randevu saatlerini JSON olarak döner.
    [HttpGet]
    public JsonResult AvailableSlots(int veterinarianId, int serviceId, DateTime date, int? excludeAppointmentId = null)
    {
        var slots = _appointmentService.GetAvailableSlots(veterinarianId, serviceId, date, excludeAppointmentId);
        return Json(slots.Select(s => new { start = s.Start.ToString("yyyy-MM-ddTHH:mm"), label = s.Start.ToString("HH:mm") }));
    }

    // ---- JSON: hizmete göre uygun veterinerler ----
    // IVeterinarianService ile hizmet ve tarihe uygun veterinerleri JSON olarak döner.
    [HttpGet]
    public JsonResult AvailableVeterinarians(int serviceId, DateTime date)
    {
        var vets = _vetService.GetByServiceAndDate(serviceId, date);
        return Json(vets.Select(v => new { id = v.Id, name = v.FullName }));
    }

    private async Task<List<Pet>> GetAccessiblePetsAsync()
    {
        var query = _db.Pets.AsQueryable();
        if (User.IsInRole(DbSeeder.RoleUye))
            query = query.Where(p => p.OwnerId == UserId);
        return await query.OrderBy(p => p.Name).ToListAsync();
    }
}