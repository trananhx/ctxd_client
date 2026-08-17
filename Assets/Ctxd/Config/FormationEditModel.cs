using System;
using System.Collections.Generic;
using System.Linq;
using Ctxd.Server;

namespace Ctxd.Config
{
    /// <summary>
    /// TRÁI TIM của cửa sổ sửa đội hình: giữ TOÀN BỘ phần khó — bám lưới, soi gương, dàn đều,
    /// đổi thế chờ/thế chiến, hoàn tác — ở dạng C# THUẦN để `dotnet test` khoá được từng ngữ nghĩa.
    /// <para>VÌ SAO tách khỏi phần vẽ: mã <c>OnGUI</c> của Unity gần như không kiểm thử tự động được.
    /// Tab Editor chỉ được VẼ và GỌI mô hình này; nếu thấy mình sắp đặt một phép toán toạ độ vào tab
    /// thì đó là dấu hiệu đặt sai chỗ — mang về đây kèm một test.</para>
    /// <para>KHÔNG <c>UnityEngine</c>, KHÔNG <c>UnityEditor</c>, KHÔNG <c>#if</c> — file này phải qua
    /// lọt cả ba đường biên dịch (Server, bộ test, Unity).</para>
    /// </summary>
    public sealed class FormationEditModel
    {
        /// <summary>Bước lưới. Nửa ô là đơn vị nhỏ nhất còn nhìn ra được trên sân, và mọi preset đều
        /// rơi đúng vào bội của nó (xem <see cref="FormationPresets"/>: X = gi - (n-1)*0.5).</summary>
        public const float GridStep = 0.5f;

        /// <summary>Sâu hơn mức "≥20 bước" mà thiết kế yêu cầu, vẫn đủ nhẹ để giữ trong RAM.</summary>
        public const int UndoDepth = 64;

        /// <summary>|X| nhỏ hơn ngần này = ô NẰM GIỮA trục — soi gương không được nhân đôi nó.</summary>
        public const float CenterEpsilon = 0.01f;

        /// <summary>Tên 4 hệ số thưởng, ĐÚNG như tên trường trong <see cref="FormationDto"/> và trong
        /// bảng mô tả (<c>ConfigSchema.Get("formation")</c>).
        /// <para>Chỉ là danh sách TÊN — nhãn, mô tả và giá trị mặc định vẫn phải tra từ bảng mô tả,
        /// tuyệt đối không chép sang đây. Có test canh hai bên khớp nhau.</para></summary>
        public static readonly IReadOnlyList<string> MultFieldNames = new[]
        {
            "NormalAtkMult", "NormalDefMult", "TacticAtkMult", "TacticDefMult",
        };

        readonly List<FormationCellDto> _cells = new List<FormationCellDto>();
        readonly List<Snapshot> _undo = new List<Snapshot>();
        FormationDto _header = new FormationDto();

        // "Vân tay" của trạng thái hiện tại. Mỗi lần chụp ảnh, trạng thái MỚI được cấp một số chưa
        // từng dùng; Undo trả về đúng số của ảnh vừa khôi phục. Nhờ vậy "bẩn hay không" chỉ là so
        // hai con số, và nó ĐÚNG cả ở ca khó: ngăn xếp tràn (lùi hết vẫn không về được bản gốc → số
        // khác → vẫn báo bẩn) lẫn ca lưu giữa chừng (lùi về đúng điểm lưu → cùng số → sạch trở lại).
        int _rev, _nextRev, _savedRev;

        // Gộp thao tác LIÊN TIẾP thành MỘT bước hoàn tác. Cú kéo chuột gọi MoveSelected mỗi frame và
        // ô nhập chữ gọi SetName mỗi phím gõ; không gộp thì ngăn xếp đầy trong một giây và nút Hoàn
        // tác thành vô dụng. Chuỗi được nhận diện bằng (ô, thế, tên trường); khác một cái là cắt chuỗi,
        // và mọi thao tác rời rạc (thêm/xoá/soi gương/dàn đều/đánh dấu đã lưu) cũng cắt chuỗi.
        bool _chaining;
        int _chainCell = -1;
        bool _chainTheChien;
        string _chainField;

        sealed class Snapshot
        {
            public List<FormationCellDto> Cells;
            public FormationDto Header;
            public int Selected;
            public int Rev;
        }

