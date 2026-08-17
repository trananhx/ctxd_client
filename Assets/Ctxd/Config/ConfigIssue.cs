using System;
using System.Collections.Generic;

namespace Ctxd.Config
{
    public enum IssueLevel { Error, Warning }

    /// <summary>Một phát hiện của bộ soát lỗi. <see cref="Path"/> đủ để tool nhảy tới đúng chỗ sai.</summary>
    public sealed class ConfigIssue
    {
        public IssueLevel Level;
        /// <summary>File chứa lỗi, vd "roster.json".</summary>
        public string File = "";
        /// <summary>Đường dẫn trong file, vd "Generals[0].Troop".</summary>
        public string Path = "";
        public string Message = "";
        /// <summary>Gợi ý sửa, vd "ý bạn là ThuongBinh?". Rỗng nếu không đoán được.</summary>
        public string Suggestion = "";

        public override string ToString()
            => $"[{(Level == IssueLevel.Error ? "LỖI" : "cảnh báo")}] {File}:{Path} — {Message}"
             + (string.IsNullOrEmpty(Suggestion) ? "" : $" ({Suggestion})");
    }

    /// <summary>
    /// Đoán ý người gõ sai. Đây là thứ cứu người được bàn giao khỏi ngồi mò hàng giờ:
    /// server hiện nay im lặng nuốt enum sai, còn ở đây ta nói thẳng "ý bạn là X phải không".
    /// </summary>
    public static class Suggest
    {
        /// <summary>
        /// Những cái gõ sai vì HIỂU SAI chứ không phải vì trượt phím — máy đếm chữ cái không đoán nổi,
        /// phải khai tay. Giữ danh sách này NGẮN: chỉ những cái đã thật sự cắn người trong dự án.
        /// <para>"BoBinh": bộ binh trong game này tên là ThuongBinh. Đếm chữ cái thì "BoBinh" cách
        /// "KyBinh" đúng 2 bước mà cách "ThuongBinh" tới 5 bước, nên khoảng cách chỉnh sửa luôn đoán
        /// thành KyBinh — nới ngưỡng cũng vô ích, vì ngưỡng chỉ quyết định CÓ NHẬN hay không, không
        /// đổi được ứng viên gần nhất. Đây là lỗi NGHĨA, phải chữa bằng từ điển.</para>
        /// </summary>
        private static readonly Dictionary<string, string> BiDanh =
            new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                { "BoBinh", "ThuongBinh" },
            };

        /// <summary>Ứng viên gần nhất, hoặc null nếu không cái nào đủ gần.
        /// Ngưỡng: khoảng cách ≤ 1/3 độ dài ứng viên — đủ rộng để bắt lỗi gõ, đủ hẹp để không đoán bừa.</summary>
        public static string Closest(string typo, IEnumerable<string> candidates)
        {
            if (string.IsNullOrEmpty(typo) || candidates == null) return null;

            // Từ điển đi TRƯỚC. Vẫn phải có mặt trong danh sách hợp lệ mới gợi ý: gợi một cái tên
            // không được phép khai ở chỗ đó thì người config sửa theo xong lại sai tiếp.
            if (BiDanh.TryGetValue(typo.Trim(), out var bidanh))
                foreach (var c in candidates)
                    if (string.Equals(c, bidanh, StringComparison.OrdinalIgnoreCase)) return c;

            string best = null; int bestD = int.MaxValue;
            foreach (var c in candidates)
            {
                if (string.IsNullOrEmpty(c)) continue;
                int d = Distance(typo.ToLowerInvariant(), c.ToLowerInvariant());
                if (d < bestD) { bestD = d; best = c; }
            }
            if (best == null) return null;
            int limit = Math.Max(1, best.Length / 3);
            return bestD <= limit ? best : null;
        }

        /// <summary>
        /// Khoảng cách chỉnh sửa Damerau-Levenshtein (biến thể OSA) — ba hàng đệm, không dựng cả ma trận.
        /// <para>ĐẢO CHỖ hai chữ cái liền nhau tính là MỘT bước, vì đó là kiểu gõ nhầm phổ biến nhất
        /// của con người: hai ngón tay đặt xuống sai thứ tự. Levenshtein trần đếm nó thành hai bước,
        /// mà với tên trường ngắn thì hai bước đã vượt ngưỡng — hoá ra gợi ý câm lặng đúng vào lúc
        /// cần nó nhất ("Scpoe" mà không đoán ra "Scope" thì bảng gợi ý coi như vô dụng).</para>
        /// </summary>
        private static int Distance(string a, string b)
        {
            if (a == b) return 0;
            if (a.Length == 0) return b.Length;
            if (b.Length == 0) return a.Length;

            var prev2 = new int[b.Length + 1];   // hàng i-2, chỉ dùng cho nước đảo chỗ
            var prev = new int[b.Length + 1];
            var cur = new int[b.Length + 1];
            for (int j = 0; j <= b.Length; j++) prev[j] = j;

            for (int i = 1; i <= a.Length; i++)
            {
                cur[0] = i;
                for (int j = 1; j <= b.Length; j++)
                {
                    int cost = a[i - 1] == b[j - 1] ? 0 : 1;
                    int v = Math.Min(Math.Min(cur[j - 1] + 1, prev[j] + 1), prev[j - 1] + cost);
                    if (i > 1 && j > 1 && a[i - 1] == b[j - 2] && a[i - 2] == b[j - 1])
                        v = Math.Min(v, prev2[j - 2] + 1);
                    cur[j] = v;
                }
                var t = prev2; prev2 = prev; prev = cur; cur = t;
            }
            return prev[b.Length];
        }
    }
}
