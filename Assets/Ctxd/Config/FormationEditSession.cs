// THUẦN C# — không `UnityEngine`, không `UnityEditor`, không `#if`. Việc gói/mở phiên nằm ở đây
// chứ không nằm trong tab Editor để `dotnet test` khoá được: thứ này chỉ chạy đúng vào lúc KHÔNG ai
// nhìn (Unity biên dịch lại script), nên nếu nó hỏng thì hỏng trong im lặng.
using System;
using System.Collections.Generic;
using Ctxd.Battle.Sim.Net;
using Ctxd.Server;

namespace Ctxd.Config
{
    /// <summary>
    /// Ảnh chụp một PHIÊN SỬA DỞ, đủ để dựng lại sau khi Unity nạp lại miền ứng dụng.
    /// <para><b>Vì sao cần:</b> mỗi lần biên dịch lại script — người dùng sửa một dòng C#, hoặc chỉ
    /// cần Unity nhập lại asset — là toàn bộ đối tượng C# trong Editor bị vứt đi và dựng lại. Cửa sổ
    /// tỉnh dậy thấy mọi trường bằng null rồi dựng mô hình mới tinh, và hai mươi phút xếp quân biến
    /// mất KHÔNG MỘT LỜI. Trong Unity đây không phải chuyện hiếm, đây là chuyện hàng ngày.</para>
    /// <para><b>Cố ý TỐI THIỂU:</b> chỉ gói đội hình đang sửa, ô đang chọn, thế đang xem và cờ bẩn.
    /// LỊCH SỬ HOÀN TÁC KHÔNG được gói — nó có thể tới 64 ảnh chụp và phải sống qua một cái khe
    /// chuỗi ký tự. Mất lịch sử hoàn tác là chuyện phiền; mất hai mươi phút xếp quân là chuyện khác
    /// hẳn. Nơi gọi PHẢI nói cho người dùng biết là lịch sử đã mất (xem cờ <see cref="Dirty"/>).</para>
    /// </summary>
    public sealed class FormationEditSession
    {
        /// <summary>Id đội hình lúc gói. Là khoá tra CHÍNH vì nó bền hơn chỉ số: người dùng có thể đã
        /// thêm/bớt đội hình khác trong file giữa chừng.</summary>
        public string Id;

        /// <summary>Chỉ số trong thư viện lúc gói — chỉ dùng khi tra theo <see cref="Id"/> trượt, tức
        /// đúng ca người dùng vừa ĐỔI Id trong ô nhập rồi Unity biên dịch lại.</summary>
        public int ChiSo = -1;

        /// <summary>Nội dung đội hình ĐANG SỬA (đã gồm mọi thay đổi chưa lưu).</summary>
        public FormationDto DoiHinh;

        /// <summary>Lúc gói có thay đổi chưa ghi ra đĩa hay không. Phải gói, vì mô hình dựng lại từ
        /// ảnh chụp luôn tưởng mình sạch.</summary>
        public bool Dirty;

        public int Selected = -1;
        public bool TheChien;

        /// <summary>Gói mô hình đang sửa thành một chuỗi. <c>null</c> nghĩa là "không có gì để giữ"
        /// — nơi gọi cứ ghi thẳng, mở lại sẽ ra <c>null</c>.</summary>
        public static string Pack(FormationEditModel m, int chiSo)
        {
            if (m == null) return null;
            var p = new FormationEditSession
            {
                Id = m.Id,
                ChiSo = chiSo,
                DoiHinh = m.ToDto(),
                Dirty = m.Dirty,
                Selected = m.Selected,
                TheChien = m.TheChien,
            };
            try { return Wire.Serialize(p); }
            catch { return null; }          // gói hỏng thì thà mất phiên còn hơn làm sập cửa sổ Editor
        }

        /// <summary>Mở lại một chuỗi đã gói. <c>null</c> với MỌI thứ không dùng được (rỗng, rác, thiếu
        /// đội hình) — không bao giờ ném, vì hàm này chạy trong <c>OnEnable</c> của cửa sổ.</summary>
        public static FormationEditSession Unpack(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            try
            {
                var p = Wire.Deserialize<FormationEditSession>(s);
                return p == null || p.DoiHinh == null ? null : p;
            }
            catch { return null; }
        }

        /// <summary>
        /// Chỗ của đội hình này trong thư viện vừa nạp lại. Tra theo <see cref="Id"/> trước (bền khi
        /// thư viện bị xáo thứ tự), rơi về <see cref="ChiSo"/> khi trượt — đó đúng là ca người dùng
        /// vừa gõ một Id mới rồi Unity biên dịch lại, và ta vẫn phải trả họ về ĐÚNG chỗ cũ.
        /// <para>-1 = không còn chỗ nào nhận: đội hình đã bị xoá khỏi file từ bên ngoài. Nơi gọi phải
        /// NÓI RA chứ không được lặng lẽ dựng lại vào một chỗ bất kỳ.</para>
        /// </summary>
        public int TimChoTrong(List<FormationDto> thuVien)
        {
            if (thuVien == null || thuVien.Count == 0) return -1;
            if (!string.IsNullOrEmpty(Id))
                for (int i = 0; i < thuVien.Count; i++)
                    if (thuVien[i] != null && string.Equals(thuVien[i].Id, Id, StringComparison.OrdinalIgnoreCase))
                        return i;
            return ChiSo >= 0 && ChiSo < thuVien.Count ? ChiSo : -1;
        }

        /// <summary>Dựng lại mô hình từ ảnh chụp, kèm ô đang chọn / thế đang xem / cờ bẩn.
        /// <para>Ngăn xếp hoàn tác KHÔNG dựng lại được (xem ghi chú đầu lớp) — mô hình trả về có
        /// <c>CanUndo == false</c> nhưng <c>Dirty</c> ĐÚNG như lúc gói.</para></summary>
        public FormationEditModel DungLaiMoHinh()
        {
            var m = FormationEditModel.Open(DoiHinh);
            m.TheChien = TheChien;
            m.Selected = Selected >= 0 && Selected < m.Cells.Count ? Selected : -1;
            if (Dirty) m.MarkUnsaved();
            return m;
        }
    }
}
