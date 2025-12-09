using ClientServices.Models;
using iText.IO.Image;
using iText.Layout;
using iText.Layout.Element;
using PdfSharp.Drawing;
using PdfSharp.Pdf.IO;
using SkiaSharp;
using System.Text.RegularExpressions;
using UglyToad.PdfPig;
using UglyToad.PdfPig.Content;
using Image = iText.Layout.Element.Image;
using ITextPdf = iText.Kernel.Pdf;
using Page = UglyToad.PdfPig.Content.Page;

namespace ClientServices.Services
{
    public class SignatureCnst
    {
        public const string phrasePriority1 = "ký và ghi rõ họ tên";
        public const string phrasePriority2 = "kt.";
        public const string phrasePriority3 = "Ký tên, đóng dấu";
        public static readonly string[] phrasesUseIgnore = new string[] { "Đ/c", "(để báo cáo)", ";", "-" };
        
        // Danh sách các biến thể ký nháy có thể gặp
        public static readonly List<string> phrasesKyNhay = new List<string> 
        { 
            "./.",      // Chuẩn
            "./ .",     // Có khoảng trắng
            ". /.",     // Có khoảng trắng
            ". / ."    // Nhiều khoảng trắng
        };
    }
    public class PdfSignatureFinder
    {
        public PdfSignatureFinder()
        {
        }

