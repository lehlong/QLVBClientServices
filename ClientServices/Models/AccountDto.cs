namespace ClientServices.Models
{
    public class AccountDto
    {
        public string? userName { get; set; }
        public string? fullName { get; set; }
        public string? phoneNumber { get; set; }
        public string? email { get; set; }
        public string? address { get; set; }
        public string? accountType { get; set; }
        public string? userRoleCode { get; set; }
        public string? userRoleName { get; set; }
        public string? organizeCode { get; set; }
        public string? urlImage { get; set; }
        public string? emailLDAP { get; set; }
        public string? thuKyId { get; set; }
        public bool? isSoLoaiVB { get; set; }
        public bool? isSoLoaiVBDang { get; set; }
        public string? lanhDaoThuKy { get; set; }
        public bool? isHandleDefault { get; set; }
        public string? signatureFileId { get; set; }
        public string? initialSignatureFileId { get; set; }
        public string? usbToken { get; set; }
        public bool? isDaChoYKien { get; set; } = false;
        public bool? userCurrentIsLanhDaoCaoNhat { get; set; } = false;
        public bool? userCurrentIsLanhDao { get; set; } = false;
        public string? capBacId { get; set; }
        public string? capBacName { get; set; }
        public int? capBacLevel { get; set; }
        public int? level { get; set; }
        public string? urlDefault { get; set; }
    }
}