        /// <summary>Danh sách ô ĐANG sửa, CHỈ ĐỌC. Vẫn là danh sách sống (tab khỏi phải chép mỗi frame)
        /// nhưng đội lốt <see cref="IReadOnlyList{T}"/>, nên <c>Cells.Add</c> / <c>Cells.Clear</c> /
        /// <c>Cells.Insert</c> / <c>Cells[i] = …</c> KHÔNG biên dịch nổi nữa.
        /// <para>Cùng lối siết đã dùng cho <c>TypeSpec.Fields</c> và <c>ConfigSchema.All</c>, và không
        /// phải cho đẹp: mọi lần sửa lọt ra ngoài các hàm của mô hình là qua mặt <see cref="Dirty"/> và
        /// <see cref="Undo"/> — nút Lưu vẫn xám, người dùng đóng cửa sổ là mất trắng trong im lặng.
        /// Tab Đội hình hôm nay không đi lối đó, nhưng tab Tướng và tab Màn chơi thì chưa ai viết.</para>
        /// <para>CÒN MỘT KHE HỞ: phần tử vẫn là đối tượng sống nên <c>Cells[0].X = 5</c> vẫn biên dịch
        /// được — C# không có "chỉ đọc sâu". Khe đó bịt bằng test quét mã nguồn các tab (xem
        /// <c>Tab_Editor_KHONG_Duoc_Sua_Thang_Vao_Cells</c>); lối ĐÚNG là các hàm <c>SetCell*</c>.</para></summary>
        public IReadOnlyList<FormationCellDto> Cells => _cells;

        /// <summary>Chỉ số ô đang chọn; -1 = không chọn. Chỉ số ngoài khoảng được coi như không chọn
        /// (mọi hàm đều tự kiểm) — đổi lựa chọn KHÔNG phải là một sửa đổi nên không sinh bước hoàn tác.</summary>
        public int Selected { get; set; } = -1;

        /// <summary>false = thế chờ (đọc/ghi X/Y) · true = thế chiến (đọc/ghi EX/EY).
        /// Đây là cách NHÌN, không phải nội dung — nên bật tắt không làm bẩn và không sinh bước hoàn tác.</summary>
        public bool TheChien { get; set; }

        /// <summary>Có sửa đổi chưa lưu hay không.
        /// <para><b>Đo theo ĐƯỜNG ĐI, không phải theo nội dung:</b> mỗi lần sửa được cấp một "vân
        /// tay" chưa từng dùng, và bẩn nghĩa là vân tay bây giờ khác vân tay lúc ghi ra đĩa. Hệ quả
        /// phải biết: thêm một ô rồi tự tay xoá nó đi vẫn báo BẨN, dù nội dung đã y hệt bản trên đĩa.
        /// Đó là chọn lựa cố ý — so nội dung thì phải chép cả đội hình ra để đối chiếu mỗi lần vẽ,
        /// mà báo bẩn oan chỉ tốn một lần bấm Lưu thừa, còn báo sạch oan là mất dữ liệu.</para>
        /// <para>Lùi về đúng trạng thái đã ghi ra đĩa (dù nó nằm giữa lịch sử) thì vân tay khớp lại →
        /// sạch. Lùi QUA điểm lưu → bẩn lại. Và nếu ngăn xếp đã tràn thì lùi hết cũng không về được
        /// bản gốc, nên vẫn báo bẩn — đúng sự thật, không phải phỏng đoán an toàn.</para></summary>
        public bool Dirty => _rev != _savedRev;

        /// <summary>Còn bước để lùi hay không — tab dùng để làm mờ nút Hoàn tác.</summary>
        public bool CanUndo => _undo.Count > 0;

        // ── Phần ĐẦU đội hình ────────────────────────────────────────────────────
        //
        //  Sửa TẠI CHỖ, không đi vòng ToDto → Open: đường vòng đó dựng một mô hình MỚI, tức là
        //  XOÁ SẠCH lịch sử hoàn tác của cả đội hình đang xếp dở — mà ô nhập của IMGUI gọi lại mỗi
        //  phím gõ, nên chỉ cần gõ một cái tên là mất trắng.

        public string Id => _header.Id;
        public string Name => _header.Name;
        public string Desc => _header.Desc;

        /// <summary>Đổi Id đội hình. Gán lại đúng giá trị đang có = không làm gì, không làm bẩn —
        /// tab vẽ lại mỗi frame và gán ngược vào mô hình, không chặn thì cửa sổ báo "chưa lưu" ngay
        /// khi vừa mở ra.</summary>
        public void SetId(string v) => SetText("Id", _header.Id, v, x => _header.Id = x);

