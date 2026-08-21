// THUẦN C# — không `UnityEngine`, không `UnityEditor`, không `#if`. Mọi luật của tab Tướng nằm ở
// đây: mảng nào chứa tướng, nhân bản thế nào, xoá được không, Id mới lấy đâu ra. Trong `OnGUI` thì
// những thứ đó vĩnh viễn không test được, mà chúng đụng thẳng vào `roster.json` — file có nhiều dữ
// liệu hơn cả `formations.json`.
using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Ctxd.Config
{
    /// <summary>Một tướng trong tài liệu đang mở: nằm ở mảng nào, chỗ thứ mấy, và cây JSON SỐNG của nó.</summary>
    public sealed class MucTuong
    {
        /// <summary>Tên mảng chứa nó: "Generals" (roster) hoặc "Offense"/"Defense"/… (kịch bản).</summary>
        public string Mang;

        public int ChiSoTrongMang;

        /// <summary>Cây JSON SỐNG — form sửa thẳng vào đây, nên nó chính là dữ liệu sẽ được ghi.</summary>
        public JObject Obj;

        public string Id;

        /// <summary>Tên hiển thị đã ghép sẵn cho danh sách bên trái ("Quan Vũ · guanyu").</summary>
        public string Nhan;

        /// <summary>Đường dẫn kiểu bộ soát lỗi ("Generals[0]") — để bấm một dòng lỗi là nhảy đúng tướng.</summary>
        public string Duong => Mang + "[" + ChiSoTrongMang + "]";
    }

    /// <summary>
    /// Bản LÀM VIỆC của một file tướng (<c>roster.json</c> hoặc một file kịch bản), giữ dưới dạng
    /// cây JSON thô.
    /// <para><b>Vì sao JObject chứ không DTO:</b> giống hệt <see cref="ConfigValidator"/> — DTO nuốt
    /// khoá lạ trong im lặng, nên mở một file có <c>"Trooop"</c> rồi bấm Lưu là XOÁ MẤT dòng người
    /// ta gõ, không một lời nào.</para>
    /// <para><b>Vì sao sửa THẲNG vào cây (không tách bản sao từng tướng):</b> đơn vị ghi ra đĩa là
    /// CẢ FILE, nên tách bản sao chỉ thêm một đường commit-back để sai. Đổi lại, chuyển sang tướng
    /// khác KHÔNG mất gì — mọi sửa đổi vẫn nằm trong tài liệu và cờ bẩn vẫn bật. Chỗ THẬT SỰ mất dữ
    /// liệu là lúc rời cả TÀI LIỆU (đổi sang file khác, nạp lại), và đó mới là chỗ phải hỏi.</para>
    /// </summary>
    public sealed class RosterEditModel
    {
        /// <summary>Mảng gốc của <c>roster.json</c>. Khai thẳng ở đây vì nó là container ở mức FILE
        /// nên không thuộc <see cref="TypeSpec"/> nào — <see cref="ConfigValidator"/> cũng khai đúng
        /// tên ấy, nên đây là cùng một sự thật chứ không phải bản thứ hai.</summary>
        public const string MangRoster = "Generals";

        public const string FileRoster = "roster.json";

        /// <summary>Hậu tố cho tướng nhân bản, cùng lối với <see cref="FormationLibraryEdit.HauToBanSao"/>.</summary>
        public const string HauToBanSao = " (bản sao)";

        readonly List<MucTuong> _tuong = new List<MucTuong>();
        readonly List<string> _cacMang = new List<string>();
        bool _ban;

        RosterEditModel(string file, JObject doc)
        {
            File = file;
            Doc = doc;
            _cacMang.AddRange(TenCacMang(file));
            QuetLai();
        }

        public string File { get; private set; }

        /// <summary>Cây JSON SỐNG của cả file. Ghi ra đĩa là ghi chính cái này.</summary>
        public JObject Doc { get; private set; }

        /// <summary>Các mảng CÓ THỂ chứa tướng trong file này, kể cả mảng chưa có trong file — người
        /// dùng phải thêm được tướng vào <c>DefenseReserve</c> ngay cả khi nó chưa tồn tại.</summary>
        public IReadOnlyList<string> CacMang => _cacMang;

        /// <summary>Danh sách tướng đã trải phẳng theo thứ tự mảng rồi tới thứ tự trong mảng.</summary>
        public IReadOnlyList<MucTuong> Tuong => _tuong;

        /// <summary>Tướng đang mở; -1 = chưa chọn.</summary>
        public int Selected { get; set; } = -1;

        /// <summary>Có thay đổi chưa ghi ra đĩa hay không.</summary>
        public bool Dirty => _ban;

        public MucTuong DangMo
            => Selected >= 0 && Selected < _tuong.Count ? _tuong[Selected] : null;

        // ── Mở / ghi ─────────────────────────────────────────────────────────────

        /// <summary>Mở một file tướng. <c>null</c> + lý do khi JSON hỏng — nơi gọi PHẢI hiện câu đó
        /// lên chứ không được mở ra một tài liệu rỗng rồi cho bấm Lưu.</summary>
        public static RosterEditModel Open(string file, string json, out string error)
        {
            if (string.IsNullOrWhiteSpace(json))
            {
                error = $"'{file}' rỗng hoặc không đọc được.";
                return null;
            }
            JObject doc;
            try { doc = JObject.Parse(json); }
            catch (Exception e)
            {
                error = $"'{file}' không phải JSON hợp lệ nên KHÔNG mở được: {e.Message}";
                return null;
            }
            error = "";
            return new RosterEditModel(file, doc);
        }

        /// <summary>Mở thẳng từ một cây JSON đã có (lối khôi phục phiên dùng).</summary>
        public static RosterEditModel Open(string file, JObject doc)
            => doc == null ? null : new RosterEditModel(file, doc);

        public string ToJson() => ConfigDocStore.ToJsonNguoiDoc(Doc);

        /// <summary>Nơi gọi báo "người dùng vừa sửa một ô". Bộ vẽ ô nhập ghi THẲNG vào cây, nên mô
        /// hình không tự biết — nó chỉ biết nhờ câu này.</summary>
        public void DanhDauSua() { _ban = true; }

        /// <summary>Vừa ghi ra đĩa xong. KHÔNG nạp lại từ file: nạp lại là vứt mất chính cây người
        /// dùng đang trỏ tới, và ô đang chọn nhảy đi đâu không ai biết.</summary>
        public void MarkSaved() { _ban = false; }

        // ── Danh sách tướng ──────────────────────────────────────────────────────

        /// <summary>
        /// Các mảng chứa tướng của một file. <c>roster.json</c> có đúng một mảng; file kịch bản thì
        /// hỏi BẢNG MÔ TẢ (mọi trường <c>Nested</c> trỏ tới "general" và <c>IsList</c>) — khai thêm
        /// một danh sách tướng thứ năm vào bảng là chỗ này tự biết.
        /// </summary>
        public static IEnumerable<string> TenCacMang(string file)
        {
            if (string.Equals(file, FileRoster, StringComparison.OrdinalIgnoreCase))
            {
                yield return MangRoster;
                yield break;
            }

            var spec = ConfigSchema.Get("scenario");
            if (spec == null) yield break;
            for (int i = 0; i < spec.Fields.Count; i++)
            {
                var f = spec.Fields[i];
                if (f != null && f.Kind == FieldKind.Nested && f.IsList
                    && string.Equals(f.RefTarget, "general", StringComparison.OrdinalIgnoreCase))
                    yield return f.Name;
            }
        }

        /// <summary>
        /// Những file trong thư mục dữ liệu CÓ chứa tướng, đã sắp thứ tự (<c>roster.json</c> lên đầu vì
        /// nó là sổ dùng chung, còn lại theo bảng chữ cái để danh sách không nhảy giữa hai lần mở).
        /// <para>Dò bằng chính BẢNG MÔ TẢ — file nào có một trong các mảng tướng thì vào danh sách —
        /// chứ không đoán theo tên file: đặt tên file kiểu gì là quyền của chủ dự án.</para>
        /// <para>Ở đây (thuần C#, có test) chứ không trong tab: hai tab cần đúng danh sách này (tab
        /// Tướng để chọn file nguồn, tab FX để chọn chỗ gán mã hình), mà hai bản dò lệch nhau thì một
        /// tab sửa được cái tab kia không thấy.</para>
        /// </summary>
        public static List<string> FileCoTuong(Dictionary<string, JObject> cacFile)
        {
            var ra = new List<string>();
            if (cacFile == null) return ra;

            foreach (var cap in cacFile)
            {
                if (cap.Value == null) continue;
                foreach (string mang in TenCacMang(cap.Key))
                    if (ArtCatalog.TimKhoa(cap.Value, mang) is JArray)
                    {
                        ra.Add(cap.Key);
                        break;
                    }
            }

            ra.Sort((a, b) =>
            {
                bool ra_ = string.Equals(a, FileRoster, StringComparison.OrdinalIgnoreCase);
                bool rb = string.Equals(b, FileRoster, StringComparison.OrdinalIgnoreCase);
                if (ra_ != rb) return ra_ ? -1 : 1;
                return string.Compare(a, b, StringComparison.OrdinalIgnoreCase);
            });
            return ra;
        }

        /// <summary>Dựng lại danh sách phẳng từ cây. Gọi sau MỌI lần đổi cấu trúc — chỉ số cũ trỏ
        /// vào chỗ khác sau một lần thêm/xoá, mà "chỉ số cũ vẫn nằm trong khoảng hợp lệ" đúng là
        /// kiểu lỗi đã ghi đè mất một đội hình ở vòng trước.</summary>
        public void QuetLai()
        {
            _tuong.Clear();
            foreach (string ten in _cacMang)
            {
                var arr = Mang(ten);
                if (arr == null) continue;
                for (int i = 0; i < arr.Count; i++)
                {
                    var g = arr[i] as JObject;
                    if (g == null) continue;      // phần tử không phải đối tượng: bộ soát lỗi lo
                    _tuong.Add(new MucTuong
                    {
                        Mang = ten,
                        ChiSoTrongMang = i,
                        Obj = g,
                        Id = Chuoi(g, "Id") ?? "",
                        Nhan = NhanCua(g),
                    });
                }
            }
            if (Selected >= _tuong.Count) Selected = _tuong.Count - 1;
        }

        /// <summary>Chỗ đứng của một tướng trong danh sách phẳng theo ĐỐI TƯỢNG (không theo Id — Id
        /// còn đổi được, và file gõ tay có thể có hai Id trùng nhau). -1 = không có.</summary>
        public int ChiSoCua(JObject g)
        {
            if (g == null) return -1;
            for (int i = 0; i < _tuong.Count; i++)
                if (ReferenceEquals(_tuong[i].Obj, g)) return i;
            return -1;
        }

        /// <summary>Chỗ đứng của tướng mang Id này (bản ĐẦU TIÊN — đúng bản mà server nhận khi file
        /// lỡ có hai Id trùng). -1 = không có.</summary>
        public int ChiSoTheoId(string id)
        {
            if (string.IsNullOrEmpty(id)) return -1;
            for (int i = 0; i < _tuong.Count; i++)
                if (string.Equals(_tuong[i].Id, id, StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        /// <summary>Chỗ đứng theo đường dẫn của bộ soát lỗi ("Generals[2]", "Defense[0].MainTactic.Power").
        /// -1 = đường dẫn không trỏ vào tướng nào của file này.</summary>
        public int ChiSoTheoDuong(string duong)
        {
            if (string.IsNullOrEmpty(duong)) return -1;
            foreach (string ten in _cacMang)
            {
                int i = ChiSoTrongNgoac(duong, ten + "[");
                if (i < 0) continue;
                for (int k = 0; k < _tuong.Count; k++)
                    if (_tuong[k].ChiSoTrongMang == i
                        && string.Equals(_tuong[k].Mang, ten, StringComparison.Ordinal)) return k;
            }
            return -1;
        }

        /// <summary>Lọc theo Id hoặc tên hiển thị, không phân biệt hoa thường. Trả về CHỈ SỐ trong
        /// danh sách phẳng, để nơi gọi vẽ danh sách đã lọc mà vẫn chọn đúng tướng.</summary>
        public List<int> Loc(string tu)
        {
            var ra = new List<int>();
            string t = (tu ?? "").Trim();
            for (int i = 0; i < _tuong.Count; i++)
            {
                if (t.Length == 0
                    || _tuong[i].Nhan.IndexOf(t, StringComparison.OrdinalIgnoreCase) >= 0)
                    ra.Add(i);
            }
            return ra;
        }

        // ── Thêm / nhân bản / xoá ────────────────────────────────────────────────

        /// <summary>Mọi Id tướng đang có trong tài liệu — nguồn để sinh Id chưa ai dùng.</summary>
        public List<string> MoiIdDangDung()
        {
            var ra = new List<string>();
            for (int i = 0; i < _tuong.Count; i++)
                if (!string.IsNullOrEmpty(_tuong[i].Id)) ra.Add(_tuong[i].Id);
            return ra;
        }

        /// <summary>
        /// Thêm một tướng RỖNG vào cuối một mảng. Trả về chỗ đứng mới trong danh sách phẳng, -1 khi
        /// không thêm được.
        /// <para>Chỉ đặt sẵn <c>Id</c> — mọi trường khác để trống, vì bỏ trống nghĩa là "dùng mặc
        /// định" và mặc định của bảng mô tả bao giờ cũng đúng hơn một con số tôi bịa ra.</para>
        /// </summary>
        public int ThemMoi(string mang, string goiYId, out string error)
        {
            if (!MangHopLe(mang, out error)) return -1;

            var arr = MangHoacTao(mang);
            var g = new JObject();
            g["Id"] = FormationLibraryEdit.IdChuaDung(MoiIdDangDung(),
                          string.IsNullOrWhiteSpace(goiYId) ? "tuongmoi" : goiYId);
            arr.Add(g);

            QuetLai();
            _ban = true;
            error = "";
            return ChiSoCua(g);
        }

        /// <summary>
        /// Nhân bản tướng: chép SÂU mọi trường (kể cả khoá lạ), Id mới, tên thêm "(bản sao)", đặt
        /// NGAY SAU bản gốc để so hai cái cạnh nhau.
        /// <para>Chép NÔNG là cái bẫy chính: hai tướng dùng chung cây chiến pháp thì sửa bản sao là
        /// bản gốc đổi theo, và người dùng chỉ phát hiện ra sau khi đã lưu đè.</para>
        /// </summary>
        public int NhanBan(int i, out string error)
        {
            if (i < 0 || i >= _tuong.Count)
            {
                error = "chưa chọn tướng nào để nhân bản.";
                return -1;
            }
            var nguon = _tuong[i];
            var arr = Mang(nguon.Mang);
            if (arr == null)
            {
                error = $"mảng '{nguon.Mang}' không còn trong file.";
                return -1;
            }

            var ban = (JObject)nguon.Obj.DeepClone();
            ban["Id"] = FormationLibraryEdit.IdChuaDung(MoiIdDangDung(),
                            string.IsNullOrEmpty(nguon.Id) ? "tuongmoi" : nguon.Id);

            string ten = Chuoi(nguon.Obj, "DisplayName");
            if (!string.IsNullOrEmpty(ten)) ban["DisplayName"] = ten + HauToBanSao;

            arr.Insert(nguon.ChiSoTrongMang + 1, ban);
            QuetLai();
            _ban = true;
            error = "";
            return ChiSoCua(ban);
        }

        /// <summary>Xoá theo CHỖ ĐỨNG chứ không theo Id: file gõ tay có thể có hai Id trùng nhau, và
        /// lúc đó xoá theo Id là xoá nhầm cái người dùng không hề chọn.</summary>
        public bool Xoa(int i, out string error)
        {
            if (i < 0 || i >= _tuong.Count)
            {
                error = "chưa chọn tướng nào để xoá.";
                return false;
            }
            var muc = _tuong[i];
            var arr = Mang(muc.Mang);
            if (arr == null || muc.ChiSoTrongMang >= arr.Count)
            {
                error = $"không còn thấy tướng này trong '{muc.Mang}'.";
                return false;
            }

            arr.RemoveAt(muc.ChiSoTrongMang);
            QuetLai();
            _ban = true;

            // Dời sang cái kế bên chứ không văng về chỗ trống — xoá liền tay mấy cái là việc thường.
            if (_tuong.Count == 0) Selected = -1;
            else if (Selected >= _tuong.Count) Selected = _tuong.Count - 1;
            error = "";
            return true;
        }

        /// <summary>Đưa một tướng lên trước / xuống sau TRONG CÙNG MẢNG. Thứ tự là thứ tự RA TRẬN ở
        /// file kịch bản, nên nó là dữ liệu chứ không phải chuyện trình bày.</summary>
        public bool DoiCho(int i, int buoc, out string error)
        {
            if (i < 0 || i >= _tuong.Count)
            {
                error = "chưa chọn tướng nào.";
                return false;
            }
            var muc = _tuong[i];
            var arr = Mang(muc.Mang);
            int a = muc.ChiSoTrongMang, b = a + buoc;
            if (arr == null || b < 0 || b >= arr.Count)
            {
                error = "đã ở đầu/cuối mảng rồi.";
                return false;
            }

            var ta = arr[a].DeepClone();
            var tb = arr[b].DeepClone();
            arr[a] = tb;
            arr[b] = ta;

            QuetLai();
            _ban = true;
            // Bám theo tướng vừa dời chứ không bám theo chỗ cũ — người dùng bấm "▲" ba lần liên
            // tiếp phải dời ĐÚNG một tướng, không phải dời ba tướng khác nhau.
            Selected = ChiSoCua(arr[b] as JObject);
            error = "";
            return true;
        }

        // ── Mấy hàm vặt ──────────────────────────────────────────────────────────

        bool MangHopLe(string mang, out string error)
        {
            foreach (string t in _cacMang)
                if (string.Equals(t, mang, StringComparison.OrdinalIgnoreCase))
                {
                    error = "";
                    return true;
                }
            error = $"'{File}' không có mảng tướng tên '{mang}'.";
            return false;
        }

        JArray Mang(string ten) => ArtCatalog.TimKhoa(Doc, ten) as JArray;

        JArray MangHoacTao(string ten)
        {
            var arr = Mang(ten);
            if (arr != null) return arr;
            arr = new JArray();
            Doc[ten] = arr;
            return arr;
        }

        static string Chuoi(JObject o, string ten)
        {
            var v = ArtCatalog.TimKhoa(o, ten) as JValue;
            return v == null || v.Value == null ? null : v.ToString();
        }

        static string NhanCua(JObject g)
        {
            string ten = Chuoi(g, "DisplayName");
            string id = Chuoi(g, "Id");
            if (string.IsNullOrEmpty(ten)) return string.IsNullOrEmpty(id) ? "(chưa có Id)" : id;
            if (string.IsNullOrEmpty(id) || string.Equals(ten, id, StringComparison.Ordinal)) return ten;
            return ten + "  ·  " + id;
        }

        /// <summary>Số trong ngoặc ngay sau <paramref name="khoa"/>, vd "Generals[" trong
        /// "Generals[2].MainTactic.Power" → 2. -1 nếu không có.</summary>
        static int ChiSoTrongNgoac(string duong, string khoa)
        {
            int i = duong.IndexOf(khoa, StringComparison.Ordinal);
            if (i < 0) return -1;
            int j = duong.IndexOf(']', i);
            if (j < 0) return -1;
            int n;
            return int.TryParse(duong.Substring(i + khoa.Length, j - i - khoa.Length), out n) ? n : -1;
        }
    }
}
