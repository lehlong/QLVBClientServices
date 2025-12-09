namespace ClientServices.Models
{
    public class FileBase64Request
    {
        public string? Base64File { get; set; }
        public string? FileName { get; set; }
        public string? FilePath { get; set; }
        public string? UserName { get; set; }
        public bool? IsOpenLocal { get; set; }

        public bool? IsChoSo { get; set; }
    }
}
