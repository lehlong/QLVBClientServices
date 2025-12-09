using ClientServices.Models;
using iTextSharp.text.pdf.codec;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.VisualBasic.ApplicationServices;
using Newtonsoft.Json;
using Org.BouncyCastle.Asn1.Ocsp;
using Org.BouncyCastle.Utilities;
using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Runtime.ConstrainedExecution;
using System.Security.Claims;
using System.Text;
using Constants = ClientServices.Models.Constants;

namespace ClientServices.Controllers
{
    [ApiController]
    [Route("[controller]")]
    public class OnlyOfficeController : ControllerBase
    {
        private readonly HttpClient _http;
        private readonly HttpClient _mps;
        private readonly IConfiguration _configuration;
        public OnlyOfficeController(IConfiguration configuration)
        {
            _http = new HttpClient(new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, _, _, _) => true })
            {
                Timeout = TimeSpan.FromMinutes(3)
            };

            _mps = new HttpClient(new HttpClientHandler { ServerCertificateCustomValidationCallback = (_, _, _, _) => true })
            {
                Timeout = TimeSpan.FromMinutes(3)
            };

            _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");
            _configuration = configuration;
        }

        [AllowAnonymous]
        [HttpPost("CallbackWithoutError")]
        public IActionResult CallbackWithoutError([FromBody] OnlyOfficeCallbackModel model)
        {
            return Ok(new { error = 0 });
        }

        [HttpPost("SaveFile")]
        public async Task<IActionResult> SaveFile([FromBody] SaveFileRequestModel model)
        {
            try
            {
                if (string.IsNullOrEmpty(model.url) || string.IsNullOrEmpty(model.fileId) || (model.type != 1 && model.type != 2))
                    return BadRequest("Thiếu thông tin đầu vào!");

                var authHeader = Request.Headers.Authorization.ToString();
                if (!string.IsNullOrEmpty(authHeader))
                {
                    var parts = authHeader.Split(' ');
                    if (parts.Length == 2)
                        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(parts[0], parts[1]);
                }

                string userName = "";
                if (!string.IsNullOrWhiteSpace(model.token) && model.token != null)
                {
                    JwtSecurityTokenHandler tokenHandler = new();
                    JwtSecurityToken securityToken = tokenHandler.ReadToken(model.token) as JwtSecurityToken;
                    var claim = securityToken.Claims;
                    var result = claim.FirstOrDefault(x => x.Type == ClaimTypes.Name);
                    userName = result?.Value;
                }

                var response = await _http.GetAsync(model.url);
                if (!response.IsSuccessStatusCode)
                    return BadRequest("Không thể lấy được thông tin file đã chỉnh sửa!");

                using var memoryStream = new MemoryStream();
                await response.Content.CopyToAsync(memoryStream);
                var base64String = Convert.ToBase64String(memoryStream.ToArray());

                var lstFile = new[]
                {
                    new
                    {
                        fileName = $"{model.fileId}.docx",
                        dataSign = base64String,
                        x = 0, y = 0, w = 0, h = 0, page = 1,
                        signatureTextOption = new
                        {
                            withText = false, withCertCommonName = false, withCertEmail = false,
                            withOrganistion = false, withTime = false, delimiter = "",
                            customText = "", signerTextPosition = "RIGHT", mode = 1
                        },
                        signatureImageOption = new { withImage = false, signatureImageBase64 = "" }
                    }
                };

                var payloadSign = new
                {
                    sign = false,
                    usingCertFromServer = true,
                    certFromServer = model.lstCers,
                    data2SignRests = lstFile
                };

                var encryptResp = await _mps.PostAsync($"{Constants.GetMpsSignUrl()}/signAndEncrypt",
                    new StringContent(JsonConvert.SerializeObject(payloadSign), Encoding.UTF8, "application/json"));
                encryptResp.EnsureSuccessStatusCode();

                dynamic encryptData = JsonConvert.DeserializeObject<dynamic>(await encryptResp.Content.ReadAsStringAsync());
                var results = encryptData?.result;
                if (results == null || results.Count == 0)
                    return BadRequest("Không nhận được file mã hóa từ MPS!");

                var firstFile = results[0];
                string encryptedBase64 = firstFile?.fileContent?.ToString();
                string fileName = firstFile?.fileName?.ToString() ?? $"{model.fileId}.bm3";
                if (string.IsNullOrEmpty(encryptedBase64))
                    return BadRequest("File mã hóa rỗng từ MPS!");

                using var encryptedStream = new MemoryStream(Convert.FromBase64String(encryptedBase64));
                using var content = new MultipartFormDataContent();
                var fileContent = new StreamContent(encryptedStream);
                fileContent.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.wordprocessingml.document");
                content.Add(fileContent, "file", fileName);

                var uploadResponse = await _http.PostAsync($"{Constants.GetBaseUrl()}/File/Upload", content);
                if (!uploadResponse.IsSuccessStatusCode)
                    return BadRequest("Upload file mã hóa thất bại!");

                var uploadObj = JsonConvert.DeserializeObject<dynamic>(await uploadResponse.Content.ReadAsStringAsync());
                var fileDtoJson = uploadObj?.data?.ToString();
                if (string.IsNullOrEmpty(fileDtoJson))
                    return BadRequest("Upload file không trả về dữ liệu hợp lệ!");

                var newFile = JsonConvert.DeserializeObject<FileDto>(fileDtoJson);


                var folder = Path.Combine(Directory.GetCurrentDirectory(), "DecryptedFiles", userName);
                Directory.CreateDirectory(folder);
                var fullPath = Path.Combine(folder, newFile.path);
                System.IO.File.WriteAllBytes(fullPath, memoryStream.ToArray());


                if (model.type == 2)
                {
                    var savePayload = new { newFileDto = JsonConvert.DeserializeObject<FileDto>(fileDtoJson) };
                    var saveResp = await _http.PostAsync(
                        $"{Constants.GetBaseUrl()}/VanBanDiDonVi/SaveFileMatOutgoing?fileId={model.fileId}",
                        new StringContent(JsonConvert.SerializeObject(savePayload), Encoding.UTF8, "application/json"));

                    if (!saveResp.IsSuccessStatusCode)
                        return BadRequest($"Cập nhật phiếu thất bại! ({saveResp.StatusCode}) => {await saveResp.Content.ReadAsStringAsync()}");

                    return Ok("Cập nhật file Thành công");
                }

                return Ok();
            }
            catch (HttpRequestException ex)
            {
                return StatusCode(500, $"Lỗi kết nối máy chủ: {ex.Message}");
            }
            catch (JsonException ex)
            {
                return StatusCode(500, $"Lỗi xử lý JSON: {ex.Message}");
            }
            catch (Exception ex)
            {
                return StatusCode(500, $"Lỗi không xác định: {ex.Message}");
            }
        }


    }
}