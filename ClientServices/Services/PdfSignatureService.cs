using Aspose.Words;
using Aspose.Words.Settings;
using Aspose.Cells;
using ClientServices.Models;
using Newtonsoft.Json;
using Org.BouncyCastle.Asn1.Ocsp;
using Org.BouncyCastle.Utilities;
using SixLabors.ImageSharp;
using System.Diagnostics;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;
using static iText.StyledXmlParser.Jsoup.Select.Evaluator;

namespace ClientServices.Services
{
    public class PdfSignatureService
    {
        private static readonly HttpClient _http = new() { Timeout = TimeSpan.FromMinutes(3) };
        private static readonly HttpClient _mps;
        static PdfSignatureService()
        {
            _http = new(new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (_, _, _, _) => true
            })
            { Timeout = TimeSpan.FromMinutes(3) };

            _mps = new(new HttpClientHandler
            {
                ServerCertificateCustomValidationCallback = (_, _, _, _) => true
            })
            { Timeout = TimeSpan.FromMinutes(3) };

            _http.DefaultRequestHeaders.UserAgent.ParseAdd("Mozilla/5.0 (Windows NT 10.0; Win64; x64)");

            try
            {
                // Set license cho Aspose.Words
                var licWord = new Aspose.Words.License();
                using var msWord = new MemoryStream(Encoding.UTF8.GetBytes(Constants.licenseAsposeWord));
                licWord.SetLicense(msWord);

                // Set license cho Aspose.Cells (sử dụng cùng license với Words)
                var licCells = new Aspose.Cells.License();
                using var msCells = new MemoryStream(Encoding.UTF8.GetBytes(Constants.licenseAsposeWord));
                licCells.SetLicense(msCells);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"License failed: {ex.Message}");
            }
        }

        public async Task<string> FindPositionsPdf(PdfSignRequestDto pdfSign, HttpRequest request)
        {
            try
            {
                if (pdfSign.files == null || !pdfSign.files.Any())
                    throw new Exception("Danh sách files là bắt buộc.");

                if (pdfSign.types == null || !pdfSign.types.Any())
                    throw new Exception("Danh sách types là bắt buộc.");

                var authHeader = request.Headers.Authorization.ToString();
                if (!string.IsNullOrEmpty(authHeader))
                {
                    var parts = authHeader.Split(' ');
                    if (parts.Length == 2)
                        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(parts[0], parts[1]);
                }

                List<TextToImagePosition> dataPosition = new List<TextToImagePosition>();

                if (pdfSign.hasPositionInDB == true)
                {
                    var resPosition = await _http.GetAsync($"{Constants.GetBaseUrl()}/PdfSignature/LayThongTinToaDoPhieu?idSoPhieu={pdfSign.idSoPhieu}");
                    var json = await resPosition.Content.ReadAsStringAsync();

                    dataPosition = JsonConvert.DeserializeObject<List<TextToImagePosition>>(json)
                                   ?? new List<TextToImagePosition>();
                }

                var transferObject = new TransferObject();
                List<PdfNeedSignModel> processedPdfFiles = new List<PdfNeedSignModel>();

                #region Xử lý logic vai trò người ký
                var resUser = await _http.GetAsync($"{Constants.GetBaseUrl()}/PdfSignature/GetCurrentUser?userName={pdfSign.userName}");
                var currentUser = JsonConvert.DeserializeObject<AccountDto>(await resUser.Content.ReadAsStringAsync());

                //Lấy cấu hình chữ ký của user
                var resUserSignSettings = await _http.GetAsync($"{Constants.GetBaseUrl()}/PdfSignature/GetUserSignSetting?userName={pdfSign.userName}");
                SignatureUserConfigDto userSignSettings = null;
                if (resUserSignSettings.IsSuccessStatusCode)
                {
                    var userSignSettingsJson = await resUserSignSettings.Content.ReadAsStringAsync();
                    userSignSettings = JsonConvert.DeserializeObject<SignatureUserConfigDto>(userSignSettingsJson);
                }

                var vaiTroKys = new List<string>();
                //Lấy danh sách vai trò ký để phục vụ tìm vùng ký
                foreach (var type in pdfSign.types)
                {
                    //Nếu người dùng hiện tại là có chức vụ Văn thư
                    if (type == 1)
                        vaiTroKys.Add(VaiTroKyEnum.KY_CHINH.ToString());
                    if (type == 2)
                        vaiTroKys.Add(VaiTroKyEnum.KY_CHINH.ToString());
                    if (type == 3)
                        vaiTroKys.Add(VaiTroKyEnum.DAU_BAN_SO.ToString());
                    if (type == 4)
                        vaiTroKys.Add(VaiTroKyEnum.DAU_MAT.ToString());
                    if (type == 5)
                        vaiTroKys.Add(VaiTroKyEnum.DAU_TOI_MAT.ToString());
                    if (type == 6)
                        vaiTroKys.Add(VaiTroKyEnum.DAU_TUYET_MAT.ToString());
                    if (type == 7)
                        vaiTroKys.Add(VaiTroKyEnum.DAU_DANG_BO.ToString());
                    if (type == 8)
                        vaiTroKys.Add(VaiTroKyEnum.DAU_DON_VI.ToString());
                    if (type == 17)
                        vaiTroKys.Add(VaiTroKyEnum.DAU_DANG_DV.ToString());
                    if (type == 18)
                        vaiTroKys.Add(VaiTroKyEnum.DAU_BO.ToString());
                    if (type == 9)
                        vaiTroKys.Add(VaiTroKyEnum.SO_VAN_BAN.ToString());
                    if (type == 10)
                        vaiTroKys.Add(VaiTroKyEnum.NGAY_VAN_BAN.ToString());
                    if (type == 11)
                        vaiTroKys.Add(VaiTroKyEnum.THANG_VAN_BAN.ToString());
                    if (type == 12)
                        vaiTroKys.Add(VaiTroKyEnum.NAM_VAN_BAN.ToString());
                    if (type == 13)
                        vaiTroKys.Add(VaiTroKyEnum.DAU_KHAN.ToString());
                    if (type == 14)
                        vaiTroKys.Add(VaiTroKyEnum.DAU_THUONG_KHAN.ToString());
                    if (type == 15)
                        vaiTroKys.Add(VaiTroKyEnum.DAU_HOA_TOC.ToString());
                    if (type == 16)
                        vaiTroKys.Add(VaiTroKyEnum.DAU_TEN_NGUOI_KY.ToString());
                }
                //Danh sách cấu hình chữ ký theo vai trò ký
                var contentVaiTroKys = new StringContent(JsonConvert.SerializeObject(vaiTroKys), Encoding.UTF8, "application/json");
                var resVaiTroSettings = await _http.PostAsync($"{Constants.GetBaseUrl()}/PdfSignature/GetSignatureSettings", contentVaiTroKys);

                var lstVaiTroSettings = JsonConvert.DeserializeObject<List<SignatureSettingDto>>(await resVaiTroSettings.Content.ReadAsStringAsync());

                var folder = Path.Combine(Directory.GetCurrentDirectory(), "DecryptedFiles", pdfSign.userName);
                
                byte[] dataFile;

                foreach (var pdfFile in pdfSign.files)
                {
                    var baseFileName = Path.GetFileNameWithoutExtension(pdfFile);
                    var existingFile = Directory.Exists(folder) ? Directory.GetFiles(folder, $"{baseFileName}.*").FirstOrDefault() : null;

                    if (existingFile != null)
                    {
                        dataFile = System.IO.File.ReadAllBytes(existingFile);
                    }
                    else
                    {
                        dataFile = await DownloadAndDecryptAsync(pdfFile);
                    }

                    var ext = Constants.GetFileExtension(dataFile).ToLower();

                    byte[] byteFile = Array.Empty<byte>();

                    if (ext.Contains("pdf"))
                    {
                        byteFile = dataFile;
                    }
                    if (ext.Contains("doc"))
                    {
                        using var input = new MemoryStream(dataFile);
                        using var output = new MemoryStream();
                        var doc = new Document(input);
                        doc.Cleanup();
                        doc.AcceptAllRevisions();
                        doc.CompatibilityOptions.OptimizeFor(MsWordVersion.Word2019);
                        doc.Save(output, Aspose.Words.SaveFormat.Pdf);
                        byteFile = output.ToArray();
                    }
                    if (ext.Contains("xls"))
                    {
                        using var input = new MemoryStream(dataFile);
                        using var output = new MemoryStream();
                        var workbook = new Aspose.Cells.Workbook(input);
                        
                        // Cấu hình chuyển đổi sang PDF
                        var pdfSaveOptions = new Aspose.Cells.PdfSaveOptions
                        {
                            AllColumnsInOnePagePerSheet = false,
                            OnePagePerSheet = false,
                            PrintingPageType = Aspose.Cells.PrintingPageType.Default
                        };
                        
                        workbook.Save(output, pdfSaveOptions);
                        byteFile = output.ToArray();
                    }
    
                    MemoryStream ms = new MemoryStream(byteFile);

                    if (ms == null)
                    {
                        transferObject.status = false;
                        transferObject.messageObject.messageType = MessageType.Error;
                        transferObject.messageObject.message = $"Hệ thống gặp lỗi khi convert từ file word sang pdf. Vui lòng liên hệ quản trị viên!";
                        return System.Text.Json.JsonSerializer.Serialize(transferObject);
                    }
                    var (document, pages) = PdfSignatureFinder.GetPages(ms);
                    PdfNeedSignModel pdfNeedSign = new PdfNeedSignModel();
                    pdfNeedSign.filePdfRefId = pdfFile;
                    pdfNeedSign.dataSignBase64 = Convert.ToBase64String(ms.ToArray());

                    #region Lấy tọa độ vùng ký theo từng loại ký
                    //2: Ký chính
                    if (pdfSign.types.Any(s => s == 2))
                    {
                        var resfileChuKy = await _http.GetAsync($"{Constants.GetBaseUrl()}/PdfSignature/GetFileChuKy?id={currentUser.signatureFileId}");
                        var fileChuKy = JsonConvert.DeserializeObject<FileDto>(await resfileChuKy.Content.ReadAsStringAsync());

                        if (fileChuKy == null || fileChuKy.id == null)
                        {
                            transferObject.status = false;
                            transferObject.messageObject.messageType = MessageType.Error;
                            transferObject.messageObject.message = $"Không tìm thấy cấu hình chữ ký. Đồng chí vui lòng cài đặt cấu hình chữ ký để thực hiện chức năng này !";
                            return System.Text.Json.JsonSerializer.Serialize(transferObject);
                        }

                        var resDataFileChuKy = await _http.GetAsync($"{Constants.GetBaseUrl()}/File/DownloadDirectBase64/{fileChuKy.path}");
                        if (!resDataFileChuKy.IsSuccessStatusCode)
                            throw new HttpRequestException($"Download failed: {resDataFileChuKy.StatusCode}");

                        var resDataFileChuKyJson = JsonConvert.DeserializeObject<dynamic>(await resDataFileChuKy.Content.ReadAsStringAsync());
                        byte[] fileBytesChuKy = Convert.FromBase64String(resDataFileChuKyJson.data.base64Data.ToString());
                        MemoryStream chuKyStream = new MemoryStream(fileBytesChuKy);

                        if (chuKyStream == null || chuKyStream.Length == 0)
                        {
                            transferObject.status = false;
                            transferObject.messageObject.messageType = MessageType.Error;
                            transferObject.messageObject.message = "Không tìm thấy hoặc file chữ ký không hợp lệ.";
                            return System.Text.Json.JsonSerializer.Serialize(transferObject);
                        }
                        string maChucDanh = currentUser.userRoleCode;
                        var kyChinhSetting = lstVaiTroSettings.FirstOrDefault(s => s.maChucDanh == maChucDanh);
                        var phraseWordArrays = lstVaiTroSettings.Where(s => s.vaiTro == VaiTroKyEnum.KY_CHINH.ToString()).Select(s => s.chucDanh).ToList();
                        SignaturePosition signaturePosition = PdfSignatureFinder.FindSignaturePositionsFromStreamPdf(pages, phraseWordArrays, true);
                        signaturePosition.dataSignBase64 = Convert.ToBase64String(chuKyStream.ToArray());
                        
                        //Ghi đè nếu có cấu hình từ người dùng
                        if (userSignSettings != null)
                        {
                            signaturePosition.width = userSignSettings.kcChieuRong ?? 140;
                            signaturePosition.height = userSignSettings.kcChieuCao ?? 100;
                            signaturePosition.x = signaturePosition.x + (userSignSettings.kcOffsetX ?? 0);
                            signaturePosition.y = signaturePosition.y + (userSignSettings.kcOffsetY ?? 0);
                        }
                        else
                        {
                            if (signaturePosition.x > 0)
                                signaturePosition.x = signaturePosition.x + (kyChinhSetting?.toaDoX ?? 0);
                            else
                                signaturePosition.x = 0;
                            if (signaturePosition.y > 0)
                                signaturePosition.y = signaturePosition.y + (kyChinhSetting?.toaDoY ?? 0);
                            else
                                signaturePosition.y = 0;
                            signaturePosition.width = kyChinhSetting?.chieuRong ?? 140;
                            signaturePosition.height = kyChinhSetting?.chieuCao ?? 100;
                        }
                        signaturePosition.type = 2;
                        signaturePosition.id = Guid.NewGuid().ToString();
                        pdfNeedSign.signaturePositions.Add(signaturePosition);
                    }

                    //7: Đóng dấu Đảng
                    if (pdfSign.types.Any(s => s == 7))
                    {
                        //Lấy tất cả chức vụ để tìm với vai trò Văn Thư
                        var resVaiTroVTSettings = await _http.GetAsync($"{Constants.GetBaseUrl()}/PdfSignature/GetSignatureSettingsVT");

                        var lstChucVuSettingVT = JsonConvert.DeserializeObject<List<SignatureSettingDto>>(await resVaiTroVTSettings.Content.ReadAsStringAsync());
                        var phraseWordArrays = lstChucVuSettingVT.Select(s => s.chucDanh).ToList();
                        //End
                        var dauDangSetting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.DAU_DANG_BO.ToString());
                        SignaturePosition signaturePosition = PdfSignatureFinder.FindSignaturePositionsFromStreamPdf(pages, phraseWordArrays, true);
                        if (signaturePosition == null)
                        {
                            signaturePosition = new SignaturePosition
                            {
                                pageNumber = 0,
                                x = 0,
                                y = 0,
                                type = 3
                            };
                        }
                        signaturePosition.dataSignBase64 = (dauDangSetting?.giaTri ?? "");
                        signaturePosition.width = dauDangSetting?.chieuRong ?? 0;
                        signaturePosition.height = dauDangSetting?.chieuCao ?? 0;
                        if (signaturePosition.x > 0)
                            signaturePosition.x = signaturePosition.x + (dauDangSetting?.toaDoX ?? 0);
                        else
                            signaturePosition.x = 0;
                        if (signaturePosition.y > 0)
                            signaturePosition.y = signaturePosition.y + (dauDangSetting?.toaDoY ?? 0);
                        else
                            signaturePosition.y = 0;
                        signaturePosition.id = Guid.NewGuid().ToString();
                        signaturePosition.type = 7;
                        pdfNeedSign.signaturePositions.Add(signaturePosition);
                    }


                    //8: Đóng dấu Đơn vị
                    if (pdfSign.types.Any(s => s == 8))
                    {
                        //Lấy tất cả chức vụ để tìm với vai trò Văn Thư
                        var resVaiTroVTSettings = await _http.GetAsync($"{Constants.GetBaseUrl()}/PdfSignature/GetSignatureSettingsVT");

                        var lstChucVuSettingVT = JsonConvert.DeserializeObject<List<SignatureSettingDto>>(await resVaiTroVTSettings.Content.ReadAsStringAsync());

                        var phraseWordArrays = lstChucVuSettingVT.Select(s => s.chucDanh).ToList();
                        //End

                        var resCauHinhDonVi = await _http.GetAsync($"{Constants.GetBaseUrl()}/PdfSignature/GetDauDonVi?maDonVi={currentUser?.organizeCode ?? ""}");
                        var lstCauHinhDonVi = JsonConvert.DeserializeObject<List<SignatureSettingDto>>(await resCauHinhDonVi.Content.ReadAsStringAsync()) ?? new List<SignatureSettingDto>();

                        var dauDonViSettings = new List<SignatureSettingDto>();
                        if (pdfSign.ids != null && pdfSign.ids.Any())
                        {
                            foreach (var cfgId in pdfSign.ids)
                            {
                                var setting = lstCauHinhDonVi.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.DAU_DON_VI.ToString() && s.id == cfgId);
                                if (setting != null)
                                    dauDonViSettings.Add(setting);
                            }
                        }
                        else
                        {
                            var setting = lstCauHinhDonVi.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.DAU_DON_VI.ToString());
                            if (setting != null) dauDonViSettings.Add(setting);
                        }

                        if (dauDonViSettings == null || !dauDonViSettings.Any())
                        {
                            transferObject.status = false;
                            transferObject.messageObject.messageType = MessageType.Error;
                            transferObject.messageObject.message = "Không tìm thấy cấu hình dấu đơn vị. Đồng chí vui lòng cấu hình dấu đơn vị để đóng dấu!";
                            return System.Text.Json.JsonSerializer.Serialize(transferObject);
                        }

                        foreach (var dauDonViSetting in dauDonViSettings)
                        {
                            SignaturePosition signaturePosition = PdfSignatureFinder.FindSignaturePositionsFromStreamPdf(pages, phraseWordArrays, true);
                            if (signaturePosition == null)
                            {
                                signaturePosition = new SignaturePosition
                                {
                                    pageNumber = 0,
                                    x = 0,
                                    y = 0,
                                    type = 3
                                };
                            }
                            signaturePosition.dataSignBase64 = (dauDonViSetting?.giaTri ?? "");
                            signaturePosition.width = dauDonViSetting?.chieuRong ?? 0;
                            signaturePosition.height = dauDonViSetting?.chieuCao ?? 0;
                            if (signaturePosition.x > 0)
                                signaturePosition.x = signaturePosition.x + (dauDonViSetting?.toaDoX ?? 0);
                            else
                                signaturePosition.x = 0;
                            if (signaturePosition.y > 0)
                                signaturePosition.y = signaturePosition.y + (dauDonViSetting?.toaDoY ?? 0);
                            else
                                signaturePosition.y = 0;
                            signaturePosition.id = Guid.NewGuid().ToString();
                            signaturePosition.type = 8;
                            signaturePosition.dauId = dauDonViSetting?.id.ToString();
                            pdfNeedSign.signaturePositions.Add(signaturePosition);
                        }
                    }

                    //17: Đóng dấu Đảng đơn vị
                    if (pdfSign.types.Any(s => s == 17))
                    {
                        var resVaiTroVTSettings = await _http.GetAsync($"{Constants.GetBaseUrl()}/PdfSignature/GetSignatureSettingsVT");
                        var lstChucVuSettingVT = JsonConvert.DeserializeObject<List<SignatureSettingDto>>(await resVaiTroVTSettings.Content.ReadAsStringAsync());
                        var phraseWordArrays = lstChucVuSettingVT.Select(s => s.chucDanh).ToList();

                        var dauDangDvSetting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.DAU_DANG_DV.ToString());
                        SignaturePosition signaturePosition = PdfSignatureFinder.FindSignaturePositionsFromStreamPdf(pages, phraseWordArrays, true);
                        if (signaturePosition == null)
                        {
                            signaturePosition = new SignaturePosition
                            {
                                pageNumber = 0,
                                x = 0,
                                y = 0,
                                type = 3
                            };
                        }
                        signaturePosition.dataSignBase64 = (dauDangDvSetting?.giaTri ?? "");
                        signaturePosition.width = dauDangDvSetting?.chieuRong ?? 0;
                        signaturePosition.height = dauDangDvSetting?.chieuCao ?? 0;
                        if (signaturePosition.x > 0)
                            signaturePosition.x = signaturePosition.x + (dauDangDvSetting?.toaDoX ?? 0);
                        else
                            signaturePosition.x = 0;
                        if (signaturePosition.y > 0)
                            signaturePosition.y = signaturePosition.y + (dauDangDvSetting?.toaDoY ?? 0);
                        else
                            signaturePosition.y = 0;
                        signaturePosition.id = Guid.NewGuid().ToString();
                        signaturePosition.type = 17;
                        pdfNeedSign.signaturePositions.Add(signaturePosition);
                    }

                    //18: Đóng dấu Bộ công an
                    if (pdfSign.types.Any(s => s == 18))
                    {
                        var resVaiTroVTSettings = await _http.GetAsync($"{Constants.GetBaseUrl()}/PdfSignature/GetSignatureSettingsVT");
                        var lstChucVuSettingVT = JsonConvert.DeserializeObject<List<SignatureSettingDto>>(await resVaiTroVTSettings.Content.ReadAsStringAsync());
                        var phraseWordArrays = lstChucVuSettingVT.Select(s => s.chucDanh).ToList();

                        var dauBoSetting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.DAU_BO.ToString());
                        SignaturePosition signaturePosition = PdfSignatureFinder.FindSignaturePositionsFromStreamPdf(pages, phraseWordArrays, true);
                        if (signaturePosition == null)
                        {
                            signaturePosition = new SignaturePosition
                            {
                                pageNumber = 0,
                                x = 0,
                                y = 0,
                                type = 3
                            };
                        }
                        signaturePosition.dataSignBase64 = (dauBoSetting?.giaTri ?? "");
                        signaturePosition.width = dauBoSetting?.chieuRong ?? 0;
                        signaturePosition.height = dauBoSetting?.chieuCao ?? 0;
                        if (signaturePosition.x > 0)
                            signaturePosition.x = signaturePosition.x + (dauBoSetting?.toaDoX ?? 0);
                        else
                            signaturePosition.x = 0;
                        if (signaturePosition.y > 0)
                            signaturePosition.y = signaturePosition.y + (dauBoSetting?.toaDoY ?? 0);
                        else
                            signaturePosition.y = 0;
                        signaturePosition.id = Guid.NewGuid().ToString();
                        signaturePosition.type = 18;
                        pdfNeedSign.signaturePositions.Add(signaturePosition);
                    }


                    //1: Ký nháy;
                    if (pdfSign.types.Any(s => s == 1))
                    {
                        var resfileChuKyNhay = await _http.GetAsync($"{Constants.GetBaseUrl()}/PdfSignature/GetFileChuKy?id={currentUser.initialSignatureFileId}");
                        var fileChuKyNhay = JsonConvert.DeserializeObject<FileDto>(await resfileChuKyNhay.Content.ReadAsStringAsync());

                        if (fileChuKyNhay == null || fileChuKyNhay.id == null)
                        {
                            transferObject.status = false;
                            transferObject.messageObject.messageType = MessageType.Error;
                            transferObject.messageObject.message = $"Không tìm thấy cấu hình chữ ký nháy.";
                            return System.Text.Json.JsonSerializer.Serialize(transferObject);
                        }

                        var resDataFileChuKy = await _http.GetAsync($"{Constants.GetBaseUrl()}/File/DownloadDirectBase64/{fileChuKyNhay.path}");
                        if (!resDataFileChuKy.IsSuccessStatusCode)
                            throw new HttpRequestException($"Download failed: {resDataFileChuKy.StatusCode}");

                        var resDataFileChuKyJson = JsonConvert.DeserializeObject<dynamic>(await resDataFileChuKy.Content.ReadAsStringAsync());
                        byte[] fileBytesChuKy = Convert.FromBase64String(resDataFileChuKyJson.data.base64Data.ToString());
                        MemoryStream chuKyNhayStream = new MemoryStream(fileBytesChuKy);

                        if (chuKyNhayStream == null || chuKyNhayStream.Length == 0)
                        {
                            transferObject.status = false;
                            transferObject.messageObject.messageType = MessageType.Error;
                            transferObject.messageObject.message = "Không tìm thấy hoặc file chữ ký không hợp lệ.";
                            return System.Text.Json.JsonSerializer.Serialize(transferObject);
                        }
                        string maChucDanh = currentUser.userRoleCode;
                        var kyNhaySetting = lstVaiTroSettings.FirstOrDefault(s => s.maChucDanh == maChucDanh);
                        var signaturePositions = PdfSignatureFinder.FindAllInitialSignaturePositionsFromStreamPdf(pages, SignatureCnst.phrasesKyNhay);
                        string kyNhayBase64 = Convert.ToBase64String(chuKyNhayStream.ToArray());
                        if (signaturePositions == null || !signaturePositions.Any())
                        {
                            signaturePositions.Add(new SignaturePosition
                            {
                                pageNumber = 0,
                                x = 0,
                                y = 0,
                                width = kyNhaySetting?.kyNhayRong ?? 35,
                                height = kyNhaySetting?.kyNhayCao ?? 20,
                                type = 1
                            });
                        }
                        foreach (var item in signaturePositions)
                        {
                            item.dataSignBase64 = kyNhayBase64;
                            item.id = Guid.NewGuid().ToString();

                            if (userSignSettings != null)
                            {
                                item.width = userSignSettings.knChieuRong ?? 35;
                                item.height = userSignSettings.knChieuCao ?? 20;
                                item.x = item.x + (userSignSettings.knOffsetX ?? 0);
                                item.y = item.y + (userSignSettings.knOffsetY ?? 0);
                            }
                            else
                            {
                                // Áp dụng offset từ cấu hình ký nháy
                                if (item.x > 0)
                                    item.x = item.x + (kyNhaySetting?.toaDoKyNhayX ?? 0);
                                else
                                    item.x = 0;
                                if (item.y > 0)
                                    item.y = item.y + (kyNhaySetting?.toaDoKyNhayY ?? 0);
                                else
                                    item.y = 0;

                                // Áp dụng kích thước từ cấu hình
                                item.width = kyNhaySetting?.kyNhayRong ?? 35;
                                item.height = kyNhaySetting?.kyNhayCao ?? 20;
                            }
                        }

                        pdfNeedSign.signaturePositions.AddRange(signaturePositions);

                    }

                    //3: Đóng bản số;
                    if (pdfSign.types.Any(s => s == 3))
                    {
                        var banSoSetting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.DAU_BAN_SO.ToString());
                        var signaturePosition = PdfSignatureFinder.FindStampAreaAboveFirstLine(pages);
                        if (signaturePosition == null)
                        {
                            signaturePosition = new SignaturePosition
                            {
                                pageNumber = 0,
                                x = 0,
                                y = 0,
                                type = 3
                            };
                        }
                        signaturePosition.dataSignBase64 = (banSoSetting != null && (banSoSetting?.kieuDuLieu ?? 0) == 3) ? banSoSetting.giaTri : "";
                        if (signaturePosition.x > 0)
                            signaturePosition.x = signaturePosition.x + (banSoSetting?.toaDoX ?? 0);
                        else
                            signaturePosition.x = 0;
                        if (signaturePosition.y > 0)
                            signaturePosition.y = signaturePosition.y + (banSoSetting?.toaDoY ?? 0);
                        else
                            signaturePosition.y = 0;
                        signaturePosition.width = banSoSetting?.chieuRong ?? 0;
                        signaturePosition.height = banSoSetting?.chieuCao ?? 0;
                        signaturePosition.id = Guid.NewGuid().ToString();
                        pdfNeedSign.signaturePositions.Add(signaturePosition);
                    }

                    ////3: Đóng dấu khẩn;
                    if (pdfSign.types.Any(s => s == 13 || s == 14 || s == 15))
                    {
                        KeyValuePair<short, string> type = new KeyValuePair<short, string>(0, "");
                        if (pdfSign.types.Any(s => s == 13))
                            type = new KeyValuePair<short, string>(13, VaiTroKyEnum.DAU_KHAN.ToString());
                        else if (pdfSign.types.Any(s => s == 14))
                            type = new KeyValuePair<short, string>(14, VaiTroKyEnum.DAU_THUONG_KHAN.ToString());
                        else if (pdfSign.types.Any(s => s == 15))
                            type = new KeyValuePair<short, string>(15, VaiTroKyEnum.DAU_HOA_TOC.ToString());
                        List<TypeAreaModel> typeAreaKeyWords = new List<TypeAreaModel>();
                        typeAreaKeyWords.Add(new TypeAreaModel
                        {
                            type = type.Key,
                            phraseWordArrays = new List<string[]>
                            {
                                new[] { "Số:" },
                                new[] { "Số :" }
                            }
                        }); // Số văn bản
                        var signaturePositions = new List<SignaturePosition>();
                        SignaturePosition signaturePosition = null;
                        if (typeAreaKeyWords.Any())
                            signaturePositions = PdfSignatureFinder.FindSoAndNgayPositions(pages, typeAreaKeyWords);
                        if (signaturePositions.Any())
                        {
                            signaturePosition = signaturePositions.FirstOrDefault();
                        }
                        else
                        {
                            //Position mặc định nếu không tìm thấy vị trí
                            signaturePosition = new SignaturePosition()
                            {
                                pageNumber = 1,
                                x = 20,
                                y = 60,
                                type = 13
                            };
                        }
                        var dauKhanSetting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == type.Value);
                        signaturePosition.dataSignBase64 = (dauKhanSetting != null && (dauKhanSetting?.kieuDuLieu ?? 0) == 3) ? dauKhanSetting.giaTri : "";
                        if (!string.IsNullOrEmpty(signaturePosition.dataSignBase64) && pdfSign.types.Any(s => s == 15))
                            signaturePosition.dataSignBase64 = PdfSignatureFinder.RotateImageBase64(signaturePosition.dataSignBase64, -45);
                        if (signaturePosition.x > 0)
                            signaturePosition.x = signaturePosition.x + (dauKhanSetting?.toaDoX ?? 0);
                        else
                            signaturePosition.x = 0;
                        if (signaturePosition.y > 0)
                            signaturePosition.y = signaturePosition.y + (dauKhanSetting?.toaDoY ?? 0);
                        else
                            signaturePosition.y = 0;
                        signaturePosition.width = dauKhanSetting?.chieuRong ?? 0;
                        signaturePosition.height = dauKhanSetting?.chieuCao ?? 0;
                        signaturePosition.id = Guid.NewGuid().ToString();
                        pdfNeedSign.signaturePositions.Add(signaturePosition);
                    }
                    /// 4: Đóng dấu mật
                    /// 5: Đóng dấu tối mật
                    /// 6: Đóng dấu tuyệt mật
                    /// 9: Số văn bản
                    /// 10: Ngày văn bản
                    /// 11: Tháng văn 
                    /// 12: Năm văn bản
                    if (pdfSign.types.Any(s => s == 3 || s == 4 || s == 5 || s == 6 || s == 7 || s == 8 || s == 9 || s == 10 || s == 11 || s == 12))
                    {
                        List<TypeAreaModel> typeAreaKeyWords = new List<TypeAreaModel>();
                        List<SignaturePosition> ngayThangNamPositions = new List<SignaturePosition>();
                        List<TextToImagePosition> textToPositions = new List<TextToImagePosition>();
                        //Nếu không có idSoPhieu thì hệ thống sẽ tìm ngày và số văn bản theo từ khóa
                        if (string.IsNullOrEmpty(pdfSign.idSoPhieu))
                        {
                            if (pdfSign.types.Any(s => s == 9))
                                typeAreaKeyWords.Add(new TypeAreaModel
                                {
                                    type = 9,
                                    phraseWordArrays = new List<string[]>
                            {
                                new[] { "Số:" },
                                new[] { "Số :" }
                            }
                                }); // Số văn bản
                            if (pdfSign.types.Any(s => s == 10))
                            {
                                typeAreaKeyWords.Add(new TypeAreaModel
                                {
                                    type = 10,
                                    phraseWordArrays = new List<string[]>() { new string[] { "ngày" } }
                                }); // Ngày văn bản
                            }
                            if (pdfSign.types.Any(s => s == 11))
                            {
                                typeAreaKeyWords.Add(new TypeAreaModel
                                {
                                    type = 11,
                                    phraseWordArrays = new List<string[]>() { new string[] { "tháng" } }
                                }); //tháng
                            }
                            if (pdfSign.types.Any(s => s == 12))
                            {
                                typeAreaKeyWords.Add(new TypeAreaModel
                                {
                                    type = 12,
                                    phraseWordArrays = new List<string[]>() { new string[] { "năm" } }
                                }); //năm
                            }
                        }
                        else
                        {

                            //Logic lấy từ lưu tọa cho số và ngày từ cho số
                            //var (positions, sophieu) = await _pdfSignService.LayThongTinToaDoPhieu(pdfSign.idSoPhieu);
                            //ngayThangNamPositions = positions;
                            //pdfSign.soVanBan = sophieu;
                        }

                        if (pdfSign.types.Any(s => s == 4))
                            typeAreaKeyWords.Add(new TypeAreaModel
                            {
                                type = 4,
                                phraseWordArrays = new List<string[]>() { new string[] { "kính", "gửi" } }
                            }); // Dấu mật
                        if (pdfSign.types.Any(s => s == 5))
                            typeAreaKeyWords.Add(new TypeAreaModel
                            {
                                type = 5,
                                phraseWordArrays = new List<string[]>() { new string[] { "kính", "gửi" } }
                            }); // Dấu tối mật
                        if (pdfSign.types.Any(s => s == 6))
                            typeAreaKeyWords.Add(new TypeAreaModel
                            {
                                type = 6,
                                phraseWordArrays = new List<string[]>() { new string[] { "kính", "gửi" } }
                            }); // Dấu tuyệt mật
                        var signaturePositions = new List<SignaturePosition>();

                        if (typeAreaKeyWords.Any())
                            signaturePositions = PdfSignatureFinder.FindSoAndNgayPositions(new List<UglyToad.PdfPig.Content.Page> { pages.FirstOrDefault() }, typeAreaKeyWords);


                        //Nếu lấy được số và ngày văn bản thì sẽ thêm vào danh sách vị trí ký
                        //Phục vụ việc lấy tọa đô ký số văn bản và ngày tháng năm văn bản lưu luôn vào file
                        if (!string.IsNullOrEmpty(pdfSign.idSoPhieu) && ngayThangNamPositions.Any())
                        {
                            foreach (var item in ngayThangNamPositions)
                            {
                                if (item.type == 9)
                                {
                                    TextToImagePosition positionInDb = null; if (dataPosition != null) { positionInDb = dataPosition.FirstOrDefault(p => p.type == 9); }
                                    var setting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.SO_VAN_BAN.ToString());
                                    var textValue = pdfSign.soVanBan ?? "";

                                    // Tạo ảnh base64 từ text
                                    var textImageBase64 = PdfSignatureFinder.ConvertTextToImageBase64(
                                        textValue,
                                        fontSize: (int)(item.fontSize > 0 ? item.fontSize : 16),
                                        fontFamily: "Times New Roman",
                                        color: "#000000",
                                        isBold: false
                                    );

                                    item.x += ((dataPosition == null || pdfSign.hasPositionInDB != true ? setting?.toaDoX - 55 : positionInDb?.x - 55) ?? 0);
                                    item.y += ((dataPosition == null || pdfSign.hasPositionInDB != true ? setting?.toaDoY - 55 : positionInDb?.x - 20) ?? 0);
                                    item.width = setting?.chieuRong + 100 ?? 180;
                                    item.height = setting?.chieuCao + 5 ?? 30;
                                    item.dataSignBase64 = textImageBase64;
                                    item.textView = pdfSign.soVanBan;
                                }
                                else if (item.type == 10)
                                {
                                    var setting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.NGAY_VAN_BAN.ToString());
                                    var textValue = pdfSign.ngayVanBan?.Day.ToString("00") ?? "";

                                    var textImageBase64 = PdfSignatureFinder.ConvertTextToImageBase64(
                                        textValue,
                                        fontSize: (int)(item.fontSize > 0 ? item.fontSize : 16),
                                        fontFamily: "Times New Roman",
                                        color: "#000000",
                                        isBold: false
                                    );

                                    item.x += (setting?.toaDoX - 55 ?? 0);
                                    item.y += (setting?.toaDoY - 20 ?? 0);
                                    item.width = setting?.chieuRong + 100 ?? 180;
                                    item.height = setting?.chieuCao + 5 ?? 30;
                                    item.dataSignBase64 = textImageBase64;
                                    item.textView = pdfSign.ngayVanBan?.Day.ToString("00") ?? "";
                                }
                                else if (item.type == 11)
                                {
                                    var setting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.THANG_VAN_BAN.ToString());
                                    var textValue = pdfSign.ngayVanBan?.Month.ToString("00") ?? "";

                                    var textImageBase64 = PdfSignatureFinder.ConvertTextToImageBase64(
                                        textValue,
                                        fontSize: (int)(item.fontSize > 0 ? item.fontSize : 16),
                                        fontFamily: "Times New Roman",
                                        color: "#000000",
                                        isBold: false
                                    );

                                    item.x += (setting?.toaDoX - 55 ?? 0);
                                    item.y += (setting?.toaDoY - 20 ?? 0);
                                    item.width = setting?.chieuRong + 100 ?? 180;
                                    item.height = setting?.chieuCao + 5 ?? 30;
                                    item.dataSignBase64 = textImageBase64;
                                    item.textView = pdfSign.ngayVanBan?.Month.ToString("00") ?? "";
                                }
                                else if (item.type == 12)
                                {
                                    var setting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.NAM_VAN_BAN.ToString());
                                    var textValue = pdfSign.ngayVanBan?.Year.ToString() ?? "";

                                    var textImageBase64 = PdfSignatureFinder.ConvertTextToImageBase64(
                                        textValue,
                                        fontSize: (int)(item.fontSize > 0 ? item.fontSize : 16),
                                        fontFamily: "Times New Roman",
                                        color: "#000000",
                                        isBold: false
                                    );

                                    item.x += (setting?.toaDoX - 55 ?? 0);
                                    item.y += (setting?.toaDoY - 20 ?? 0);
                                    item.width = setting?.chieuRong + 100 ?? 180;
                                    item.width = setting?.chieuRong + 5 ?? 30;
                                    item.dataSignBase64 = textImageBase64;
                                    item.textView = pdfSign.ngayVanBan?.Year.ToString("00") ?? "";
                                }
                            }
                        }

                        //TextToImagePosition phục vụ cho việc lấy số và ngày văn bản
                        //Lấy tọa độ vùng ký số văn bản và ngày tháng năm văn bản
                        foreach (var item in signaturePositions)
                        {
                            item.id = Guid.NewGuid().ToString();
                            if (item.type == 4)
                            {
                                var dauMatSetting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.DAU_MAT.ToString());
                                item.x = item.x + (dauMatSetting?.toaDoX ?? 0);
                                item.y = item.y + (dauMatSetting?.toaDoY ?? 0);
                                item.width = dauMatSetting?.chieuRong ?? 0;
                                item.height = dauMatSetting?.chieuCao ?? 0;
                                item.dataSignBase64 = (dauMatSetting?.giaTri ?? ""); // Lấy dấu mật
                            }
                            else if (item.type == 5)
                            {
                                var dauToiMatSetting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.DAU_TOI_MAT.ToString());
                                item.x = item.x + (dauToiMatSetting?.toaDoX ?? 0);
                                item.y = item.y + (dauToiMatSetting?.toaDoY ?? 0);
                                item.width = dauToiMatSetting?.chieuRong ?? 0;
                                item.height = dauToiMatSetting?.chieuCao ?? 0;
                                item.dataSignBase64 = (dauToiMatSetting?.giaTri ?? ""); // Lấy số tối mật
                            }
                            else if (item.type == 6)
                            {
                                var dauTuyetMatSetting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.DAU_TUYET_MAT.ToString());
                                item.x = item.x + (dauTuyetMatSetting?.toaDoX ?? 0);
                                item.y = item.y + (dauTuyetMatSetting?.toaDoY ?? 0);
                                item.width = dauTuyetMatSetting?.chieuRong ?? 0;
                                item.height = dauTuyetMatSetting?.chieuCao ?? 0;
                                item.dataSignBase64 = (dauTuyetMatSetting?.giaTri ?? ""); // Lấy số tuyệt mật
                            }
                            else if (item.type == 9)
                            {
                                TextToImagePosition positionInDb = null; if (dataPosition != null) { positionInDb = dataPosition.FirstOrDefault(p => p.type == 9); }
                                var setting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.SO_VAN_BAN.ToString());
                                var textValue = pdfSign.soVanBan ?? "";

                                // Tạo ảnh base64 từ text
                                var textImageBase64 = PdfSignatureFinder.ConvertTextToImageBase64(
                                    textValue,
                                    fontSize: (int)(item.fontSize > 0 ? item.fontSize : 16),
                                    fontFamily: "Times New Roman",
                                    isBold: false

                                );

                                item.x = ((dataPosition == null || pdfSign.hasPositionInDB != true ? setting?.toaDoX - 55 : positionInDb?.x - 55) ?? 0);
                                item.y = ((dataPosition == null || pdfSign.hasPositionInDB != true ? setting?.toaDoY - 20 : positionInDb?.y - 20) ?? 0);
                                item.width = setting?.chieuRong + 100 ?? 180;
                                item.height = setting?.chieuCao + 5 ?? 30;
                                item.dataSignBase64 = textImageBase64;
                                item.textView = pdfSign.soVanBan;

                            }
                            else if (item.type == 10)
                            {
                                TextToImagePosition positionInDb = null; if (dataPosition != null) { positionInDb = dataPosition.FirstOrDefault(p => p.type == 10); }
                                var setting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.NGAY_VAN_BAN.ToString());
                                var textValue = pdfSign.ngayVanBan?.Day.ToString("00") ?? "";

                                var textImageBase64 = PdfSignatureFinder.ConvertTextToImageBase64(
                                    textValue,
                                    fontSize: (int)(item.fontSize > 0 ? item.fontSize : 16),
                                    fontFamily: "Times New Roman",
                                    color: "#000000",
                                    isBold: false
                                );

                                item.x = ((dataPosition == null || pdfSign.hasPositionInDB != true ? setting?.toaDoX - 55 : positionInDb?.x - 55) ?? 0);
                                item.y = ((dataPosition == null || pdfSign.hasPositionInDB != true ? setting?.toaDoY - 20 : positionInDb?.y - 19) ?? 0);
                                item.width = setting?.chieuRong + 100 ?? 180;
                                item.height = setting?.chieuCao + 5 ?? 30;
                                item.dataSignBase64 = textImageBase64;
                                item.textView = pdfSign.ngayVanBan?.Day.ToString("00") ?? "";

                            }
                            else if (item.type == 11)
                            {
                                TextToImagePosition positionInDb = null; if (dataPosition != null) { positionInDb = dataPosition.FirstOrDefault(p => p.type == 11); }
                                var setting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.THANG_VAN_BAN.ToString());
                                var textValue = pdfSign.ngayVanBan?.Month.ToString("00") ?? "";

                                var textImageBase64 = PdfSignatureFinder.ConvertTextToImageBase64(
                                    textValue,
                                    fontSize: (int)(item.fontSize > 0 ? item.fontSize : 16),
                                    fontFamily: "Times New Roman",
                                    color: "#000000",
                                    isBold: false
                                );

                                item.x = ((dataPosition == null || pdfSign.hasPositionInDB != true ? setting?.toaDoX - 55 : positionInDb?.x - 55) ?? 0);
                                item.y = ((dataPosition == null || pdfSign.hasPositionInDB != true ? setting?.toaDoY - 20 : positionInDb?.y - 19) ?? 0);
                                item.width = setting?.chieuRong + 100 ?? 180;
                                item.height = setting?.chieuCao + 5 ?? 30;
                                item.dataSignBase64 = textImageBase64;
                                item.textView = pdfSign.ngayVanBan?.Month.ToString("00") ?? "";
                            }
                            else if (item.type == 12)
                            {
                                TextToImagePosition positionInDb = null; if (dataPosition != null) { positionInDb = dataPosition.FirstOrDefault(p => p.type == 12); }
                                var setting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.NAM_VAN_BAN.ToString());
                                var textValue = pdfSign.ngayVanBan?.Year.ToString() ?? "";

                                var textImageBase64 = PdfSignatureFinder.ConvertTextToImageBase64(
                                    textValue,
                                    fontSize: (int)(item.fontSize > 0 ? item.fontSize : 16),
                                    fontFamily: "Times New Roman",
                                    color: "#000000",
                                    isBold: false
                                );

                                item.x = ((dataPosition == null || pdfSign.hasPositionInDB != true ? setting?.toaDoX - 55 : positionInDb?.x - 55) ?? 0);
                                item.y = ((dataPosition == null || pdfSign.hasPositionInDB != true ? setting?.toaDoY - 20 : positionInDb?.y - 19) ?? 0);
                                item.width = setting?.chieuRong + 100 ?? 180;
                                item.height = setting?.chieuCao + 5 ?? 30;
                                item.dataSignBase64 = textImageBase64;
                                item.textView = pdfSign.ngayVanBan?.Year.ToString("00") ?? "";
                            }
                        }

                        // Đảm bảo type 4, 5, 6 được thêm vào nếu có trong types nhưng không tìm thấy trong signaturePositions
                        if (pdfSign.types.Any(s => s == 4 || s == 5 || s == 6))
                        {
                            // Kiểm tra xem type 4, 5, 6 đã có trong signaturePositions chưa
                            if (pdfSign.types.Any(s => s == 4) && !signaturePositions.Any(p => p.type == 4))
                            {
                                var dauMatSetting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.DAU_MAT.ToString());
                                var item = new SignaturePosition
                                {
                                    id = Guid.NewGuid().ToString(),
                                    pageNumber = 0,
                                    type = 4,
                                    x = 0,
                                    y = 0,
                                    width = dauMatSetting?.chieuRong ?? 0,
                                    height = dauMatSetting?.chieuCao ?? 0,
                                    dataSignBase64 = dauMatSetting?.giaTri ?? ""
                                };
                                signaturePositions.Add(item);
                            }
                            if (pdfSign.types.Any(s => s == 5) && !signaturePositions.Any(p => p.type == 5))
                            {
                                var dauToiMatSetting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.DAU_TOI_MAT.ToString());
                                var item = new SignaturePosition
                                {
                                    id = Guid.NewGuid().ToString(),
                                    pageNumber = 0,
                                    type = 5,
                                    x = 0,
                                    y = 0,
                                    width = dauToiMatSetting?.chieuRong ?? 0,
                                    height = dauToiMatSetting?.chieuCao ?? 0,
                                    dataSignBase64 = dauToiMatSetting?.giaTri ?? ""
                                };
                                signaturePositions.Add(item);
                            }
                            if (pdfSign.types.Any(s => s == 6) && !signaturePositions.Any(p => p.type == 6))
                            {
                                var dauTuyetMatSetting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.DAU_TUYET_MAT.ToString());
                                var item = new SignaturePosition
                                {
                                    id = Guid.NewGuid().ToString(),
                                    pageNumber = 0,
                                    type = 6,
                                    x = 0,
                                    y = 0,
                                    width = dauTuyetMatSetting?.chieuRong ?? 0,
                                    height = dauTuyetMatSetting?.chieuCao ?? 0,
                                    dataSignBase64 = dauTuyetMatSetting?.giaTri ?? ""
                                };
                                signaturePositions.Add(item);
                            }
                        }

                        if(pdfSign.hasPositionInDB == true)
                        {
                            if (pdfSign.types.Any(s => s == 9))
                            {
                                var item = new SignaturePosition();
                                TextToImagePosition positionInDb = null; if (dataPosition != null) { positionInDb = dataPosition.FirstOrDefault(p => p.type == 9); }
                                var setting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.SO_VAN_BAN.ToString());
                                var textValue = pdfSign.soVanBan ?? "";

                                // Tạo ảnh base64 từ text
                                var textImageBase64 = PdfSignatureFinder.ConvertTextToImageBase64(
                                    textValue,
                                    fontSize: (int)(item.fontSize > 0 ? item.fontSize : 16),
                                    fontFamily: "Times New Roman",
                                    isBold: false

                                );

                                item.id = Guid.NewGuid().ToString();
                                item.pageNumber = 1;
                                item.type = 9;
                                item.x = ((dataPosition == null || pdfSign.hasPositionInDB != true ? setting?.toaDoX - 55 : positionInDb?.x - 55) ?? 0);
                                item.y = ((dataPosition == null || pdfSign.hasPositionInDB != true ? setting?.toaDoY - 20 : positionInDb?.y - 19) ?? 0);
                                item.width = setting?.chieuRong + 100 ?? 180;
                                item.height = setting?.chieuCao + 5 ?? 30;
                                item.dataSignBase64 = textImageBase64;
                                item.textView = pdfSign.soVanBan;
                                item.fontSize = item.fontSize;

                                signaturePositions.Add(item);
                            }
                            if (pdfSign.types.Any(s => s == 10))
                            {
                                var item = new SignaturePosition();
                                TextToImagePosition positionInDb = null; if (dataPosition != null) { positionInDb = dataPosition.FirstOrDefault(p => p.type == 10); }
                                var setting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.NGAY_VAN_BAN.ToString());
                                var textValue = pdfSign.ngayVanBan?.Day.ToString("00") ?? "";

                                var textImageBase64 = PdfSignatureFinder.ConvertTextToImageBase64(
                                    textValue,
                                    fontSize: (int)(item.fontSize > 0 ? item.fontSize : 16),
                                    fontFamily: "Times New Roman",
                                    color: "#000000",
                                    isBold: false
                                );
                                item.id = Guid.NewGuid().ToString();
                                item.pageNumber = 1;
                                item.type = 10;
                                item.x = ((dataPosition == null || pdfSign.hasPositionInDB != true ? setting?.toaDoX - 55 : positionInDb?.x - 55) ?? 0);
                                item.y = ((dataPosition == null || pdfSign.hasPositionInDB != true ? setting?.toaDoY - 20 : positionInDb?.y - 19) ?? 0);
                                item.width = setting?.chieuRong + 100 ?? 180;
                                item.height = setting?.chieuCao + 5 ?? 30;
                                item.dataSignBase64 = textImageBase64;
                                item.textView = pdfSign.ngayVanBan?.Day.ToString("00") ?? "";
                                item.fontSize = item.fontSize;

                                signaturePositions.Add(item);
                            }

                            if (pdfSign.types.Any(s => s == 11))
                            {
                                var item = new SignaturePosition();
                                TextToImagePosition positionInDb = null; if (dataPosition != null) { positionInDb = dataPosition.FirstOrDefault(p => p.type == 11); }
                                var setting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.THANG_VAN_BAN.ToString());
                                var textValue = pdfSign.ngayVanBan?.Month.ToString("00") ?? "";

                                var textImageBase64 = PdfSignatureFinder.ConvertTextToImageBase64(
                                    textValue,
                                    fontSize: (int)(item.fontSize > 0 ? item.fontSize : 16),
                                    fontFamily: "Times New Roman",
                                    color: "#000000",
                                    isBold: false
                                );
                                item.id = Guid.NewGuid().ToString();
                                item.pageNumber = 1;
                                item.type = 11;
                                item.x = ((dataPosition == null || pdfSign.hasPositionInDB != true ? setting?.toaDoX - 55 : positionInDb?.x - 55) ?? 0);
                                item.y = ((dataPosition == null || pdfSign.hasPositionInDB != true ? setting?.toaDoY - 20 : positionInDb?.y - 19) ?? 0);
                                item.width = setting?.chieuRong + 100 ?? 180;
                                item.height = setting?.chieuCao + 5 ?? 30;
                                item.dataSignBase64 = textImageBase64;
                                item.textView = pdfSign.ngayVanBan?.Month.ToString("00") ?? "";
                                item.fontSize = item.fontSize;

                                signaturePositions.Add(item);
                            }

                            if (pdfSign.types.Any(s => s == 12))
                            {
                                var item = new SignaturePosition();
                                TextToImagePosition positionInDb = null; if (dataPosition != null) { positionInDb = dataPosition.FirstOrDefault(p => p.type == 12); }
                                var setting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.NAM_VAN_BAN.ToString());
                                var textValue = pdfSign.ngayVanBan?.Year.ToString() ?? "";

                                var textImageBase64 = PdfSignatureFinder.ConvertTextToImageBase64(
                                    textValue,
                                    fontSize: (int)(item.fontSize > 0 ? item.fontSize : 16),
                                    fontFamily: "Times New Roman",
                                    color: "#000000",
                                    isBold: false
                                );
                                item.id = Guid.NewGuid().ToString();
                                item.pageNumber = 1;
                                item.type = 12;
                                item.x = ((dataPosition == null || pdfSign.hasPositionInDB != true ? setting?.toaDoX - 55 : positionInDb?.x - 55) ?? 0);
                                item.y = ((dataPosition == null || pdfSign.hasPositionInDB != true ? setting?.toaDoY - 20 : positionInDb?.y - 19) ?? 0);
                                item.width = setting?.chieuRong + 100 ?? 180;
                                item.height = setting?.chieuCao + 5 ?? 30;
                                item.dataSignBase64 = textImageBase64;
                                item.textView = pdfSign.ngayVanBan?.Year.ToString("00") ?? "";
                                item.fontSize = item.fontSize;

                                signaturePositions.Add(item);
                            }
                        }

                        //Lấy ố và ngày trước khi ký
                        if (pdfSign.allowAutoBindSoVaNgay && textToPositions.Count > 0)
                        {
                            using var output = PdfSignatureFinder.InsertNumberAndDate(ms, textToPositions);
                            pdfNeedSign.dataSignBase64 = Convert.ToBase64String(output.ToArray());
                        }
                        //Thêm các vị trí ký vào danh sách
                        pdfNeedSign.signaturePositions.AddRange(signaturePositions);
                    }

                    //16: Đóng dấu tên người ký
                    if (pdfSign.types.Any(s => s == 16))
                    {
                        var tenNguoiKySetting = lstVaiTroSettings.FirstOrDefault(s => s.vaiTro == VaiTroKyEnum.DAU_TEN_NGUOI_KY.ToString());
                        if (tenNguoiKySetting != null && !string.IsNullOrEmpty(pdfSign.tenNguoiKy))
                        {
                            // Tìm vị trí chữ ký để đặt tên bên dưới
                            var kyChinhPosition = pdfNeedSign.signaturePositions.FirstOrDefault(p => p.type == 2);
                            
                            SignaturePosition titleTextPosition = null;
                            var resVaiTroKCSettings = await _http.GetAsync($"{Constants.GetBaseUrl()}/PdfSignature/GetSignatureSettings");
                            var contentKC = new StringContent(JsonConvert.SerializeObject(new List<string> { VaiTroKyEnum.KY_CHINH.ToString() }), Encoding.UTF8, "application/json");
                            var resKCSettings = await _http.PostAsync($"{Constants.GetBaseUrl()}/PdfSignature/GetSignatureSettings", contentKC);
                            var lstChucDanhSettings = JsonConvert.DeserializeObject<List<SignatureSettingDto>>(await resKCSettings.Content.ReadAsStringAsync());
                            var phraseWordArrays = lstChucDanhSettings.Select(s => s.chucDanh).ToList();
                            
                            if (phraseWordArrays.Any())
                            {
                                var searchResult = PdfSignatureFinder.FindSignaturePositionsFromStreamPdf(pages, phraseWordArrays, false);
                                if (searchResult.status == 1)
                                {
                                    titleTextPosition = searchResult;
                                    // Nếu chưa có vị trí ký chính (Type 2) thì dùng vị trí text tìm được làm chuẩn
                                    if (kyChinhPosition == null)
                                    {
                                        kyChinhPosition = searchResult;
                                    }
                                }
                            }

                            if (kyChinhPosition != null)
                            {
                                // Chuyển đổi text tên người ký thành ảnh base64
                                var tenNguoiKyImageBase64 = PdfSignatureFinder.ConvertTextToImageBase64(
                                    pdfSign.tenNguoiKy,
                                    fontSize: 24,
                                    fontFamily: "Times New Roman",
                                    color: "#000000"
                                );

                                double finalWidth = tenNguoiKySetting?.chieuRong ?? 180;
                                double finalHeight = tenNguoiKySetting?.chieuCao ?? 25;
                                try
                                {
                                    var imageBytes = Convert.FromBase64String(tenNguoiKyImageBase64);
                                    using (var image = SixLabors.ImageSharp.Image.Load(imageBytes))
                                    {
                                        double imgWidth = image.Width;
                                        double imgHeight = image.Height;

                                        if (imgHeight > 0)
                                        {
                                            double aspectRatio = imgWidth / imgHeight;

                                            double calculatedWidth = finalHeight * aspectRatio;

                                            if (calculatedWidth > finalWidth)
                                            {
                                                finalHeight = finalWidth / aspectRatio;
                                            }
                                            else
                                            {
                                                finalWidth = calculatedWidth;
                                            }
                                        }
                                    }
                                }
                                catch
                                {
                                    // Nếu có lỗi khi load ảnh, giữ nguyên kích thước config mặc định
                                }
                                double nameX = 0;
                                
                                double titleCenterX = 0;
                                if (titleTextPosition != null && titleTextPosition.width > 0)
                                {
                                    titleCenterX = titleTextPosition.x + (titleTextPosition.width / 2);
                                }
                                else
                                {
                                    titleCenterX = kyChinhPosition.x + (kyChinhPosition.width / 2);
                                }

                                nameX = titleCenterX - (finalWidth / 2);

                                var tenNguoiKyPosition = new SignaturePosition
                                {
                                    id = Guid.NewGuid().ToString(),
                                    pageNumber = kyChinhPosition.pageNumber,
                                    x = nameX + (tenNguoiKySetting?.toaDoX ?? 0), // Offset X lúc này chỉ để tinh chỉnh nhỏ
                                    y = kyChinhPosition.y + (tenNguoiKySetting?.toaDoY ?? 0), // Y vẫn giữ theo ảnh chữ ký để nằm dưới
                                    width = finalWidth,
                                    height = finalHeight,
                                    type = 16,
                                    dataSignBase64 = tenNguoiKyImageBase64, // Ảnh base64 của tên người ký
                                    fontSize = 24 
                                };
                                pdfNeedSign.signaturePositions.Add(tenNguoiKyPosition);
                            }
                        }
                    }
                    #endregion

                    processedPdfFiles.Add(pdfNeedSign);
                    document.Dispose();
                    ms.Dispose();
                }
                #endregion

                transferObject.data = processedPdfFiles;
                return System.Text.Json.JsonSerializer.Serialize(transferObject);
            }
            catch (Exception ex)
            {
                return ex.ToString();
            }

        }

        private async Task<byte[]> DownloadAndDecryptAsync(string path)
        {
            try
            {
                var resp = await _http.GetAsync($"{Constants.GetBaseUrl()}/File/DownloadDirectBase64/{path}");
                if (!resp.IsSuccessStatusCode)
                    throw new HttpRequestException($"Download failed: {resp.StatusCode}");

                var resFile = JsonConvert.DeserializeObject<dynamic>(await resp.Content.ReadAsStringAsync());

                var payload = new[] { new { fileName = resFile.data.fileName, fileContent = resFile.data.base64Data } };
                var content = new StringContent(JsonConvert.SerializeObject(payload), Encoding.UTF8, "application/json");

                var decryptResp = await _mps.PostAsync($"{Constants.GetMpsSignUrl()}/decrypt", content);
                if (!decryptResp.IsSuccessStatusCode)
                {
                    var err = await decryptResp.Content.ReadAsStringAsync();
                    throw new HttpRequestException($"Decrypt failed: {decryptResp.StatusCode} - {err}");
                }

                var result = JsonConvert.DeserializeObject<dynamic>(await decryptResp.Content.ReadAsStringAsync());
                var fileContent = result?.result?[0]?.fileContent?.ToString();

                if (string.IsNullOrEmpty(fileContent))
                    throw new InvalidOperationException("No fileContent in decrypt response");

                return Convert.FromBase64String(fileContent);
            }
            catch (Exception ex)
            {
                throw new InvalidOperationException($"Download error: {ex.Message}", ex);
            }
        }
    }
}
