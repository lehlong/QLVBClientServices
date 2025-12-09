namespace ClientServices.Models
{
    public class PdfSignRequestDto
    {
        public List<string> files { get; set; }
        public List<int> types { get; set; }
        public string? soVanBan { get; set; }
        public DateTime? ngayVanBan { get; set; }
        public bool allowAutoBindSoVaNgay { get; set; } = true;
        public string? idSoPhieu { get; set; }
        public string? userName { get; set; }
        public bool? hasPositionInDB { get; set; } = false;
        public string? tenNguoiKy { get; set; }
        /// <summary>
        /// Danh sách id cấu hình dấu đơn vị (type = 8) nếu chọn nhiều.
        /// </summary>
        public List<int>? ids { get; set; }
    }
}
