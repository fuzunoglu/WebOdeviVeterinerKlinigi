// Randevu için API controller. Mobil/istemci tarafı buradan veri alabilir.
using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using VeterinerKlinigi.Data;
using VeterinerKlinigi.Models;
using VeterinerKlinigi.Services;
using VeterinerKlinigi.Services.Dtos;

namespace VeterinerKlinigi.Controllers.Api;

[ApiController]
[Route("api/appointments")]
[Authorize]
public class AppointmentsApiController : ControllerBase
{
    private readonly IAppointmentService _appointmentService;
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _userManager;

    public AppointmentsApiController(
        IAppointmentService appointmentService,
        ApplicationDbContext db,
        UserManager<ApplicationUser> userManager)
    {
        _appointmentService = appointmentService;
        _db = db;
        _userManager = userManager;
    }

    private bool IsAdmin => User.IsInRole(DbSeeder.RoleAdmin);

    // Giriş yapan veteriner bu randevunun sahibi mi kontrol ediyorum.
    private async Task<bool> IsAssignedVeterinarianAsync(Appointment appointment)
    {
        if (IsAdmin) return true;
        if (!User.IsInRole(DbSeeder.RoleVeteriner)) return false;

        var userId = _userManager.GetUserId(User);
        var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == userId);
        if (user == null || user.VeterinarianId == null) return false;
        return user.VeterinarianId == appointment.VeterinarianId;
    }

    // GET api/appointments/mine -> oturum açan kullanıcının hayvanlarına ait randevuları tarihe göre sıralayıp 200 döndürür.
    /// <summary>Kullanıcının kendi randevularını listeler (LINQ).</summary>
    [HttpGet("mine")]
    [ProducesResponseType(typeof(IEnumerable<AppointmentDto>), StatusCodes.Status200OK)]
    public ActionResult<IEnumerable<AppointmentDto>> GetMine()
    {
        var userId = _userManager.GetUserId(User)!;

        var query = _db.Appointments
            .Where(a => a.Pet!.OwnerId == userId)
            .OrderBy(a => a.AppointmentDate)
            .Select(a => new AppointmentDto
            {
                Id = a.Id,
                PetName = a.Pet!.Name,
                Species = a.Pet.Species,
                ServiceName = a.Service!.Name,
                VeterinarianName = a.Veterinarian!.FullName,
                AppointmentDate = a.AppointmentDate,
                DurationMinutes = a.DurationMinutes,
                Price = a.Price,
                Status = a.Status.ToString(),
                Notes = a.Notes
            });

        return Ok(query);
    }

    // POST api/appointments -> hayvan sahipliğini doğrulayıp randevu açar; başarıda 201, hatada 400 döndürür.
    /// <summary>Yeni randevu oluşturur (durum: Bekliyor). İş kuralları servis katmanında.</summary>
    [HttpPost]
    [ProducesResponseType(typeof(AppointmentResult), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(AppointmentResult), StatusCodes.Status400BadRequest)]
    public ActionResult<AppointmentResult> Create([FromBody] CreateAppointmentRequest request)
    {
        var userId = _userManager.GetUserId(User);

        // Yetkilendirme: üye yalnızca kendi hayvanı için randevu alabilir.
        var pet = _db.Pets.FirstOrDefault(p => p.Id == request.PetId);
        if (pet == null)
            return BadRequest(new AppointmentResult { Success = false, Message = "Evcil hayvan bulunamadı." });

        if (!User.IsInRole(DbSeeder.RoleAdmin) && !User.IsInRole(DbSeeder.RoleVeteriner)
            && pet.OwnerId != userId)
            return BadRequest(new AppointmentResult { Success = false, Message = "Bu hayvan için randevu alma yetkiniz yok." });

        var result = _appointmentService.CreateAppointment(request.PetId, request);
        if (!result.Success)
            return BadRequest(result);

        return CreatedAtAction(nameof(GetMine), new { }, result);
    }

    // PUT api/appointments/{id} -> randevuyu günceller; sahibi/admin değilse 403, bulunamazsa 404 döndürür.
    /// <summary>Var olan randevuyu günceller (admin veya randevunun sahibi üye).</summary>
    [HttpPut("{id:int}")]
    [ProducesResponseType(typeof(AppointmentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppointmentResult), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<AppointmentResult> Update(int id, [FromBody] CreateAppointmentRequest request)
    {
        var appointment = _db.Appointments
            .Include(a => a.Pet)
            .FirstOrDefault(a => a.Id == id);
        if (appointment == null)
            return NotFound(new AppointmentResult { Success = false, Message = "Randevu bulunamadı." });

        var userId = _userManager.GetUserId(User);
        if (!IsAdmin && appointment.Pet?.OwnerId != userId)
            return Forbid();

        // Üye yalnızca kendi hayvanını seçebilir; admin tüm hayvanları seçebilir.
        var pet = _db.Pets.FirstOrDefault(p => p.Id == request.PetId);
        if (pet == null)
            return BadRequest(new AppointmentResult { Success = false, Message = "Evcil hayvan bulunamadı." });
        if (!IsAdmin && pet.OwnerId != userId)
            return BadRequest(new AppointmentResult { Success = false, Message = "Bu hayvan için yetkiniz yok." });

        var result = _appointmentService.UpdateAppointment(id, request);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    // DELETE api/appointments/{id} -> randevuyu siler; sahibi/admin değilse 403, bulunamazsa 404 döndürür.
    /// <summary>Randevuyu siler (admin veya randevunun sahibi üye).</summary>
    [HttpDelete("{id:int}")]
    [ProducesResponseType(typeof(AppointmentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<AppointmentResult> Delete(int id)
    {
        var appointment = _db.Appointments
            .Include(a => a.Pet)
            .FirstOrDefault(a => a.Id == id);
        if (appointment == null)
            return NotFound(new AppointmentResult { Success = false, Message = "Randevu bulunamadı." });

        var userId = _userManager.GetUserId(User);
        if (!IsAdmin && appointment.Pet?.OwnerId != userId)
            return Forbid();

        var result = _appointmentService.DeleteAppointment(id);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    // GET api/appointments/veterinarian -> veteriner/admin'in kendi randevularını getirir; bağlı hekim yoksa 400.
    /// <summary>Bir veterinerin kendi randevularını listeler.</summary>
    [HttpGet("veterinarian")]
    [Authorize(Roles = DbSeeder.RoleVeteriner + "," + DbSeeder.RoleAdmin)]
    [ProducesResponseType(typeof(IEnumerable<AppointmentDto>), StatusCodes.Status200OK)]
    public ActionResult<IEnumerable<AppointmentDto>> GetForVeterinarian()
    {
        var userId = _userManager.GetUserId(User)!;
        var user = _db.Users.Include(u => u.Veterinarian).FirstOrDefault(u => u.Id == userId);
        if (user?.VeterinarianId == null)
            return BadRequest(new { message = "Bu kullanıcı bir veterinere bağlı değil." });

        return Ok(_appointmentService.GetAppointmentsForVeterinarian(user.VeterinarianId.Value));
    }

    // POST api/appointments/{id}/approve -> bekleyen randevuyu onaylar; yoksa 404, kural hatasında 400 döndürür.
    /// <summary>Bekleyen randevuyu onaylar (veteriner/admin).</summary>
    [HttpPost("{id:int}/approve")]
    [Authorize(Roles = DbSeeder.RoleVeteriner + "," + DbSeeder.RoleAdmin)]
    [ProducesResponseType(typeof(AppointmentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppointmentResult), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AppointmentResult>> Approve(int id)
    {
        var appointment = await _db.Appointments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        if (appointment == null)
            return NotFound(new AppointmentResult { Success = false, Message = "Randevu bulunamadı." });
        if (!await IsAssignedVeterinarianAsync(appointment))
            return Forbid();

        var result = _appointmentService.Approve(id);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    // POST api/appointments/{id}/reject -> gerekçeyle randevuyu reddeder; bulunamazsa 404, kural hatasında 400.
    /// <summary>Bekleyen randevuyu reddeder (veteriner/admin).</summary>
    [HttpPost("{id:int}/reject")]
    [Authorize(Roles = DbSeeder.RoleVeteriner + "," + DbSeeder.RoleAdmin)]
    [ProducesResponseType(typeof(AppointmentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppointmentResult), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AppointmentResult>> Reject(int id, [FromBody] RejectRequest request)
    {
        var appointment = await _db.Appointments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        if (appointment == null)
            return NotFound(new AppointmentResult { Success = false, Message = "Randevu bulunamadı." });
        if (!await IsAssignedVeterinarianAsync(appointment))
            return Forbid();

        var result = _appointmentService.Reject(id, request?.Reason ?? "Gerekçe belirtilmedi.");
        return result.Success ? Ok(result) : BadRequest(result);
    }

    // POST api/appointments/{id}/complete -> onaylanmış randevuyu tamamlar; sahibi olmayan veterinere 403 döndürür.
    /// <summary>Onaylanmış randevuyu tamamlandı olarak işaretler (veteriner/admin).</summary>
    [HttpPost("{id:int}/complete")]
    [Authorize(Roles = DbSeeder.RoleVeteriner + "," + DbSeeder.RoleAdmin)]
    [ProducesResponseType(typeof(AppointmentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(AppointmentResult), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AppointmentResult>> Complete(int id)
    {
        var appointment = await _db.Appointments.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        if (appointment == null)
            return NotFound(new AppointmentResult { Success = false, Message = "Randevu bulunamadı." });
        if (!await IsAssignedVeterinarianAsync(appointment))
            return Forbid();

        var result = _appointmentService.Complete(id);
        return result.Success ? Ok(result) : BadRequest(result);
    }
}

public class RejectRequest
{
    public string? Reason { get; set; }
}