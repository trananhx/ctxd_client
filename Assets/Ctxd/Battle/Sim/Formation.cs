using System;
using System.Collections.Generic;

namespace Ctxd.Battle.Sim
{
    /// <summary>Visual/tactical shape of a troop row (set by formation/situation). The sim treats it as a hint.
    /// APPEND-ONLY (wire enum = int): CanhTrai/CanhPhai = hàng đứng làm CÁNH trái/phải bên hông đội chính, luôn giao tranh.</summary>
    public enum RowShape { HangNgang, CanhCung, CanhTrai, CanhPhai }

    /// <summary>
    /// A cluster of soldiers of one troop type. <see cref="Soldiers"/> act as HP; <see cref="SpriteCols"/>×<see cref="SpriteRows"/>
    /// is the SYMBOLIC on-field sprite count (a 6-sprite group can represent hundreds of troops).
    /// </summary>
    public sealed class Group
    {
        public TroopType Troop;
        public int MaxSoldiers, Soldiers;
        public int SpriteCols = FormationBuilder.DefaultSpriteCols;
        public int SpriteRows = FormationBuilder.DefaultSpriteRows;
        public float Scale = 1f;      // multiplies the field-wide unit scale (1 = normal soldier)
        public string VisualId;       // null = art chosen by troop type; set = a specific UnitVisualDefinition

        // ── Đội hình data-driven: chỗ đứng do DỮ LIỆU quyết, thay cho enum RowShape. ──
        // Ox/Oy là ĐỘ LỆCH so với vạch hàng (không tuyệt đối) → hàng sau vẫn dồn lên khi hàng trước chết.
        // Ex/Ey là chỗ đứng khi hàng ĐANG giao tranh; null = đứng yên. Neo = toạ độ tuyệt đối, không chiếm slot.
        public float Ox, Oy;
        public bool Neo;
        public float? Ex, Ey;

        public bool Alive => Soldiers > 0;
    }

    /// <summary>
    /// Per-general override of how a unit is DRAWN — never how it fights. Lets a scenario author one oversized
    /// figure (a boss / duel unit) instead of the default 3 groups × 6 sprites, without inventing troop types.
    /// <para>Every field is opt-in: 0 or null means "keep the default", so existing generals are untouched.
    /// <see cref="GroupsPerRow"/> belongs here rather than on the layout because the formation is rebuilt from
    /// scratch on several paths (reinforcement, phantom, deputy) that only know the combatant, not its JSON.</para>
    /// </summary>
    public sealed class GroupStyle
    {
        public int GroupsPerRow;              // 0 → BattleConfig.GroupsPerRow (3)
        public int SpriteCols, SpriteRows;    // 0 → 3 × 2 = 6 sprites
        public float Scale;                   // 0 → 1×
        public string VisualId;               // null → by troop type

        // ── Package D: nhóm GIỮA hàng CUỐI thành MỘT hình lớn (không đụng nhóm khác) ──
        public bool LastRowMiddleSingle;      // true → middle group of the LAST row = one enlarged figure
        public string LastRowMiddleVisualId;  // art "B" cho hình đó; null → giữ art của nhóm
        public float LastRowMiddleScale;      // 0 → FormationBuilder.DefaultLastRowMiddleScale (1.3)

        // ── [G2] Dáng hàng (thế trận cánh cung). Client chỉ UỐN hàng ĐANG giao tranh (rowSlot 0) —
        // ngữ nghĩa "engagedShape": hàng sau thẳng, tiến lên hàng đầu mới cong. Nằm trên style để sống qua 6 đường rebuild.
        public RowShape RowShape = RowShape.HangNgang;
        /// <summary>Dáng RIÊNG từng hàng (theo index hàng ĐÃ dựng); null = dùng RowShape chung. Cho phép
        /// đội hình hỗn hợp: hàng chính thẳng + 2 hàng CÁNH trái/phải (Trương Phi).</summary>
        public RowShape[] RowShapes;

        // ── [F] Đổi hình khi TỔN THƯƠNG (gãy giáp): nhóm dưới LowHpPct máu → server đổi VisualId,
        // client SwapVisual dựng lại tại chỗ. Server-authoritative — client chỉ nghe snapshot.
        public string LowHpVisualId;          // null = tắt
        public float LowHpPct;                // 0 → mặc định 0.5 (50%)
    }

    /// <summary>One row of groups. Rows engage SEQUENTIALLY: only the front living row fights; cleared → the next advances.</summary>
    public sealed class Row
    {
        public RowShape Shape = RowShape.HangNgang;

        /// <summary>true = hàng này dựng từ THƯ VIỆN (ô có toạ độ) → client đặt quân theo Ox/Oy,
        /// bỏ qua hoàn toàn <see cref="Shape"/>. Cờ tường minh, KHÔNG suy ra bằng cách dò offset khác 0:
        /// một ô đặt đúng gốc {X:0,Y:0} là hợp lệ (tướng một hình đơn) và sẽ bị nhận nhầm.</summary>
        public bool Free;

