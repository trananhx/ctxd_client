// THUẦN C# — không `UnityEngine`, không `UnityEditor`, không `#if`. File nằm trong
// Assets/Ctxd/Config/** nên cả ba đường biên dịch đều nuốt được (Server, bộ test, Unity).
using System;
using System.Collections.Generic;
using System.Text;
using Ctxd.Server;
using Newtonsoft.Json.Linq;

namespace Ctxd.Config
{
    /// <summary>
    /// Luật sửa CẢ THƯ VIỆN đội hình: thêm mới · nhân bản · xoá · đổi Id — cộng một hàm ĐẾM xem
    /// còn ai đang trỏ tới đội hình sắp bị đụng vào.
    /// <para><b>Vì sao là một lớp riêng, thuần C#:</b> cột "Thư viện đội hình" trước nay chỉ có
    /// danh sách để ngắm. Thêm được nút thì kèm theo cả một chùm luật dễ sai âm thầm — sinh Id
    /// trùng (thư viện chỉ giữ một bản, bản kia mất hút), nhân bản NÔNG (sửa bản sao là bản gốc
    /// đổi theo), xoá mất đội hình mà mấy tướng vẫn trỏ tới. Đặt chúng trong <c>OnGUI</c> là đặt
    /// vào chỗ <c>dotnet test</c> không với tới được.</para>
    /// <para><see cref="FormationEditModel"/> lo MỘT đội hình (ô, hoàn tác, cờ bẩn); lớp này lo
    /// DANH SÁCH đội hình. Hai việc khác nhau nên tách hai lớp — và lớp này cố ý KHÔNG chạm đĩa,
    /// việc ghi vẫn đi qua <see cref="ConfigDocStore.WriteFormations"/>.</para>
    /// </summary>
    public static class FormationLibraryEdit
    {
        /// <summary>Gợi ý Id khi nơi gọi không đưa gì. Không để rỗng: đội hình không Id là dữ liệu
        /// hỏng ngay từ lúc sinh ra (bộ soát lỗi kêu, thư viện bỏ nó lúc nạp).</summary>
        public const string GoiYIdMacDinh = "doihinh";

        /// <summary>Tên hiển thị của đội hình vừa tạo. Có tên sẵn để dòng trong danh sách đọc được
        /// ngay, còn phân biệt thì đã có Id đi kèm.</summary>
        public const string TenDoiHinhMoi = "Đội hình mới";

        /// <summary>Đuôi gắn vào Name của bản nhân bản. CHỈ để người đọc phân biệt — Id mới mới là
        /// thứ máy tra.</summary>
        public const string HauToBanSao = " (bản sao)";

        /// <summary>Đội hình MỚI sinh ra với 3 ô một hàng chứ KHÔNG rỗng.
        /// <para>Rỗng thì <see cref="ConfigValidator"/> kêu LỖI ngay ("đội hình không có ô nào") và
        /// server cho tướng rơi về khối vuông mặc định — người dùng vừa bấm "Thêm mới" đã thấy đèn
        /// đỏ, tưởng mình vừa làm hỏng cái gì. Ba ô là hình mẫu nhỏ nhất còn có trái/giữa/phải để
        /// kéo thả tiếp.</para></summary>
        public const int SoOCuaDoiHinhMoi = 3;

        /// <summary>Số chỗ dùng kê ra trong lời cảnh báo trước khi xoá/đổi Id. Kê hết thì hộp thoại
        /// dài quá màn hình, kê 0 chỗ thì câu cảnh báo trống rỗng.</summary>
        public const int SoChoKeRa = 5;

        /// <summary>
        /// Ký tự KHÔNG được có trong Id. Id là KHOÁ để máy tra (tướng gọi bằng ĐÚNG chuỗi đó ở
        /// <c>FormationId</c>) và nó còn được in vào đường dẫn của bộ soát lỗi —
        /// <c>Formations[2](muiten).Cells[3]</c>. Cho lọt dấu ngoặc hay dấu chấm vào đó là biến
        /// đường dẫn thành thứ không ai đọc ra được nữa.
        /// <para>Cố ý KHÔNG cấm chữ có dấu: "mũitên" là Id hợp lệ. Thứ thật sự nguy là khoảng
        /// trắng (vô hình, gõ thừa một cái là hai Id khác nhau mà nhìn y hệt), ký tự điều khiển,
        /// và mấy dấu dưới đây.</para>
        /// </summary>
        public const string KyTuCam = "\"'\\/:;,.=#[](){}<>|?*";

