// THUẦN C# — không `UnityEngine`, không `UnityEditor`, không `#if`. Việc gói/mở phiên nằm ở đây chứ
// không trong tab Editor để `dotnet test` khoá được: thứ này chỉ chạy đúng vào lúc KHÔNG ai nhìn
// (Unity biên dịch lại script), nên nếu nó hỏng thì hỏng trong im lặng.
using System;
using Ctxd.Battle.Sim.Net;
using Newtonsoft.Json.Linq;

namespace Ctxd.Config
{
    /// <summary>
    /// Ảnh chụp một PHIÊN SỬA MÀN CHƠI dở dang, đủ để dựng lại sau khi Unity nạp lại miền ứng dụng.
    /// <para><b>Vì sao cần:</b> mỗi lần biên dịch lại script — sửa một dòng C#, hay chỉ cần Unity nhập
    /// lại asset — là mọi đối tượng C# trong Editor bị vứt đi và dựng lại. Cửa sổ tỉnh dậy thấy null
    /// rồi đọc lại file từ đĩa, và cả một kịch bản trận vừa dựng biến mất KHÔNG MỘT LỜI.</para>
    /// <para><b>Gói CẢ HAI FILE</b>, vì một màn chơi vốn nằm ở hai chỗ: gói mỗi thẻ màn thì kịch bản
    /// bốc hơi, gói mỗi kịch bản thì cái thẻ vừa tạo bốc hơi — mà thẻ không có kịch bản đúng là cái
    /// bẫy tab này sinh ra để chặn.</para>
    /// </summary>
    public sealed class StageEditSession
    {
        /// <summary>Cả stages.json đang sửa, dạng chuỗi JSON. Chuỗi chứ không phải <see cref="JObject"/>
        /// vì khe phiên của Unity chỉ nhận chuỗi, và một vòng qua chuỗi cũng là phép thử miễn phí rằng
        /// thứ ta đang giữ vẫn còn là JSON hợp lệ.</summary>
        public string Stages;

        /// <summary>Lúc gói, thẻ màn có thay đổi chưa ghi ra đĩa hay không.</summary>
        public bool BanThe;

        /// <summary>Kịch bản đang mở, dạng chuỗi JSON. <c>null</c> = lúc gói không mở được kịch bản nào
        /// (thiếu file / file hỏng) — ca hợp lệ, và khôi phục xong vẫn phải giữ nguyên cảnh đó.</summary>
        public string KichBan;

        public string FileKichBan;

        public bool BanKichBan;

        /// <summary>Lúc gói, kịch bản CHƯA HỀ CÓ trên đĩa (màn vừa tạo, hay vừa đổi Id). Mất cờ này là
        /// lần Lưu sau chỉ ghi thẻ màn và cả trận đánh vừa dựng bốc hơi — xem
        /// <see cref="StageEditModel.KichBanChuaCoTrenDia"/>.</summary>
        public bool ChuaCoTrenDia;

        /// <summary>Id màn đang mở, để tìm lại đúng nó. Kèm cả chỉ số vì Id có thể rỗng hoặc vừa bị
        /// đổi dở.</summary>
        public string ManId;

        public int ChiSo = -1;

        /// <summary>Ô lọc đang gõ. Gói luôn cho khỏi phải gõ lại — rẻ, và mất nó thì người dùng tưởng
        /// danh sách vừa nhảy lung tung.</summary>
        public string Loc;

        /// <summary>"Dấu" của stages.json lúc nơi gọi ĐỌC nó (xem <see cref="ConfigDocStore.DauFile"/>).
        /// <para>Chốt chặn xung đột: lúc phục hồi, đem so với dấu của file BÂY GIỜ. Khác nhau nghĩa là
        /// trong lúc Unity biên dịch lại đã có người khác sửa file — server ghi đè, <c>git checkout</c>,
        /// hay người thứ hai đang mở cùng dự án. Đè bản sửa dở lên đó là xoá việc của họ trong im
        /// lặng, nên nơi gọi PHẢI hỏi.</para></summary>
        public string DauStages;

        /// <summary>Dấu của file kịch bản lúc nạp, cùng công dụng với <see cref="DauStages"/>.</summary>
        public string DauKichBan;