        public void SetName(string v) => SetText("Name", _header.Name, v, x => _header.Name = x);

        public void SetDesc(string v) => SetText("Desc", _header.Desc, v, x => _header.Desc = x);

        /// <summary>Đọc một trong 4 hệ số thưởng theo TÊN TRƯỜNG (xem <see cref="MultFieldNames"/>).
        /// Tên lạ → <c>double.NaN</c>, để nơi gọi thấy ngay chứ không nhận nhầm một con số có vẻ hợp lệ.</summary>
        public double GetMult(string field)
        {
            if (Khop(field, "NormalAtkMult")) return _header.NormalAtkMult;
            if (Khop(field, "NormalDefMult")) return _header.NormalDefMult;
            if (Khop(field, "TacticAtkMult")) return _header.TacticAtkMult;
            if (Khop(field, "TacticDefMult")) return _header.TacticDefMult;
            return double.NaN;
        }

        /// <summary>Ghi một trong 4 hệ số thưởng theo TÊN TRƯỜNG. Trả về false khi tên không có trong
        /// bảng — TỪ CHỐI ra mặt chứ không nuốt im lặng, đúng thứ mà cả nhánh công cụ này sinh ra để chữa.</summary>
        public bool SetMult(string field, double value)
        {
            if (double.IsNaN(GetMult(field))) return false;
            if (GetMult(field) == value) return true;      // gán lại giá trị cũ: không làm gì, không làm bẩn

            PushChain(-1, field);
            if (Khop(field, "NormalAtkMult")) _header.NormalAtkMult = value;
            else if (Khop(field, "NormalDefMult")) _header.NormalDefMult = value;
            else if (Khop(field, "TacticAtkMult")) _header.TacticAtkMult = value;
            else _header.TacticDefMult = value;
            return true;
        }

        void SetText(string field, string cu, string moi, Action<string> ghi)
        {
            if (string.Equals(cu, moi, StringComparison.Ordinal)) return;
            PushChain(-1, field);
            ghi(moi);
        }

        static bool Khop(string a, string b) => string.Equals(a, b, StringComparison.OrdinalIgnoreCase);

        FormationEditModel() { }

        /// <summary>Mở một đội hình để sửa. CHÉP SÂU: sửa trong mô hình không đụng tới dto của nơi gọi,
        /// nên bấm Huỷ là quẳng mô hình đi, không cần nạp lại file. dto null → mô hình rỗng, không ném lỗi
        /// (dữ liệu hỏng không được làm sập cửa sổ Editor).</summary>
        public static FormationEditModel Open(FormationDto dto)
        {
            var m = new FormationEditModel();
            m._header = CloneHeader(dto);
            if (dto?.Cells != null)
                foreach (var c in dto.Cells)
                    if (c != null) m._cells.Add(CloneCell(c));
            return m;
        }

        /// <summary>Kết xuất ra DTO mới tinh để đưa cho <see cref="FormationLoader.ToJson"/>.
        /// Cũng chép sâu: gọi nhiều lần không làm hai bản dính vào nhau.</summary>
        public FormationDto ToDto()
        {
            var dto = CloneHeader(_header);
            dto.Cells = new List<FormationCellDto>();
            foreach (var c in _cells) dto.Cells.Add(CloneCell(c));
            return dto;
        }

        /// <summary>Thêm ô mới và CHỌN luôn nó (bấm là sửa được ngay). Trả về chỉ số ô mới.
        /// <para>Ô mới chỉ nhận X/Y, KHÔNG sinh EX/EY — ô thiếu EX/EY tự rơi về X/Y nên nó hiện đúng
        /// chỗ vừa bấm ở CẢ HAI thế; sinh sẵn EX/EY thì lại ghim chết ô ở thế chiến mà người dùng
        /// không hề yêu cầu. Cũng KHÔNG tự bám lưới: nơi gọi tự quyết bằng cách gọi <see cref="Snap"/>.</para></summary>
        public int AddCell(float x, float y, int row)
        {
            PushEdit();
            _cells.Add(new FormationCellDto { X = x, Y = y, Row = row });
            Selected = _cells.Count - 1;
            return Selected;
        }

        /// <summary>Xoá ô đang chọn. Không chọn gì → không làm gì (và KHÔNG làm bẩn).
        /// Sau khi xoá, lựa chọn dời sang ô kế bên chứ không văng về -1: xoá liền tay mấy ô là việc thường.</summary>
        public void RemoveSelected()
        {
            if (!HasSelection) return;
            PushEdit();
            _cells.RemoveAt(Selected);
            Selected = _cells.Count == 0 ? -1 : Math.Min(Selected, _cells.Count - 1);
        }