        // ── Sinh Id ──────────────────────────────────────────────────────────────

        /// <summary>
        /// Id CHƯA AI DÙNG, dựa trên gợi ý: "muiten" trống thì trả luôn "muiten"; đã có thì
        /// "muiten_2", rồi "muiten_3"… Đưa vào "muiten_2" mà nó đã có thì đếm tiếp từ 3 chứ không
        /// đẻ ra "muiten_2_2".
        /// <para>So Id KHÔNG phân biệt hoa thường, đúng cách <c>FormationLibrary</c> tra Id — nếu
        /// không thì "MuiTen" lọt qua rồi hai đội hình giẫm lên nhau lúc nạp.</para>
        /// </summary>
        public static string IdChuaDung(FormationLibraryDto lib, string goiY)
        {
            var da = new List<string>();
            if (lib != null && lib.Formations != null)
                foreach (var f in lib.Formations)
                    if (f != null && !string.IsNullOrEmpty(f.Id)) da.Add(f.Id);
            return IdChuaDung(da, goiY);
        }

        /// <summary>
        /// Bản DÙNG CHUNG của hàm trên: chỉ cần biết những Id ĐÃ CÓ, không cần biết chúng ở đâu ra.
        /// <para>Sinh ra vì tab Tướng nhân bản TƯỚNG cũng theo đúng luật này (Id mới, đếm tiếp từ hậu
        /// tố sẵn có, không phân biệt hoa thường) mà tướng không phải đội hình. Chép luật sang một
        /// lớp thứ hai là chắc chắn lệch — và bản lệch bao giờ cũng là bản người dùng tin nhầm.</para>
        /// <para>So Id KHÔNG phân biệt hoa thường bất kể nơi gọi đưa vào kiểu tập hợp gì: dựng lại
        /// tập hợp ở đây chứ không tin vào <c>Contains</c> của họ.</para>
        /// </summary>
        public static string IdChuaDung(IEnumerable<string> daDung, string goiY)
        {
            var da = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (daDung != null)
                foreach (var s in daDung)
                    if (!string.IsNullOrEmpty(s)) da.Add(s);

            string sach = LamSach(goiY);
            if (sach.Length == 0) sach = GoiYIdMacDinh;
            if (!da.Contains(sach)) return sach;

            string than = sach;
            int tu = 2;
            int gach = sach.LastIndexOf('_');
            if (gach > 0 && gach < sach.Length - 1)
            {
                string duoi = sach.Substring(gach + 1);
                int n;
                if (ToanSo(duoi) && int.TryParse(duoi, out n))
                {
                    than = sach.Substring(0, gach);
                    tu = Math.Max(2, n + 1);
                }
            }

            // Chắc chắn dừng: mỗi vòng thử một chuỗi KHÁC nhau mà tập hợp chỉ có hữu hạn Id.
            for (int i = tu; ; i++)
            {
                string ung_vien = than + "_" + i;
                if (!da.Contains(ung_vien)) return ung_vien;
            }
        }

        // ── Thêm / nhân bản / xoá ────────────────────────────────────────────────

        /// <summary>Thêm một đội hình MỚI vào cuối thư viện và trả về chính nó (nơi gọi mở luôn
        /// để người dùng xếp được ngay). <c>null</c> khi không có thư viện để mà thêm vào.</summary>
        public static FormationDto ThemMoi(FormationLibraryDto lib, string goiYId)
        {
            if (lib == null) return null;
            if (lib.Formations == null) lib.Formations = new List<FormationDto>();

            var f = new FormationDto
            {
                Id = IdChuaDung(lib, string.IsNullOrEmpty(goiYId) ? GoiYIdMacDinh : goiYId),
                Name = TenDoiHinhMoi,
            };
            // Cùng công thức trải ngang với FormationPresets: X = i - (n-1)/2, nên 3 ô rơi đúng
            // vào -1 / 0 / 1 và nằm gọn trên lưới 0.5 của sân.
            for (int i = 0; i < SoOCuaDoiHinhMoi; i++)
                f.Cells.Add(new FormationCellDto { X = i - (SoOCuaDoiHinhMoi - 1) * 0.5f, Y = 0f, Row = 0 });

            lib.Formations.Add(f);
            return f;
        }