        /// <summary>
        /// Gói mô hình đang sửa thành một chuỗi. <c>null</c> = "không có gì đáng giữ".
        /// <para>Chỉ gói khi CÓ thay đổi chưa lưu: tài liệu sạch thì đọc lại từ đĩa ra đúng thế, mà
        /// gói thừa lại tạo cớ hỏi một câu xung đột hoàn toàn vô lý khi người dùng chẳng sửa gì.</para>
        /// </summary>
        public static string Pack(StageEditModel m, string loc, string dauStages, string dauKichBan)
        {
            if (m == null || !m.Dirty) return null;
            var muc = m.DangMo;
            var p = new StageEditSession
            {
                Stages = m.Doc == null ? null : m.Doc.ToString(Newtonsoft.Json.Formatting.None),
                BanThe = m.BanThe,
                KichBan = m.KichBan == null ? null : m.KichBan.ToString(Newtonsoft.Json.Formatting.None),
                FileKichBan = m.FileKichBan,
                BanKichBan = m.BanKichBan,
                ChuaCoTrenDia = m.KichBanChuaCoTrenDia,
                ManId = muc == null ? null : muc.Id,
                ChiSo = m.Selected,
                Loc = loc,
                DauStages = dauStages,
                DauKichBan = dauKichBan,
            };
            try { return Wire.Serialize(p); }
            catch { return null; }      // gói hỏng thì thà mất phiên còn hơn làm sập cửa sổ Editor
        }

        /// <summary>Mở lại một chuỗi đã gói. <c>null</c> với MỌI thứ không dùng được — không bao giờ
        /// ném, vì hàm này chạy trong <c>OnEnable</c> của cửa sổ.</summary>
        public static StageEditSession Unpack(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return null;
            try
            {
                var p = Wire.Deserialize<StageEditSession>(s);
                return p == null || string.IsNullOrWhiteSpace(p.Stages) ? null : p;
            }
            catch { return null; }
        }

        /// <summary>Từ lúc gói tới giờ, có file nào bị sửa TỪ BÊN NGOÀI không.
        /// <para>Kịch bản CHƯA CÓ TRÊN ĐĨA lúc gói thì dấu của nó là "" — nếu bây giờ đã có file thật
        /// thì đó cũng là xung đột, vì lần Lưu tới sẽ đè lên một file ta chưa hề đọc.</para></summary>
        public bool FileDaDoiTuBenNgoai(string dauStagesBayGio, string dauKichBanBayGio)
            => !string.Equals(DauStages ?? "", dauStagesBayGio ?? "", StringComparison.Ordinal)
            || (KichBan != null
                && !string.Equals(DauKichBan ?? "", dauKichBanBayGio ?? "", StringComparison.Ordinal));

        /// <summary>Dựng lại mô hình từ ảnh chụp, kèm màn đang mở, kịch bản đang mở và hai cờ bẩn.
        /// <c>null</c> khi chuỗi JSON bên trong đã hỏng — nơi gọi phải KÊU chứ đừng lặng lẽ bỏ qua, vì
        /// lúc đó bản sửa dở thật sự đã mất.</summary>
        public StageEditModel DungLaiMoHinh()
        {
            JObject doc;
            try { doc = JObject.Parse(Stages); }
            catch { return null; }

            var m = StageEditModel.Open(doc);
            if (m == null) return null;

            // Tra theo Id trước (bền khi danh sách bị xáo), rơi về chỉ số khi trượt — đó đúng là ca
            // người dùng vừa gõ một Id mới rồi Unity biên dịch lại.
            int i = m.ChiSoTheoId(ManId);
            if (i < 0) i = ChiSo >= 0 && ChiSo < m.Man.Count ? ChiSo : -1;
            m.Selected = i;

            if (KichBan != null)
            {
                JObject kb;
                try { kb = JObject.Parse(KichBan); }
                catch { kb = null; }
                if (kb == null) return null;        // mất nửa dữ liệu thì thà kêu còn hơn im lặng khôi phục nửa vời
                m.MoKichBan(FileKichBan, kb, "");
                if (ChuaCoTrenDia) m.DanhDauKichBanChuaCoTrenDia();
                if (BanKichBan) m.DanhDauSuaKichBan();
            }

            if (BanThe) m.DanhDauSuaThe();
            return m;
        }
    }
}
