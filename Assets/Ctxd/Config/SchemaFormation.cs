using Ctxd.Battle.Sim;

namespace Ctxd.Config
{
    /// <summary>
    /// Bảng mô tả trường của ĐỘI HÌNH và Ô — nguồn cho form, soát lỗi, và tài liệu bàn giao.
    /// <para>Mô tả viết cho NGƯỜI VẬN HÀNH GAME đọc, không phải cho lập trình viên: bảng này được
    /// xuất thẳng ra docs/config-reference.md. Trường thiếu mô tả bị test chặn.</para>
    /// </summary>
    internal static class SchemaFormation
    {
        /// <summary>5 binh chủng. KHÔNG có "BoBinh" — bộ binh là ThuongBinh (bẫy kinh điển).</summary>
        internal static readonly string[] Troops = { "KyBinh", "ThuongBinh", "CungBinh", "ChienXa", "MuuSi" };

        internal static void Register()
        {
            // ── ĐỘI HÌNH: một mục trong thư viện formations.json ──────────────────────
            var f = new TypeSpec { Id = "formation", Name = "Đội hình", Owner = "formations.json" };
            f.Fields.Add(new FieldSpec { Name = "Id", Kind = FieldKind.Text, Required = true,
                Desc = "Khoá duy nhất của đội hình. Tướng gọi đội hình này bằng ĐÚNG chuỗi đó ở trường FormationId. " +
                       "Gõ sai một chữ là tướng không tìm thấy đội hình và lặng lẽ rơi về cách xếp quân cũ." });
            f.Fields.Add(new FieldSpec { Name = "Name", Kind = FieldKind.Text, Default = "= Id",
                Desc = "Tên hiển thị cho người đọc, vd \"Cánh Cung\". Bỏ trống thì lấy luôn Id làm tên." });
            f.Fields.Add(new FieldSpec { Name = "Desc", Kind = FieldKind.Text,
                Desc = "Mô tả một dòng — ghi cho người sau hiểu ý đồ của đội hình này. Không ảnh hưởng gì tới trận đánh." });
            f.Fields.Add(new FieldSpec { Name = "NormalAtkMult", Kind = FieldKind.Number, Default = "1.0",
                Desc = "Thưởng sát thương ĐÁNH THƯỜNG cho tướng dùng đội hình này. 1.0 = không thưởng, 1.2 = mạnh hơn 20%. " +
                       "Số ≤ 0 bị coi như KHÔNG KHAI (tự về 1.0) và server ghi cảnh báo — nếu không, gõ 0 với ý " +
                       "\"không thưởng\" sẽ xoá sạch sức đánh của tướng." });
            f.Fields.Add(new FieldSpec { Name = "NormalDefMult", Kind = FieldKind.Number, Default = "1.0",
                Desc = "Thưởng phòng thủ trước đòn ĐÁNH THƯỜNG. Cũng như trên: số ≤ 0 coi như không khai." });
            f.Fields.Add(new FieldSpec { Name = "TacticAtkMult", Kind = FieldKind.Number, Default = "1.0",
                Desc = "Thưởng sát thương CHIẾN PHÁP (đòn kỹ năng). Số ≤ 0 coi như không khai." });
            f.Fields.Add(new FieldSpec { Name = "TacticDefMult", Kind = FieldKind.Number, Default = "1.0",
                Desc = "Thưởng phòng thủ trước CHIẾN PHÁP của địch. Số ≤ 0 coi như không khai." });
            f.Fields.Add(new FieldSpec { Name = "FavouredTroops", Kind = FieldKind.List, Allowed = Troops,
                EnumType = typeof(TroopType), Default = "không khai",
                Desc = "Danh sách binh chủng hợp với đội hình này, vd [\"CungBinh\"]. Hiện MỚI CHỈ là ghi chú gợi ý " +
                       "cho người config — CHƯA ảnh hưởng một con số nào trong trận. Tên gõ sai bị bỏ qua kèm cảnh báo." });
            f.Fields.Add(new FieldSpec { Name = "Cells", Kind = FieldKind.Nested, RefTarget = "cell", IsList = true, Required = true,
                Desc = "Danh sách ô — mỗi ô là một nhóm quân: vừa là một túi máu, vừa là một chỗ đứng trên sân. " +
                       "Để rỗng thì đội hình coi như vô hiệu: server cảnh báo rồi cho tướng dùng cách xếp quân cũ, " +
                       "tướng KHÔNG ăn được các hệ số thưởng ở trên." });
            ConfigSchema.Register(f);

            // ── Ô: một nhóm quân trong đội hình ───────────────────────────────────────
            var c = new TypeSpec { Id = "cell", Name = "Ô đội hình", Owner = "formations.json → Cells" };
            c.Fields.Add(new FieldSpec { Name = "X", Kind = FieldKind.Number, Default = "0",
                Desc = "Lệch NGANG so với trục giữa đội hình. Âm = dịch sang trái, dương = sang phải. " +
                       "Đơn vị là 1 khoảng cách nhóm, nên X = 1 nghĩa là đứng cạnh nhóm giữa đúng một chỗ." });
            c.Fields.Add(new FieldSpec { Name = "Y", Kind = FieldKind.Number, Default = "0",
                Desc = "Lệch NÔNG/SÂU so với VẠCH CỦA HÀNG MÌNH — là ĐỘ LỆCH, không phải toạ độ tuyệt đối, nên hàng " +
                       "sau vẫn tự dồn lên khi hàng trước chết sạch. Số ÂM = nhô LÊN VỀ PHÍA ĐỊCH, dương = lùi ra sau." });
            c.Fields.Add(new FieldSpec { Name = "EX", Kind = FieldKind.Number, Default = "= X",
                Desc = "Chỗ đứng NGANG riêng cho lúc GIÁP LÁ CÀ (khi hàng này đã lên tuyến đầu và đang đánh nhau). " +
                       "Bỏ trống = đứng nguyên chỗ cũ, không xê dịch khi vào trận." });
            c.Fields.Add(new FieldSpec { Name = "EY", Kind = FieldKind.Number, Default = "= Y",
                Desc = "Chỗ đứng NÔNG/SÂU riêng cho lúc giáp lá cà. Đây chính là chỗ để tạo độ cong của thế cánh cung: " +
                       "hàng chờ thì dàn thẳng, xáp trận mới ưỡn giữa lên. Bỏ trống = đứng yên." });
            c.Fields.Add(new FieldSpec { Name = "Row", Kind = FieldKind.Int, Default = "0",
                Desc = "Hàng LOGIC dùng cho LUẬT ĐÁNH NHAU: các ô cùng số Row họp thành một hàng, hàng có SỐ NHỎ NHẤT " +
                       "xáp trận và chịu đòn trước, chết sạch thì hàng có số nhỏ kế tiếp tiến lên. Số không cần liền " +
                       "mạch — khai Row 5 và Row 7 vẫn chạy, game chỉ xếp chúng theo thứ tự tăng dần. " +
                       "KHÔNG quyết định chỗ đứng — chỗ đứng là X/Y. Ba ô cùng Row nhưng Y khác nhau vẫn " +
                       "cùng đánh và cùng chết một lượt, dù trông chúng đứng so le trên sân." });
            c.Fields.Add(new FieldSpec { Name = "Neo", Kind = FieldKind.Bool, Default = "false",
                Desc = "Bật (true) thì X/Y trở thành toạ độ TUYỆT ĐỐI: ô đứng chết một chỗ trên sân, không bị đẩy tới " +
                       "lui theo hàng, và luôn được vẽ ở tư thế đã áp sát. Dùng cho các cột quân neo bên hông. " +
                       "CHỈ ĐỔI CHỖ ĐỨNG, KHÔNG đổi thứ tự đánh: trong mô phỏng đánh nhau, ô Neo vẫn hoàn toàn " +
                       "theo Row như mọi ô khác — nó không được đánh trước, cũng không bị đánh trước." });
            c.Fields.Add(new FieldSpec { Name = "Troop", Kind = FieldKind.Enum, Allowed = Troops, EnumType = typeof(TroopType),
                Default = "theo binh chủng tướng",
                Desc = "Binh chủng riêng của ô, cho phép trộn nhiều loại quân trong một đội hình. Bỏ trống = dùng binh " +
                       "chủng của tướng. LƯU Ý bộ binh viết là \"ThuongBinh\" — KHÔNG có \"BoBinh\"; gõ sai thì server " +
                       "cảnh báo rồi lặng lẽ dùng binh chủng của tướng, quân hiện ra sai loại mà không rõ vì sao." });
            c.Fields.Add(new FieldSpec { Name = "VisualId", Kind = FieldKind.ArtId, Default = "theo binh chủng",
                Desc = "Mã HÌNH LÍNH riêng cho ô, để trộn nhiều loại hình trong một đội hình. Bỏ trống = game tự " +
                       "chọn hình theo binh chủng. Danh sách mã có sẵn nằm ở Assets/Ctxd/Sample/Visuals/ — tên file " +
                       "unit_43.asset nghĩa là mã \"43\". Hiện có 8 mã: 2, 10, 31, 33, 43, 67, 102, 1001." });
            c.Fields.Add(new FieldSpec { Name = "Scale", Kind = FieldKind.Number, Default = "0 → 1×",
                Desc = "Phóng to/thu nhỏ hình lính của ô, NHÂN lên cỡ lính chung của sân. Để 0 nghĩa là cỡ thường (1×). " +
                       "Đặt 1.5 cho ô boss to hơn đám lính xung quanh." });
            c.Fields.Add(new FieldSpec { Name = "SpriteCols", Kind = FieldKind.Int, Default = "0 → 3",
                Desc = "Số CỘT hình lính vẽ trong ô. Đây chỉ là cách VẼ, không phải quân số thật. " +
                       "Đặt 1 kèm SpriteRows = 1 để cả ô rút lại thành đúng MỘT hình (tướng đơn / boss)." });
            c.Fields.Add(new FieldSpec { Name = "SpriteRows", Kind = FieldKind.Int, Default = "0 → 2",
                Desc = "Số HÀNG hình lính vẽ trong ô. Đặt SpriteCols lớn cùng SpriteRows = 1 để dàn lính thành một dải mỏng." });
            c.Fields.Add(new FieldSpec { Name = "Weight", Kind = FieldKind.Number, Default = "0 → 1",
                Desc = "Tỉ trọng chia quân số cho ô này. Để trống hết mọi ô = chia đều. Khai 2 cho ô đầu và 1 cho ô sau " +
                       "nghĩa là ô đầu nhận gấp đôi quân — nó dai gấp đôi vì quân số chính là máu." });
            ConfigSchema.Register(c);
        }
    }
}
