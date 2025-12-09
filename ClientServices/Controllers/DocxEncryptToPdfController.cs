using Aspose.Words;
using Aspose.Words.Saving;
using Aspose.Words.Settings;
using Aspose.Words.Tables;
using Aspose.Cells;
using ClientServices.Models;
using iTextSharp.text.pdf.codec;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Text;
using Constants = ClientServices.Models.Constants;

namespace ClientServices.Controllers
{
    [ApiController]
    public class DocxEncryptToPdfController : ControllerBase
    {
        private static readonly HttpClient _http;
        private static readonly HttpClient _mps;
        private static bool _licenseInitialized = false;
        private readonly IConfiguration _configuration;
        private static readonly object _licenseLock = new object();
        private static readonly SemaphoreSlim _requestSemaphore = new SemaphoreSlim(1, 1);

        static DocxEncryptToPdfController()
        {

            _http = new HttpClient(new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (_, _, _, _) => true
            })
            { Timeout = TimeSpan.FromMinutes(3) };

            _mps = new HttpClient(new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (_, _, _, _) => true
            })
            { Timeout = TimeSpan.FromMinutes(3) };

            _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");

            InitializeLicense();
        }

        private static void InitializeLicense()
        {
            if (_licenseInitialized) return;

            lock (_licenseLock)
            {
                if (_licenseInitialized) return;

                try
                {
                    // Khởi tạo license cho Aspose.Words
                    var wordsLic = new Aspose.Words.License();
                    using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(Constants.licenseAsposeWord)))
                    {
                        wordsLic.SetLicense(ms);
                    }
                    
                    // Khởi tạo license cho Aspose.Cells
                    var cellsLic = new Aspose.Cells.License();
                    using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(Constants.licenseAsposeWord)))
                    {
                        cellsLic.SetLicense(ms);
                    }
                    
                    _licenseInitialized = true;
                    Debug.WriteLine("Aspose licenses (Words & Cells) initialized successfully");
                }
                catch (Exception ex)
                {
                    Debug.WriteLine($"Aspose License failed: {ex.Message}");
                }
            }
        }

        public DocxEncryptToPdfController(IConfiguration configuration)
        {
            _configuration = configuration;
        }

        [HttpPost("DocxEncryptToPdf")]
        public async Task<IActionResult> DocxEncryptToPdf(FileBase64Request request)
        {
            await _requestSemaphore.WaitAsync();
            try
            {
                return await ProcessDocxEncryptToPdf(request);
            }
            finally
            {
                _requestSemaphore.Release();
            }
        }

        private async Task<IActionResult> ProcessDocxEncryptToPdf(FileBase64Request request)
        {
            if (string.IsNullOrEmpty(request.FilePath))
                return BadRequest(new FileResponse
                {
                    errorCode = 1,
                    status = false,
                    messageError = "Lỗi QLVB Client Services",
                    messageDetail = "Thiếu tham số FilePath. Vui lòng liên hệ quản trị viên!"
                });

            if (string.IsNullOrEmpty(request.UserName))
                return BadRequest(new FileResponse
                {
                    errorCode = 2,
                    status = false,
                    messageError = "Lỗi QLVB Client Services",
                    messageDetail = "Thiếu tham số UserName. Vui lòng liên hệ quản trị viên!"
                });

            var authHeader = Request.Headers.Authorization;
            if (!string.IsNullOrEmpty(authHeader))
            {
                var parts = authHeader.ToString().Split(' ');
                if (parts.Length == 2)
                    _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(parts[0], parts[1]);
            }

            var isOnlyOffice = _configuration.GetValue<bool>("IsInstallOnlyOffice");

            var folder = Path.Combine(Directory.GetCurrentDirectory(), "DecryptedFiles", request.UserName);
            var baseFileName = Path.GetFileNameWithoutExtension(request.FilePath);
            var existingFile = Directory.Exists(folder)
                ? Directory.GetFiles(folder, $"{baseFileName}.*").FirstOrDefault()
                : null;

            byte[] bytes = null;
            string ext = string.Empty;

            try
            {
                if (existingFile != null)
                {
                    bytes = await System.IO.File.ReadAllBytesAsync(existingFile);
                    ext = Path.GetExtension(existingFile).TrimStart('.').ToLower();
                }
                else
                {
                    HttpResponseMessage resp;
                    try
                    {
                        resp = await _http.GetAsync($"{Constants.GetBaseUrl()}/File/DownloadDirect/{request.FilePath}");
                        if (!resp.IsSuccessStatusCode)
                        {
                            return Ok(new FileResponse
                            {
                                errorCode = 10,
                                status = false,
                                messageError = "Lỗi QLVB Client Services",
                                messageDetail = $"Không tải được file từ hệ thống QLVB. <br> Vui lòng liên hệ quản trị viên!"
                            });
                        }
                    }
                    catch (Exception ex)
                    {
                        return Ok(new FileResponse
                        {
                            errorCode = 11,
                            status = false,
                            messageError = "Lỗi QLVB Client Services",
                            messageDetail = $"Không tải được file từ hệ thống QLVB. <br> Vui lòng liên hệ quản trị viên!",
                            exception = ex.ToString()
                        });
                    }

                    var fileEncrypt = await resp.Content.ReadAsByteArrayAsync();

                    if (fileEncrypt == null || fileEncrypt.Length == 0)
                    {
                        return Ok(new FileResponse
                        {
                            errorCode = 18,
                            status = false,
                            messageError = "Lỗi QLVB Client Services",
                            messageDetail = "Dữ liệu file mã hoá tải xuống lỗi hoặc không hợp lệ!. <br> Vui lòng liên hệ quản trị viên!"
                        });
                    }

                    var payload = new[] { new { fileName = request.FileName, fileContent = Convert.ToBase64String(fileEncrypt) } };
                    var content = new StringContent(JsonConvert.SerializeObject(payload), Encoding.UTF8, "application/json");

                    HttpResponseMessage decryptResp;
                    try
                    {
                        decryptResp = await _mps.PostAsync($"{Constants.GetMpsSignUrl()}/decrypt", content);
                        if (!decryptResp.IsSuccessStatusCode)
                        {
                            var decryptRes = await decryptResp.Content.ReadAsStringAsync();
                            return Ok(new FileResponse
                            {
                                errorCode = 12,
                                status = false,
                                messageError = "Lỗi MPSSIGN CRYPT",
                                messageDetail = $"Giải mã không thành công! <br> {decryptRes}",
                            });
                        }
                        else
                        {
                            var decryptRes = await decryptResp.Content.ReadAsStringAsync();
                            if (string.IsNullOrWhiteSpace(decryptRes) || decryptRes.Trim() == "{}")
                            {
                                return Ok(new FileResponse
                                {
                                    errorCode = 12,
                                    status = false,
                                    messageError = "Lỗi MPSSIGN CRYPT",
                                    messageDetail = "MPSSIGN CTYPT đã trả ra thông báo lỗi!",
                                });
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        return Ok(new FileResponse
                        {
                            errorCode = 13,
                            status = false,
                            messageError = "Lỗi kết nối MPSSIGN CRYPT",
                            messageDetail = "Đồng chí vui lòng kiểm tra:<br> - MPSSIGN CRYPT đã bật chưa?",
                            exception = ex.ToString()
                        });
                    }

                    var decryptContent = await decryptResp.Content.ReadAsStringAsync();
                    dynamic result = JsonConvert.DeserializeObject<dynamic>(decryptContent);

                    if (result == null || result.result == null || result.result.Count == 0)
                    {
                        return Ok(new FileResponse
                        {
                            errorCode = 14,
                            status = false,
                            messageError = "Lỗi MPSSIGN CRYPT",
                            messageDetail = "Dữ liệu giải mã không hợp lệ. <br> Vui lòng liên hệ quản trị viên!"
                        });
                    }

                    var fileContent = result?.result?[0]?.fileContent?.ToString();
                    if (string.IsNullOrEmpty(fileContent))
                    {
                        return Ok(new FileResponse
                        {
                            errorCode = 15,
                            status = false,
                            messageError = "Lỗi MPSSIGN CRYPT",
                            messageDetail = "Dữ liệu giải mã không hợp lệ. <br> Vui lòng liên hệ quản trị viên!"
                        });
                    }

                    try
                    {
                        bytes = Convert.FromBase64String(fileContent);
                        ext = Constants.GetFileExtension(bytes).ToLower();
                        SaveDecryptedFile(bytes, request.FilePath, ext, request.UserName);
                    }
                    catch (Exception ex)
                    {
                        return Ok(new FileResponse
                        {
                            errorCode = 16,
                            status = false,
                            messageError = "Lỗi QLVB Client Services",
                            messageDetail = "Không thể lưu hoặc xác định định dạng file. <br> Vui lòng liên hệ quản trị viên!",
                            exception = ex.ToString()
                        });
                    }
                }
            }
            catch (Exception ex)
            {
                return Ok(new FileResponse
                {
                    errorCode = 17,
                    status = false,
                    messageError = "Lỗi QLVB Client Services",
                    messageDetail = "Xảy ra lỗi không xác định trong quá trình giải mã file. <br> Vui lòng liên hệ quản trị viên!",
                    exception = ex.ToString()
                });
            }

            if (bytes == null || bytes.Length == 0)
            {
                return Ok(new FileResponse
                {
                    errorCode = 18,
                    status = false,
                    messageError = "Lỗi QLVB Client Services",
                    messageDetail = "Không đọc được dữ liệu sau khi giải mã. <br> Vui lòng liên hệ quản trị viên!"
                });
            }

            var isDoc = ext.Contains("doc");
            var isExcel = ext.Contains("xls");
            var isPdf = ext.Contains("pdf");

            byte[] output;
            try
            {
                // Convert Word sang PDF
                if (!isOnlyOffice && isDoc && !isPdf)
                {
                    output = ConvertWordToPdf(bytes);
                }
                // Convert Excel sang PDF
                else if (!isOnlyOffice && isExcel && !isPdf)
                {
                    output = ConvertExcelToPdf(bytes);
                }
                else
                {
                    output = bytes;
                }

                if(isOnlyOffice && !isPdf && isDoc && request.IsChoSo == true){
                    output = ConvertWordToPdf(output);
                } else if(isOnlyOffice && !isPdf && isExcel && request.IsChoSo == true){
                    output = ConvertExcelToPdf(output);
                }
            }
            catch (Exception ex)
            {
                return Ok(new FileResponse
                {
                    errorCode = 19,
                    status = false,
                    messageError = "Lỗi QLVB Client Services",
                    messageDetail = "Không thể chuyển đổi file sang PDF. <br> Vui lòng liên hệ quản trị viên!",
                    exception = ex.ToString()
                });
            }

            return Ok(new FileResponse
            {
                fileName = request.FileName + "." + ext,
                status = true,
                isInstallOnlyOffice = isOnlyOffice,
                isView = (isPdf || isDoc || isExcel),
                base64File = Convert.ToBase64String(output),
                url = $"http://localhost:5678/DecryptedFiles/{request.UserName}/{baseFileName}.{ext}"
            });
        }

        private void SaveDecryptedFile(byte[] bytes, string path, string ext, string userName)
        {
            var folder = Path.Combine(Directory.GetCurrentDirectory(), "DecryptedFiles", userName);
            Directory.CreateDirectory(folder);

            var fileName = $"{Path.GetFileNameWithoutExtension(path)}.{ext}";
            var fullPath = Path.Combine(folder, fileName);

            System.IO.File.WriteAllBytes(fullPath, bytes);
        }

        /// <summary>
        /// Convert Word sang PDF
        /// </summary>
        private byte[] ConvertWordToPdf(byte[] wordBytes)
        {
            try
            {
                using var input = new MemoryStream(wordBytes);
                var doc = new Document(input);

                doc.Cleanup();
                doc.AcceptAllRevisions();
                doc.RemoveMacros();

                try
                {
                    var harfBuzzType = Type.GetType("Aspose.Words.Shaping.HarfBuzz.HarfBuzzTextShaperFactory, Aspose.Words.Shaping.HarfBuzz");
                    if (harfBuzzType != null)
                    {
                        var instanceProperty = harfBuzzType.GetProperty("Instance");
                        if (instanceProperty != null)
                        {
                            var instance = instanceProperty.GetValue(null);
                            doc.LayoutOptions.TextShaperFactory = (Aspose.Words.Shaping.ITextShaperFactory)instance;
                        }
                    }
                }
                catch (Exception harfBuzzEx)
                {
                    Debug.WriteLine($"Không thể kích hoạt HarfBuzz Text Shaper: {harfBuzzEx.Message}");
                }

                doc.CompatibilityOptions.OptimizeFor(MsWordVersion.Word2019);
                doc.CompatibilityOptions.BalanceSingleByteDoubleByteWidth = true;
                doc.CompatibilityOptions.GrowAutofit = false;

                foreach (Table table in doc.GetChildNodes(NodeType.Table, true))
                {
                    table.AutoFit(AutoFitBehavior.FixedColumnWidths);
                    table.AllowAutoFit = false;
                }

                doc.UpdateTableLayout();
                doc.UpdatePageLayout();

                var pdfSaveOptions = new Aspose.Words.Saving.PdfSaveOptions
                {
                    EmbedFullFonts = true,
                    OptimizeOutput = false,
                    PreserveFormFields = true,
                    MetafileRenderingOptions = new MetafileRenderingOptions
                    {
                        RenderingMode = MetafileRenderingMode.Vector,
                        UseEmfEmbeddedToWmf = false
                    }
                };

                using var output = new MemoryStream();
                doc.Save(output, pdfSaveOptions);

                return output.ToArray();
            }
            catch (Exception ex)
            {
                throw new Exception("Lỗi Convert Word sang PDF", ex);
            }
        }

        /// <summary>
        /// Convert Excel sang PDF
        /// </summary>
        private byte[] ConvertExcelToPdf(byte[] excelBytes)
        {
            try
            {
                using var input = new MemoryStream(excelBytes);
                var workbook = new Workbook(input);

                // Cấu hình PDF options
                var pdfSaveOptions = new Aspose.Cells.PdfSaveOptions
                {
                    AllColumnsInOnePagePerSheet = false,
                    Compliance = Aspose.Cells.Rendering.PdfCompliance.None,
                    OptimizationType = Aspose.Cells.Rendering.PdfOptimizationType.Standard,
                    PrintingPageType = Aspose.Cells.PrintingPageType.Default,
                    OnePagePerSheet = false
                };

                // Tối ưu layout cho từng worksheet
                foreach (Worksheet worksheet in workbook.Worksheets)
                {
                    worksheet.PageSetup.FitToPagesWide = 1;
                    worksheet.PageSetup.FitToPagesTall = 0;
                    worksheet.PageSetup.Zoom = 100;
                }

                using var output = new MemoryStream();
                workbook.Save(output, pdfSaveOptions);

                return output.ToArray();
            }
            catch (Exception ex)
            {
                throw new Exception("Lỗi Convert Excel sang PDF", ex);
            }
        }
    }

    public class FileResponse
    {
        public bool? isInstallOnlyOffice { get; set; }
        public bool? isView { get; set; }
        public string? fileName { get; set; }
        public string? base64File { get; set; }
        public string? url { get; set; }
        public bool? status { get; set; }
        public int? errorCode { get; set; }
        public string? messageError { get; set; }
        public string? exception { get; set; }
        public string? messageDetail { get; set; }
    }
}