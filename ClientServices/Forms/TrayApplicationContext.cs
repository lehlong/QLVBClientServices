using ClientServices.Forms;
using IWshRuntimeLibrary;
using Microsoft.Win32;
using System.Diagnostics;
using System.Net;
using System.Text.Json;
using SystemInformation = ClientServices.Forms.SystemInformation;

public class TrayApplicationContext : ApplicationContext
{
    private NotifyIcon? trayIcon;
    private bool isExiting = false;
    private const string APP_NAME = "QLVB_ClientServices";
    private string appSettingsPath = string.Empty;
    private ToolStripMenuItem? onlyOfficeMenuItem;

    public TrayApplicationContext()
    {
        var exeDirectory = Path.GetDirectoryName(Application.ExecutablePath) ?? AppDomain.CurrentDomain.BaseDirectory;
        appSettingsPath = Path.Combine(exeDirectory, "appsettings.json");

        if (!System.IO.File.Exists(appSettingsPath))
        {
            var fallbackPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "appsettings.json");
            if (System.IO.File.Exists(fallbackPath))
                appSettingsPath = fallbackPath;
            else
                appSettingsPath = string.Empty;
        }

        var onlyOfficeUrl = GetValueAppSetting("OnlyOfficeUrl");
        var isInstallOnlyOffice = GetValueAppSetting("IsInstallOnlyOffice");
        var isOnlyOfficeAlive = IsUrlAlive(onlyOfficeUrl);
        if (isInstallOnlyOffice == "true" && !isOnlyOfficeAlive)
        {
            MessageBox.Show("Không thể kết nối đến OnlyOffice Local!\nĐồng chí vui lòng kiểm tra dịch vụ của OnlyOffice Local có chạy không?\nHoặc chuyển sang chế độ không cài OnlyOffice Local bằng cách bỏ tích cài đặt trong icon dưới góc phải màn hình!",
        "QLVB Client Services", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }

        CreateDesktopShortcut();
        InitializeTrayIcon();
    }

    public static bool IsUrlAlive(string url)
    {
        try
        {
            var request = (HttpWebRequest)WebRequest.Create(url);
            request.Timeout = 3000;
            request.Method = "HEAD";

            using (var response = (HttpWebResponse)request.GetResponse())
            {
                return response.StatusCode == HttpStatusCode.OK;
            }
        }
        catch
        {
            return false;
        }
    }

