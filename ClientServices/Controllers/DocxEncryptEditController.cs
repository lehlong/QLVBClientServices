using ClientServices.Models;
using ClientServices.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Win32;
using Newtonsoft.Json;
using System.Diagnostics;
using System.Net.Http.Headers;
using System.Runtime.InteropServices;
using System.Text;

namespace ClientServices.Controllers
{
    [ApiController]
    public class DocxEncryptEditController : ControllerBase
    {
        private readonly HttpClient _http;
        private readonly HttpClient _mps;
        private readonly IConfiguration _configuration;

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        private const int SW_RESTORE = 9;
        public DocxEncryptEditController(IConfiguration configuration)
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

        [HttpPost("DocxEncryptEdit")]
        public async Task<IActionResult> DocxEncryptEdit(FileBase64Request request)
        {
            if (string.IsNullOrEmpty(request.FilePath))
                return BadRequest("Không tìm thấy đường dẫn file!");
            if (string.IsNullOrEmpty(request.UserName))
                return BadRequest("Không nhận được tham số Username!");

            var authHeader = Request.Headers.Authorization;
            if (!string.IsNullOrEmpty(authHeader))
            {
                var parts = authHeader.ToString().Split(' ');
                if (parts.Length == 2)
                {
                    _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue(parts[0], parts[1]);
                }
            }

            var isOnlyOffice = _configuration.GetSection("IsInstallOnlyOffice").Value == "true";

            try
            {
                var decryptFolder = Path.Combine(Directory.GetCurrentDirectory(), "DecryptedFiles", request.UserName);
                var tempFolder = Path.Combine(Directory.GetCurrentDirectory(), "TempEditDocx");
                Directory.CreateDirectory(tempFolder);

                var baseFileName = Path.GetFileNameWithoutExtension(request.FilePath);
                var existingFile = Directory.Exists(decryptFolder)
                    ? Directory.GetFiles(decryptFolder, $"{baseFileName}.*").FirstOrDefault()
                    : null;

                byte[] bytes;
                string ext;

                if (existingFile != null)
                {
                    bytes = System.IO.File.ReadAllBytes(existingFile);
                    ext = Path.GetExtension(existingFile).TrimStart('.').ToLower();
                }
                else
                {
                    bytes = await DownloadAndDecryptAsync(request.FilePath, request.FileName);
                    ext = Constants.GetFileExtension(bytes).ToLower();
                    SaveDecryptedFile(bytes, request.FilePath, ext, request.UserName);
                }

                if (ext == "pdf")
                {
                    return StatusCode(500, new { error = "Không thể chỉnh sửa file PDF" });
                }

                var fileName = $"{baseFileName}.{ext}";
                var tempPath = Path.Combine(tempFolder, fileName);
                await System.IO.File.WriteAllBytesAsync(tempPath, bytes);

                if (isOnlyOffice)
                {
                    var url = $"http://localhost:5678/TempEditDocx/{fileName}";
                    return Ok(new { url, isInstallOnlyOffice = true });
                }

                var officeInfo = DetectInstalledOffice(ext);
                if (officeInfo == null)
                    OpenWithDefaultApplication(tempPath);
                else
                {
                    //var process = OpenWithOffice(tempPath, officeInfo);
                    //await WaitForProcessAndFileAccessAsync(process, tempPath);
                    await OpenWordAndWaitAsync(tempPath);
                }

                if (!System.IO.File.Exists(tempPath))
                    return StatusCode(500, new { error = "File đã bị xóa trong quá trình chỉnh sửa" });

                var fileInfo = new FileInfo(tempPath);
                if (fileInfo.Length == 0)
                    return StatusCode(500, new { error = "File rỗng sau khi chỉnh sửa" });

                var editedBytes = await System.IO.File.ReadAllBytesAsync(tempPath);
                var base64Edited = Convert.ToBase64String(editedBytes);

                try { System.IO.File.Delete(tempPath); } catch { }

                return Ok(new { base64File = base64Edited, isInstallOnlyOffice = false });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { error = "Lỗi khi mở hoặc đọc file", details = ex.Message });
            }
        }

        private void SaveDecryptedFile(byte[] bytes, string path, string ext, string userName)
        {
            var folder = Path.Combine(Directory.GetCurrentDirectory(), "DecryptedFiles", userName);
            Directory.CreateDirectory(folder);

            var fileName = $"{Path.GetFileNameWithoutExtension(path)}.{ext}";
            var fullPath = Path.Combine(folder, fileName);

            System.IO.File.WriteAllBytes(fullPath, bytes);
        }

