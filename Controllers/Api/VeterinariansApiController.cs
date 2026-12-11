// Veteriner hekimleri listeleme ve müsaitlik sorgulama REST API'si.
// Uç noktalar oturum açmış tüm kullanıcılara açıktır.
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using VeterinerKlinigi.Services;

namespace VeterinerKlinigi.Controllers.Api;

[ApiController]
[Route("api/veterinarians")]
[Authorize]
public class VeterinariansApiController : ControllerBase
{
    private readonly IVeterinarianService _service;

    public VeterinariansApiController(IVeterinarianService service)
    {
        _service = service;
    }

    // GET api/veterinarians -> aktif veteriner hekimlerin listesini 200 ile döndürür.
    /// <summary>Tüm aktif veteriner hekimleri listeler.</summary>
    [HttpGet]
    [ProducesResponseType(typeof(IEnumerable<VeterinarianDto>), StatusCodes.Status200OK)]
    public ActionResult<IEnumerable<VeterinarianDto>> GetAll()
    {
        return Ok(_service.GetAll());
    }

    // GET api/veterinarians/available?serviceId=&date= -> o hizmeti o tarihte verebilen hekimleri getirir; geçersiz serviceId 400.
    /// <summary>Belirli bir tarihte, seçilen hizmet için uygun veterinerleri getirir (LINQ).</summary>
    [HttpGet("available")]
    [ProducesResponseType(typeof(IEnumerable<VeterinarianDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public ActionResult<IEnumerable<VeterinarianDto>> GetAvailable(
        [FromQuery] int serviceId,
        [FromQuery] DateTime date)
    {
        if (serviceId <= 0)
            return BadRequest(new { message = "serviceId pozitif olmalıdır." });

        var result = _service.GetByServiceAndDate(serviceId, date);
        return Ok(result);
    }

    // GET api/veterinarians/{id}/slots?serviceId=&date= -> hekimin o günkü boş saatlerini döndürür; bulunamazsa 404.
    /// <summary>Belirli bir veterinerin seçili hizmet ve tarihteki müsait saatlerini getirir.</summary>
    [HttpGet("{id:int}/slots")]
    [ProducesResponseType(typeof(IEnumerable<DateTime>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<IEnumerable<DateTime>> GetSlots(int id, [FromQuery] int serviceId, [FromQuery] DateTime date)
    {
        if (_service.GetById(id) == null)
            return NotFound(new { message = "Veteriner bulunamadı." });

        return Ok(_service.GetAvailableTimes(id, serviceId, date));
    }

    // GET api/veterinarians/{id} -> tek veterinerin bilgisini döndürür; bulunamazsa 404.
    [HttpGet("{id:int}")]
    [ProducesResponseType(typeof(VeterinarianDto), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public ActionResult<VeterinarianDto> GetById(int id)
    {
        var vet = _service.GetById(id);
        if (vet == null)
            return NotFound(new { message = "Veteriner bulunamadı." });
        return Ok(vet);
    }
}