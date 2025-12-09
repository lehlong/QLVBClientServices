using ClientServices.Services;
using Microsoft.AspNetCore.Mvc;

namespace ClientServices.Controllers
{
    [ApiController]
    public class FileController : ControllerBase
    {
        [HttpPost("SaveFileToCache")]
        public async Task<IActionResult> SaveFileToCache([FromBody] SaveFileToCache request)
        {
            try
            {
                if (string.IsNullOrEmpty(request.Base64File) ||
                    string.IsNullOrEmpty(request.FilePath) ||
                    string.IsNullOrEmpty(request.UserName))
                    return BadRequest("Thiếu thông tin đầu vào!");

                string baseFolder = Path.Combine(Directory.GetCurrentDirectory(), "DecryptedFiles", request.UserName);
                if (!Directory.Exists(baseFolder))
                    Directory.CreateDirectory(baseFolder);

                string savePath = Path.Combine(baseFolder, request.FilePath);

                byte[] fileBytes = Convert.FromBase64String(request.Base64File);
                await System.IO.File.WriteAllBytesAsync(savePath, fileBytes);

                return Ok(new { message = "Lưu file thành công!", path = savePath });
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Lỗi khi lưu file: {ex.Message}");
            }
        }
    }

    public class SaveFileToCache
    {
        public string? Base64File { get; set; }
        public string? FilePath { get; set; }
        public string? UserName { get; set; }
    }
}
