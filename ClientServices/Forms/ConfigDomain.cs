using System.Text.Json;

namespace ClientServices.Forms
{
    public partial class ConfigDomain : Form
    {
        private string appSettingsPath = Path.Combine(Application.StartupPath, "appsettings.json");
        public ConfigDomain()
        {
            InitializeComponent();
        }

        private void ConfigDomain_Load(object sender, EventArgs e)
        {
            if (File.Exists(appSettingsPath))
            {
                string json = File.ReadAllText(appSettingsPath);
                using JsonDocument doc = JsonDocument.Parse(json);
                if (doc.RootElement.TryGetProperty("BaseUrl", out JsonElement baseUrlElement))
                {
                    domain.Text = baseUrlElement.GetString()?.Replace("/api", "");
                }
            }
        }

        private void button1_Click(object sender, EventArgs e)
        {
            var text = domain.Text;
            if (string.IsNullOrEmpty(text))
            {
                MessageBox.Show("Vui lòng nhập đầy đủ thông tin!");
            }

            if (!File.Exists(appSettingsPath))
            {
                MessageBox.Show("Không tìm thấy file appsettings.json");
                return;
            }

            string json = File.ReadAllText(appSettingsPath);
            var jsonObj = JsonSerializer.Deserialize<Dictionary<string, object>>(json);

            if (jsonObj != null)
            {
                jsonObj["BaseUrl"] = domain.Text + "/api";
                jsonObj["UpdateUrl"] = domain.Text + "/UpdateSystem/QLVBClientServices.zip";

                string newJson = JsonSerializer.Serialize(jsonObj, new JsonSerializerOptions { WriteIndented = true });
                File.WriteAllText(appSettingsPath, newJson);

                MessageBox.Show("Cập nhật domain thành công! Vui lòng khởi động lại!");
            }
        }
    }
}
