namespace ClientServices.Models
{
    public class SignatureSettingDto
    {
        public int? id { get; set; }
        public string? keyName { get; set; }
        public string? vaiTro { get; set; }
        public string? maChucDanh { get; set; }
        public string? chucDanh { get; set; }
        public double? chieuRong { get; set; }
        public double? chieuCao { get; set; }
        public double? toaDoX { get; set; }
        public double? toaDoY { get; set; }
        public double? kyNhayRong { get; set; }
        public double? kyNhayCao { get; set; }
        public double? toaDoKyNhayX { get; set; }
        public double? toaDoKyNhayY { get; set; }
        public string? giaTri { get; set; }
        public short? kieuDuLieu { get; set; }
        public string? maDonVi { get; set; }
        public bool? isGlobal { get; set; }
    }
}