        public readonly List<Group> Groups = new List<Group>();

        public int Soldiers { get { int s = 0; foreach (var g in Groups) s += g.Soldiers; return s; } }
        public int MaxSoldiers { get { int s = 0; foreach (var g in Groups) s += g.MaxSoldiers; return s; } }
        public bool Alive { get { foreach (var g in Groups) if (g.Alive) return true; return false; } }
    }

    /// <summary>Builds a Combatant's row/group formation from a layout (per-group troop types) + a total troop budget.</summary>
    public static class FormationBuilder
    {
        public const int DefaultGroupsPerRow = 3;
        public const int DefaultSpriteCols = 3, DefaultSpriteRows = 2;   // a×b = 6 sprites/group
        public const float DefaultLastRowMiddleScale = 1.3f;            // Package D: +30% so lính thường

        /// <summary>Uniform formation: rows×groupsPerRow groups, all one troop type, total split evenly.
        /// A <paramref name="style"/> with GroupsPerRow set WINS over the caller's value — the rebuild paths
        /// (reinforcement / phantom / deputy) all pass the config default, which would silently re-split a
        /// single-figure boss back into three groups.</summary>
        public static List<Row> Uniform(int rows, int groupsPerRow, TroopType troop, int totalTroops, GroupStyle style = null)
        {
            if (style != null && style.GroupsPerRow > 0) groupsPerRow = style.GroupsPerRow;
            rows = rows < 1 ? 1 : rows;
            groupsPerRow = groupsPerRow < 1 ? 1 : groupsPerRow;
            var layout = new List<List<TroopType>>(rows);
            for (int r = 0; r < rows; r++)
            {
                var row = new List<TroopType>(groupsPerRow);
                for (int c = 0; c < groupsPerRow; c++) row.Add(troop);
                layout.Add(row);
            }
            return FromLayout(layout, totalTroops, style);
        }

        /// <summary>Explicit per-group troop-type layout (rows × groups). Total split evenly across all groups.</summary>
        public static List<Row> FromLayout(List<List<TroopType>> layout, int totalTroops, GroupStyle style = null)
        {
            var rows = new List<Row>();
            if (layout == null) return rows;
            int groupCount = 0;
            foreach (var r in layout) groupCount += (r?.Count ?? 0);
            if (groupCount <= 0) return rows;

            int per = Math.Max(1, totalTroops / groupCount);
            int remainder = Math.Max(0, totalTroops - per * groupCount);
            foreach (var rl in layout)
            {
                if (rl == null) continue;
                var row = new Row();
                // [G2] dáng hàng: ưu tiên per-row (RowShapes[index hàng đã dựng]), rơi về RowShape chung
                if (style != null)
                {
                    int shapeIdx = rows.Count;
                    if (style.RowShapes != null && shapeIdx < style.RowShapes.Length) row.Shape = style.RowShapes[shapeIdx];
                    else if (style.RowShape != RowShape.HangNgang) row.Shape = style.RowShape;
                }
                foreach (var t in rl)
                {
                    int s = per + (remainder > 0 ? 1 : 0);
                    if (remainder > 0) remainder--;
                    row.Groups.Add(NewGroup(t, s, style));
                }
                rows.Add(row);
            }

            // ── Package D: nhóm GIỮA của hàng CUỐI (đã dựng) → 1 hình lớn; HP + nhóm khác giữ nguyên ──
            // Đặt Ở ĐÂY (choke point của các đường rebuild kiểu CŨ) nên phantom/viện binh/phó tướng đều giữ được hình.
            // Đường THƯ VIỆN (FromCells) KHÔNG đi qua đây và cố ý không áp: đội hình thư viện không có khái
            // niệm "nhóm giữa hàng cuối" — muốn hình lớn thì khai Scale/SpriteCols/SpriteRows ngay trên Ô.
            if (style != null && style.LastRowMiddleSingle && rows.Count > 0)
            {
                var last = rows[rows.Count - 1];
                int gc = last.Groups.Count;
                if (gc > 0)
                {
                    var g = last.Groups[gc / 2];          // floor(n/2): giữa (chẵn → upper-middle)
                    g.SpriteCols = 1; g.SpriteRows = 1;   // "1 con" = 1 SPRITE (Soldiers/HP giữ nguyên)
                    g.Scale = style.LastRowMiddleScale > 0f ? style.LastRowMiddleScale : DefaultLastRowMiddleScale;
                    if (!string.IsNullOrEmpty(style.LastRowMiddleVisualId)) g.VisualId = style.LastRowMiddleVisualId;
                }
            }
            return rows;
        }