        /// <summary>
        /// Nhân bản: chép SÂU mọi trường của đội hình nguồn, đổi Id (sinh mới) và Name (thêm
        /// "(bản sao)") cho phân biệt. Bản mới nằm NGAY SAU bản gốc trong danh sách để so hai cái
        /// cạnh nhau. <c>null</c> khi không có đội hình nào mang Id ấy.
        /// <para>Chép NÔNG là cái bẫy chính ở đây: hai đội hình dùng chung danh sách ô thì sửa bản
        /// sao là bản gốc đổi theo, và người dùng chỉ phát hiện ra sau khi đã lưu đè.</para>
        /// </summary>
        public static FormationDto NhanBan(FormationLibraryDto lib, string idNguon)
        {
            int i = ChiSoCua(lib, idNguon);
            if (i < 0) return null;

            var nguon = lib.Formations[i];
            var ban = ChepSau(nguon);
            ban.Id = IdChuaDung(lib, nguon.Id);
            ban.Name = string.IsNullOrEmpty(nguon.Name) ? ban.Id : nguon.Name + HauToBanSao;
            lib.Formations.Insert(i + 1, ban);
            return ban;
        }

        /// <summary>Xoá đội hình mang Id này (bản ĐẦU TIÊN, đúng bản mà thư viện giữ lúc nạp khi
        /// file lỡ có hai Id trùng nhau). false = không có cái nào tên vậy.</summary>
        public static bool Xoa(FormationLibraryDto lib, string id)
            => XoaTaiChiSo(lib, ChiSoCua(lib, id));

        /// <summary>Xoá theo CHỖ ĐỨNG trong danh sách. Nơi gọi có sẵn chỉ số (cửa sổ Editor đang mở
        /// đúng cái đó) thì đi lối này: file gõ tay có thể có hai Id trùng nhau, và lúc đó xoá theo
        /// Id là xoá nhầm cái người dùng không hề chọn.</summary>
        public static bool XoaTaiChiSo(FormationLibraryDto lib, int chiSo)
        {
            if (lib == null || lib.Formations == null) return false;
            if (chiSo < 0 || chiSo >= lib.Formations.Count) return false;
            lib.Formations.RemoveAt(chiSo);
            return true;
        }

        /// <summary>
        /// Đặt một đội hình CÓ SẴN NỘI DUNG vào thư viện, cố gắng đúng chỗ cũ
        /// (<paramref name="viTriMuon"/> ngoài khoảng → xếp vào cuối). Trả về chỗ đã đặt, -1 nếu
        /// không đặt được.
        /// <para>Sinh ra cho ĐÚNG MỘT việc: khôi phục đội hình vừa tạo mà chưa kịp Lưu, sau khi
        /// Unity nạp lại miền ứng dụng — lúc đó thư viện vừa đọc lại từ đĩa nên không có nó, còn
        /// nội dung thì vẫn nằm trong ảnh chụp phiên (xem
        /// <see cref="FormationEditSession.ChuaCoTrongFile"/>).</para>
        /// <para>KHÔNG kiểm trùng Id và KHÔNG tự sinh Id mới: nơi gọi phải chắc chắn Id này chưa ai
        /// dùng (đường gọi duy nhất đã tra Id trong thư viện và không thấy gì). Kiểm ở đây thì cách
        /// xử duy nhất còn lại là lặng lẽ ĐỔI Id của đội hình người dùng đang xếp dở — đúng loại
        /// "giúp đỡ" mà cả công cụ này sinh ra để chữa.</para>
        /// </summary>
        public static int DatLai(FormationLibraryDto lib, FormationDto dto, int viTriMuon)
        {
            if (lib == null || dto == null) return -1;
            if (lib.Formations == null) lib.Formations = new List<FormationDto>();

            int i = viTriMuon < 0 || viTriMuon > lib.Formations.Count ? lib.Formations.Count : viTriMuon;
            lib.Formations.Insert(i, dto);
            return i;
        }

