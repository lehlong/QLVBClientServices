using System.Text;
using System.Security.Cryptography;

namespace ClientServices.Models
{
    public static class Constants
    {
        private static IConfiguration _configuration;

        public static void Initialize(IConfiguration configuration)
        {
            _configuration = configuration;
        }
        public static string licenseAsposeWord = @"<License>
            <Data>
            <LicensedTo>The World Bank</LicensedTo>
            <EmailTo>kkumar3@worldbankgroup.org</EmailTo>
            <LicenseType>Developer Small Business</LicenseType>
            <LicenseNote>1 Developer And 1 Deployment Location</LicenseNote>
            <OrderID>210316185957</OrderID>
            <UserID>744916</UserID>
            <OEM>This is not a redistributable license</OEM>
            <Products>
            <Product>Aspose.Total for .NET</Product>
            </Products>
            <EditionType>Professional</EditionType>
            <SerialNumber>03fb199a-5c8a-48db-992e-d084ff066d0c</SerialNumber>
            <SubscriptionExpiry>20220516</SubscriptionExpiry>
            <LicenseVersion>3.0</LicenseVersion>
            <LicenseInstructions>https://purchase.aspose.com/policies/use-license</LicenseInstructions>
            </Data>
            <Signature>WnBX6rNtzBrSLWzAtYj8Kdt1KIB92Qk/lDlSf2S5LTHXgdq/PCcjXuNFjt4BnFfp4VKsulJ8VxQ1jB0nc4GYVqfKzMxHQdiqneM752Z29OngrUn4bM+sYzYeRLOT8JqlOQ7NkDU4mI6gUrCwqr7gQV1l2IZBq5s3LAG0TcCVgpA=</Signature>
            </License>";
        public static string GetBaseUrl()
        {
            return _configuration.GetSection("BaseUrl").Value ?? string.Empty;
        }

        public static string GetMpsSignUrl()
        {
            return _configuration.GetSection("MpsSignUrl").Value ?? string.Empty;
        }
        public static string SanitizeFileName(string fileName)
        {
            var invalidChars = Path.GetInvalidFileNameChars();
            var sb = new StringBuilder();
            foreach (char c in fileName)
            {
                if (!invalidChars.Contains(c)) sb.Append(c);
                else sb.Append('_');
            }
            return sb.ToString();
        }

        public static string GetFileExtension(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0)
                return "bin";

            // PDF
            if (bytes.Length >= 4 && bytes[0] == 0x25 && bytes[1] == 0x50 && bytes[2] == 0x44 && bytes[3] == 0x46)
                return "pdf";

            // XLSX, DOCX, PPTX (Open XML formats) - Đọc sâu vào nội dung
            if (bytes.Length >= 4 && bytes[0] == 0x50 && bytes[1] == 0x4B && bytes[2] == 0x03 && bytes[3] == 0x04)
            {
                if (bytes.Length >= 2000)
                {
                    // Chuyển đổi một phần bytes thành string để tìm kiếm
                    string content = System.Text.Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 2000));

                    // XLSX - Tìm các marker đặc trưng của Excel
                    if (content.Contains("xl/") || content.Contains("workbook") || content.Contains("worksheet"))
                        return "xlsx";

                    // DOCX - Tìm các marker đặc trưng của Word
                    if (content.Contains("word/") || content.Contains("document.xml"))
                        return "docx";

                    // PPTX - Tìm các marker đặc trưng của PowerPoint
                    if (content.Contains("ppt/") || content.Contains("slides/") || content.Contains("presentation"))
                        return "pptx";
                }