        /// <summary>
        /// Lấy danh sách page trong file pdf từ memoryStream
        /// </summary>
        /// <param name="streamPdf"></param>
        /// <returns></returns>
        public static (PdfDocument Document, List<Page> Pages) GetPages(MemoryStream streamPdf)
        {
            streamPdf.Position = 0;
            var document = PdfDocument.Open(streamPdf);
            var pages = document.GetPages().ToList();
            return (document, pages);
        }
        /// <summary>
        /// Tìm vị trí từ khóa trên file PDF lấy từ MemoryStream.
        /// </summary>
        /// <param name="streamPdf">MemoryStream từ file Pdf</param>
        /// <param name="phrases">Danh sách từ khóa cần tìm</param>
        /// <returns>Vị trí tìm được</returns>
        public static SignaturePosition FindSignaturePositionsFromStreamPdf(List<Page> pages, List<string> phrases, bool isPrimarySigner = false)
        {

            var result = new SignaturePosition();
            string phrasePriority1 = SignatureCnst.phrasePriority1; // ưu tiên cao nhất
            string phrasePriority2 = SignatureCnst.phrasePriority2; // ưu tiên cao nhất
            string phrasePriority3 = SignatureCnst.phrasePriority3; // ưu tiên cao nhất
            // Tiền xử lý: tách mỗi phrase thành mảng từ
            var phraseWordPriorityArrays = new List<string[]>()
            {
                phrasePriority1.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries), // ưu tiên cao nhất
                phrasePriority2.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries), // ưu tiên cao
                phrasePriority3.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries), // ưu tiên cao
            };
            var phraseWordArrays = new List<string[]>();

            foreach (var phrase in phrases)
            {
                if (!phrase.Contains(SignatureCnst.phrasePriority2, StringComparison.OrdinalIgnoreCase))
                    phraseWordArrays.Add(phrase.Trim().ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries));
            }


            for (int p = pages.Count - 1; p >= 0; p--)
            {
                var page = pages[p];

                string text = page.Text;
                //Nếu là ký chính thì không tìm kiếm vùng ký nữa cần người dùng ký tay
                if (isPrimarySigner &&
                    text.Contains(phrasePriority1, StringComparison.OrdinalIgnoreCase) &&
                    text.Contains(phrasePriority2, StringComparison.OrdinalIgnoreCase))
                {
                    result.status = 2;
                    return result;
                }
                var words = page.GetWords();
                var wordList = new List<Word>(words);
                //1.Ưu tiên tìm cụm từ "ký và ghi rõ họ tên" hoặc "kt." trên trang
                var resultPos1 = RuleiSignature(page, wordList, phraseWordPriorityArrays);
                if (resultPos1.status == 1)
                    return resultPos1;
                //2.Ưu tiên tìm cụm từ theo chức vụ trên trang
                var resultPos2 = RuleiSignature(page, wordList, phraseWordArrays);
                if (resultPos2.status == 1)
                    return resultPos2;
            }
            return result;
        }
        private static SignaturePosition RuleiSignature(Page page, List<Word> wordList, List<string[]> phraseWordArrays)
        {
            var result = new SignaturePosition { status = 3 };

            // Hàm kiểm tra xem chuỗi có phải dòng thông tin người nhận (không phải vùng ký)
            bool IsInlineRecipientLine(string phrase)
            {
                return SignatureCnst.phrasesUseIgnore.Any(s => phrase.Contains(s, StringComparison.OrdinalIgnoreCase));
            }

            var matchedList = new List<SignaturePosition>();

            for (int i = wordList.Count - 1; i >= 0; i--)
            {
                foreach (var phraseWords in phraseWordArrays)
                {
                    //if(i==115)
                    //    Console.WriteLine("Debugging position: " + i);

                    if (i - phraseWords.Length + 1 < 0)
                        continue;

                    bool match = true;
                    for (int j = 0; j < phraseWords.Length; j++)
                    {
                        var word = wordList[i - phraseWords.Length + 1 + j];
                        if (!word.Text.Contains(phraseWords[j], StringComparison.OrdinalIgnoreCase))
                        {
                            match = false;
                            break;
                        }
                    }

                    if (match)
                    {

                        // Lấy từ đầu tiên của cụm từ
                        var firstWord = wordList[i - phraseWords.Length + 1];
                        double yLine = firstWord.BoundingBox.Bottom;
                        double yTolerance = 1.5;

                        // Lấy tất cả các từ trên dòng này
                        var lineWords = wordList
                            .Where(w => Math.Abs(w.BoundingBox.Bottom - yLine) < yTolerance)
                            .OrderBy(w => w.BoundingBox.Left)
                            .ToList();

                        // Ghép lại thành chuỗi dòng
                        string lineText = string.Join(" ", lineWords.Select(w => w.Text));
                        // Ghép cụm từ lại để kiểm tra nội dung đầy đủ
                        //var phraseText = string.Join(" ", wordList
                        //    .Skip(i - phraseWords.Length + 1)
                        //    .Take(phraseWords.Length)
                        //    .Select(w => w.Text));

                        // Loại cụm không phải vùng ký
                        if (IsInlineRecipientLine(lineText))
                            continue;

                        var first = wordList[i - phraseWords.Length + 1];
                        double x = first.BoundingBox.Left;
                        double y = page.Height - first.BoundingBox.Bottom;

                        matchedList.Add(new SignaturePosition
                        {
                            status = 1,
                            pageNumber = page.Number,
                            x = x,
                            y = y,
                            //DataSignBase64= first.Text//Sử dụng tạm để test
                        });
                    }
                }
            }

            // Lấy vùng ký thấp nhất (gần cuối trang nhất)
            if (matchedList.Any())
            {
                result = matchedList.First();
            }

            return result;
        }

        /// <summary>
        /// Tìm tất cả vị trí ký nháy (./.)
        /// </summary>
        /// <param name="pages">Danh sách trang</param>
        /// <param name="phrases">Danh sách các từ khóa (ký nháy)</param>
        /// <returns></returns>
        public static List<SignaturePosition> FindAllInitialSignaturePositionsFromStreamPdf(List<Page> pages, List<string> phrases)
        {
            var result = new List<SignaturePosition>();

            // Chuẩn hóa từ khóa: xóa khoảng trắng để so sánh chính xác
            var cleanPhrases = phrases?
                .Where(p => !string.IsNullOrWhiteSpace(p))
                .Select(p => p.Replace(" ", "").Trim().ToLowerInvariant())
                .ToList();

            if (cleanPhrases == null || !cleanPhrases.Any())
                return result;

            // Từ khóa loại trừ
            var ignorePhrases = new List<string> { "nơi nhận", "lưu:", "vt,", "vt ,", "kính gửi" };

            // Hàm kiểm tra 2 từ có cùng dòng không (sai số cho phép 5 unit)
            bool IsSameLine(Word w1, Word w2)
            {
                if (w1 == null || w2 == null) return false;
                return Math.Abs(w1.BoundingBox.Bottom - w2.BoundingBox.Bottom) < 5.0;
            }

            for (int p = pages.Count - 1; p >= 0; p--)
            {
                var page = pages[p];
                var words = page.GetWords().ToList();

                for (int i = words.Count - 1; i >= 0; i--)
                {
                    var currentWord = words[i];

                    var lineWords = words
                        .Where(w => IsSameLine(w, currentWord))
                        .Select(w => w.Text.ToLowerInvariant())
                        .ToList();
                    string fullLineText = string.Join(" ", lineWords);
                    if (ignorePhrases.Any(ignore => fullLineText.Contains(ignore))) continue;
                    // Lấy các từ liền trước
                    Word w1 = currentWord;
                    Word w2 = (i > 0) ? words[i - 1] : null;
                    Word w3 = (i > 1) ? words[i - 2] : null;

                    // Kiểm tra xem w2, w3 có cùng dòng với w1 không. Nếu khác dòng thì gán rỗng text
                    string t1 = w1.Text.ToLowerInvariant();
                    string t2 = (w2 != null && IsSameLine(w1, w2)) ? w2.Text.ToLowerInvariant() : "";
                    string t3 = (w3 != null && w2 != null && IsSameLine(w1, w3) && IsSameLine(w1, w2)) ? w3.Text.ToLowerInvariant() : "";

                    // Tạo các biến thể chuỗi ghép (đã xóa khoảng trắng)
                    // Chỉ ghép nếu từ liền trước CÙNG DÒNG
                    string combine3 = (!string.IsNullOrEmpty(t3) && !string.IsNullOrEmpty(t2)) ? (t3 + t2 + t1).Replace(" ", "") : "";
                    string combine2 = (!string.IsNullOrEmpty(t2)) ? (t2 + t1).Replace(" ", "") : "";
                    string combine1 = t1.Replace(" ", "");

                    int matchCount = 0;

                    // Ưu tiên khớp chuỗi dài nhất trước
                    if (!string.IsNullOrEmpty(combine3) && cleanPhrases.Any(p => combine3.Contains(p))) matchCount = 3;
                    else if (!string.IsNullOrEmpty(combine2) && cleanPhrases.Any(p => combine2.Contains(p))) matchCount = 2;
                    else if (cleanPhrases.Any(p => combine1.Contains(p))) matchCount = 1;

                    if (matchCount > 0)
                    {
                        // Xác định từ bắt đầu và kết thúc của cụm tìm thấy
                        var startWord = words[i - matchCount + 1];
                        var endWord = words[i];

                        // Tính toán vùng bao (Bounding Box) gộp
                        double left = startWord.BoundingBox.Left;
                        double bottom = Math.Min(startWord.BoundingBox.Bottom, endWord.BoundingBox.Bottom);
                        double right = endWord.BoundingBox.Left + endWord.BoundingBox.Width;
                        double top = Math.Max(startWord.BoundingBox.Top, endWord.BoundingBox.Top);

                        // Chuyển đổi tọa độ Y 
                        double finalY = page.Height - top;

                        result.Add(new SignaturePosition
                        {
                            pageNumber = page.Number,
                            x = right, 
                            y = finalY, 
                            width = right - left,
                            height = top - bottom,
                            status = 1,
                            type = 1,
                            textView = matchCount == 3 ? combine3 : (matchCount == 2 ? combine2 : combine1) // Để debug
                        });

                        // Tìm thấy ký nháy hợp lệ trên trang này rồi thì break để chuyển sang trang tiếp theo
                        // (mỗi trang chỉ lấy 1 ký nháy - ký nháy cuối cùng của trang)
                        break;
                    }
                }
            }
            return result;
        }
        /// <summary>
        /// Tìm bounding box của dòng dữ liệu đầu tiên trên trang đầu tiên để phục vụ chèn dấu "Bản số".
        /// </summary>
        /// <param name="streamPdf">MemoryStream từ file PDF</param>
        /// <param name="rectWidth">Chiều rộng vùng chèn dấu (point)</param>
        /// <param name="rectHeight">Chiều cao vùng chèn dấu (point)</param>
        /// <param name="margin">Khoảng cách từ dòng đầu tiên đến vùng chèn dấu (point)</param>
        /// <returns>SignaturePosition tọa độ vùng chèn dấu "Bản số"</returns>
        public static SignaturePosition FindStampAreaAboveFirstLine(List<Page> pages, double rectWidth = 60, double rectHeight = 15, double margin = 25)
        {
            var firstPage = pages.FirstOrDefault();
            if (firstPage == null)
                return null;

            var wordList = firstPage.GetWords().ToList();
            if (!wordList.Any())
                return null;

            // Tìm Y cao nhất (trên cùng)
            double firstLineY = wordList.Max(w => w.BoundingBox.Bottom);

            // Các từ thuộc dòng đầu tiên (với tolerance)
            double yTolerance = 2.0;
            var firstLineWords = wordList
                .Where(w => Math.Abs(w.BoundingBox.Bottom - firstLineY) < yTolerance)
                .OrderBy(w => w.BoundingBox.Left)
                .ToList();

            if (!firstLineWords.Any())
                return null;

            // ✅ Tìm cụm chữ in hoa dài nhất (có thể là tên cơ quan)
            var allUpperWords = firstLineWords
                .Where(w => w.Text.All(c => !char.IsLetter(c) || char.IsUpper(c))) // toàn chữ hoa hoặc dấu cách
                .ToList();

            double left, right;

            if (allUpperWords.Count >= 2)
            {
                left = allUpperWords.First().BoundingBox.Left;
                right = allUpperWords.Last().BoundingBox.Left + allUpperWords.Last().BoundingBox.Width;
            }
            else
            {
                // fallback: lấy cả dòng
                left = firstLineWords.Min(w => w.BoundingBox.Left);
                right = firstLineWords.Max(w => w.BoundingBox.Left + w.BoundingBox.Width);
            }

            double phraseCenter = (left + right) / 4.0;
            double rectX = phraseCenter - rectWidth / 2.0;
            rectX = Math.Max(0, rectX);

            double top = firstLineWords.Max(w => w.BoundingBox.Top);
            double rectY = firstPage.Height - top - rectHeight - margin;
            rectY = Math.Max(0, rectY);

            return new SignaturePosition
            {
                pageNumber = firstPage.Number,
                x = rectX,
                y = rectY,
                width = rectWidth,
                height = rectHeight,
                type = 3 // Bản số
            };
        }

        /// <summary>
        /// Tìm vị trí của "Số:" và "Hà Nội, ngày", "Kính gửi"  trong file PDF lấy từ MemoryStream. 
        /// </summary>
        /// <param name="streamPdf"></param>
        /// <returns>Trả về các tọa độ cho số, ngày tháng năm,   List<SignaturePosition></returns>
        public static List<SignaturePosition> FindSoAndNgayPositions(List<Page> pages, List<TypeAreaModel> models /*string[] soKeywords, string[] ngayKeywords, string[] dauMatKeywords*/)
        {
            var result = new List<SignaturePosition>();
            foreach (var page in pages)
            {
                var words = page.GetWords();
                var wordList = new List<Word>(words);

                foreach (var typeArea in models)
                {
                    var soPosition = RuleFindAreaFirstLine(page, wordList, typeArea.phraseWordArrays);
                    if (soPosition.status == 1)
                    {
                        soPosition.type = typeArea.type;
                        // Removed the problematic line as 'FontSize' is not a property of 'Word'.  
                        result.Add(soPosition);
                    }
                }
            }
            return result;
        }
        /// <summary>
        /// Xoay ảnh từ chuỗi base64 theo góc độ nhất định và trả về chuỗi base64 mới.
        /// </summary>
        /// <param name="base64Image"></param>
        /// <param name="angleDegrees"></param>
        /// <returns></returns>
        public static string RotateImageBase64(string base64Image, float angleDegrees)
        {
            // Chuyển base64 thành mảng byte
            var imageBytes = Convert.FromBase64String(base64Image);

            using var inputStream = new MemoryStream(imageBytes);
            using var inputData = SKData.Create(inputStream);
            using var bitmap = SKBitmap.Decode(inputData);

            // Tính toán kích thước mới cho ảnh xoay
            var radians = Math.PI * angleDegrees / 180.0;
            var sin = Math.Abs(Math.Sin(radians));
            var cos = Math.Abs(Math.Cos(radians));
            int newWidth = (int)(bitmap.Width * cos + bitmap.Height * sin);
            int newHeight = (int)(bitmap.Width * sin + bitmap.Height * cos);

            using var surface = SKSurface.Create(new SKImageInfo(newWidth, newHeight));
            var canvas = surface.Canvas;

            // Di chuyển gốc, xoay, vẽ lại ảnh
            canvas.Translate(newWidth / 2f, newHeight / 2f);
            canvas.RotateDegrees(angleDegrees);
            canvas.Translate(-bitmap.Width / 2f, -bitmap.Height / 2f);

            canvas.DrawBitmap(bitmap, 0, 0);

            using var image = surface.Snapshot();
            using var outputData = image.Encode(SKEncodedImageFormat.Png, 100);
            var rotatedBytes = outputData.ToArray();

            // Trả về kết quả là chuỗi base64
            return Convert.ToBase64String(rotatedBytes);
        }

        private static SignaturePosition RuleFindAreaFirstLine(Page page, List<Word> wordList, List<string[]> phraseWordArrays)
        {
            var result = new SignaturePosition { status = 3 };


            var matchedList = new List<SignaturePosition>();

            for (int i = 0; i < wordList.Count; i++)
            {
                foreach (var phraseWords in phraseWordArrays)
                {
                    //if (i - phraseWords.Length + 1 < 0)
                    //    continue;
                    if (i + phraseWords.Length > wordList.Count)
                        continue;

                    bool match = true;
                    for (int j = 0; j < phraseWords.Length; j++)
                    {
                        var word = wordList[i + j];
                        if (!word.Text.Contains(phraseWords[j], StringComparison.OrdinalIgnoreCase))
                        {
                            match = false;
                            break;
                        }
                    }

                    if (match)
                    {
                        var first = wordList[i];
                        //double x = first.BoundingBox.Left - first.BoundingBox.Width;
                        double x = first.BoundingBox.Right;
                        double y = page.Height - first.BoundingBox.Bottom - first.BoundingBox.Height;

                        return new SignaturePosition
                        {
                            status = 1,
                            pageNumber = page.Number,
                            x = x,
                            y = y,
                            fontSize = (float)(first.Letters.FirstOrDefault()?.FontSize ?? 12), // Lấy kích thước font chữ của từ đầu tiên
                            dataSignBase64 = FindFirstNgayThangNam(page.Text)//Lấy text để phục vụ kiểm tra Năm có tồn tại chưa, ko phải là dữ liệu ảnh
                        };
                    }
                }
            }

            return result;
        }
        public static HasDayMonYearAfterNumModel HasDayMonthYearAfterNum(string input)
        {
            var objCheck = new HasDayMonYearAfterNumModel();

            if (string.IsNullOrEmpty(input))
                return objCheck;

            string lowerInput = input.ToLower();

            // Kiểm tra "năm" theo sau là số có 4 chữ số
            var matchYear = Regex.Match(lowerInput, @"năm\s+(\d{4})");
            objCheck.hasValueAfterYear = matchYear.Success;

            // Kiểm tra "tháng" theo sau là số có 1 hoặc 2 chữ số
            var matchMonth = Regex.Match(lowerInput, @"tháng\s+(\d{1,2})");
            objCheck.hasValueAfterYear = matchMonth.Success;

            // Kiểm tra "ngày" theo sau là số có 1 hoặc 2 chữ số
            var matchDay = Regex.Match(lowerInput, @"ngày\s+(\d{1,2})");
            objCheck.hasValueAfterYear = matchDay.Success;

            return objCheck;
        }

        public static string FindFirstNgayThangNam(string text)
        {
            string pattern = @"ngày\s*(\d{1,2})?\s*tháng\s*(\d{1,2})?\s*năm\s*(\d{4})?";

            Match match = Regex.Match(text, pattern, RegexOptions.IgnoreCase);
            return match.Success ? match.Value : null;
        }
        public static string InsertFormatPlaceholders(string input)
        {
            // Tìm tất cả các khoảng trắng dài hơn 1 ký tự
            var regex = new Regex(@"\s{2,}");
            int placeholderIndex = 0;

            // Dùng MatchEvaluator để thay thế động
            string result = regex.Replace(input, match =>
            {
                return $" {{{placeholderIndex++}}} ";
            });

            return result;
        }
        public static string ReplaceAllTextWithSinglePlaceholder(string input)
        {
            char[] chars = input.ToCharArray();
            int length = chars.Length;

            // Tìm vùng đầu tiên chứa chữ hoặc số
            int start = -1;
            int end = -1;

            for (int i = 0; i < length; i++)
            {
                if (char.IsLetterOrDigit(chars[i]))
                {
                    if (start == -1) start = i;
                    end = i;
                }
            }

            // Nếu không có chữ/số → trả nguyên
            if (start == -1)
                return input;

            // Tạo placeholder
            string placeholder = "{0}";

            // Ghi đè placeholder vào vị trí bắt đầu
            for (int i = 0; i < placeholder.Length && (start + i) <= end; i++)
            {
                chars[start + i] = placeholder[i];
            }

            // Phần còn lại của vùng được lấp bằng space
            for (int i = start + placeholder.Length; i <= end; i++)
            {
                chars[i] = ' ';
            }

            return new string(chars);
        }

        /// <summary>
        /// Chèn một ảnh PNG vào vị trí chỉ định trên file PDF.
        /// </summary>
        /// <param name="inputPdfStream">PDF gốc (MemoryStream, Position=0)</param>
        /// <param name="outputPdfStream">PDF kết quả (MemoryStream)</param>
        /// <param name="imageBytes">Ảnh PNG dạng byte[]</param>
        /// <param name="pageNumber">Trang cần chèn (bắt đầu từ 1)</param>
        /// <param name="x">Tọa độ X (point)</param>
        /// <param name="y">Tọa độ Y (point)</param>
        /// <param name="width">Chiều rộng ảnh (point)</param>
        /// <param name="height">Chiều cao ảnh (point)</param>
        public static bool InsertPngToPdf(Stream inputPdfStream, Stream outputPdfStream, byte[] imageBytes, int pageNumber, double offsetX, double offsetY, double width, double height)
        {
            bool success = false;
            try
            {
                // Mở PDF bằng iText
                var pdfReader = new ITextPdf.PdfReader(inputPdfStream);
                var pdfWriter = new ITextPdf.PdfWriter(outputPdfStream);
                pdfReader.SetCloseStream(false);
                pdfWriter.SetCloseStream(false);

                using (var pdfDocument = new ITextPdf.PdfDocument(pdfReader, pdfWriter))
                {
                    // Kiểm tra số trang hợp lệ
                    if (pageNumber < 1 || pageNumber > pdfDocument.GetNumberOfPages())
                        throw new ArgumentOutOfRangeException(nameof(pageNumber), "Page number is out of range.");

                    // Lấy trang cần chèn ảnh
                    var page = pdfDocument.GetPage(pageNumber);
                    var pageSize = page.GetPageSize();
                    var rotation = page.GetRotation();
                    var pageWidth = pageSize.GetWidth();
                    var pageHeight = pageSize.GetHeight();
                    // Đảo chiều rộng và chiều cao nếu trang bị xoay
                    //if (rotation == 90 || rotation == 270)
                    //{
                    //(pageWidth, pageHeight) = (pageHeight, pageWidth);
                    //}

                    // Tạo đối tượng Image từ byte[]
                    var imageData = ImageDataFactory.Create(imageBytes);
                    var image = new Image(imageData);

                    // Thiết lập vị trí và kích thước ảnh
                    float x = (float)offsetX;
                    float y = (float)offsetY;

                    // Xử lý tọa độ và xoay ảnh theo rotation của trang
                    if (rotation == 270)
                    {
                        // Trang xoay 270 độ: gốc tọa độ ở góc trên bên trái, trục X hướng xuống, trục Y sang phải
                        x = (float)(pageWidth - height + offsetY);
                        y = (float)(width + offsetY);
                        image.SetRotationAngle((float)(-Math.PI / 2)); // Xoay ngược chiều kim đồng hồ 90 độ
                    }
                    else
                    {
                        x = (float)(pageWidth - width + offsetX);
                        y = (float)(pageHeight - height + offsetY);
                    }
                    image.SetFixedPosition(pageNumber, x, y);
                    // Đặt kích thước ảnh
                    image.ScaleToFit((float)width, (float)height);

                    // Thêm ảnh vào trang
                    var document = new Document(pdfDocument);
                    document.Add(image);
                    document.Close();
                }

                success = true;
            }
            catch
            {
                success = false;
            }

            // Đảm bảo output stream ở đầu
            outputPdfStream.Position = 0;
            inputPdfStream.Position = 0;
            return success;
        }

        //public static void InsertPngToPdf(Stream inputPdfStream, Stream outputPdfStream, byte[] imageBytes, int pageNumber, double offsetX, double offsetY, double width, double height)
        //{
        //    // Đảm bảo stream ở đầu
        //    inputPdfStream.Position = 0;
        //    // Mở PDF
        //    using (var pdf = PdfReader.Open(inputPdfStream, PdfDocumentOpenMode.Modify))
        //    {
        //        if (pageNumber < 1 || pageNumber > pdf.PageCount)
        //            throw new ArgumentOutOfRangeException(nameof(pageNumber), "Page number is out of range.");
        //        var page = pdf.Pages[pageNumber - 1];
        //        #region Kiểm lơp text/vector
        //        // Kiểm tra lớp text/vector
        //        bool hasTextOrVector = false;
        //        bool IsPdfPageTextOrVector(Page page)
        //        {
        //            // Có text hoặc có từ (word) thì là PDF text/vector
        //            return page.GetWords().Any() || !string.IsNullOrWhiteSpace(page.Text);
        //        }
        //        try
        //        {
        //            // Dùng PdfPig để kiểm tra
        //            using (var ms = new MemoryStream())
        //            {
        //                inputPdfStream.Position = 0;
        //                inputPdfStream.CopyTo(ms);
        //                ms.Position = 0;
        //                var pigDoc = UglyToad.PdfPig.PdfDocument.Open(ms);
        //                var pigPage = pigDoc.GetPage(pageNumber);
        //                hasTextOrVector = IsPdfPageTextOrVector(pigPage);
        //            }
        //        }
        //        catch
        //        {
        //            // Nếu lỗi, giả định là không có text
        //            hasTextOrVector = false;
        //        }
        //        #endregion
        //        using (var gfx = XGraphics.FromPdfPage(page))
        //        using (var imgStream = new MemoryStream(imageBytes))
        //        {
        //            var image = XImage.FromStream(imgStream); // Fixed: Directly pass the MemoryStream instance
        //            // Chèn ảnh vào vị trí (x, y) với kích thước (width, height)
        //            double xRight = page.Width.Value - width;
        //            gfx.DrawImage(image, xRight + offsetX, offsetY, width, height);
        //        }
        //        pdf.Save(outputPdfStream, false);
        //    }
        //    outputPdfStream.Position = 0;
        //}
        /// <summary>
        /// Chèn văn bản vào ảnh từ stream, thường dùng để chèn thông tin đầu văn bản đến.
        /// </summary>
        /// <param name="base64Image"></param>
        /// <param name="textToImagePositions"></param>
        /// <returns></returns>
        /// <exception cref="ArgumentException"></exception>
        public static byte[] AddTextToImage(string base64Image, List<TextToImagePosition> textToImagePositions)
        {
            if (string.IsNullOrWhiteSpace(base64Image))
                throw new ArgumentException("Base64 image is null or empty.", nameof(base64Image));
            // Loại bỏ tiền tố nếu có
            if (base64Image.StartsWith("data:image"))
            {
                int commaIndex = base64Image.IndexOf(',');
                if (commaIndex >= 0)
                    base64Image = base64Image.Substring(commaIndex + 1);
            }
            var imageBytes = Convert.FromBase64String(base64Image);
            using var ms = new MemoryStream(imageBytes);
            return AddTextToImage(ms, textToImagePositions);
        }
        /// <summary>
        /// Chèn văn bản vào ảnh từ stream, thường dùng để chèn thông tin đầu văn bản đến.
        /// </summary>
        /// <param name="inputStream"></param>
        /// <param name="textToImagePositions">Đây là danh sách nội dung và tọa độ của text</param>
        /// <returns>Trả về ảnh là stream</returns>
        public static byte[] AddTextToImage(Stream inputStream, List<TextToImagePosition> textToImagePositions)
        {
            // Load ảnh từ stream  
            using var inputData = SKData.Create(inputStream);
            using var bitmap = SKBitmap.Decode(inputData);

            // Tạo canvas để vẽ  
            using var surface = SKSurface.Create(new SKImageInfo(bitmap.Width, bitmap.Height));
            var canvas = surface.Canvas;

            // Vẽ ảnh gốc  
            canvas.Clear(SKColors.Transparent);
            canvas.DrawBitmap(bitmap, 0, 0);

            // Vẽ text lên ảnh (tọa độ điều chỉnh tùy ảnh)
            foreach (var item in textToImagePositions)
            {
                // Font vẽ  
                var font = new SKFont(SKTypeface.FromFamilyName(item.fontFamily, SKFontStyle.Bold), item.fontSize);
                var paint = new SKPaint
                {
                    Color = SKColor.Parse(item.color),
                    IsAntialias = true,
                    TextAlign = SKTextAlign.Left // ✅ Thiết lập TextAlign trong SKPaint
                };

                // ✅ Sử dụng đúng overload của DrawText (chỉ 4 tham số)
                canvas.DrawText(item.text, item.x, item.y, paint);
            }

            // Xuất ra stream PNG  
            using var image = surface.Snapshot();
            using var outputData = image.Encode(SKEncodedImageFormat.Png, 100);
            var outputStream = new MemoryStream();
            outputData.SaveTo(outputStream);
            outputStream.Position = 0;

            return outputStream.ToArray();
        }

        public static MemoryStream InsertNumberAndDate(Stream inputPdfStream, List<TextToImagePosition> textToPositions/* string soVanBan, DateTime ngayVanBan*/)
        {
            // Bắt buộc phải đảm bảo stream có thể Seek
            if (!inputPdfStream.CanSeek)
                throw new ArgumentException("Không có file PDF đầu vào.", nameof(inputPdfStream));

            // Tạo 2 bản sao stream
            //var pdfPigStream = new MemoryStream();
            var pdfSharpStream = new MemoryStream();
            //inputPdfStream.CopyTo(pdfPigStream);
            inputPdfStream.Position = 0;
            inputPdfStream.CopyTo(pdfSharpStream);

            // ----- 2. Dùng PDFsharp để chèn dữ liệu vào vị trí -----
            var outputPdfStream = new MemoryStream();
            pdfSharpStream.Position = 0;

            using var pdfDocument = PdfSharp.Pdf.IO.PdfReader.Open(pdfSharpStream, PdfDocumentOpenMode.Modify);
            var pdfPage = pdfDocument.Pages[0];
            var gfx = XGraphics.FromPdfPage(pdfPage);


            // Giả định vị trí vẽ (tùy bạn xác định thêm bằng PdfPig nếu muốn chính xác)
            foreach (var item in textToPositions)
            {
                // Vẽ từng text vào vị trí tương ứng
                string hex = item.color;

                // Bỏ ký tự '#' nếu có
                if (hex.StartsWith("#"))
                    hex = hex.Substring(1);

                // Tách thành R, G, B
                byte r = Convert.ToByte(hex.Substring(0, 2), 16);
                byte g = Convert.ToByte(hex.Substring(2, 2), 16);
                byte b = Convert.ToByte(hex.Substring(4, 2), 16);
                var font = new XFont(item.fontFamily, item.fontSize);

                // Tạo XColor và XSolidBrush
                XColor color = XColor.FromArgb(r, g, b);
                XSolidBrush brush = new XSolidBrush(color);
                item.text = (item.text == null) ? string.Empty : item.text;
                gfx.DrawString(item.text, font, brush, new XPoint(item.x, item.y));
            }

            pdfDocument.Save(outputPdfStream);
            outputPdfStream.Position = 0;

            return outputPdfStream;
        }

        public static string ConvertTextToImageBase64(string text, float fontSize = 12, string fontFamily = "Times New Roman", string color = "#000000", string backgroundColor = "transparent", bool isBold = true)
        {
            if (string.IsNullOrEmpty(text))
                return string.Empty;

            try
            {
                // Tạo ảnh với kích thước phù hợp và độ phân giải cao
                int scale = 2; // Tăng độ phân giải 2x để text sắc nét hơn
                int width = Math.Max((int)(text.Length * fontSize * 0.65 * scale), 250);
                int height = (int)(fontSize * 2.0 * scale);

                using var surface = SKSurface.Create(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Premul));
                var canvas = surface.Canvas;

                // Đặt màu nền
                if (backgroundColor != "transparent")
                {
                    canvas.Clear(SKColor.Parse(backgroundColor));
                }
                else
                {
                    canvas.Clear(SKColors.Transparent);
                }

                // Tạo font với chất lượng cao - in đậm
                var style = isBold ? SKFontStyle.Bold : SKFontStyle.Normal;
                var typeface = SKTypeface.FromFamilyName(fontFamily, style);
                var font = new SKFont(typeface, fontSize * scale);
                var paint = new SKPaint
                {
                    Color = SKColor.Parse(color),
                    IsAntialias = true,
                    IsDither = true,
                    FilterQuality = SKFilterQuality.High,
                    TextAlign = SKTextAlign.Center,
                    SubpixelText = true,
                    HintingLevel = SKPaintHinting.Full
                };

                // Vẽ text vào giữa ảnh với offset chính xác
                float x = width / 2f;
                float y = height - (height - fontSize * scale) / 2f - 5; // Offset để text căn giữa tốt hơn
                canvas.DrawText(text, x, y, font, paint);

                // Chuyển đổi thành base64 với chất lượng cao
                using var image = surface.Snapshot();
                using var outputData = image.Encode(SKEncodedImageFormat.Png, 100);
                var imageBytes = outputData.ToArray();

                return Convert.ToBase64String(imageBytes);
            }
            catch (Exception ex)
            {
                // Log error nếu cần
                return string.Empty;
            }
        }

    }
}