        //private async Task WaitForProcessAndFileAccessAsync(Process process, string filePath)
        //{
        //    var maxWaitTime = TimeSpan.FromMinutes(30);
        //    var startTime = DateTime.Now;

        //    while (!process.HasExited)
        //    {
        //        if (DateTime.Now - startTime > maxWaitTime)
        //            throw new TimeoutException("Quá thời gian chờ người dùng đóng file (30 phút)");
        //        await Task.Delay(1000);
        //    }

        //    await Task.Delay(2000);

        //    var maxRetries = 10;
        //    for (int i = 0; i < maxRetries; i++)
        //    {
        //        try
        //        {
        //            using (var stream = System.IO.File.Open(filePath, FileMode.Open, FileAccess.Read, FileShare.None))
        //            {
        //                break;
        //            }
        //        }
        //        catch (IOException)
        //        {
        //            if (i >= maxRetries - 1)
        //                throw new Exception("File vẫn đang được sử dụng bởi ứng dụng khác");
        //            await Task.Delay(1000);
        //        }
        //    }
        //}

        private Process OpenWordSingleProcess(string filePath)
        {
            return Process.Start(new ProcessStartInfo
            {
                FileName = "winword.exe",
                Arguments = $"/w \"{filePath}\"",
                UseShellExecute = true
            });
        }

        private async Task OpenWordAndWaitAsync(string filePath)
        {
            if (!System.IO.File.Exists(filePath))
                throw new Exception("File không tồn tại trước khi mở Word");

            var process = OpenWordSingleProcess(filePath);

            await Task.Delay(800);

            if (process != null)
            {
                try
                {
                    ShowWindow(process.MainWindowHandle, SW_RESTORE);
                    SetForegroundWindow(process.MainWindowHandle);
                }
                catch { }
            }

            await Task.Delay(700);

            await WaitUntilFileIsReleasedAsync(filePath);
        }

        private async Task WaitUntilFileIsReleasedAsync(string filePath)
        {
            var timeout = TimeSpan.FromMinutes(30);
            var startTime = DateTime.Now;

            while (true)
            {
                try
                {
                    using (new FileStream(
                        filePath,
                        FileMode.Open,
                        FileAccess.ReadWrite,
                        FileShare.None))
                    {
                        return;
                    }
                }
                catch (IOException)
                {
                    if (DateTime.Now - startTime > timeout)
                        throw new TimeoutException("Người dùng giữ file Word quá lâu (30 phút)");

                    await Task.Delay(1000);
                }
            }
        }

        private string SaveToTempFolder(byte[] fileBytes, string extension)
        {
            var tempFolder = Path.Combine(Directory.GetCurrentDirectory(), "TempEditDocx");
            Directory.CreateDirectory(tempFolder);
            var fileName = $"{Guid.NewGuid()}.{extension}";
            var fullPath = Path.Combine(tempFolder, fileName);
            System.IO.File.WriteAllBytes(fullPath, fileBytes);
            return $"http://localhost:5678/TempEditDocx/{fileName}";
        }

        private async Task<byte[]> DownloadAndDecryptAsync(string path, string name)
        {
            try
            {
                var resp = await _http.GetAsync($"{Constants.GetBaseUrl()}/File/DownloadDirect/{path}");
                resp.EnsureSuccessStatusCode();
                var bytes = await resp.Content.ReadAsByteArrayAsync();

                var payload = new[] { new { fileName = name, fileContent = Convert.ToBase64String(bytes) } };
                var content = new StringContent(JsonConvert.SerializeObject(payload), Encoding.UTF8, "application/json");

                var decryptResp = await _mps.PostAsync($"{Constants.GetMpsSignUrl()}/decrypt", content);
                decryptResp.EnsureSuccessStatusCode();

                var decryptContent = await decryptResp.Content.ReadAsStringAsync();
                dynamic result = JsonConvert.DeserializeObject<dynamic>(decryptContent);
                var fileContent = result?.result?[0]?.fileContent?.ToString();

                if (string.IsNullOrEmpty(fileContent))
                    throw new Exception("No fileContent in decrypt response");

                return Convert.FromBase64String(fileContent);
            }
            catch (Exception ex)
            {
                throw new Exception("Lỗi tải file và giải mã", ex);
            }
        }