                // Nếu không xác định được cụ thể, mặc định kiểm tra thêm
                return "bin";
            }

            // XLS (Excel 97-2003)
            if (bytes.Length >= 8 && bytes[0] == 0xD0 && bytes[1] == 0xCF && bytes[2] == 0x11 && bytes[3] == 0xE0 &&
                bytes[4] == 0xA1 && bytes[5] == 0xB1 && bytes[6] == 0x1A && bytes[7] == 0xE1)
            {
                if (bytes.Length >= 2080)
                {
                    string streamCheck = System.Text.Encoding.ASCII.GetString(bytes, 512, Math.Min(bytes.Length - 512, 1568));

                    if (streamCheck.Contains("Workbook") || streamCheck.Contains("Book"))
                        return "xls";

                    if (streamCheck.Contains("WordDocument"))
                        return "doc";

                    if (streamCheck.Contains("PowerPoint") || streamCheck.Contains("Current User"))
                        return "ppt";
                }
                return "doc"; // Mặc định
            }

            // JPEG
            if (bytes.Length >= 3 && bytes[0] == 0xFF && bytes[1] == 0xD8 && bytes[2] == 0xFF)
                return "jpg";

            // PNG
            if (bytes.Length >= 8 && bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47 &&
                bytes[4] == 0x0D && bytes[5] == 0x0A && bytes[6] == 0x1A && bytes[7] == 0x0A)
                return "png";

            // GIF
            if (bytes.Length >= 6 && bytes[0] == 0x47 && bytes[1] == 0x49 && bytes[2] == 0x46)
                return "gif";

            // BMP
            if (bytes.Length >= 2 && bytes[0] == 0x42 && bytes[1] == 0x4D)
                return "bmp";

            // WebP
            if (bytes.Length >= 12 && bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46 &&
                bytes[8] == 0x57 && bytes[9] == 0x45 && bytes[10] == 0x42 && bytes[11] == 0x50)
                return "webp";

            // TIFF
            if (bytes.Length >= 4)
            {
                if ((bytes[0] == 0x49 && bytes[1] == 0x49 && bytes[2] == 0x2A && bytes[3] == 0x00) ||
                    (bytes[0] == 0x4D && bytes[1] == 0x4D && bytes[2] == 0x00 && bytes[3] == 0x2A))
                    return "tif";
            }

            // MP4
            if (bytes.Length >= 12 && bytes[4] == 0x66 && bytes[5] == 0x74 && bytes[6] == 0x79 && bytes[7] == 0x70)
                return "mp4";

            // AVI
            if (bytes.Length >= 12 && bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46 &&
                bytes[8] == 0x41 && bytes[9] == 0x56 && bytes[10] == 0x49 && bytes[11] == 0x20)
                return "avi";

            // MKV
            if (bytes.Length >= 4 && bytes[0] == 0x1A && bytes[1] == 0x45 && bytes[2] == 0xDF && bytes[3] == 0xA3)
                return "mkv";

            // MOV
            if (bytes.Length >= 8 && bytes[4] == 0x6D && bytes[5] == 0x6F && bytes[6] == 0x6F && bytes[7] == 0x76)
                return "mov";

            // MP3
            if (bytes.Length >= 3)
            {
                if ((bytes[0] == 0xFF && (bytes[1] & 0xE0) == 0xE0) ||
                    (bytes[0] == 0x49 && bytes[1] == 0x44 && bytes[2] == 0x33))
                    return "mp3";
            }

            // WAV
            if (bytes.Length >= 12 && bytes[0] == 0x52 && bytes[1] == 0x49 && bytes[2] == 0x46 && bytes[3] == 0x46 &&
                bytes[8] == 0x57 && bytes[9] == 0x41 && bytes[10] == 0x56 && bytes[11] == 0x45)
                return "wav";

            // OGG
            if (bytes.Length >= 4 && bytes[0] == 0x4F && bytes[1] == 0x67 && bytes[2] == 0x67 && bytes[3] == 0x53)
                return "ogg";

            // RAR
            if (bytes.Length >= 7 && bytes[0] == 0x52 && bytes[1] == 0x61 && bytes[2] == 0x72 && bytes[3] == 0x21 &&
                bytes[4] == 0x1A && bytes[5] == 0x07)
                return "rar";

            // 7Z
            if (bytes.Length >= 6 && bytes[0] == 0x37 && bytes[1] == 0x7A && bytes[2] == 0xBC && bytes[3] == 0xAF &&
                bytes[4] == 0x27 && bytes[5] == 0x1C)
                return "7z";

            // TXT (UTF-8 with BOM)
            if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
                return "txt";

            return "bin";
        }

        public static (byte[] bytes, (string input, string output)) PrepareFiles(string base64File)
        {
            var bytes = Convert.FromBase64String(base64File);
            string ext = FileUtils.GetFileExtension(bytes);
            string tempDir = FileUtils.GetOptimalTempDirectory();
            string guid = Guid.NewGuid().ToString("N")[..6];
            string tempIn = Path.Combine(tempDir, $"{guid}{ext}");
            string tempOut = Path.Combine(tempDir, $"{guid}.pdf");
            File.WriteAllBytes(tempIn, bytes);
            return (bytes, (tempIn, tempOut));
        }

        public static byte[] GenerateFixedKey(string input)
        {
            using var sha = SHA256.Create();
            var hash = sha.ComputeHash(Encoding.UTF8.GetBytes(input));
            var result = new byte[16];
            Array.Copy(hash, result, 16);
            return result;
        }
    }
}