        // ── Đổi Id ───────────────────────────────────────────────────────────────

        /// <summary>
        /// Id mới có DÙNG ĐƯỢC không, KHÔNG đụng vào dữ liệu. Tách riêng khỏi <see cref="DoiId"/>
        /// vì nơi gọi cần biết TRƯỚC: hiện hộp thoại "đang có 3 tướng trỏ tới đây" rồi mới báo
        /// "Id trùng" là bắt người dùng đọc hai lời từ chối cho một cú bấm.
        /// <para><paramref name="loi"/> nói lý do bằng tiếng Việt, và luôn là "" khi trả về true.</para>
        /// </summary>
        public static bool IdDatDuoc(FormationLibraryDto lib, string idCu, string idMoi, out string loi)
        {
            if (lib == null || lib.Formations == null)
            {
                loi = "chưa mở được thư viện đội hình nên không đổi Id cho ai được.";
                return false;
            }

            string moi = (idMoi ?? "").Trim();
            if (moi.Length == 0)
            {
                loi = "Id không được để trống — đội hình không có Id thì không tướng nào gọi tới được, "
                    + "và thư viện bỏ nó ngay lúc nạp.";
                return false;
            }

            char xau;
            if (CoKyTuCam(moi, out xau))
            {
                loi = $"Id '{moi}' có ký tự không dùng được ('{MoTaKyTu(xau)}') — Id là KHOÁ để máy tra và "
                    + "còn được in vào đường dẫn của bộ soát lỗi. Tên đọc cho người thì để ở ô Name.";
                return false;
            }

            int cu = ChiSoCua(lib, idCu);
            if (cu < 0)
            {
                loi = $"không tìm thấy đội hình nào mang Id '{idCu}' để đổi.";
                return false;
            }

            // Trùng với CHÍNH NÓ thì không phải trùng — đổi hoa thường (hay bấm nút mà chưa sửa gì)
            // phải đi lọt, nếu không thì công cụ tự chặn một việc hoàn toàn hợp lệ.
            for (int i = 0; i < lib.Formations.Count; i++)
            {
                if (i == cu) continue;
                var f = lib.Formations[i];
                if (f == null || !Trung(f.Id, moi)) continue;
                loi = $"đã có một đội hình khác mang Id '{f.Id}' — hai đội hình trùng Id thì thư viện chỉ "
                    + "giữ được một bản, bản kia mất hút mà không ai hay.";
                return false;
            }

            loi = "";
            return true;
        }

        /// <summary>Đổi Id đội hình. Từ chối (kèm lý do tiếng Việt) khi Id rỗng, có ký tự cấm, hay
        /// trùng Id của đội hình KHÁC; đổi thành chính nó thì được.
        /// <para>KHÔNG tự sửa các chỗ đang trỏ tới Id cũ — xem <see cref="TimNoiDungDoiHinh"/>: nơi
        /// gọi phải NÓI RA cho người dùng biết mình sắp làm hỏng bao nhiêu chỗ.</para></summary>
        public static bool DoiId(FormationLibraryDto lib, string idCu, string idMoi, out string loi)
        {
            if (!IdDatDuoc(lib, idCu, idMoi, out loi)) return false;
            lib.Formations[ChiSoCua(lib, idCu)].Id = (idMoi ?? "").Trim();
            return true;
        }

        // ── Ai đang trỏ tới đội hình này ─────────────────────────────────────────

