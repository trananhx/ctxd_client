using System.Collections.Generic;
using System.Linq;

namespace Ctxd.Config
{
    /// <summary>
    /// Luật cho nút "Lưu tất cả" ở trang chào — phần suy nghĩ, tách khỏi phần vẽ.
    ///
    /// <para><b>Vì sao cần luật riêng:</b> hai tab có thể cùng sửa MỘT file (tab Tướng và tab FX đều
    /// sửa <c>roster.json</c>; tab Tướng và tab Màn Chơi đều sửa file kịch bản). Khi cả hai đang dở,
    /// mỗi tab giữ một bản JSON riêng trong bộ nhớ — bản của tab này KHÔNG chứa sửa đổi của tab kia.
    /// Ghi lần lượt thì bản ghi sau đè sạch bản ghi trước. Không có thứ tự nào cứu được: đây không
    /// phải lỗi thứ tự, mà là hai bản dữ liệu đã rẽ nhánh từ trước đó.</para>
    ///
    /// <para><b>Vì sao phải chặn TRƯỚC khi ghi cái đầu tiên:</b> chốt chặn xung đột ở từng tab sẽ bắt
    /// được — nhưng chỉ bắt được ở tab thứ HAI, sau khi tab thứ nhất đã ghi xuống đĩa rồi. Người dùng
    /// nhận về một trạng thái nửa vời: một tab sạch, một tab vừa dơ vừa không lưu nổi, và không hiểu
    /// vì sao "Lưu tất cả" lại chỉ lưu được một nửa. Thà không ghi gì và nói rõ một câu.</para>
    /// </summary>
    public static class LuuTatCa
    {
        /// <summary>Một tab đang dở, kèm những file nó sẽ ghi khi bấm Lưu.</summary>
        public sealed class TabDangDo
        {
            public string Ten;
            public IReadOnlyList<string> FileSeGhi;

            public TabDangDo(string ten, params string[] fileSeGhi)
            {
                Ten = ten;
                FileSeGhi = fileSeGhi ?? new string[0];
            }
        }

        /// <summary>
        /// Soi xem lưu tất cả có an toàn không.
        /// <returns><c>null</c> = lưu được. Ngược lại là câu giải thích cho người KHÔNG biết lập
        /// trình, nêu rõ file nào, hai tab nào, và phải làm gì tiếp.</returns>
        /// </summary>
        public static string VaCham(IReadOnlyList<TabDangDo> tabs)
        {
            if (tabs == null || tabs.Count < 2) return null;

            // file → danh sách tab sẽ ghi nó. So tên file không phân biệt hoa thường (Windows).
            var theoFile = new Dictionary<string, List<string>>(System.StringComparer.OrdinalIgnoreCase);
            foreach (var t in tabs)
            {
                if (t?.FileSeGhi == null || string.IsNullOrEmpty(t.Ten)) continue;
                foreach (string f in t.FileSeGhi)
                {
                    if (string.IsNullOrEmpty(f)) continue;
                    if (!theoFile.TryGetValue(f, out var ds)) theoFile[f] = ds = new List<string>();
                    // Cùng một tab khai trùng file hai lần thì không phải va chạm.
                    if (!ds.Contains(t.Ten)) ds.Add(t.Ten);
                }
            }

            var dungDo = theoFile.Where(kv => kv.Value.Count > 1)
                                 .OrderBy(kv => kv.Key, System.StringComparer.OrdinalIgnoreCase)
                                 .ToList();
            if (dungDo.Count == 0) return null;

            var cau = new List<string>
            {
                "KHÔNG lưu gì cả — có hai tab đang sửa dở CÙNG MỘT FILE:"
            };
            foreach (var kv in dungDo)
                cau.Add($"  • {kv.Key} ← {string.Join(" và ", kv.Value)}");
            cau.Add("");
            cau.Add("Mỗi tab đang giữ một bản riêng của file đó, và bản của tab này không có sửa đổi "
                  + "của tab kia. Ghi cả hai thì bản ghi sau xoá sạch bản ghi trước — đổi thứ tự cũng "
                  + "không cứu được.");
            cau.Add("");
            cau.Add("Cách làm: sang một tab, bấm Lưu ở đó. Rồi sang tab kia bấm \"Nạp lại từ đĩa\" để "
                  + "lấy về bản vừa ghi, làm lại phần việc của nó, rồi mới lưu.");
            return string.Join("\n", cau);
        }
    }
}
