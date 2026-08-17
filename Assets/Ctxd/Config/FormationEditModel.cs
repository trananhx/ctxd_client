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

        readonly List<FormationCellDto> _cells = new List<FormationCellDto>();
        readonly List<Snapshot> _undo = new List<Snapshot>();
        FormationDto _header = new FormationDto();

        /// <summary>Đã có bước bị đẩy khỏi ngăn xếp vì chạm trần → "hoàn tác hết" KHÔNG còn đồng nghĩa
        /// với "về đúng bản gốc", nên cờ bẩn phải nhớ riêng.</summary>
        bool _historyDropped;

        // Gộp thao tác KÉO: một cú kéo chuột gọi MoveSelected mỗi frame. Nếu mỗi lần gọi là một bước
        // hoàn tác thì ngăn xếp đầy trong một giây và nút Undo trở thành vô dụng. Nên chuỗi MoveSelected
        // liên tiếp trên CÙNG một ô, CÙNG một thế chỉ chụp ảnh MỘT lần; mọi thao tác khác cắt chuỗi.
        bool _lastOpWasMove;
        int _lastMoveCell = -1;
        bool _lastMoveTheChien;

        sealed class Snapshot
        {
            public List<FormationCellDto> Cells;
            public int Selected;
        }

        /// <summary>Danh sách ô ĐANG sửa. Trả thẳng danh sách sống để tab vẽ khỏi phải chép mỗi frame.
        /// <para>CẢNH BÁO: sửa thẳng vào đây là qua mặt hệ hoàn tác. Mọi thay đổi phải đi qua các hàm
        /// <c>AddCell</c>/<c>RemoveSelected</c>/<c>MoveSelected</c>/<c>MirrorHorizontal</c>/<c>SpreadEvenly</c>.</para></summary>
        public List<FormationCellDto> Cells => _cells;

        /// <summary>Chỉ số ô đang chọn; -1 = không chọn. Chỉ số ngoài khoảng được coi như không chọn
        /// (mọi hàm đều tự kiểm) — đổi lựa chọn KHÔNG phải là một sửa đổi nên không sinh bước hoàn tác.</summary>
        public int Selected { get; set; } = -1;

        /// <summary>false = thế chờ (đọc/ghi X/Y) · true = thế chiến (đọc/ghi EX/EY).
        /// Đây là cách NHÌN, không phải nội dung — nên bật tắt không làm bẩn và không sinh bước hoàn tác.</summary>
        public bool TheChien { get; set; }

        /// <summary>Có sửa đổi chưa lưu hay không. Hoàn tác hết sạch → sạch trở lại (trừ khi lịch sử đã
        /// tràn: lúc đó không thể chứng minh là đã về bản gốc, nên cứ báo bẩn cho an toàn).</summary>
        public bool Dirty => _undo.Count > 0 || _historyDropped;

        /// <summary>Còn bước để lùi hay không — tab dùng để làm mờ nút Hoàn tác.</summary>
        public bool CanUndo => _undo.Count > 0;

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
        /// Dời tới đúng chỗ đang đứng = không làm gì, không làm bẩn (chống việc bấm hụt cũng tính là sửa).</para></summary>
        public void MoveSelected(float x, float y, bool snap)
        {
            if (!HasSelection) return;
            if (snap) { x = Snap(x); y = Snap(y); }

            var c = _cells[Selected];
            if (TheChien)
            {
                if (c.EX.HasValue && c.EY.HasValue && c.EX.Value == x && c.EY.Value == y) return;
                PushMove(Selected);
                c.EX = x; c.EY = y;
            }
            else
            {
                if (c.X == x && c.Y == y) return;
                PushMove(Selected);
                c.X = x; c.Y = y;
            }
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
            Selected = s.Selected;
            _lastOpWasMove = false;              // chuỗi kéo đứt tại đây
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

        /// <summary>Toạ độ ngang HIỆU LỰC ở thế đang xem: thế chiến mà ô chưa khai EX thì rơi về X,
        /// đúng như lúc dựng trận (<c>FormationCell.Ex ?? X</c>).</summary>
        float AxisX(FormationCellDto c) => TheChien ? (c.EX ?? c.X) : c.X;

        bool HasSelection => Selected >= 0 && Selected < _cells.Count;

        /// <summary>Thao tác rời rạc: luôn là MỘT bước hoàn tác, và cắt chuỗi gộp của cú kéo đang dở.</summary>
        void PushEdit()
        {
            _lastOpWasMove = false;
            PushSnapshot();
        }

        /// <summary>Thao tác kéo: cả cú kéo (nhiều lần gọi liên tiếp trên cùng ô, cùng thế) chỉ là MỘT bước.</summary>
        void PushMove(int cell)
        {
            if (_lastOpWasMove && _lastMoveCell == cell && _lastMoveTheChien == TheChien) return;
            PushSnapshot();
            _lastOpWasMove = true;
            _lastMoveCell = cell;
            _lastMoveTheChien = TheChien;
        }

        void PushSnapshot()
        {
            var snap = new Snapshot { Selected = Selected, Cells = new List<FormationCellDto>(_cells.Count) };
            foreach (var c in _cells) snap.Cells.Add(CloneCell(c));   // chép SÂU, nếu không thì "hoàn tác" chỉ hoàn tác cái vỏ
            _undo.Add(snap);
            if (_undo.Count > UndoDepth)
            {
                _undo.RemoveAt(0);
                _historyDropped = true;
            }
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