        /// <summary>
        /// Dựng đội hình từ THƯ VIỆN (danh sách ô có toạ độ) — đường data-driven thay cho enum RowShape.
        /// Ô được gom theo <see cref="FormationCell.Row"/> (hàng LOGIC, sắp tăng dần); ô cùng hàng giữ
        /// đúng thứ tự khai báo để kết quả TẤT ĐỊNH (test dựa vào tính tất định này).
        /// </summary>
        /// <param name="fallbackTroop">Binh chủng của tướng — dùng cho ô không khai Troop.</param>
        public static List<Row> FromCells(FormationSpec spec, int totalTroops, TroopType fallbackTroop, GroupStyle style = null)
        {
            var rows = new List<Row>();
            if (spec == null || spec.Cells == null || spec.Cells.Count == 0) return rows;

            var cells = new List<FormationCell>(spec.Cells.Count);
            foreach (var c in spec.Cells) if (c != null) cells.Add(c);
            if (cells.Count == 0) return rows;

            var share = SplitTroops(cells, Math.Max(1, totalTroops));

            var order = new List<int>();
            var byRow = new Dictionary<int, Row>();
            for (int i = 0; i < cells.Count; i++)
            {
                var c = cells[i];
                if (!byRow.TryGetValue(c.Row, out var row))
                {
                    row = new Row { Free = true };   // đánh dấu: client đặt quân theo toạ độ
                    byRow[c.Row] = row;
                    order.Add(c.Row);
                }
                row.Groups.Add(NewCellGroup(c, share[i], fallbackTroop, style));
            }
            order.Sort();
            foreach (var r in order) rows.Add(byRow[r]);
            return rows;
        }

        /// <summary>Chia binh cho từng ô. KHÔNG ô nào khai Weight → chia đều y hệt <see cref="FromLayout"/>
        /// (đây là chống hồi quy: đổi cách chia sẽ làm lệch mọi màn đang chạy).</summary>
        private static int[] SplitTroops(List<FormationCell> cells, int totalTroops)
        {
            int n = cells.Count;
            var outv = new int[n];

            bool anyWeight = false;
            double totalW = 0;
            for (int i = 0; i < n; i++)
            {
                float w = cells[i].Weight;
                if (w > 0f) anyWeight = true;
                totalW += w > 0f ? w : 1f;
            }

            if (!anyWeight)
            {
                int per = Math.Max(1, totalTroops / n);
                int remainder = Math.Max(0, totalTroops - per * n);
                for (int i = 0; i < n; i++)
                {
                    outv[i] = per + (remainder > 0 ? 1 : 0);
                    if (remainder > 0) remainder--;
                }
                return outv;
            }

            int assigned = 0;
            for (int i = 0; i < n; i++)
            {
                double w = cells[i].Weight > 0f ? cells[i].Weight : 1f;
                // LÀM TRÒN, không cắt cụt: 3000 × (2/3) ra 1999.9999999999998, cắt cụt sẽ thành 1999
                // và tỉ trọng 2:1 người dùng gõ vào lại hiện ra 2001:999.
                outv[i] = Math.Max(1, (int)Math.Round(totalTroops * (w / totalW)));
                assigned += outv[i];
            }
            // Dồn phần dư/thiếu vào ô ĐẦU để tổng luôn khớp TroopCapacity và kết quả tất định.
            outv[0] = Math.Max(1, outv[0] + (totalTroops - assigned));
            return outv;
        }

        /// <summary>Một ô → một nhóm. Style của TƯỚNG làm nền, khai báo trên Ô đè lên.</summary>
        private static Group NewCellGroup(FormationCell c, int soldiers, TroopType fallbackTroop, GroupStyle style)
        {
            var g = new Group
            {
                Troop = c.Troop ?? fallbackTroop,
                MaxSoldiers = soldiers, Soldiers = soldiers,
                Ox = c.X, Oy = c.Y, Ex = c.Ex, Ey = c.Ey, Neo = c.Neo,
            };
            if (style != null)
            {
                if (style.SpriteCols > 0) g.SpriteCols = style.SpriteCols;
                if (style.SpriteRows > 0) g.SpriteRows = style.SpriteRows;
                if (style.Scale > 0f) g.Scale = style.Scale;
                if (!string.IsNullOrEmpty(style.VisualId)) g.VisualId = style.VisualId;
            }
            if (c.SpriteCols > 0) g.SpriteCols = c.SpriteCols;
            if (c.SpriteRows > 0) g.SpriteRows = c.SpriteRows;
            if (c.Scale > 0f) g.Scale = c.Scale;
            if (!string.IsNullOrEmpty(c.VisualId)) g.VisualId = c.VisualId;
            return g;
        }

        static Group NewGroup(TroopType troop, int soldiers, GroupStyle style)
        {
            var g = new Group { Troop = troop, MaxSoldiers = soldiers, Soldiers = soldiers };
            if (style == null) return g;
            if (style.SpriteCols > 0) g.SpriteCols = style.SpriteCols;
            if (style.SpriteRows > 0) g.SpriteRows = style.SpriteRows;
            if (style.Scale > 0f) g.Scale = style.Scale;
            if (!string.IsNullOrEmpty(style.VisualId)) g.VisualId = style.VisualId;
            return g;
        }
    }
}
