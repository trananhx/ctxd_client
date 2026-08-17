// THUẦN C# — không `UnityEngine`, không `UnityEditor`, không `#if`. Việc gói/mở phiên nằm ở đây
// chứ không trong tab Editor để `dotnet test` khoá được: thứ này chỉ chạy đúng vào lúc KHÔNG ai
// nhìn (Unity biên dịch lại script), nên nếu nó hỏng thì hỏng trong im lặng.
using System;
using Ctxd.Battle.Sim.Net;
using Newtonsoft.Json.Linq;

namespace Ctxd.Config
{
    /// <summary>
    /// Ảnh chụp một PHIÊN SỬA TƯỚNG dở dang, đủ để dựng lại sau khi Unity nạp lại miền ứng dụng.
    /// <para><b>Vì sao cần:</b> mỗi lần biên dịch lại script — sửa một dòng C#, hay chỉ cần Unity
    /// nhập lại asset — là mọi đối tượng C# trong Editor bị vứt đi và dựng lại. Cửa sổ tỉnh dậy thấy
    /// null rồi đọc lại file từ đĩa, và hai mươi phút cân chỉnh chỉ số biến mất KHÔNG MỘT LỜI. Tab
    /// Đội hình đã ăn đúng đòn này một lần; <c>roster.json</c> còn nhiều dữ liệu hơn.</para>
    /// <para><b>Gói CẢ TÀI LIỆU chứ không chỉ tướng đang mở</b> — cùng lý do với
    /// <see cref="FormationEditSession.ThuVien"/>: sửa tướng A, chuyển sang B, rồi biên dịch lại thì
    /// ảnh chụp chỉ giữ B còn A bốc hơi. Cái giá là vài KB chui qua khe chuỗi ký tự; công cân chỉnh
    /// bị mất đắt hơn nhiều.</para>
    /// </summary>
    public sealed class RosterEditSession
    {
        /// <summary>File đang mở ("roster.json" / "stage_quando.json"). Phải gói: người dùng có thể
        /// đã chuyển sang file khác trước khi Unity biên dịch lại, và khôi phục nhầm file là ghi đè
        /// bậy khi bấm Lưu.</summary>
        public string File;

        /// <summary>Cả tài liệu đang sửa, dạng chuỗi JSON. Chuỗi chứ không phải <see cref="JObject"/>
        /// vì khe phiên của Unity chỉ nhận chuỗi, và một vòng qua chuỗi cũng là phép thử miễn phí
        /// rằng thứ ta đang giữ vẫn còn là JSON hợp lệ.</summary>
        public string Doc;

        /// <summary>Id của tướng đang mở, để tìm lại đúng nó. Kèm cả chỉ số vì Id có thể rỗng hoặc
        /// vừa bị đổi dở.</summary>
        public string TuongId;

        public int ChiSo = -1;

        /// <summary>Lúc gói có thay đổi chưa ghi ra đĩa hay không. Phải gói, vì mô hình dựng lại từ
        /// ảnh chụp luôn tưởng mình sạch.</summary>
        public bool Dirty;

        /// <summary>Ô lọc đang gõ. Gói luôn cho khỏi phải gõ lại — rẻ, và mất nó thì người dùng
        /// tưởng danh sách vừa nhảy lung tung.</summary>
        public string Loc;

        /// <summary>
        /// "Dấu" của file lúc nơi gọi ĐỌC nó (xem <see cref="ConfigDocStore.DauFile"/>).
        /// <para>Chốt chặn xung đột: lúc phục hồi, đem so với dấu của file BÂY GIỜ. Khác nhau nghĩa
        /// là trong lúc Unity biên dịch lại đã có người khác sửa file — server ghi đè,
        /// <c>git checkout</c>, hay người thứ hai đang mở cùng dự án. Đè bản sửa dở lên đó là xoá
        /// việc của họ trong im lặng, nên nơi gọi PHẢI hỏi.</para>
        /// </summary>
        public string DauFile;

        /// <summary>
        /// Gói mô hình đang sửa thành một chuỗi. <c>null</c> = "không có gì đáng giữ".
        /// <para>Chỉ gói khi CÓ thay đổi chưa lưu: tài liệu sạch thì đọc lại từ đĩa ra đúng thế, mà
        /// gói thừa lại tạo cớ hỏi một câu xung đột hoàn toàn vô lý khi người dùng chẳng sửa gì.</para>
        /// </summary>
        public static string Pack(RosterEditModel m, string loc, string dauFile)
        {
            if (m == null || !m.Dirty) return null;
            var muc = m.DangMo;
            var p = new RosterEditSession
            {
                File = m.File,
                Doc = m.Doc == null ? null : m.Doc.ToString(Newtonsoft.Json.Formatting.None),
                TuongId = muc == null ? null : muc.Id,
                ChiSo = m.Selected,
                Dirty = true,
                Loc = loc,
                DauFile = dauFile,
            };
            try { return Wire.Serialize(p); }
            catch { return null; }      // gói hỏng thì thà mất phiên còn hơn làm sập cửa sổ Editor
        }

        /// <summary>Mở lại một chuỗi đã gói. <c>null</c> với MỌI thứ không dùng được — không bao giờ
        /// ném, vì hàm này chạy trong <c>OnEnable</c> của cửa sổ.</summary>
        public static RosterEditSession Unpack(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            try
            {
                var p = Wire.Deserialize<RosterEditSession>(s);
                return p == null || string.IsNullOrWhiteSpace(p.Doc) || string.IsNullOrWhiteSpace(p.File)
                     ? null : p;
            }
            catch { return null; }
        }

        /// <summary>Từ lúc gói tới giờ, file trên đĩa có bị ai sửa TỪ BÊN NGOÀI không.</summary>
        public bool FileDaDoiTuBenNgoai(string dauFileBayGio)
            => !string.Equals(DauFile ?? "", dauFileBayGio ?? "", StringComparison.Ordinal);

        /// <summary>Dựng lại mô hình từ ảnh chụp, kèm tướng đang mở và cờ bẩn. <c>null</c> khi chuỗi
        /// JSON bên trong đã hỏng — nơi gọi phải KÊU chứ đừng lặng lẽ bỏ qua, vì lúc đó bản sửa dở
        /// thật sự đã mất.</summary>
        public RosterEditModel DungLaiMoHinh()
        {
            JObject doc;
            try { doc = JObject.Parse(Doc); }
            catch { return null; }

            var m = RosterEditModel.Open(File, doc);
            if (m == null) return null;

            // Tra theo Id trước (bền khi danh sách bị xáo), rơi về chỉ số khi trượt — đó đúng là ca
            // người dùng vừa gõ một Id mới rồi Unity biên dịch lại.
            int i = m.ChiSoTheoId(TuongId);
            if (i < 0) i = ChiSo >= 0 && ChiSo < m.Tuong.Count ? ChiSo : -1;
            m.Selected = i;

            if (Dirty) m.DanhDauSua();
            return m;
        }
    }
}