        /// <summary>
        /// Mọi chỗ đang trỏ tới đội hình <paramref name="id"/>, dạng <c>"file:đường dẫn"</c> —
        /// vd <c>roster.json:Generals[0](guanyu)</c>.
        /// <para><b>Đọc JSON THÔ chứ không qua DTO</b>, đúng lối <see cref="ConfigValidator"/>: mỗi
        /// file kịch bản <c>stage_*.json</c> cũng khai tướng (và tướng khai <c>FormationId</c>), mà
        /// những file đó không có lớp DTO nào ở phía Editor. Quét thô còn bắt được cả chỗ lồng sâu
        /// — <c>Deputy</c> của một tướng chẳng hạn — mà không phải kể tên từng đường.</para>
        /// <para>Thứ tự ỔN ĐỊNH: file sắp theo tên, trong một file thì theo thứ tự khai. Danh sách
        /// này đi thẳng vào hộp thoại xác nhận, nhảy lung tung giữa hai lần bấm là mất tin cậy.</para>
        /// </summary>
        public static List<string> TimNoiDungDoiHinh(Dictionary<string, JObject> cacFile, string id)
        {
            var ra = new List<string>();
            if (cacFile == null || string.IsNullOrEmpty(id)) return ra;

            var ten = new List<string>(cacFile.Keys);
            ten.Sort(StringComparer.Ordinal);
            foreach (var f in ten)
            {
                JObject goc;
                if (!cacFile.TryGetValue(f, out goc) || goc == null) continue;
                Quet(goc, "", id, f, ra);
            }
            return ra;
        }

        /// <summary>Vài chỗ đầu của danh sách nơi dùng, kèm "… và N chỗ nữa" khi còn dư — phần thân
        /// của lời cảnh báo trước khi xoá / đổi Id.
        /// <para>Ở đây (có test) chứ không ở <c>OnGUI</c>: phép trừ "còn bao nhiêu chỗ nữa" là đúng
        /// loại lệch một đơn vị mà nhìn mắt thường không ra.</para></summary>
        public static string TomTatNoiDung(List<string> noi, int toiDa)
        {
            if (noi == null || noi.Count == 0) return "";
            if (toiDa < 1) toiDa = 1;

            int n = Math.Min(toiDa, noi.Count);
            var sb = new StringBuilder();
            for (int i = 0; i < n; i++) sb.Append("  • ").Append(noi[i]).Append('\n');
            if (noi.Count > n) sb.Append("  … và ").Append(noi.Count - n).Append(" chỗ nữa\n");
            return sb.ToString();
        }

        // ── Chép sâu ─────────────────────────────────────────────────────────────

        /// <summary>Bản sao ĐỘC LẬP HOÀN TOÀN của một đội hình: sửa bản mới không đụng một bit nào
        /// của bản gốc. Viết tay đủ 9 trường + 12 trường mỗi ô (dễ đọc hơn reflection), bù lại có
        /// test reflection canh — thêm trường mà quên chép ở đây là bộ test ĐỎ ngay.</summary>
        public static FormationDto ChepSau(FormationDto s)
        {
            var d = new FormationDto();
            if (s == null) return d;

            d.Id = s.Id; d.Name = s.Name; d.Desc = s.Desc;
            d.NormalAtkMult = s.NormalAtkMult; d.NormalDefMult = s.NormalDefMult;
            d.TacticAtkMult = s.TacticAtkMult; d.TacticDefMult = s.TacticDefMult;
            d.FavouredTroops = s.FavouredTroops == null ? null : new List<string>(s.FavouredTroops);

            d.Cells = new List<FormationCellDto>();
            if (s.Cells == null) return d;                 // "Cells": null trong file gõ tay
            foreach (var c in s.Cells)
            {
                if (c == null) continue;
                d.Cells.Add(new FormationCellDto
                {
                    X = c.X, Y = c.Y, EX = c.EX, EY = c.EY, Row = c.Row, Neo = c.Neo,
                    Troop = c.Troop, VisualId = c.VisualId, Scale = c.Scale,
                    SpriteCols = c.SpriteCols, SpriteRows = c.SpriteRows, Weight = c.Weight,
                });
            }
            return d;
        }

        // ── Mấy hàm dùng chung ───────────────────────────────────────────────────

        /// <summary>Chỗ đứng của đội hình mang Id này trong danh sách; -1 = không có.</summary>
        public static int ChiSoCua(FormationLibraryDto lib, string id)
        {
            if (lib == null || lib.Formations == null || string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < lib.Formations.Count; i++)
            {
                var f = lib.Formations[i];
                if (f != null && Trung(f.Id, id)) return i;
            }
            return -1;
        }

