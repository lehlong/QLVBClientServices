namespace ClientServices.Models
{
    public class FileDto
    {
        public string? id { get; set; }
        public string? refrenceFileId { get; set; }
        public string? refrencePdfFileId { get; set; }
        public string? fileName { get; set; }
        public string? fileType { get; set; }
        public decimal? fileSize { get; set; }
        public string? path { get; set; }
        public bool? isAllowDelete { get; set; }
        public bool? isDefault { get; set; }

        public string? fileNameKhongDau { get; set; }
        public string? pathPdfFile { get; set; }
        public DateTime? createDate { get; set; }
        public string? createBy { get; set; }
        public string? type { get; set; }
        public string? phieuId { get; set; }
        public string? phieuVersionId { get; set; }
        public string? documentId { get; set; }
        public int? trangThaiPhieu { get; set; }
        public int? loaiPhieuId { get; set; }
        public string? notes { get; set; }
        public string? tieuDePhieuVersion { get; set; }
        public string? soPhieu { get; set; }
        public bool? isDelete { get; set; }
        public DateTime? createDatePhieu { get; set; }
        public string? createByPhieuFullName { get; set; }
        public string? updateByPhieuFullName { get; set; }
        public string? createByFileFullName { get; set; }
        public string? actionType { get; set; }
        public bool? isDecrypt { get; set; }
        public string? encryptFileId { get; set; }
        public string? base64String { get; set; }
    }
}