        /// <summary>Dời ô đang chọn tới (x, y) trên trục của THẾ ĐANG XEM:
        /// thế chờ ghi vào X/Y · thế chiến ghi vào EX/EY. Ô chưa có EX/EY mà bị kéo ở thế chiến thì
        /// EX/EY được SINH RA, còn X/Y giữ nguyên từng bit — đó chính là cách khai một ô "khi giao tranh
        /// thì nhô lên" mà vẫn giữ chỗ đứng lúc chờ.
        /// <para><paramref name="snap"/> = true → bám lưới <see cref="GridStep"/>.
        /// Dời tới đúng chỗ đang đứng = không làm gì, không làm bẩn (chống việc bấm hụt cũng tính là sửa).</para>
        /// <para>"Chỗ đang đứng" ở thế chiến là chỗ đứng HIỆU LỰC (<see cref="ToaDoX"/>), tức đã tính cả
        /// luật rơi-về-X/Y. Nhờ vậy nhích chuột một pixel rồi thả về đúng chỗ cũ trên một ô CHƯA khai
        /// EX/EY thì KHÔNG sinh ra EX/EY: file không tự mọc thêm hai khoá bằng đúng X/Y, và cờ bẩn không
        /// bật cho một thao tác mà người dùng coi là "chưa làm gì". Muốn ghim EX/EY đúng bằng X/Y thì
        /// khai TƯỜNG MINH bằng <see cref="SetCellNumber"/> (tab có sẵn công tắc "khai riêng").</para></summary>
        public void MoveSelected(float x, float y, bool snap)
        {
            if (!HasSelection) return;
            if (snap) { x = Snap(x); y = Snap(y); }

            var c = _cells[Selected];
            if (TheChien)
            {
                if (ToaDoX(c, true) == x && ToaDoY(c, true) == y) return;
                PushChain(Selected, null);
                c.EX = x; c.EY = y;
            }
            else
            {
                if (c.X == x && c.Y == y) return;
                PushChain(Selected, null);
                c.X = x; c.Y = y;
            }
        }

        // ── Sửa MỘT trường của ô ĐANG CHỌN ───────────────────────────────────────
        //
        //  VÌ SAO bắt buộc phải có: gõ thẳng `Cells[i].Troop = "CungBinh"` thì ô ĐỔI THẬT, nhưng
        //  KHÔNG qua ngăn xếp hoàn tác và KHÔNG bật cờ bẩn — nút Lưu vẫn xám, chấm "● chưa lưu" vẫn
        //  tắt, người dùng đóng cửa sổ là MẤT SẠCH TRONG IM LẶNG. Bốn hàm dưới đây (cộng
        //  <see cref="MoveSelected"/> cho cú kéo) là lối DUY NHẤT tab được phép sửa một ô.
        //
        //  Tên trường viết ĐÚNG như khoá JSON và như bảng mô tả `ConfigSchema.Get("cell")`; gõ sai
        //  tên thì TRẢ VỀ FALSE chứ không nuốt im lặng, cùng lối với `SetMult`. Chưa chọn ô nào
        //  cũng trả false — "đặt được rồi" mà thật ra chẳng đặt vào đâu là đúng loại nói dối mà cả
        //  nhánh công cụ này sinh ra để chữa.

        /// <summary>Đủ 12 tên trường của một ô, ĐÚNG thứ tự khai trong <see cref="FormationCellDto"/>.
        /// <para>Có test canh ba bên khớp nhau: danh sách này ↔ các trường của DTO ↔ bảng mô tả "cell".
        /// Thêm trường thứ 13 vào DTO mà quên hàm đặt ở đây thì bộ test ĐỎ ngay, chứ không để tab
        /// sửa được một trường mà cờ bẩn không hay biết.</para></summary>
        public static readonly IReadOnlyList<string> CellFieldNames = new[]
        {
            "X", "Y", "EX", "EY", "Row", "Neo",
            "Troop", "VisualId", "Scale", "SpriteCols", "SpriteRows", "Weight",
        };

