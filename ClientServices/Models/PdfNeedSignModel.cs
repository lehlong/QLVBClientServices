namespace ClientServices.Models
{
    public class PdfNeedSignModel
    {
        public string dataSignBase64 { get; set; }
        public string filePdfRefId { get; set; }
        public List<SignaturePosition> signaturePositions { get; set; } = new List<SignaturePosition>();
    }

    public class SignaturePosition
    {
        public string id { get; set; }
        public int pageNumber { get; set; }
        public double x { get; set; }
        public double y { get; set; }
        public double width { get; set; }
        public double height { get; set; }
        public short type { get; set; }
        public float fontSize { get; set; } = 12;
        public string dataSignBase64 { get; set; }
        public short status { get; set; }
        public string textView { get; set; }
        public string dauId { get; set; }
    }

    public class TextToImagePosition
    {
        public string text { get; set; }
        public float x { get; set; }
        public float y { get; set; }
        public float fontSize { get; set; } = 32;
        public string color { get; set; } = "#cd1519";
        public string fontFamily { get; set; } = "Times New Roman";

        public int? type { get; set; }
    }

    public class DauVBDModelSetting
    {
        public string objectNameMiniIO { get; set; }
        public List<TextToImagePosition> textToImagePositions { get; set; }
    }

    public class TypeAreaModel
    {
        public short type { get; set; }
        public List<string[]> phraseWordArrays { get; set; }
    }

    public class HasDayMonYearAfterNumModel
    {
        public bool hasValueAfterYear { get; set; }
        public bool hasValueAfterMonth { get; set; }
        public bool hasValueAfterDay { get; set; }
    }

    public class ToaDoPhieuResponse
    {
        public int status { get; set; }
        public string message { get; set; }
        public List<TextToImagePosition> data { get; set; }
    }
}
