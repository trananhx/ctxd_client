using System;
using System.IO;

namespace Ctxd.Config
{
    /// <summary>
    /// Luật cho tính năng "chọn thư mục dữ liệu" của Bàn Công Cụ — phần suy nghĩ, tách khỏi phần vẽ.
    ///
    /// <para><b>Vì sao cần tính năng này:</b> mấy file JSON ở đây là <i>dữ liệu client sinh ra để đưa
    /// cho server</i> — không một dòng mã Unity nào đọc chúng lúc chạy. Đường đi của chúng là: tool
    /// ghi ra → chép nguyên thư mục lên server. Khi server và client tách hẳn ra hai chỗ, cách dò
    /// "đi ngược lên tìm thư mục chung" không còn cây thư mục chung nào để mà đi, và cái nút chọn
    /// thư mục thành cầu nối duy nhất.</para>
    ///
    /// <para><b>Vì sao CHUẨN HOÁ là phần đáng giá nhất ở đây:</b> hộp thoại chọn thư mục của Unity
    /// trả về đường dẫn dùng gạch XUÔI và đôi khi kèm gạch cuối; hàm dò tự động lại dựng đường bằng
    /// <c>Path.Combine</c> nên ra gạch NGƯỢC, không gạch cuối. So thẳng hai chuỗi ấy là cùng một thư
    /// mục nhưng bị kết luận là khác nhau — tool sẽ dán chữ "(khác mặc định)" vĩnh viễn dù người dùng
    /// đang đứng đúng chỗ mặc định. Cảnh báo sai kiểu đó dạy người ta bỏ qua cảnh báo.</para>
    /// </summary>
    public static class ThuMucDuLieu
    {
        /// <summary>Những file đủ để nhận ra "đây là một thư mục dữ liệu config", không phải thư mục
        /// bất kỳ. Chỉ cần thấy MỘT cái là đủ — thư mục có thể mới dựng và chưa đủ bộ.</summary>
        public static readonly string[] FileNhanDien =
            { "formations.json", "roster.json", "stages.json", "scenario.json" };

        /// <summary>
        /// Đưa một đường dẫn về dạng DUY NHẤT để so sánh và cất giữ: giải quyết <c>..</c> và <c>.</c>,
        /// thống nhất kiểu gạch, bỏ gạch cuối (trừ gốc ổ đĩa).
        /// <para>Rỗng / null / đường dẫn hỏng đều ra <c>""</c> chứ KHÔNG ném lỗi: hàm này bị gọi từ
        /// trong <c>OnGUI</c>, và một ngoại lệ ở đó là vỡ cả cửa sổ Editor giữa lúc vẽ.</para>
        /// </summary>
        public static string ChuanHoa(string duong)
        {
            if (string.IsNullOrWhiteSpace(duong)) return "";
            try
            {
                string d = duong.Trim()
                                .Replace(Path.AltDirectorySeparatorChar, Path.DirectorySeparatorChar)
                                .Replace('/', Path.DirectorySeparatorChar)
                                .Replace('\\', Path.DirectorySeparatorChar);
                d = Path.GetFullPath(d);

                // Bỏ gạch cuối, NHƯNG giữ của gốc ổ đĩa: "C:\" mà cắt thành "C:" là đổi nghĩa —
                // "C:" nghĩa là thư mục ĐANG ĐỨNG của ổ C, không phải gốc ổ C.
                string goc = Path.GetPathRoot(d) ?? "";
                if (d.Length > goc.Length) d = d.TrimEnd(Path.DirectorySeparatorChar);
                return d;
            }
            catch (ArgumentException) { return ""; }        // ký tự không hợp lệ trong đường dẫn
            catch (NotSupportedException) { return ""; }    // dạng đường dẫn không dùng được
            catch (PathTooLongException) { return ""; }
            catch (System.Security.SecurityException) { return ""; }
        }