        private OfficeInfo DetectInstalledOffice(string fileExtension)
        {
            try
            {
                var officeVersions = new[]
                {
                    new { Version = "16.0", Name = "Office 2016/2019/2021/365", Year = 2016 },
                    new { Version = "15.0", Name = "Office 2013", Year = 2013 },
                    new { Version = "14.0", Name = "Office 2010", Year = 2010 },
                    new { Version = "12.0", Name = "Office 2007", Year = 2007 },
                    new { Version = "11.0", Name = "Office 2003", Year = 2003 }
                };

                string appName = GetOfficeAppName(fileExtension);
                if (string.IsNullOrEmpty(appName)) return null;

                foreach (var version in officeVersions)
                {
                    var registryPaths = new[]
                    {
                        $@"SOFTWARE\Microsoft\Office\{version.Version}\{appName}\InstallRoot",
                        $@"SOFTWARE\WOW6432Node\Microsoft\Office\{version.Version}\{appName}\InstallRoot"
                    };

                    foreach (var regPath in registryPaths)
                    {
                        try
                        {
                            using (var key = Registry.LocalMachine.OpenSubKey(regPath))
                            {
                                if (key != null)
                                {
                                    var path = key.GetValue("Path") as string;
                                    if (!string.IsNullOrEmpty(path))
                                    {
                                        var exeName = GetOfficeExeName(appName);
                                        var fullPath = Path.Combine(path, exeName);
                                        if (System.IO.File.Exists(fullPath))
                                        {
                                            return new OfficeInfo
                                            {
                                                Version = version.Version,
                                                Name = version.Name,
                                                AppName = appName,
                                                ExecutablePath = fullPath,
                                                Year = version.Year
                                            };
                                        }
                                    }
                                }
                            }
                        }
                        catch { }
                    }
                }

                return TryFindOfficeInDefaultPaths(appName);
            }
            catch
            {
                return null;
            }
        }

        private OfficeInfo TryFindOfficeInDefaultPaths(string appName)
        {
            var exeName = GetOfficeExeName(appName);
            var defaultPaths = new[]
            {
                @"C:\Program Files\Microsoft Office\root\Office16",
                @"C:\Program Files (x86)\Microsoft Office\root\Office16",
                @"C:\Program Files\Microsoft Office\Office16",
                @"C:\Program Files (x86)\Microsoft Office\Office16",
                @"C:\Program Files\Microsoft Office\Office15",
                @"C:\Program Files (x86)\Microsoft Office\Office15",
                @"C:\Program Files\Microsoft Office\Office14",
                @"C:\Program Files (x86)\Microsoft Office\Office14"
            };

            foreach (var path in defaultPaths)
            {
                var fullPath = Path.Combine(path, exeName);
                if (System.IO.File.Exists(fullPath))
                {
                    var versionFolder = Path.GetFileName(path).Replace("Office", "");
                    return new OfficeInfo
                    {
                        Version = $"{versionFolder}.0",
                        Name = GetOfficeName(versionFolder),
                        AppName = appName,
                        ExecutablePath = fullPath,
                        Year = GetOfficeYear(versionFolder)
                    };
                }
            }
            return null;
        }

        private string GetOfficeAppName(string extension) => extension.ToLower() switch
        {
            "doc" or "docx" or "docm" or "dot" or "dotx" or "dotm" => "Word",
            "xls" or "xlsx" or "xlsm" or "xlt" or "xltx" or "xltm" => "Excel",
            "ppt" or "pptx" or "pptm" or "pot" or "potx" or "potm" => "PowerPoint",
            _ => ""
        };

        private string GetOfficeExeName(string appName) => appName switch
        {
            "Word" => "WINWORD.EXE",
            "Excel" => "EXCEL.EXE",
            "PowerPoint" => "POWERPNT.EXE",
            _ => ""
        };

        private string GetOfficeName(string versionNumber) => versionNumber switch
        {
            "16" => "Office 2016/2019/2021/365",
            "15" => "Office 2013",
            "14" => "Office 2010",
            "12" => "Office 2007",
            "11" => "Office 2003",
            _ => $"Office {versionNumber}"
        };

        private int GetOfficeYear(string versionNumber) => versionNumber switch
        {
            "16" => 2016,
            "15" => 2013,
            "14" => 2010,
            "12" => 2007,
            "11" => 2003,
            _ => 0
        };

        private Process OpenWithOffice(string filePath, OfficeInfo officeInfo)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = officeInfo.ExecutablePath,
                Arguments = $"\"{filePath}\"",
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Normal
            };
            return Process.Start(startInfo);
        }

        private void OpenWithDefaultApplication(string filePath)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = filePath,
                UseShellExecute = true,
                WindowStyle = ProcessWindowStyle.Normal
            };
            Process.Start(startInfo);
        }
    }

    public class OfficeInfo
    {
        public string Version { get; set; }
        public string Name { get; set; }
        public string AppName { get; set; }
        public string ExecutablePath { get; set; }
        public int Year { get; set; }
    }
}