        /// <summary>Đặt một trường SỐ THỰC của ô đang chọn: X, Y, EX, EY, Scale, Weight.
        /// <para>EX/EY đang bỏ trống thì được SINH RA. Muốn bỏ trống lại phải gọi
        /// <see cref="ClearCellNumber"/> — gán 0 không phải là bỏ trống, 0 là một chỗ đứng thật.</para>
        /// <para>KHÔNG tự bám lưới: nơi gọi tự quyết bằng <see cref="Snap"/>, đúng như
        /// <see cref="AddCell"/>. Ô nhập số của tab là chỗ người dùng gõ TAY một giá trị chính xác,
        /// ép lưới ở đây là cướp mất khả năng đó.</para></summary>
        public bool SetCellNumber(string field, float value)
        {
            if (!HasSelection) return false;
            var c = _cells[Selected];
            switch (TenChuan(field))
            {
                case "X":      return DatSo(c.X == value, "X", () => c.X = value);
                case "Y":      return DatSo(c.Y == value, "Y", () => c.Y = value);
                case "EX":     return DatSo(c.EX.HasValue && c.EX.Value == value, "EX", () => c.EX = value);
                case "EY":     return DatSo(c.EY.HasValue && c.EY.Value == value, "EY", () => c.EY = value);
                case "Scale":  return DatSo(c.Scale == value, "Scale", () => c.Scale = value);
                case "Weight": return DatSo(c.Weight == value, "Weight", () => c.Weight = value);
                default:       return false;
            }
        }

        /// <summary>Bỏ trống EX/EY — hai trường DUY NHẤT của ô có nghĩa "không khai" (rơi về X/Y).
        /// Mười trường còn lại luôn có giá trị nên trả về false.</summary>
        public bool ClearCellNumber(string field)
        {
            if (!HasSelection) return false;
            var c = _cells[Selected];
            switch (TenChuan(field))
            {
                case "EX": return DatSo(!c.EX.HasValue, "EX", () => c.EX = null);
                case "EY": return DatSo(!c.EY.HasValue, "EY", () => c.EY = null);
                default:   return false;
            }
        }

        /// <summary>Đặt một trường SỐ NGUYÊN của ô đang chọn: Row, SpriteCols, SpriteRows.</summary>
        public bool SetCellInt(string field, int value)
        {
            if (!HasSelection) return false;
            var c = _cells[Selected];
            switch (TenChuan(field))
            {
                case "Row":        return DatSo(c.Row == value, "Row", () => c.Row = value);
                case "SpriteCols": return DatSo(c.SpriteCols == value, "SpriteCols", () => c.SpriteCols = value);
                case "SpriteRows": return DatSo(c.SpriteRows == value, "SpriteRows", () => c.SpriteRows = value);
                default:           return false;
            }
        }

        /// <summary>Đặt trường ĐÚNG/SAI của ô đang chọn: hiện chỉ có Neo.</summary>
        public bool SetCellBool(string field, bool value)
        {
            if (!HasSelection) return false;
            var c = _cells[Selected];
            switch (TenChuan(field))
            {
                case "Neo": return DatSo(c.Neo == value, "Neo", () => c.Neo = value);
                default:    return false;
            }
        }

        /// <summary>Đặt một trường CHỮ của ô đang chọn: Troop, VisualId.
        /// <para>Chuỗi rỗng được quy về <c>null</c> — cả hai đều nghĩa là "không khai", nhưng chuỗi
        /// rỗng còn bị ghi hẳn ra file thành <c>"Troop": ""</c>, trông y như dữ liệu hỏng với người
        /// đọc file bằng mắt (mà chủ dự án sửa file này bằng tay).</para></summary>
        public bool SetCellText(string field, string value)
        {
            if (!HasSelection) return false;
            if (string.IsNullOrEmpty(value)) value = null;
            var c = _cells[Selected];
            switch (TenChuan(field))
            {
                case "Troop":    return DatSo(string.Equals(c.Troop, value, StringComparison.Ordinal),
                                              "Troop", () => c.Troop = value);
                case "VisualId": return DatSo(string.Equals(c.VisualId, value, StringComparison.Ordinal),
                                              "VisualId", () => c.VisualId = value);
                default:         return false;
            }
        }

        /// <summary>Ghi một trường của ô: y nguyên = không làm gì (không bẩn, không sinh bước hoàn tác),
        /// khác thì mở một CHUỖI gộp theo (ô, thế, tên trường) rồi ghi.
        /// <para>Chuỗi gộp là bắt buộc ở đây vì ô nhập của IMGUI gọi lại mỗi phím gõ — không gộp thì
        /// gõ xong một mã ngoại hình là ngăn xếp 64 bước bay sạch.</para></summary>
        bool DatSo(bool yNguyen, string field, Action ghi)
        {
            if (yNguyen) return true;
            PushChain(Selected, field);
            ghi();
            return true;
        }

