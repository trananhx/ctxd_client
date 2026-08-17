// THUẦN C# — không `UnityEngine`, không `UnityEditor`, không `#if`. Mọi luật của tab Màn chơi nằm ở
// đây: Id đặt thế nào mới thành tên file được, tạo màn mới phải sinh mấy chỗ, xoá màn thì cái gì còn
// sót lại trên đĩa. Trong `OnGUI` thì những thứ đó vĩnh viễn không test được, mà chúng đụng thẳng
// vào hai file cùng lúc — đúng chỗ dễ sai nhất của cả bộ config.
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Ctxd.Config
{
    /// <summary>Một THẺ MÀN trong stages.json: chỗ đứng, Id, và cây JSON SỐNG của nó.</summary>
    public sealed class MucMan
    {
        public int ChiSo;

        /// <summary>Cây JSON SỐNG — form sửa thẳng vào đây, nên nó chính là dữ liệu sẽ được ghi.</summary>
        public JObject Obj;

        public string Id;

        /// <summary>Tên hiển thị đã ghép sẵn cho danh sách bên trái ("Đại Chiến Quan Độ · stage_quando").</summary>
        public string Nhan;

        /// <summary>Đường dẫn kiểu bộ soát lỗi ("Stages[1]").</summary>
        public string Duong => StageEditModel.MangStages + "[" + ChiSo + "]";

        /// <summary>Đường dẫn KÈM Id, đúng cách <see cref="ConfigValidator"/> in ra
        /// ("Stages[1](stage_quando)") — để lọc phát hiện của đúng màn này.</summary>
        public string DuongCoId => string.IsNullOrEmpty(Id) ? Duong : Duong + "(" + Id + ")";

        /// <summary>Tên file kịch bản SUY RA TỪ Id. Suy ra chứ không lưu riêng: hai nguồn cho một
        /// sự thật thì chúng lệch nhau đúng vào lúc người dùng vừa sửa Id.</summary>
        public string FileKichBan => StageEditModel.TenFileCua(Id);
    }

    /// <summary>
    /// Bản LÀM VIỆC của MỘT CẶP FILE: thẻ màn trong <c>stages.json</c> và kịch bản trận trong
    /// <c>&lt;Id&gt;.json</c>.
    /// <para><b>Vì sao một mô hình ôm hai file:</b> một màn chơi vốn nằm ở hai chỗ và hai chỗ đó
    /// KHÔNG tự đồng bộ. Lỗi hay gặp nhất khi làm tay là tạo thẻ màn mà quên tạo file kịch bản (bấm
    /// vào màn thì game rơi về một trận mặc định dựng sẵn), hoặc đổi Id mà quên đổi tên file. Tách
    /// thành hai mô hình rời là để nguyên cái bẫy đó, chỉ thêm một cửa sổ đẹp lên trên.</para>
    /// <para><b>Vì sao JObject chứ không DTO:</b> giống hệt <see cref="RosterEditModel"/> —
    /// Newtonsoft vứt khoá lạ đi trong im lặng, nên mở một file có <c>"Terrian"</c> rồi bấm Lưu là
    /// XOÁ MẤT dòng người ta gõ, không một lời nào.</para>
    /// <para><b>Cờ bẩn tách làm hai</b> (<see cref="BanThe"/> / <see cref="BanKichBan"/>): ghi ra đĩa
    /// là HAI lần ghi, và lần thứ hai hỏng được. Gộp một cờ thì lần ghi hỏng nửa chừng vẫn tắt cờ,
    /// người dùng đóng cửa sổ mà không ai hỏi gì.</para>
    /// </summary>
    public sealed class StageEditModel
    {
        /// <summary>File chứa các thẻ màn. Khai thẳng vì nó là tên FILE chứ không phải trường của
        /// <see cref="TypeSpec"/> nào — <see cref="ConfigValidator"/> và <see cref="ConfigDocStore"/>
        /// cũng khai đúng tên ấy.</summary>
        public const string FileStages = "stages.json";

        /// <summary>Mảng gốc của stages.json, cùng lý do với <see cref="FileStages"/>.</summary>
        public const string MangStages = "Stages";

        public const string DuoiJson = ".json";

        /// <summary>Gợi ý Id khi nơi gọi không đưa gì.</summary>
        public const string GoiYIdMacDinh = "stage_moi";

        /// <summary>
        /// Dài tối đa của Id màn. Không phải con số thẩm mỹ: Id là TÊN FILE, mà đường dẫn đầy đủ còn
        /// gánh thêm cả đường tới thư mục dữ liệu. Cắt ở 64 để tên file luôn còn xa giới hạn của mọi
        /// hệ tệp, kể cả khi dự án bị chép vào một thư mục sâu.
        /// </summary>
        public const int DaiIdToiDa = 64;

        /// <summary>Ký tự được phép trong Id màn — CHỈ chữ Latin không dấu, chữ số, gạch dưới, gạch
        /// ngang. Xem <see cref="IdManHopLe"/> để biết vì sao chặt hơn hẳn Id đội hình.</summary>
        public const string ChuCaiChoPhep = "abcdefghijklmnopqrstuvwxyzABCDEFGHIJKLMNOPQRSTUVWXYZ0123456789_-";

        readonly List<MucMan> _man = new List<MucMan>();
        bool _banThe, _banKichBan;

        StageEditModel(JObject doc)
        {
            Doc = doc;
            QuetLai();
        }

        /// <summary>Cây JSON SỐNG của stages.json. Ghi ra đĩa là ghi chính cái này.</summary>
        public JObject Doc { get; private set; }

        /// <summary>Các thẻ màn theo thứ tự khai — thứ tự này CHÍNH LÀ thứ tự thẻ hiện ở màn chọn.</summary>
        public IReadOnlyList<MucMan> Man => _man;

        /// <summary>Màn đang mở; -1 = chưa chọn.</summary>
        public int Selected { get; set; } = -1;

        public MucMan DangMo => Selected >= 0 && Selected < _man.Count ? _man[Selected] : null;

        // ── Kịch bản đang mở ─────────────────────────────────────────────────────

        /// <summary>Cây JSON SỐNG của file kịch bản đang mở; <c>null</c> khi chưa mở được (thiếu file
        /// hoặc file hỏng — xem <see cref="LoiKichBan"/>).</summary>
        public JObject KichBan { get; private set; }

        /// <summary>Tên file kịch bản ĐANG MỞ. Khác <see cref="MucMan.FileKichBan"/> khi người dùng
        /// vừa sửa Id mà chưa chuyển file — xem <see cref="IdLechFileKichBan"/>.</summary>
        public string FileKichBan { get; private set; } = "";

        /// <summary>Kịch bản đang mở CHƯA HỀ CÓ trên đĩa (màn vừa tạo, hoặc vừa đổi Id nên phải sinh
        /// file mới). Cờ này bắt buộc phải gói qua phiên: mất nó thì lần Lưu sau chỉ ghi thẻ màn, và
        /// cả kịch bản người ta vừa dựng bốc hơi.</summary>
        public bool KichBanChuaCoTrenDia { get; private set; }

        /// <summary>Vì sao không mở được kịch bản; "" khi mở được. Nơi gọi PHẢI hiện câu này lên chứ
        /// đừng lặng lẽ để trống — kịch bản trống là màn chơi không đánh được.</summary>
        public string LoiKichBan { get; private set; } = "";

        /// <summary>
        /// Id màn CÓ file kịch bản trên đĩa, để soát "thẻ màn không có kịch bản". Nơi gọi đặt vào
        /// (nó đọc được thư mục, lớp thuần C# này thì không).
        /// <para><c>null</c> = BỎ QUA kiểm ấy, đúng quy ước <see cref="ValidationInput.KnownStageFiles"/>
        /// — chưa dò ra thư mục mà kêu mọi màn đều thiếu kịch bản là kêu oan toàn bộ.</para>
        /// </summary>
        public HashSet<string> FileKichBanCoThat;

        // ── Cờ bẩn ───────────────────────────────────────────────────────────────

        /// <summary>Thẻ màn (stages.json) có thay đổi chưa ghi ra đĩa hay không.</summary>
        public bool BanThe => _banThe;

        /// <summary>Kịch bản có gì chưa ghi ra đĩa hay không — kể cả ca "file chưa hề tồn tại".</summary>
        public bool BanKichBan => _banKichBan || (KichBanChuaCoTrenDia && KichBan != null);

        public bool Dirty => BanThe || BanKichBan;

        /// <summary>Nơi gọi báo "người dùng vừa sửa một ô của THẺ MÀN". Bộ vẽ ô nhập ghi thẳng vào
        /// cây nên mô hình không tự biết.</summary>
        public void DanhDauSuaThe() { _banThe = true; }

        public void DanhDauSuaKichBan() { _banKichBan = true; }

        /// <summary>Vừa ghi stages.json xong. KHÔNG nạp lại từ file: nạp lại là vứt mất chính cây
        /// người dùng đang trỏ tới.</summary>
        public void MarkSavedThe() { _banThe = false; }

        /// <summary>Vừa ghi file kịch bản xong — từ đây nó ĐÃ có trên đĩa.</summary>
        public void MarkSavedKichBan()
        {
            _banKichBan = false;
            KichBanChuaCoTrenDia = false;
        }

        // ── Mở ───────────────────────────────────────────────────────────────────

        /// <summary>Mở stages.json. <c>null</c> + lý do khi JSON hỏng — nơi gọi PHẢI hiện câu đó lên
        /// chứ không được mở ra một tài liệu rỗng rồi cho bấm Lưu, vì một lần Lưu như thế là xoá
        /// trắng danh sách màn của cả dự án.</summary>
        public static StageEditModel Open(string json, out string error)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                error = $"'{FileStages}' rỗng hoặc không đọc được.";
                return null;
            }
            JObject doc;
            try { doc = JObject.Parse(json); }
            catch (Exception e)
            {
                error = $"'{FileStages}' không phải JSON hợp lệ nên KHÔNG mở được: {e.Message}";
                return null;
            }
            error = "";
            return new StageEditModel(doc);
        }

        /// <summary>Mở thẳng từ một cây JSON đã có (lối khôi phục phiên dùng).</summary>
        public static StageEditModel Open(JObject doc) => doc == null ? null : new StageEditModel(doc);

        /// <summary>Gắn kịch bản VỪA ĐỌC TỪ ĐĨA vào màn đang mở. <paramref name="doc"/> = <c>null</c>
        /// kèm lý do là ca hợp lệ (thiếu file / file hỏng): mô hình ghi nhận và nơi gọi kêu lên.</summary>
        public void MoKichBan(string file, JObject doc, string loi)
        {
            FileKichBan = file ?? "";
            KichBan = doc;
            LoiKichBan = doc == null ? (string.IsNullOrEmpty(loi) ? $"không đọc được '{file}'." : loi) : "";
            KichBanChuaCoTrenDia = false;
            _banKichBan = false;
        }

        /// <summary>Đánh dấu kịch bản đang mở là CHƯA HỀ CÓ trên đĩa. CHỈ dùng ở lối khôi phục phiên:
        /// <see cref="MoKichBan"/> luôn tắt cờ ấy (nó là lối "vừa đọc từ đĩa"), mà ảnh chụp phiên thì
        /// có thể đang giữ đúng một màn vừa tạo chưa kịp Lưu.</summary>
        public void DanhDauKichBanChuaCoTrenDia()
        {
            if (KichBan == null) return;
            KichBanChuaCoTrenDia = true;
        }

        /// <summary>Đóng kịch bản đang mở (chuyển màn, vừa xoá màn). KHÔNG kiểm cờ bẩn: chốt "hỏi
        /// trước khi mất" là việc của nơi gọi, vì chỉ nó mới hiện được hộp thoại.</summary>
        public void DongKichBan()
        {
            FileKichBan = "";
            KichBan = null;
            LoiKichBan = "";
            KichBanChuaCoTrenDia = false;
            _banKichBan = false;
        }

        // ── Danh sách thẻ màn ────────────────────────────────────────────────────

        /// <summary>Dựng lại danh sách phẳng từ cây. Gọi sau MỌI lần đổi cấu trúc — chỉ số cũ trỏ vào
        /// chỗ khác sau một lần thêm/xoá.</summary>
        public void QuetLai()
        {
            _man.Clear();
            var arr = Mang();
            if (arr != null)
                for (int i = 0; i < arr.Count; i++)
                {
                    var o = arr[i] as JObject;
                    if (o == null) continue;      // phần tử không phải đối tượng: bộ soát lỗi lo
                    _man.Add(new MucMan
                    {
                        ChiSo = _man.Count,
                        Obj = o,
                        Id = ChuoiCua(o, "Id") ?? "",
                        Nhan = NhanCua(o),
                    });
                }
            if (Selected >= _man.Count) Selected = _man.Count - 1;
        }

        /// <summary>Chỗ đứng của một thẻ theo ĐỐI TƯỢNG (không theo Id — Id còn đổi được, và file gõ
        /// tay có thể có hai Id trùng nhau). -1 = không có.</summary>
        public int ChiSoCua(JObject o)
        {
            if (o == null) return -1;
            for (int i = 0; i < _man.Count; i++)
                if (ReferenceEquals(_man[i].Obj, o)) return i;
            return -1;
        }

        /// <summary>Chỗ đứng của màn mang Id này (bản ĐẦU TIÊN). -1 = không có.</summary>
        public int ChiSoTheoId(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < _man.Count; i++)
                if (Trung(_man[i].Id, id)) return i;
            return -1;
        }

        /// <summary>Chỗ đứng theo đường dẫn của bộ soát lỗi ("Stages[2].Terrain"). -1 = đường dẫn
        /// không trỏ vào thẻ màn nào.</summary>
        public int ChiSoTheoDuong(string duong)
        {
            if (string.IsNullOrEmpty(duong)) return -1;
            int i = duong.IndexOf(MangStages + "[", StringComparison.Ordinal);
            if (i < 0) return -1;
            int j = duong.IndexOf(']', i);
            if (j < 0) return -1;
            int n;
            int dau = i + MangStages.Length + 1;
            if (!int.TryParse(duong.Substring(dau, j - dau), out n)) return -1;
            return n >= 0 && n < _man.Count ? n : -1;
        }

        /// <summary>Lọc theo Id hoặc tên hiển thị, không phân biệt hoa thường. Trả về CHỈ SỐ để nơi
        /// gọi vẽ danh sách đã lọc mà vẫn chọn đúng màn.</summary>
        public List<int> Loc(string tu)
        {
            var ra = new List<int>();
            string t = (tu ?? "").Trim();
            for (int i = 0; i < _man.Count; i++)
                if (t.Length == 0 || _man[i].Nhan.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0)
                    ra.Add(i);
            return ra;
        }

        /// <summary>Mọi Id màn đang có — nguồn để sinh Id chưa ai dùng.</summary>
        public List<string> MoiIdDangDung()
        {
            var ra = new List<string>();
            for (int i = 0; i < _man.Count; i++)
                if (!string.IsNullOrEmpty(_man[i].Id)) ra.Add(_man[i].Id);
            return ra;
        }

        /// <summary>Màn này có file kịch bản trên đĩa không. <c>true</c> khi chưa dò được thư mục
        /// (<see cref="FileKichBanCoThat"/> = null) — không biết thì đừng vu.</summary>
        public bool CoFileKichBan(string id)
        {
            if (FileKichBanCoThat == null) return true;
            if (string.IsNullOrEmpty(id)) return false;
            if (FileKichBanCoThat.Contains(id)) return true;
            // Màn VỪA TẠO: file chưa ra đĩa nhưng nội dung đang nằm trong tay và sẽ được ghi khi bấm
            // Lưu. Kêu "thiếu kịch bản" ở đây là kêu một chuyện người dùng đang làm dở.
            return KichBanChuaCoTrenDia && KichBan != null && Trung(id, IdCuaFile(FileKichBan));
        }

        // ── Luật đặt Id ──────────────────────────────────────────────────────────

        /// <summary>Tên file kịch bản của một Id. MỘT chỗ ghép, để không nơi nào quên cái đuôi.</summary>
        public static string TenFileCua(string id) => (id ?? "") + DuoiJson;

        /// <summary>Chiều ngược lại: "stage_quando.json" → "stage_quando". Chuỗi không có đuôi .json
        /// thì trả về nguyên si.</summary>
        public static string IdCuaFile(string file)
        {
            if (string.IsNullOrEmpty(file)) return "";
            return file.EndsWith(DuoiJson, StringComparison.OrdinalIgnoreCase)
                 ? file.Substring(0, file.Length - DuoiJson.Length)
                 : file;
        }

        /// <summary>
        /// Id màn có DÙNG ĐƯỢC không. Luật ở đây CHẶT HƠN HẲN Id đội hình, và chỉ vì một lẽ:
        /// <b>Id màn TRỞ THÀNH TÊN FILE</b> (<c>stage_quando</c> → <c>Server/data/stage_quando.json</c>).
        /// <list type="bullet">
        /// <item>Id đội hình cho phép chữ có dấu ("mũitên" hợp lệ) vì nó chỉ là một khoá trong file.
        /// Cùng cái Id ấy làm tên file thì mỗi hệ điều hành bảng mã một kiểu, git đổi cách chuẩn hoá
        /// dấu, và tới lúc chép dự án sang máy khác là màn không tìm thấy kịch bản nữa.</item>
        /// <item>Khoảng trắng thì vô hình mà Windows còn tự cắt ở đầu/cuối tên file — ghi vào một
        /// file KHÁC với cái người ta tưởng.</item>
        /// <item>Trùng tên ba file gốc là kịch bản ghi đè lên sổ tướng / thư viện đội hình dùng chung.</item>
        /// </list>
        /// <paramref name="loi"/> nói lý do bằng tiếng Việt, và luôn là "" khi trả về true.
        /// </summary>
        public static bool IdManHopLe(string id, out string loi)
        {
            if (string.IsNullOrEmpty(id))
            {
                loi = "Id màn không được để trống — Id vừa là khoá tra vừa LÀ TÊN FILE kịch bản, "
                    + "thiếu nó thì không bấm vào màn được.";
                return false;
            }

            for (int i = 0; i < id.Length; i++)
                if (ChuCaiChoPhep.IndexOf(id[i]) < 0)
                {
                    loi = $"Id màn '{id}' có ký tự không dùng được ('{MoTaKyTu(id[i])}') — Id này sẽ thành "
                        + "TÊN FILE, nên chỉ nhận chữ Latin không dấu, chữ số, gạch dưới và gạch ngang. "
                        + "Tên đọc cho người thì để ở ô Name.";
                    return false;
                }

            char dau = id[0];
            if (dau == '_' || dau == '-')
            {
                loi = $"Id màn '{id}' bắt đầu bằng '{dau}' — bắt đầu bằng một chữ cái hoặc chữ số cho "
                    + "chắc, vì cái tên này còn đi thẳng vào dòng lệnh và đường dẫn.";
                return false;
            }

            if (id.Length > DaiIdToiDa)
            {
                loi = $"Id màn dài {id.Length} ký tự, quá {DaiIdToiDa} — Id là tên file, mà đường dẫn "
                    + "đầy đủ còn gánh thêm cả đường tới thư mục dữ liệu.";
                return false;
            }

            string file = TenFileCua(id);
            if (ConfigDocStore.LaFileGoc(file))
            {
                loi = $"Id màn '{id}' làm file kịch bản thành '{file}' — trùng MỘT TRONG BA FILE GỐC của "
                    + "dự án. Lưu là ghi đè mất sổ tướng / thư viện đội hình / chính danh sách màn.";
                return false;
            }

            // Chốt CUỐI: mượn nguyên bảng chặn tên file của kho ghi (tên thiết bị Windows như CON,
            // COM1 — đúng đuôi .json, đúng ký tự cho phép, mà KHÔNG PHẢI FILE). Hỏi ở đây chứ không
            // chép bảng đó sang, và hỏi NGAY LÚC GÕ chứ không đợi tới lúc bấm Lưu.
            string loiTen;
            if (!ConfigDocStore.TenHopLe(file, out loiTen))
            {
                loi = $"Id màn '{id}' không làm tên file được: {loiTen}";
                return false;
            }

            loi = "";
            return true;
        }

        /// <summary>
        /// Nắn một GỢI Ý thành Id dùng được: BỎ DẤU tiếng Việt trước, rồi vứt nốt ký tự nào còn lại
        /// mà không được phép. Đây KHÔNG phải phép kiểm — phép kiểm là <see cref="IdManHopLe"/>, và
        /// nó TỪ CHỐI chứ không lặng lẽ nắn.
        /// <para>Bỏ dấu chứ không vứt thẳng chữ có dấu: chủ dự án gõ tên màn bằng tiếng Việt, mà vứt
        /// thẳng thì "Xích Bích" ra "XchBch" — một cái tên không ai nhận ra, và người dùng phải gõ
        /// lại từ đầu. Bỏ dấu ra "XichBich", sửa vài phím là xong.</para>
        /// </summary>
        public static string LamSachId(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            var sb = new System.Text.StringBuilder(s.Length);
            foreach (char c in BoDau(s))
                if (ChuCaiChoPhep.IndexOf(c) >= 0) sb.Append(c);
            // Gạch đầu dòng ở đầu chuỗi bị luật trên từ chối, nên cắt luôn cho gợi ý dùng được ngay.
            string ra = sb.ToString().TrimStart('_', '-');
            return ra.Length > DaiIdToiDa ? ra.Substring(0, DaiIdToiDa) : ra;
        }

        /// <summary>Bỏ dấu thanh và dấu mũ: tách chữ ra thành "chữ gốc + dấu" (<c>FormD</c>) rồi vứt
        /// phần dấu. <c>đ</c>/<c>Đ</c> phải chép tay vì Unicode KHÔNG tách chúng ra được — chúng là
        /// một chữ cái riêng chứ không phải "d có dấu".</summary>
        static string BoDau(string s)
        {
            string tach;
            try { tach = s.Normalize(System.Text.NormalizationForm.FormD); }
            catch { tach = s; }      // chuỗi có ký tự không chuẩn hoá nổi: cứ lọc thô, còn hơn ném

            var sb = new System.Text.StringBuilder(tach.Length);
            foreach (char c in tach)
            {
                if (System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c)
                    == System.Globalization.UnicodeCategory.NonSpacingMark) continue;
                if (c == 'đ') sb.Append('d');
                else if (c == 'Đ') sb.Append('D');
                else sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>Id chưa ai dùng, ĐÃ qua luật đặt tên của màn chơi. Mượn phần đếm hậu tố
        /// ("_2", "_3"…) của <see cref="FormationLibraryEdit.IdChuaDung"/> — cùng một luật cho cả ba
        /// tab, chép sang đây là chắc chắn lệch.</summary>
        public string IdManChuaDung(string goiY)
        {
            string sach = LamSachId(goiY);
            if (sach.Length == 0) sach = GoiYIdMacDinh;
            return FormationLibraryEdit.IdChuaDung(MoiIdDangDung(), sach);
        }

        // ── Thêm / xoá màn ───────────────────────────────────────────────────────

        /// <summary>
        /// Tạo một màn mới — SINH CẢ HAI CHỖ: thẻ trong <c>stages.json</c> VÀ nội dung kịch bản (nó ra
        /// tới đĩa thành <c>&lt;Id&gt;.json</c> khi bấm Lưu). Trả về chỗ đứng mới, -1 khi không tạo được.
        /// <para><b>Đây là lỗi hay gặp nhất khi làm tay:</b> thêm thẻ mà quên file, rồi bấm vào màn thì
        /// game không tìm thấy trận và lặng lẽ rơi về một trận mặc định dựng sẵn. Vì vậy hai việc đó ở
        /// đây là MỘT hàm, không có đường nào làm được nửa này mà bỏ nửa kia.</para>
        /// <para>Thẻ mới chỉ đặt sẵn <c>Id</c>: bỏ trống nghĩa là "dùng mặc định", và mặc định của
        /// bảng mô tả bao giờ cũng đúng hơn một con số tôi bịa ra. Kịch bản mới thì có sẵn hai mảng
        /// <c>Offense</c>/<c>Defense</c> RỖNG — hai trường ấy khai là bắt buộc, thiếu hẳn thì bộ soát
        /// lỗi kêu ĐỎ ngay lúc người dùng vừa bấm "Thêm màn" và họ tưởng mình vừa làm hỏng cái gì.</para>
        /// <para>Nơi gọi phải chốt chặn "kịch bản đang mở còn thay đổi chưa lưu" TRƯỚC khi gọi — hàm
        /// này thay kịch bản đang mở bằng cái mới.</para>
        /// </summary>
        public int ThemMan(string goiYId, out string loi)
        {
            string id = IdManChuaDung(goiYId);
            if (!IdManHopLe(id, out loi)) return -1;

            var arr = MangHoacTao();
            var the = new JObject();
            the["Id"] = id;
            arr.Add(the);

            QuetLai();
            _banThe = true;

            KichBan = KichBanRong();
            FileKichBan = TenFileCua(id);
            KichBanChuaCoTrenDia = true;
            LoiKichBan = "";
            _banKichBan = true;

            loi = "";
            return ChiSoCua(the);
        }

        /// <summary>Kịch bản RỖNG nhưng ĐÚNG HÌNH DẠNG — xem ghi chú ở <see cref="ThemMan"/>.</summary>
        public static JObject KichBanRong()
        {
            var o = new JObject();
            foreach (var f in TruongDanhSachTuong())
                o[f] = new JArray();
            return o;
        }

        /// <summary>Tên các mảng tướng BẮT BUỘC của một kịch bản, hỏi thẳng bảng mô tả (trường
        /// <c>Nested</c> + <c>IsList</c> + <c>Required</c> của loại "scenario"). Khai thêm một mảng bắt
        /// buộc thứ ba vào bảng là chỗ này tự biết — không phải sửa một dòng nào ở đây.</summary>
        static IEnumerable<string> TruongDanhSachTuong()
        {
            var spec = ConfigSchema.Get("scenario");
            if (spec == null) yield break;
            for (int i = 0; i < spec.Fields.Count; i++)
            {
                var f = spec.Fields[i];
                if (f != null && f.Required && f.IsList && f.Kind == FieldKind.Nested)
                    yield return f.Name;
            }
        }

        /// <summary>
        /// Xoá THẺ MÀN khỏi stages.json. <b>File kịch bản trên đĩa KHÔNG bị đụng tới</b> — công cụ này
        /// không xoá file, và đó là chủ ý: một cú bấm nhầm không được phép làm bốc hơi cả một trận đánh
        /// đã dựng, trong khi một file <c>&lt;Id&gt;.json</c> nằm lại mà không thẻ nào trỏ tới thì vô
        /// hại (game không bao giờ mở tới nó). Nơi gọi phải NÓI RA cho người dùng biết file còn đó.
        /// </summary>
        public bool XoaMan(int i, out string loi)
        {
            if (i < 0 || i >= _man.Count)
            {
                loi = "chưa chọn màn nào để xoá.";
                return false;
            }
            var arr = Mang();
            var muc = _man[i];
            if (arr == null || muc.ChiSo >= arr.Count)
            {
                loi = "không còn thấy màn này trong stages.json.";
                return false;
            }

            arr.RemoveAt(muc.ChiSo);
            DongKichBan();
            QuetLai();
            _banThe = true;

            // Dời sang cái kế bên chứ không văng về chỗ trống — xoá liền tay mấy cái là việc thường.
            if (_man.Count == 0) Selected = -1;
            else if (Selected >= _man.Count) Selected = _man.Count - 1;
            loi = "";
            return true;
        }

        /// <summary>Đưa một màn lên trước / xuống sau. Thứ tự trong mảng CHÍNH LÀ thứ tự thẻ hiện ở
        /// màn chọn, nên nó là dữ liệu chứ không phải chuyện trình bày.</summary>
        public bool DoiCho(int i, int buoc, out string loi)
        {
            if (i < 0 || i >= _man.Count)
            {
                loi = "chưa chọn màn nào.";
                return false;
            }
            var arr = Mang();
            int a = _man[i].ChiSo, b = a + buoc;
            if (arr == null || b < 0 || b >= arr.Count)
            {
                loi = "đã ở đầu/cuối danh sách rồi.";
                return false;
            }

            var ta = arr[a].DeepClone();
            var tb = arr[b].DeepClone();
            arr[a] = tb;
            arr[b] = ta;

            QuetLai();
            _banThe = true;
            // Bám theo màn vừa dời chứ không bám theo chỗ cũ — bấm "▲" ba lần liên tiếp phải dời
            // ĐÚNG một màn, không phải dời ba màn khác nhau.
            Selected = ChiSoCua(arr[b] as JObject);
            loi = "";
            return true;
        }

        // ── Thêm tướng vào kịch bản ──────────────────────────────────────────────

        /// <summary>Các mảng tướng của kịch bản (Offense / Defense / …), hỏi thẳng bảng mô tả qua
        /// <see cref="RosterEditModel.TenCacMang"/> — khai thêm một mảng thứ năm vào bảng là chỗ này
        /// tự biết.
        /// <para>Truyền tên file vào vì hàm kia phân biệt sổ tướng với kịch bản bằng đúng cái tên đó.
        /// An toàn: Id "roster" bị <see cref="IdManHopLe"/> từ chối, nên <see cref="FileKichBan"/>
        /// không bao giờ là "roster.json".</para></summary>
        public List<string> MangTuongKichBan()
        {
            var ra = new List<string>();
            string file = string.IsNullOrEmpty(FileKichBan) ? "kichban.json" : FileKichBan;
            foreach (var t in RosterEditModel.TenCacMang(file)) ra.Add(t);
            return ra;
        }

        /// <summary>
        /// CHÉP một tướng từ sổ tướng vào một phe của kịch bản đang mở.
        /// <para><b>Chép chứ không trỏ tới</b>, vì đó là cách server đọc: tướng trong kịch bản là một
        /// bản khai ĐỘC LẬP với đủ chỉ số, không phải một cái Id tra ngược về <c>roster.json</c>. Khai
        /// mỗi cái Id thì ra trận là một tướng rỗng toàn chỉ số mặc định.</para>
        /// <para><b>Chép SÂU</b> là bắt buộc: chép nông thì hai file dùng chung một cây chiến pháp —
        /// Newtonsoft không cho một token có hai cha, và nếu lọt thì sửa bên này là bên kia đổi theo.</para>
        /// </summary>
        public bool ThemTuongTuRoster(string mang, JObject tuong, out string loi)
        {
            if (KichBan == null)
            {
                loi = "chưa mở được kịch bản nào để thêm tướng vào.";
                return false;
            }
            if (tuong == null)
            {
                loi = "chưa chọn tướng nào trong sổ tướng.";
                return false;
            }
            bool cho_phep = false;
            foreach (string t in MangTuongKichBan()) if (Trung(t, mang)) { cho_phep = true; break; }
            if (!cho_phep)
            {
                loi = $"'{mang}' không phải một phe của kịch bản.";
                return false;
            }

            var arr = ArtCatalog.TimKhoa(KichBan, mang) as JArray;
            if (arr == null)
            {
                arr = new JArray();
                KichBan[mang] = arr;
            }
            arr.Add(tuong.DeepClone());

            _banKichBan = true;
            loi = "";
            return true;
        }

        // ── Id lệch tên file ─────────────────────────────────────────────────────

        /// <summary>
        /// Id của thẻ đang mở KHÔNG còn khớp tên file kịch bản đang mở — tức người dùng vừa sửa ô Id.
        /// <para>Đây là cái bẫy thứ hai của màn chơi: đổi Id mà quên đổi tên file thì bấm vào màn sẽ
        /// không tìm thấy kịch bản, và game rơi về một trận mặc định dựng sẵn mà KHÔNG báo gì.</para>
        /// </summary>
        public bool IdLechFileKichBan
        {
            get
            {
                var muc = DangMo;
                if (muc == null || KichBan == null || string.IsNullOrEmpty(FileKichBan)) return false;
                return !Trung(FileKichBan, muc.FileKichBan);
            }
        }

        /// <summary>
        /// Đem NỘI DUNG kịch bản đang mở sang tên file mới ứng với Id mới. Lần Lưu tới sẽ SINH file đó.
        /// <para>File cũ <b>vẫn nằm nguyên trên đĩa</b> — công cụ không xoá file (xem
        /// <see cref="XoaMan"/>). Nơi gọi phải nói ra, vì một file kịch bản mồ côi thì vô hại nhưng
        /// người dùng cần biết mình còn một bản cũ để so hoặc để dọn tay.</para>
        /// </summary>
        public bool ChuyenKichBanSangId(out string loi)
        {
            var muc = DangMo;
            if (muc == null || KichBan == null)
            {
                loi = "chưa mở kịch bản nào để chuyển.";
                return false;
            }
            if (!IdManHopLe(muc.Id, out loi)) return false;
            if (Trung(FileKichBan, muc.FileKichBan))
            {
                loi = "Id và tên file đã khớp nhau rồi.";
                return false;
            }

            FileKichBan = muc.FileKichBan;
            KichBanChuaCoTrenDia = true;
            _banKichBan = true;
            LoiKichBan = "";
            loi = "";
            return true;
        }

        // ── Soát lỗi CẶP đang mở ─────────────────────────────────────────────────

        /// <summary>
        /// Phát hiện của bộ soát lỗi CHỈ RIÊNG cặp file đang mở (thẻ màn + kịch bản của nó).
        /// <para><b>Gọi thẳng <see cref="ConfigValidator.Validate"/> rồi lọc</b>, tuyệt đối không tự
        /// tính lại: luật "thẻ màn ghi địa hình Pass mà trận thật đánh ở Plain", "thẻ khoe 4 tướng
        /// địch mà kịch bản có 3" đã có bản DUY NHẤT ở đó, kèm test. Viết bản thứ hai trong tab là
        /// tạo ra hai câu trả lời cho một câu hỏi, và bản lệch bao giờ cũng là bản người dùng tin nhầm.</para>
        /// <para>Chỉ soi cặp đang mở chứ không cả thư mục: khay soát lỗi của cửa sổ đã lo phần toàn
        /// cục, còn ở đây người dùng cần thấy hậu quả của ô mình VỪA gõ, ngay cạnh ô đó.</para>
        /// </summary>
        public List<ConfigIssue> SoatCapDangMo()
        {
            var ra = new List<ConfigIssue>();
            var muc = DangMo;
            if (muc == null) return ra;

            var input = new ValidationInput { Stages = Doc };
            if (KichBan != null && !string.IsNullOrEmpty(muc.Id)) input.Scenarios[muc.Id] = KichBan;
            if (FileKichBanCoThat != null)
            {
                input.KnownStageFiles = new HashSet<string>(FileKichBanCoThat, StringComparer.OrdinalIgnoreCase);
                // Màn vừa tạo: file chưa ra đĩa nhưng nội dung đang trong tay. Xem CoFileKichBan.
                if (KichBanChuaCoTrenDia && KichBan != null) input.KnownStageFiles.Add(IdCuaFile(FileKichBan));
            }

            string duong = muc.DuongCoId;
            string fileKb = TenFileCua(muc.Id);
            foreach (var i in ConfigValidator.Validate(input))
            {
                if (Trung(i.File, fileKb)) { ra.Add(i); continue; }
                // So có RANH GIỚI chứ không so tiền tố trần: "Stages[1]" là tiền tố của "Stages[10]",
                // nên màn thứ hai sẽ nuốt hết lỗi của màn thứ mười một khi thẻ chưa có Id.
                if (Trung(i.File, FileStages) && i.Path != null
                    && (string.Equals(i.Path, duong, StringComparison.Ordinal)
                        || i.Path.StartsWith(duong + ".", StringComparison.Ordinal))) ra.Add(i);
            }
            return ra;
        }

        // ── Mấy hàm vặt ──────────────────────────────────────────────────────────

        JArray Mang() => ArtCatalog.TimKhoa(Doc, MangStages) as JArray;

        JArray MangHoacTao()
        {
            var arr = Mang();
            if (arr != null) return arr;
            arr = new JArray();
            Doc[MangStages] = arr;
            return arr;
        }

        static string ChuoiCua(JObject o, string ten) => ArtCatalog.ChuoiCua(o, ten);

        static string NhanCua(JObject o)
        {
            string ten = ChuoiCua(o, "Name");
            string id = ChuoiCua(o, "Id");
            if (string.IsNullOrEmpty(ten)) return string.IsNullOrEmpty(id) ? "(chưa có Id)" : id;
            if (string.IsNullOrEmpty(id) || string.Equals(ten, id, StringComparison.Ordinal)) return ten;
            return ten + "  ·  " + id;
        }

        /// <summary>Tên gọi được của một ký tự để nhét vào câu lỗi — khoảng trắng in ra nguyên si thì
        /// câu lỗi thành "có ký tự không dùng được (' ')", người đọc không thấy gì cả.</summary>
        static string MoTaKyTu(char c)
        {
            if (c == ' ') return "khoảng trắng";
            if (char.IsWhiteSpace(c) || char.IsControl(c)) return "ký tự trắng/điều khiển";
            return c.ToString();
        }

        static bool Trung(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
    }
}