        /// <summary>Hai đường dẫn có trỏ vào cùng một thư mục không.
        /// <para>So không phân biệt hoa thường vì Windows không phân biệt — đây là hệ điều hành công
        /// cụ này chạy. Trên hệ phân biệt hoa thường thì luật này rộng tay hơn thực tế một chút, và
        /// hướng rộng tay là hướng an toàn: nó chỉ làm tool BỚT dán chữ "(khác mặc định)", chứ không
        /// làm mất dữ liệu của ai.</para></summary>
        public static bool CungMotCho(string a, string b)
            => string.Equals(ChuanHoa(a), ChuanHoa(b), StringComparison.OrdinalIgnoreCase);

        /// <summary>
        /// Thư mục này dùng được không.
        /// <returns><c>null</c> = dùng được. Ngược lại là câu nói rõ vì sao, viết cho người KHÔNG
        /// biết lập trình, và LUÔN nêu đường dẫn ra thay vì bắt họ đoán mình vừa chọn nhầm cái gì.</returns>
        /// </summary>
        public static string LyDoKhongDungDuoc(string duong)
        {
            if (string.IsNullOrWhiteSpace(duong)) return "chưa chọn thư mục nào.";

            string d = ChuanHoa(duong);
            if (d.Length == 0) return $"đường dẫn không hợp lệ: \"{duong.Trim()}\"";

            try
            {
                if (Directory.Exists(d)) return null;
                if (File.Exists(d))
                    return $"\"{d}\" là một FILE chứ không phải thư mục — hãy chọn thư mục CHỨA các "
                         + "file .json, đừng chọn thẳng một file.";
                return $"thư mục không tồn tại: \"{d}\"";
            }
            catch (IOException e) { return $"không đọc được \"{d}\": {e.Message}"; }
            catch (UnauthorizedAccessException) { return $"không có quyền đọc \"{d}\"."; }
        }

        /// <summary>Thư mục có ít nhất một file config quen mặt hay không.
        /// <para>Dùng để CẢNH BÁO MỀM chứ không phải để chặn: người dùng có thể cố ý trỏ vào một thư
        /// mục trống để dựng bộ dữ liệu mới từ đầu, và chặn họ lúc đó là chặn một việc chính đáng.</para></summary>
        public static bool CoFileConfig(string duong)
        {
            string d = ChuanHoa(duong);
            if (d.Length == 0) return false;
            try
            {
                if (!Directory.Exists(d)) return false;
                foreach (string ten in FileNhanDien)
                    if (File.Exists(Path.Combine(d, ten))) return true;
                return false;
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        /// <summary>
        /// Khoá để cất lựa chọn vào <c>EditorPrefs</c>, gắn theo dự án nên hai dự án mở trên cùng
        /// một máy không giẫm lên nhau.
        ///
        /// <para><b>Không dùng <c>string.GetHashCode()</c></b>: trong .NET Core nó được xáo trộn theo
        /// từng tiến trình, nên mỗi lần mở Unity là một khoá khác — người dùng chọn thư mục xong,
        /// đóng Unity, mở lại và thấy nó lặng lẽ quay về mặc định mà không hiểu vì sao. Dưới đây là
        /// FNV-1a: ngắn, không phụ thuộc nền tảng, và cho cùng một kết quả mãi mãi.</para>
        /// </summary>
        public static string KhoaNho(string duongDanDuAn)
            => "Ctxd.BanCongCu.ThuMucDuLieu." + BamOnDinh(ChuanHoa(duongDanDuAn).ToLowerInvariant());

        /// <summary>FNV-1a 64-bit. Đây là khoá lưu trữ, không phải bảo mật — chỉ cần ổn định và ít đụng.</summary>
        static string BamOnDinh(string s)
        {
            ulong h = 14695981039346656037UL;
            foreach (char c in s)
            {
                h ^= c;
                h *= 1099511628211UL;
            }
            return h.ToString("x16");
        }
    }
}