        static bool DaDung(FormationLibraryDto lib, string id) => ChiSoCua(lib, id) >= 0;

        /// <summary>Bỏ mọi ký tự không được phép khỏi một GỢI Ý (không phải phép kiểm — phép kiểm là
        /// <see cref="IdDatDuoc"/>, và nó TỪ CHỐI chứ không lặng lẽ nắn).</summary>
        static string LamSach(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new StringBuilder(s.Length);
            foreach (char c in s.Trim())
                if (!CamKyTu(c)) sb.Append(c);
            return sb.ToString();
        }

        static bool CoKyTuCam(string s, out char xau)
        {
            foreach (char c in s)
                if (CamKyTu(c)) { xau = c; return true; }
            xau = '\0';
            return false;
        }

        static bool CamKyTu(char c)
            => char.IsWhiteSpace(c) || char.IsControl(c) || KyTuCam.IndexOf(c) >= 0;

        /// <summary>Tên gọi được của một ký tự để nhét vào câu lỗi — khoảng trắng in ra nguyên si
        /// thì câu lỗi thành "có ký tự không dùng được (' ')", người đọc không thấy gì cả.</summary>
        static string MoTaKyTu(char c)
        {
            if (c == ' ') return "khoảng trắng";
            if (char.IsWhiteSpace(c) || char.IsControl(c)) return "ký tự trắng/điều khiển";
            return c.ToString();
        }

        static bool ToanSo(string s)
        {
            if (string.IsNullOrEmpty(s)) return false;
            foreach (char c in s) if (c < '0' || c > '9') return false;
            return true;
        }

        static bool Trung(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        // ── Quét cây JSON ────────────────────────────────────────────────────────

        /// <summary>Khoá mà tướng dùng để gọi đội hình. Đúng tên trường trong bảng mô tả
        /// <c>ConfigSchema.Get("general")</c> — không chép lại một chữ mô tả nào, chỉ dùng tên.</summary>
        const string KhoaTro = "FormationId";

        /// <summary>Chỗ đứng của một cái gì đó nằm ngay ở GỐC file.</summary>
        const string ODayLaGoc = "(gốc)";

        static void Quet(JToken t, string duong, string id, string file, List<string> ra)
        {
            var o = t as JObject;
            if (o != null)
            {
                foreach (var p in o.Properties())
                {
                    // So không phân biệt hoa thường ở CẢ HAI vế: Newtonsoft khớp tên trường kiểu đó,
                    // và FormationLibrary cũng tra Id kiểu đó.
                    if (Trung(p.Name, KhoaTro))
                    {
                        var v = p.Value as JValue;
                        if (v != null && Trung(v.ToString(), id))
                            ra.Add(file + ":" + (duong.Length == 0 ? ODayLaGoc : duong));
                        continue;                       // giá trị là chuỗi, không có gì để đi tiếp
                    }
                    Quet(p.Value, KemId(Noi(duong, p.Name), p.Value), id, file, ra);
                }
                return;
            }

            var arr = t as JArray;
            if (arr == null) return;                    // số / chuỗi / true-false: hết đường
            for (int i = 0; i < arr.Count; i++)
                Quet(arr[i], KemId(duong + "[" + i + "]", arr[i]), id, file, ra);
        }

        /// <summary>Ghép Id của đối tượng vào đường dẫn — <c>Generals[0]</c> thành
        /// <c>Generals[0](guanyu)</c>. Người đọc nhận ra tướng của mình nhanh hơn hẳn so với việc
        /// đếm xem "phần tử thứ 7" là ai; cùng lối với đường dẫn của bộ soát lỗi.</summary>
        static string KemId(string duong, JToken t)
        {
            var o = t as JObject;
            if (o == null) return duong;
            foreach (var p in o.Properties())
                if (Trung(p.Name, "Id") && p.Value is JValue)
                {
                    string id = p.Value.ToString();
                    return string.IsNullOrEmpty(id) ? duong : duong + "(" + id + ")";
                }
            return duong;
        }

        static string Noi(string duong, string ten) => duong.Length == 0 ? ten : duong + "." + ten;
    }
}