    private string? GetIconPath()
    {
        try
        {
            var paths = new[]
            {
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "app.ico"),
            Path.Combine(Directory.GetCurrentDirectory(), "Resources", "app.ico")
        };
            foreach (var path in paths)
                if (System.IO.File.Exists(path))
                    return path;
        }
        catch { }
        return null;
    }

    private void CreateDesktopShortcut()
    {
        try
        {
            var exePath = Process.GetCurrentProcess().MainModule?.FileName ?? Application.ExecutablePath;
            var shell = new WshShell();

            // Tạo shortcut trên Desktop
            var desktopPath = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            var desktopShortcutPath = Path.Combine(desktopPath, "QLVB Client Services.lnk");

            if (!System.IO.File.Exists(desktopShortcutPath))
            {
                var shortcut = (IWshShortcut)shell.CreateShortcut(desktopShortcutPath);
                shortcut.TargetPath = exePath;
                shortcut.WorkingDirectory = Path.GetDirectoryName(exePath);
                shortcut.Description = "QLVB Client Services";

                var iconPath = GetIconPath();
                shortcut.IconLocation = iconPath ?? (exePath + ",0");

                shortcut.Save();
            }

            // Tạo shortcut trong Startup folder
            var startupPath = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                @"Microsoft\Windows\Start Menu\Programs\Startup"
            );

            var startupShortcutPath = Path.Combine(startupPath, "QLVB Client Services.lnk");

            if (!System.IO.File.Exists(startupShortcutPath))
            {
                var startupShortcut = (IWshShortcut)shell.CreateShortcut(startupShortcutPath);
                startupShortcut.TargetPath = exePath;
                startupShortcut.WorkingDirectory = Path.GetDirectoryName(exePath);
                startupShortcut.Description = "QLVB Client Services";

                var iconPath = GetIconPath();
                startupShortcut.IconLocation = iconPath ?? (exePath + ",0");

                startupShortcut.Save();
            }
        }
        catch { }
    }

    private void InitializeTrayIcon()
    {
        var contextMenu = new ContextMenuStrip();
        var menuSystemInfo = new ToolStripMenuItem("QLVB Client Services v1.0.0", null, OpenSystemInformation);
        menuSystemInfo.Enabled = false;
        contextMenu.Items.Add(menuSystemInfo);

        contextMenu.Items.Add(new ToolStripSeparator());

        onlyOfficeMenuItem = new ToolStripMenuItem("Sử dụng OnlyOffice Local")
        {
            CheckOnClick = true,
            Checked = GetOnlyOfficeStatus()
        };
        onlyOfficeMenuItem.Click += OnToggleOnlyOffice;

        var clearCacheMenuItem = new ToolStripMenuItem("Xoá bộ nhớ đệm", null, OnClearCache);

        contextMenu.Items.Add(onlyOfficeMenuItem);
        contextMenu.Items.Add(clearCacheMenuItem);
        contextMenu.Items.Add(new ToolStripMenuItem("Cài đặt certificate MPS SIGN và QLDH", null, InstallCertificate));
        contextMenu.Items.Add(new ToolStripMenuItem("Cấu hình domain", null, ConfigDomain));
        contextMenu.Items.Add(new ToolStripSeparator());
        contextMenu.Items.Add(new ToolStripMenuItem("Thông tin hệ thống", null, OpenSystemInformation));
        contextMenu.Items.Add(new ToolStripMenuItem("Cập nhật hệ thống", null, UpdateSystem));
        contextMenu.Items.Add("Thoát", null, OnExit);

        trayIcon = new NotifyIcon()
        {
            Icon = LoadIcon() ?? SystemIcons.Shield,
            ContextMenuStrip = contextMenu,
            Text = "QLVB Client Services",
            Visible = true
        };

        trayIcon.ShowBalloonTip(2000, "QLVB Client Services", "Services khởi động thành công!", ToolTipIcon.Info);
    }

    private void OpenSystemInformation(object? sender, EventArgs e)
    {
        var form = new SystemInformation();
        form.Show();
    }

    private void ConfigDomain(object? sender, EventArgs e)
    {
        var form = new ConfigDomain();
        form.Show();
    }

    private void InstallCertificate(object? sender, EventArgs e)
    {
        try
        {
            var result = MessageBox.Show(
                "Hệ thống sẽ cài đặt certificate MPS SIGN và QLDH.\n\n" +
                "Quá trình này yêu cầu quyền quản trị viên.\n\n" +
                "Đồng chí có muốn tiếp tục?",
                "Xác nhận cài đặt Certificate",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (result != DialogResult.Yes)
                return;

            var baseDir = AppDomain.CurrentDomain.BaseDirectory;
            var certDir = Path.Combine(baseDir, "InstallCertificate");
            var sslBatPath = Path.Combine(certDir, "Install.bat");

            if (!Directory.Exists(certDir))
            {
                MessageBox.Show(
                    "Không tìm thấy thư mục InstallCertificate!",
                    "Lỗi",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                return;
            }

            if (!System.IO.File.Exists(sslBatPath))
            {
                MessageBox.Show(
                    "Không tìm thấy file Install.bat!",
                    "Lỗi",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                return;
            }
            

            // Chạy ssl.bat với quyền admin
            var sslProcess = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = sslBatPath,
                    WorkingDirectory = certDir,
                    UseShellExecute = true,
                    Verb = "runas", // Chạy với quyền admin
                    WindowStyle = ProcessWindowStyle.Normal
                }
            };

            sslProcess.Start();
            sslProcess.WaitForExit();

            if (sslProcess.ExitCode != 0)
            {
                MessageBox.Show(
                    "Lỗi khi chạy Install.bat!\n\n" +
                    $"Exit code: {sslProcess.ExitCode}",
                    "Lỗi",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error
                );
                return;
            }
            
        }
        catch (System.ComponentModel.Win32Exception)
        {
            // User cancelled UAC prompt
            MessageBox.Show(
                "Đồng chí đã hủy yêu cầu quyền quản trị viên!",
                "Thông báo",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning
            );
        }
        catch (Exception ex)
        {
            MessageBox.Show(
                $"Lỗi khi cài đặt certificate:\n{ex.Message}",
                "Lỗi",
                MessageBoxButtons.OK,
                MessageBoxIcon.Error
            );
        }
    }
    private void UpdateSystem(object? sender, EventArgs e)
    {
        try
        {
            if (MessageBox.Show("Đồng chí có chắc chắn muốn cập nhật hệ thống không?",
                "Xác nhận cập nhật", MessageBoxButtons.YesNo, MessageBoxIcon.Question) != DialogResult.Yes)
            {
                return;
            }

            var updateUrl = GetValueAppSetting("UpdateUrl");
            if (string.IsNullOrEmpty(updateUrl))
            {
                MessageBox.Show("Không tìm thấy đường dẫn để cập nhật hệ thống! Vui lòng liên hệ với quản trị viên hệ thống!");
                return;
            }

            var updateProcess = new Process();
            updateProcess.StartInfo.FileName = "powershell.exe";
            updateProcess.StartInfo.Arguments = "-NoExit -Command \"& {" +
                "Write-Host 'UPDATING QLVB & DHTN' -ForegroundColor Yellow; " +
                "$ProgressPreference = 'Continue'; " +
                "Write-Host ''; " +
                "Write-Host 'Connecting...' -ForegroundColor Cyan; " +
                "$hostPath = '" + updateUrl + "'; " +
                "try {" +
                "    Write-Host 'Download file update...' -ForegroundColor Cyan; " +
                "    Invoke-WebRequest -Uri $hostPath -OutFile 'update.zip' -TimeoutSec 60; " +
                "    if (Test-Path 'update.zip') { " +
                "        Write-Host 'Installing...' -ForegroundColor Cyan; " +
                "        Expand-Archive -Path 'update.zip' -DestinationPath '.' -Force; " +
                "        Remove-Item 'update.zip' -Force; " +
                "        Write-Host ''; " +
                "        Write-Host 'SUCCESS!' -ForegroundColor Green; " +
                "        Write-Host 'Press any key to close...' -ForegroundColor Yellow; " +
                "        $null = $Host.UI.RawUI.ReadKey('NoEcho,IncludeKeyDown'); " +
                "        exit 0; " +
                "    } else { " +
                "        throw 'Không tải được gói cập nhật!' " +
                "    }" +
                "} catch {" +
                "    Write-Host ('LỖI: ' + $_.Exception.Message) -ForegroundColor Red; " +
                "    Write-Host 'Press any key to close...' -ForegroundColor Yellow; " +
                "    $null = $Host.UI.RawUI.ReadKey('NoEcho,IncludeKeyDown'); " +
                "    exit 1; " +
                "}}\"";
            updateProcess.StartInfo.UseShellExecute = true;
            updateProcess.StartInfo.WindowStyle = ProcessWindowStyle.Normal;
            updateProcess.StartInfo.CreateNoWindow = false;

            updateProcess.Start();
            Application.Exit();
        }
        catch (Exception ex)
        {
            MessageBox.Show("Lỗi trong quá trình cập nhật?");
        }
    }
    private void OnClearCache(object? sender, EventArgs e)
    {
        try
        {
            var confirm = MessageBox.Show(
                "Xoá bộ nhớ đệm không làm hệ thống nhanh hơn.\n\n" +
                "Sau khi xoá bộ nhớ đệm, toàn bộ các file đã giải mã sẽ bị mất\n" +
                "và cần phải giải mã lại.\n\n" +
                "Đồng chí có chắc chắn thực hiện hành động này?",
                "Thông báo",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Warning
            );

            if (confirm != DialogResult.Yes)
                return;

            string baseDir = Directory.GetCurrentDirectory();
            string decryptedPath = Path.Combine(baseDir, "DecryptedFiles");
            string tempDocxPath = Path.Combine(baseDir, "TempEditDocx");

            int deletedCount = 0;

            foreach (var dir in new[] { decryptedPath, tempDocxPath })
            {
                if (!Directory.Exists(dir)) continue;

                var files = Directory.GetFiles(dir, "*", SearchOption.AllDirectories);
                foreach (var file in files)
                {
                    try
                    {
                        System.IO.File.Delete(file);
                        deletedCount++;
                    }
                    catch { }
                }
            }

            MessageBox.Show(
                deletedCount > 0
                    ? $"Đã xoá {deletedCount} file khỏi bộ nhớ đệm."
                    : "Không có file nào để xoá.",
                "Xoá bộ nhớ đệm",
                MessageBoxButtons.OK,
                MessageBoxIcon.Information
            );
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi khi xoá bộ nhớ đệm:\n{ex.Message}",
                "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }


    private bool GetOnlyOfficeStatus()
    {
        try
        {
            if (string.IsNullOrEmpty(appSettingsPath) || !System.IO.File.Exists(appSettingsPath))
                return false;

            var jsonString = System.IO.File.ReadAllText(appSettingsPath);
            using var doc = JsonDocument.Parse(jsonString);

            if (doc.RootElement.TryGetProperty("IsInstallOnlyOffice", out var property))
            {
                var value = property.GetString()?.ToLower();
                return value == "true";
            }
        }
        catch { }
        return false;
    }

    private string GetValueAppSetting(string key)
    {
        try
        {
            if (string.IsNullOrEmpty(appSettingsPath) || !System.IO.File.Exists(appSettingsPath))
                return string.Empty;

            var jsonString = System.IO.File.ReadAllText(appSettingsPath);
            using var doc = JsonDocument.Parse(jsonString);

            if (doc.RootElement.TryGetProperty(key, out var property))
            {
                return property.GetString() ?? string.Empty;
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi đọc cấu hình cập nhật: {ex.Message}", "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        return string.Empty;
    }


    private void OnToggleOnlyOffice(object? sender, EventArgs e)
    {
        try
        {
            if (string.IsNullOrEmpty(appSettingsPath))
            {
                MessageBox.Show("Không tìm thấy file appsettings.json trong thư mục ứng dụng!", "Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                onlyOfficeMenuItem!.Checked = !onlyOfficeMenuItem.Checked;
                return;
            }

            if (!System.IO.File.Exists(appSettingsPath))
            {
                MessageBox.Show($"File không tồn tại: {appSettingsPath}", "Lỗi",
                    MessageBoxButtons.OK, MessageBoxIcon.Error);
                onlyOfficeMenuItem!.Checked = !onlyOfficeMenuItem.Checked;
                return;
            }

            var jsonString = System.IO.File.ReadAllText(appSettingsPath);
            var jsonDoc = JsonDocument.Parse(jsonString);
            var settings = new Dictionary<string, object>();
            foreach (var property in jsonDoc.RootElement.EnumerateObject())
                settings[property.Name] = ParseJsonElement(property.Value);

            var newValue = onlyOfficeMenuItem?.Checked == true ? "true" : "false";
            settings["IsInstallOnlyOffice"] = newValue;

            var options = new JsonSerializerOptions
            {
                WriteIndented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            };
            var updatedJson = JsonSerializer.Serialize(settings, options);

            var backupPath = appSettingsPath + ".backup";
            if (System.IO.File.Exists(appSettingsPath))
                System.IO.File.Copy(appSettingsPath, backupPath, true);

            System.IO.File.WriteAllText(appSettingsPath, updatedJson);
            var verifyContent = System.IO.File.ReadAllText(appSettingsPath);
            if (!verifyContent.Contains($"\"IsInstallOnlyOffice\": \"{newValue}\""))
                throw new Exception("Không thể verify nội dung file sau khi ghi!");

            var result = MessageBox.Show(
                $"Đã {(newValue == "true" ? "bật" : "tắt")} chế độ cài đặt OnlyOffice.\n\n" +
                $"File: {appSettingsPath}\n\n" +
                "Ứng dụng cần khởi động lại để áp dụng thay đổi.\n\n" +
                "Bạn có muốn khởi động lại ngay bây giờ?",
                "Xác nhận khởi động lại",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question
            );

            if (result == DialogResult.Yes)
                RestartApplication();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi khi cập nhật cấu hình:\n{ex.Message}\n\nĐường dẫn: {appSettingsPath}",
                "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
            onlyOfficeMenuItem!.Checked = !onlyOfficeMenuItem.Checked;
        }
    }

    private object ParseJsonElement(JsonElement element)
    {
        return element.ValueKind switch
        {
            JsonValueKind.Object => element.EnumerateObject().ToDictionary(p => p.Name, p => ParseJsonElement(p.Value)),
            JsonValueKind.Array => element.EnumerateArray().Select(ParseJsonElement).ToList(),
            JsonValueKind.String => element.GetString() ?? "",
            JsonValueKind.Number => element.TryGetInt32(out var i) ? i : element.GetDouble(),
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.Null => null!,
            _ => element.GetRawText()
        };
    }

    private void RestartApplication()
    {
        try
        {
            var exePath = Process.GetCurrentProcess().MainModule?.FileName ?? Application.ExecutablePath;
            Process.Start(new ProcessStartInfo
            {
                FileName = exePath,
                UseShellExecute = true,
                WorkingDirectory = AppDomain.CurrentDomain.BaseDirectory
            });
            trayIcon?.Dispose();
            Environment.Exit(0);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"Lỗi khi khởi động lại ứng dụng: {ex.Message}\n\nVui lòng khởi động lại thủ công.",
                "Lỗi", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
    }

    private Icon? LoadIcon()
    {
        try
        {
            var paths = new[]
            {
                Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Resources", "app.ico"),
                Path.Combine(Directory.GetCurrentDirectory(), "Resources", "app.ico")
            };
            foreach (var path in paths)
                if (System.IO.File.Exists(path))
                    return new Icon(path);
        }
        catch { }
        return null;
    }

    private void OnExit(object? sender, EventArgs e)
    {
        if (isExiting) return;
        isExiting = true;

        if (MessageBox.Show("Đồng chí chắc chắn muốn thoát ứng dụng?", "Xác nhận",
            MessageBoxButtons.YesNo, MessageBoxIcon.Question) == DialogResult.Yes)
        {
            trayIcon?.Dispose();
            Environment.Exit(0);
        }
        isExiting = false;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
            trayIcon?.Dispose();
        base.Dispose(disposing);
    }
}
