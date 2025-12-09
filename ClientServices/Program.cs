using System.Windows.Forms;
using System.Threading;
using Microsoft.Extensions.FileProviders;
using ClientServices.Models;

bool createdNew;
using var mutex = new Mutex(true, "QLVB_ClientServices_SingleInstance", out createdNew);

if (!createdNew)
{
    MessageBox.Show("Ứng dụng đang chạy!\nVui lòng kiểm tra system tray (góc dưới bên phải màn hình).",
        "QLVB Client Services", MessageBoxButtons.OK, MessageBoxIcon.Information);
    return;
}

var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls("http://localhost:5678");
builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddCors(options => options.AddPolicy("CorsPolicy", policy =>
{
    policy.SetIsOriginAllowed(_ => true).AllowAnyMethod().AllowAnyHeader().AllowCredentials()
          .WithExposedHeaders("Accept-Ranges", "Content-Range", "Content-Length", "Content-Disposition");
}));

Constants.Initialize(builder.Configuration);

var app = builder.Build();

var decryptedFolder = Path.Combine(Directory.GetCurrentDirectory(), "DecryptedFiles");
var tempEditFolder = Path.Combine(Directory.GetCurrentDirectory(), "TempEditDocx");
Directory.CreateDirectory(decryptedFolder);
Directory.CreateDirectory(tempEditFolder);

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(decryptedFolder),
    RequestPath = "/DecryptedFiles"
});

app.UseStaticFiles(new StaticFileOptions
{
    FileProvider = new PhysicalFileProvider(tempEditFolder),
    RequestPath = "/TempEditDocx"
});

app.UseCors("CorsPolicy");
app.UseAuthorization();
app.MapControllers();

_ = Task.Run(async () =>
{
    try { await app.RunAsync(); }
    catch (Exception ex) { MessageBox.Show($"API Error: {ex.Message}", "Error", MessageBoxButtons.OK, MessageBoxIcon.Error); }
});

Application.EnableVisualStyles();
Application.SetCompatibleTextRenderingDefault(false);
Application.Run(new TrayApplicationContext());
mutex.ReleaseMutex();