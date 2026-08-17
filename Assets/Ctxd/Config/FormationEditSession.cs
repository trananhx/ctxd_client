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

        /// <summary>
        /// Lúc gói, đội hình này CHƯA HỀ CÓ trong file trên đĩa — người dùng vừa bấm "Thêm mới"
        /// hoặc "Nhân bản" mà chưa kịp Lưu.
        /// <para><b>Cờ này chia đôi hai ca trông y hệt nhau</b> — cùng là "tra Id trong file không
        /// thấy gì" — mà cách xử phải NGƯỢC nhau:</para>
        /// <list type="number">
        /// <item>cờ BẬT: đội hình mới tinh, chưa ai ghi ra đĩa. Vứt đi là mất trắng công người ta
        /// vừa xếp, nên phải ĐẶT LẠI vào thư viện, giữ nguyên nội dung và giữ nguyên trạng thái
        /// chưa lưu.</item>
        /// <item>cờ TẮT: đội hình từng có trên đĩa mà nay không còn — ai đó vừa xoá nó khỏi file
        /// hoặc đổi Id từ bên ngoài. Ở đây TUYỆT ĐỐI không được lặng lẽ hồi sinh: làm thế là dựng
        /// lại thứ người ta cố ý xoá, rồi lần Lưu sau ghi đè lên file của họ. Nơi gọi phải kêu to
        /// và để người dùng tự quyết.</item>
        /// </list>
        /// </summary>
        public bool ChuaCoTrongFile;

        /// <summary>
        /// CẢ THƯ VIỆN đang sửa (đã gồm mọi đội hình thêm/xoá/đổi Id chưa lưu), hay <c>null</c> khi
        /// không có gì đáng giữ ở mức thư viện.
        /// <para><b>Vì sao phải gói cả thư viện</b> chứ không chỉ đội hình đang mở: thêm đội hình A,
        /// chuyển sang B, rồi Unity biên dịch lại — ảnh chụp chỉ giữ B, còn A thì BỐC HƠI, không một
        /// lời nào. Gói một đội hình chỉ chữa được ca "cái đang nhìn"; gói cả thư viện xoá hẳn cả
        /// lớp lỗi đó. Cái giá: một file cấu hình cỡ vài KB chui qua khe chuỗi ký tự — rẻ hơn nhiều
        /// so với công xếp quân bị mất.</para>
        /// </summary>
        public FormationLibraryDto ThuVien;

        /// <summary>Lúc gói, thư viện có thay đổi cấu trúc chưa ghi ra đĩa hay không. Phải gói y như
        /// <see cref="Dirty"/>: thư viện dựng lại từ ảnh chụp cũng luôn tưởng mình sạch.</summary>
        public bool ThuVienBan;

        /// <summary>
        /// "Dấu" của formations.json lúc nơi gọi ĐỌC nó (xem <see cref="ConfigDocStore.DauFile"/>).
        /// <para>Chốt chặn xung đột: lúc phục hồi, đem so với dấu của file BÂY GIỜ. Khác nhau nghĩa
        /// là trong lúc Unity biên dịch lại đã có người khác sửa file — server ghi đè,
        /// <c>git checkout</c>, hay người thứ hai đang mở cùng dự án. Đè bản sửa dở lên đó là xoá
        /// việc của họ trong im lặng, nên nơi gọi PHẢI hỏi.</para>
        /// </summary>
        public string DauFile;

        /// <summary>Gói mô hình đang sửa thành một chuỗi. <c>null</c> nghĩa là "không có gì để giữ"
        /// — nơi gọi cứ ghi thẳng, mở lại sẽ ra <c>null</c>.
        /// <para><paramref name="chuaCoTrongFile"/> mặc định false = "đội hình này đã có trên đĩa",
        /// tức đường AN TOÀN (không hồi sinh gì hết). Nơi gọi phải chủ động nói ngược lại — xem
        /// <see cref="ChuaCoTrongFile"/>.</para></summary>
        public static string Pack(FormationEditModel m, int chiSo, bool chuaCoTrongFile = false)
            => Pack(m, chiSo, chuaCoTrongFile, null, false, null);

        /// <summary>Gói CẢ THƯ VIỆN đang sửa cùng với đội hình đang mở — lối cửa sổ Editor dùng.
        /// <para>Không còn đòi phải có mô hình: xoá đội hình CUỐI CÙNG xong thì chẳng còn gì mở, mà
        /// lần xoá ấy vẫn là thay đổi chưa lưu và vẫn phải sống qua lần biên dịch lại. Chỉ khi KHÔNG
        /// có cả mô hình lẫn thư viện thì mới thật sự không có gì để giữ.</para></summary>
        public static string Pack(FormationEditModel m, int chiSo, bool chuaCoTrongFile,
                                  FormationLibraryDto thuVien, bool thuVienBan, string dauFile)
        {
            if (m == null && thuVien == null) return null;
            var p = new FormationEditSession
            {
                Id = m == null ? null : m.Id,
                ChiSo = chiSo,
                DoiHinh = m == null ? null : m.ToDto(),
                Dirty = m != null && m.Dirty,
                Selected = m == null ? -1 : m.Selected,
                TheChien = m != null && m.TheChien,
                ChuaCoTrongFile = chuaCoTrongFile,
                ThuVien = thuVien,
                ThuVienBan = thuVienBan,
                DauFile = dauFile,
            };
            try { return Wire.Serialize(p); }
            catch { return null; }          // gói hỏng thì thà mất phiên còn hơn làm sập cửa sổ Editor
        }

        /// <summary>Ảnh chụp này có mang theo cả thư viện để khôi phục không.</summary>
        public bool CoThuVien => ThuVien != null && ThuVien.Formations != null;

        /// <summary>Từ lúc gói tới giờ, file trên đĩa có bị ai sửa TỪ BÊN NGOÀI không.
        /// <para>Chỉ hỏi câu này khi ảnh chụp CÓ mang thư viện: không mang thì cũng chẳng có gì để đè
        /// lên bản của người khác, mà hỏi thừa một câu là người dùng bắt đầu bấm bừa cho xong.</para></summary>
        public bool FileDaDoiTuBenNgoai(string dauFileBayGio)
            => CoThuVien && !string.Equals(DauFile ?? "", dauFileBayGio ?? "", StringComparison.Ordinal);

        /// <summary>Mở lại một chuỗi đã gói. <c>null</c> với MỌI thứ không dùng được (rỗng, rác,
        /// không có gì bên trong) — không bao giờ ném, vì hàm này chạy trong <c>OnEnable</c> của cửa sổ.
        /// <para>Có THƯ VIỆN mà không có đội hình nào đang mở vẫn là ảnh chụp DÙNG ĐƯỢC: đó đúng là
        /// ca vừa xoá đội hình cuối cùng — không còn gì để mở, nhưng lần xoá ấy vẫn chưa ra tới đĩa
        /// và vẫn phải giữ.</para></summary>
        public static FormationEditSession Unpack(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            try
            {
                var p = Wire.Deserialize<FormationEditSession>(s);
                return p == null || (p.DoiHinh == null && !p.CoThuVien) ? null : p;
            }
            catch { return null; }
        }

        /// <summary>
        /// Chỗ của đội hình này trong thư viện vừa nạp lại. Tra theo <see cref="Id"/> trước (bền khi
        /// thư viện bị xáo thứ tự), rơi về <see cref="ChiSo"/> khi trượt — đó đúng là ca người dùng
        /// vừa gõ một Id mới rồi Unity biên dịch lại, và ta vẫn phải trả họ về ĐÚNG chỗ cũ.
        /// <para>-1 = không còn chỗ nào nhận. Hai ca rất khác nhau cùng ra -1, và
        /// <see cref="ChuaCoTrongFile"/> là thứ phân biệt chúng: đội hình VỪA TẠO chưa kịp lưu (đặt
        /// lại được) hay đội hình bị người khác xoá khỏi file (KHÔNG được lặng lẽ dựng lại vào một
        /// chỗ bất kỳ — nơi gọi phải NÓI RA).</para>
        /// </summary>
        public int TimChoTrong(List<FormationDto> thuVien)
        {
            if (thuVien == null || thuVien.Count == 0) return -1;
            if (!string.IsNullOrEmpty(Id))
                for (int i = 0; i < thuVien.Count; i++)
                    if (thuVien[i] != null && string.Equals(thuVien[i].Id, Id, StringComparison.OrdinalIgnoreCase))
                        return i;

            // Đội hình CHƯA CÓ TRONG FILE thì chỉ số lúc gói KHÔNG ánh xạ sang thư viện vừa đọc từ
            // đĩa: thư viện lúc gói còn có cả nó, mà bản NHÂN BẢN lại nằm chèn vào GIỮA danh sách.
            // Rơi về chỉ số ở đây là trả người dùng về đúng ô của một đội hình KHÁC, rồi lần Lưu
            // sau ghi đè mất đội hình đó ra file. Trả -1 để nơi gọi ĐẶT XEN vào (không đè ai cả).
            if (ChuaCoTrongFile) return -1;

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