        /// <summary>Tên trường CHUẨN (đúng hoa thường như khoá JSON), hay <c>null</c> nếu không có
        /// trường nào tên vậy. Không phân biệt hoa thường vì Newtonsoft cũng vậy.</summary>
        static string TenChuan(string field)
        {
            if (string.IsNullOrEmpty(field)) return null;
            for (int i = 0; i < CellFieldNames.Count; i++)
                if (Khop(field, CellFieldNames[i])) return CellFieldNames[i];
            return null;
        }

        /// <summary>Soi gương ngang: nửa PHẢI (X &gt; 0) là bản gốc, nửa TRÁI được dựng lại từ nó.
        /// <para>Dựng lại chứ không phải thêm vào, để bấm bao nhiêu lần cũng ra đúng một kết quả — nút
        /// "đối xứng" mà mỗi lần bấm lại nhân đôi quân là loại lỗi người dùng phát hiện quá muộn.</para>
        /// <para>Ô nằm GIỮA (|X| &lt; <see cref="CenterEpsilon"/>) được giữ nguyên và KHÔNG nhân đôi —
        /// gương của nó chính là nó. Bản sao giữ nguyên mọi trường khác (Row, Troop, VisualId…), chỉ đổi
        /// dấu X và EX; Y/EY là trục sâu nên không đụng.</para></summary>
        public void MirrorHorizontal()
        {
            var keep = new List<FormationCellDto>();
            var mirrored = new List<FormationCellDto>();
            foreach (var c in _cells)
            {
                if (c == null) continue;
                if (Math.Abs(c.X) < CenterEpsilon) { keep.Add(c); continue; }
                if (c.X < 0f) continue;                       // nửa trái cũ: bỏ đi, lát nữa dựng lại
                keep.Add(c);
                var m = CloneCell(c);
                m.X = -c.X;
                if (m.EX.HasValue) m.EX = -m.EX.Value;
                mirrored.Add(m);
            }
            if (mirrored.Count == 0 && keep.Count == _cells.Count) return;   // không có gì đổi

            var sel = HasSelection ? _cells[Selected] : null;
            PushEdit();
            _cells.Clear();
            _cells.AddRange(keep);
            _cells.AddRange(mirrored);
            // Bám theo ĐỐI TƯỢNG đang chọn chứ không theo chỉ số: danh sách vừa xáo lại.
            Selected = sel == null ? -1 : _cells.IndexOf(sel);
        }

        /// <summary>Dàn đều các ô CÙNG MỘT HÀNG theo trục ngang, GIỮ NGUYÊN hai ô ngoài cùng và chia đều
        /// khoảng giữa — đúng lối nút "distribute" của mọi trình vẽ: người dùng đã tự chọn bề rộng đội hình,
        /// việc của nút này chỉ là chia đều.
        /// <para>Trục ngang lấy theo THẾ ĐANG XEM (X hay EX), cùng quy ước với <see cref="MoveSelected"/>.
        /// Hàng có dưới 3 ô thì không có gì ở giữa để chia → bỏ qua. Không tự bám lưới: chia đều 5 ô trên
        /// bề rộng 3 thì kết quả vốn không rơi vào bội của 0.5, ép lưới sẽ làm nó hết đều.</para></summary>
        public void SpreadEvenly()
        {
            var planned = new List<KeyValuePair<FormationCellDto, float>>();
            foreach (var row in _cells.Where(c => c != null).GroupBy(c => c.Row))
            {
                var line = row.OrderBy(AxisX).ToList();          // OrderBy ổn định → ô trùng chỗ giữ nguyên thứ tự
                if (line.Count < 3) continue;
                float min = AxisX(line[0]), max = AxisX(line[line.Count - 1]);
                float step = (max - min) / (line.Count - 1);
                for (int i = 1; i < line.Count - 1; i++)         // hai đầu đứng yên
                    planned.Add(new KeyValuePair<FormationCellDto, float>(line[i], min + step * i));
            }
            // Chưa đụng vào gì cả: chỉ chụp ảnh khi thật sự có ô phải nhích, kẻo bấm nút trên đội hình
            // đã đều sẵn cũng sinh ra một bước hoàn tác rỗng.
            if (!planned.Any(p => Math.Abs(AxisX(p.Key) - p.Value) > 1e-6f)) return;

            PushEdit();
            foreach (var p in planned)
                if (TheChien) p.Key.EX = p.Value; else p.Key.X = p.Value;
        }

