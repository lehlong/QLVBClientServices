namespace ClientServices.Models
{
    public static class FileUtils
    {
        public static string GetFileExtension(byte[] bytes)
        {
            if (bytes.Length >= 4)
            {
                if (bytes[0] == 0xD0 && bytes[1] == 0xCF && bytes[2] == 0x11 && bytes[3] == 0xE0)
                    return ".doc";
                if (bytes[0] == 0x50 && bytes[1] == 0x4B)
                    return ".docx";
            }
            return ".docx";
        }

        public static string GetOptimalTempDirectory()
        {
            // Sử dụng SSD drive nếu có thể
            string[] preferredDrives = { @"C:\Temp", @"D:\Temp", Path.GetTempPath() };

            foreach (string drive in preferredDrives)
            {
                try
                {
                    if (Directory.Exists(Path.GetDirectoryName(drive)))
                    {
                        Directory.CreateDirectory(drive);
                        return drive;
                    }
                }
                catch { }
            }

            return Path.GetTempPath();
        }

        public static void CleanupTempFiles(string path)
        {
            try
            {
                if (!string.IsNullOrEmpty(path) && File.Exists(path))
                    File.Delete(path);
            }
            catch { }
        }

        public static bool IsFileLockedByProcess(string filePath)
        {
            try
            {
                using (var fs = File.Open(filePath, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
                {
                    return false;
                }
            }
            catch { return true; }
        }

        public static string GenerateEditedFileName(string originalFileName)
        {
            if (string.IsNullOrEmpty(originalFileName))
                return "EditedFile.docx";

            try
            {
                string nameWithoutExt = Path.GetFileNameWithoutExtension(originalFileName);
                string extension = Path.GetExtension(originalFileName);
                if (string.IsNullOrEmpty(extension)) extension = ".docx";

                return $"{nameWithoutExt}_Edited{extension}";
            }
            catch
            {
                return "EditedFile.docx";
            }
        }
    }
}
