using ClientServices.Models;
using ClientServices.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClientServices.Controllers
{
    [ApiController]
    public class FindPositionsPdfController : ControllerBase
    {
        [HttpPost("FindPositionsPdf")]
        public async Task<IActionResult> FindPositionsPdf(PdfSignRequestDto request)
        {
            var service = new PdfSignatureService();
            var res = await service.FindPositionsPdf(request, Request);
            return Ok(res);
        }
    }
}