        /// <summary>Lùi một bước. Khôi phục cả danh sách ô LẪN ô đang chọn (hoàn tác một lần xoá mà con trỏ
        /// vẫn ở chỗ khác thì rất khó hiểu). Hết bước thì không làm gì.
        /// <para>Danh sách được vá TẠI CHỖ, nên tham chiếu <see cref="Cells"/> mà tab đang giữ vẫn còn dùng được.</para></summary>
        public void Undo()
        {
            if (_undo.Count == 0) return;
            var s = _undo[_undo.Count - 1];
            _undo.RemoveAt(_undo.Count - 1);
            _cells.Clear();
            _cells.AddRange(s.Cells);
            _header = s.Header;
            Selected = s.Selected;
            _rev = s.Rev;                        // về đúng "vân tay" của trạng thái vừa khôi phục
            _chaining = false;                   // chuỗi kéo / chuỗi gõ đứt tại đây
        }

        /// <summary>Đánh dấu "nội dung trong RAM ĐÃ khớp với đĩa" — gọi ngay sau khi ghi file thành công.
        /// <para>KHÔNG xoá lịch sử hoàn tác: lưu xong vẫn phải lùi lại được. Chỉ ghi nhớ trạng thái nào
        /// là bản trên đĩa, để <see cref="Dirty"/> tắt bây giờ, bật lại khi sửa tiếp, và tắt lần nữa
        /// nếu người dùng lùi về đúng điểm này.</para>
        /// <para>Cũng CẮT CHUỖI gộp: nếu không, thao tác ngay sau khi lưu (gõ tiếp vào cùng ô nhập, kéo
        /// tiếp cùng một ô) sẽ gộp vào bước TRƯỚC lúc lưu — sửa mà cờ bẩn không bật lên.</para></summary>
        public void MarkSaved()
        {
            _savedRev = _rev;
            _chaining = false;
        }

        /// <summary>Ngược lại của <see cref="MarkSaved"/>: tuyên bố "nội dung này KHÁC bản trên đĩa".
        /// <para>Sinh ra cho MỘT việc: khôi phục một phiên sửa dở sau khi Unity nạp lại miền ứng dụng
        /// (biên dịch lại script). Mô hình vừa dựng lại từ ảnh chụp nên nó TƯỞNG mình sạch, trong khi
        /// người dùng vẫn còn thay đổi chưa ghi — không có hàm này thì cửa sổ mở lên với nút Lưu xám
        /// và chấm "● chưa lưu" tắt, rồi người ta đóng nó đi mà mất trắng.</para>
        /// <para>Dùng một "vân tay" chưa từng được cấp cho trạng thái nào (số âm; các số thật bắt đầu
        /// từ 0 rồi tăng dần), nên cách duy nhất để sạch trở lại là ghi ra đĩa thật.</para></summary>
        public void MarkUnsaved()
        {
            _savedRev = -1;
            _chaining = false;
        }

        /// <summary>Làm tròn về bội gần nhất của <see cref="GridStep"/>, đúng nửa thì làm tròn RA XA GỐC
        /// (0.75 → 1.0 và -0.75 → -1.0).
        /// <para>VÌ SAO ra xa gốc chứ không phải "luôn lên": để giữ <c>Snap(-v) == -Snap(v)</c>. Đội hình
        /// là thứ đối xứng qua trục giữa; nếu bám lưới lệch một bên thì soi gương xong hai cánh rơi vào
        /// hai ô lưới khác nhau — lỗi nhìn thấy được trên sân.</para>
        /// <para>Cũng nuốt luôn -0.0: đúng chuẩn IEEE754 nhưng viết ra file cấu hình thì trông như dữ liệu hỏng.</para></summary>
        public static float Snap(float v)
        {
            float r = (float)(Math.Round(v / (double)GridStep, MidpointRounding.AwayFromZero) * GridStep);
            return r == 0f ? 0f : r;
        }

        /// <summary>Toạ độ NGANG hiệu lực của một ô ở thế <paramref name="theChien"/>: thế chiến mà ô
        /// chưa khai EX thì RƠI VỀ X, đúng như lúc dựng trận (<c>FormationCell.Ex ?? X</c>).
        /// <para>Để ở đây chứ không để tab tự viết: tab cần nó cho CẢ hai thế (thế đang xem để vẽ ô,
        /// thế còn lại để vẽ bóng mờ) — hai bản chép tay là hai cơ hội lệch nhau, mà lệch ở đây thì
        /// bóng mờ chỉ sai chỗ chứ không ai biết vì sao.</para></summary>
        public static float ToaDoX(FormationCellDto c, bool theChien)
            => c == null ? 0f : (theChien ? (c.EX ?? c.X) : c.X);

        /// <summary>Toạ độ NÔNG/SÂU hiệu lực. Số ÂM = nhô lên VỀ PHÍA ĐỊCH — dấu này không được lật
        /// ở bất kỳ chỗ nào khác, kể cả trong mã vẽ.</summary>
        public static float ToaDoY(FormationCellDto c, bool theChien)
            => c == null ? 0f : (theChien ? (c.EY ?? c.Y) : c.Y);

        /// <summary>Toạ độ ngang HIỆU LỰC ở thế ĐANG XEM.</summary>
        float AxisX(FormationCellDto c) => ToaDoX(c, TheChien);

        bool HasSelection => Selected >= 0 && Selected < _cells.Count;

        /// <summary>Thao tác rời rạc: luôn là MỘT bước hoàn tác, và cắt chuỗi gộp đang dở.</summary>
        void PushEdit()
        {
            _chaining = false;
            PushSnapshot();
        }

        /// <summary>Thao tác LẶP LIÊN TIẾP: cả chuỗi chỉ là MỘT bước hoàn tác.
        /// <para>Chuỗi được nhận diện bằng bộ ba (ô, thế đang xem, tên trường): cú kéo dùng
        /// <paramref name="cell"/> với <paramref name="field"/> = null, còn ô nhập của phần đầu dùng
        /// <paramref name="cell"/> = -1 với tên trường. Lệch một cái là chuỗi mới, tức bước mới.</para></summary>
        void PushChain(int cell, string field)
        {
            if (_chaining && _chainCell == cell && _chainTheChien == TheChien
                && string.Equals(_chainField, field, StringComparison.Ordinal)) return;
            PushSnapshot();
            _chaining = true;
            _chainCell = cell;
            _chainTheChien = TheChien;
            _chainField = field;
        }

        void PushSnapshot()
        {
            var snap = new Snapshot
            {
                Selected = Selected,
                Header = CloneHeader(_header),          // phần đầu cũng phải lùi được, cùng MỘT bước với ô
                Rev = _rev,
                Cells = new List<FormationCellDto>(_cells.Count),
            };
            foreach (var c in _cells) snap.Cells.Add(CloneCell(c));   // chép SÂU, nếu không thì "hoàn tác" chỉ hoàn tác cái vỏ
            _undo.Add(snap);
            if (_undo.Count > UndoDepth) _undo.RemoveAt(0);
            _rev = ++_nextRev;                          // trạng thái vừa đổi: cấp vân tay CHƯA TỪNG dùng
        }

        /// <summary>Chép ĐỦ 12 trường của một ô. Cố ý viết tay chứ không dùng reflection cho nhanh và dễ đọc —
        /// bù lại có test reflection canh: thêm trường vào <see cref="FormationCellDto"/> mà quên thêm ở đây
        /// thì bộ test ĐỎ ngay.</summary>
        static FormationCellDto CloneCell(FormationCellDto s)
            => new FormationCellDto
            {
                X = s.X, Y = s.Y, EX = s.EX, EY = s.EY, Row = s.Row, Neo = s.Neo,
                Troop = s.Troop, VisualId = s.VisualId, Scale = s.Scale,
                SpriteCols = s.SpriteCols, SpriteRows = s.SpriteRows, Weight = s.Weight,
            };

        /// <summary>Chép phần đầu đội hình (mọi trường trừ Cells). null → DTO mặc định.</summary>
        static FormationDto CloneHeader(FormationDto s)
        {
            var d = new FormationDto();
            if (s == null) return d;
            d.Id = s.Id; d.Name = s.Name; d.Desc = s.Desc;
            d.NormalAtkMult = s.NormalAtkMult; d.NormalDefMult = s.NormalDefMult;
            d.TacticAtkMult = s.TacticAtkMult; d.TacticDefMult = s.TacticDefMult;
            d.FavouredTroops = s.FavouredTroops == null ? null : new List<string>(s.FavouredTroops);
            return d;
        }
    }
}
