namespace Ctxd.Config
{
    /// <summary>
    /// Bảng mô tả trường của TƯỚNG — nguồn cho form, soát lỗi, và tài liệu bàn giao.
    /// <para>Tướng là đối tượng NHIỀU TRƯỜNG NHẤT của game, và có hai lớp trường trộn lẫn: lớp CHỈ SỐ
    /// (đánh nhau thế nào) và lớp NGOẠI HÌNH (vẽ ra sao). Mô tả phải nói rõ trường nào thuộc lớp nào,
    /// vì sửa nhầm lớp là kiểu lỗi tốn thời gian nhất khi cân bằng game.</para>
    /// </summary>
    internal static class SchemaGeneral
    {
        /// <summary>4 dáng hàng của ĐƯỜNG CŨ (enum RowShape). Thư viện đội hình đã thay thế.</summary>
        internal static readonly string[] RowShapes = { "HangNgang", "CanhCung", "CanhTrai", "CanhPhai" };

        internal static void Register()
        {
            var g = new TypeSpec { Id = "general", Name = "Tướng", Owner = "roster.json / stage_*.json" };

            // ── Danh tính ─────────────────────────────────────────────────────────────
            g.Fields.Add(new FieldSpec { Name = "Id", Kind = FieldKind.Text, Required = true,
                Desc = "Khoá duy nhất của tướng, vd \"guanyu\". Màn chơi và đội hình người chơi chọn đều gọi tướng " +
                       "bằng đúng chuỗi này, nên đổi Id là đứt mọi chỗ đang trỏ tới." });
            g.Fields.Add(new FieldSpec { Name = "DisplayName", Kind = FieldKind.Text, Default = "= Id",
                Desc = "Tên hiển thị trên màn hình, vd \"Quan Vũ\". Bỏ trống thì game hiện luôn Id ra cho người chơi thấy." });
            g.Fields.Add(new FieldSpec { Name = "Troop", Kind = FieldKind.Enum, Allowed = SchemaFormation.Troops,
                Default = "ThuongBinh",
                Desc = "Binh chủng của tướng — quyết định hình lính và vòng khắc chế (kỵ / bộ / cung / xe). " +
                       "Bộ binh viết là \"ThuongBinh\", KHÔNG có \"BoBinh\": gõ sai thì server nuốt im lặng và " +
                       "tướng tự động thành ThuongBinh, ăn nhầm khắc chế mà không có dấu hiệu gì." });

            // ── Chỉ số chiến đấu (server sở hữu con số, client chỉ hiển thị) ──────────
            g.Fields.Add(new FieldSpec { Name = "NormalAtk", Kind = FieldKind.Number, Default = "500",
                Desc = "Sức đánh THƯỜNG — dùng cho đòn đánh mỗi hiệp, không phải chiến pháp." });
            g.Fields.Add(new FieldSpec { Name = "NormalDef", Kind = FieldKind.Number, Default = "280",
                Desc = "Sức chống đỡ đòn đánh THƯỜNG của địch." });
            g.Fields.Add(new FieldSpec { Name = "TacticAtk", Kind = FieldKind.Number, Default = "480",
                Desc = "Sức đánh của CHIẾN PHÁP (đòn kỹ năng). Tách riêng khỏi NormalAtk để làm được tướng " +
                       "đánh thường yếu nhưng chiến pháp mạnh, và ngược lại." });
            g.Fields.Add(new FieldSpec { Name = "TacticDef", Kind = FieldKind.Number, Default = "260",
                Desc = "Sức chống đỡ CHIẾN PHÁP của địch." });
            g.Fields.Add(new FieldSpec { Name = "Strategy", Kind = FieldKind.Number, Default = "75",
                Desc = "Mưu lược — càng cao thì chiến pháp càng hay nổ và càng khó bị né." });
            g.Fields.Add(new FieldSpec { Name = "Resilience", Kind = FieldKind.Number, Default = "0.1",
                Desc = "Sức bền tinh thần, ghi theo tỉ lệ 0–1 (0.1 = 10%). Giảm bớt phần sĩ khí mất đi khi bị đánh." });
            g.Fields.Add(new FieldSpec { Name = "TroopCapacity", Kind = FieldKind.Int, Default = "3800",
                Desc = "TỔNG quân số của tướng. Đây chính là MÁU: quân chết hết là tướng thua. Con số này được " +
                       "chia cho các ô/nhóm trong đội hình, nên tăng nó là tăng độ dai của toàn bộ đội quân." });

            // ── Số hàng + trình bày ở màn chọn tướng ─────────────────────────────────
            g.Fields.Add(new FieldSpec { Name = "Rows", Kind = FieldKind.Int, Default = "4",
                Desc = "Số hàng quân. Các hàng xáp trận LẦN LƯỢT: hàng đầu đánh trước, chết sạch thì hàng sau tiến lên. " +
                       "LƯU Ý: nếu tướng có khai FormationId thì số hàng THẬT do đội hình trong thư viện quyết, " +
                       "trường này bị bỏ qua khi đánh — NHƯNG màn \"Chọn tướng\" vẫn đọc đúng trường này để khoe " +
                       "với người chơi, nên vẫn phải sửa cho khớp, không thì thẻ tướng nói dối." });
            g.Fields.Add(new FieldSpec { Name = "Level", Kind = FieldKind.Int, Default = "100",
                Desc = "Cấp tướng. CHỈ để hiện lên thẻ tướng ở màn \"Chọn tướng\" — không cộng một điểm chỉ số nào." });
            g.Fields.Add(new FieldSpec { Name = "FiveStar", Kind = FieldKind.Bool, Default = "false",
                Desc = "Đánh dấu tướng 5 sao. Ảnh hưởng cách hiển thị và cộng thẳng một cục lớn vào Lực chiến (战力) " +
                       "khoe trên thẻ tướng." });
            g.Fields.Add(new FieldSpec { Name = "CanAwaken", Kind = FieldKind.Bool, Default = "false",
                Desc = "Cho phép tướng THỨC TỈNH. Chỉ thật sự thức tỉnh khi chiến pháp Skill2 cũng được đánh dấu " +
                       "là chiến pháp thức tỉnh (IsAwakening) — bật mình trường này không đủ." });
            g.Fields.Add(new FieldSpec { Name = "StartAwakened", Kind = FieldKind.Bool, Default = "false",
                Desc = "Vào trận là đã thức tỉnh sẵn, không cần chờ điều kiện. Bật cái này thì CanAwaken không còn cần thiết." });

            // ── Chiến pháp ───────────────────────────────────────────────────────────
            g.Fields.Add(new FieldSpec { Name = "Skill1", Kind = FieldKind.Nested, RefTarget = "tactic", Default = "không có",
                Desc = "Chiến pháp PHỤ. Bỏ trống = tướng chỉ đánh thường." });
            g.Fields.Add(new FieldSpec { Name = "Skill2", Kind = FieldKind.Nested, RefTarget = "tactic", Default = "không có",
                Desc = "Chiến pháp CHÍNH — cái được khoe tên trên thẻ tướng, và là cái mang cờ thức tỉnh. " +
                       "Nếu bỏ trống thì thẻ tướng hiện tên của Skill1 thay thế." });

            // ── Đội hình: đường THƯ VIỆN (mới) và đường KHAI TAY (cũ) ────────────────
            g.Fields.Add(new FieldSpec { Name = "FormationId", Kind = FieldKind.Ref, RefTarget = "formation", Default = "không khai",
                Desc = "Trỏ tới một đội hình trong thư viện formations.json. ĐÂY LÀ CÁCH XẾP QUÂN ĐƯỢC KHUYẾN NGHỊ. " +
                       "Khai trường này thì thư viện THẮNG: nó quyết cả số hàng lẫn chỗ đứng, còn Formation / Rows / " +
                       "RowShape / RowShapes khai tay đều bị bỏ qua. Trỏ vào một Id không có trong thư viện, hoặc vào " +
                       "một đội hình rỗng ô, thì server cảnh báo rồi cho tướng rơi về đường cũ — và tướng KHÔNG ăn " +
                       "hệ số thưởng của đội hình." });
            g.Fields.Add(new FieldSpec { Name = "Formation", Kind = FieldKind.List, Allowed = SchemaFormation.Troops,
                Default = "không khai",
                Desc = "ĐƯỜNG CŨ — bảng binh chủng theo từng hàng, vd [[\"KyBinh\",\"KyBinh\"],[\"CungBinh\"]] nghĩa là " +
                       "hàng đầu 2 nhóm kỵ binh, hàng sau 1 nhóm cung binh. Nay đã có thư viện đội hình (FormationId) " +
                       "thay thế; khai cả hai thì THƯ VIỆN THẮNG và bảng này bị bỏ qua hoàn toàn. " +
                       "Bỏ trống cả hai = quân dàn thành khối vuông đều theo Rows × GroupsPerRow." });
            g.Fields.Add(new FieldSpec { Name = "Deputy", Kind = FieldKind.Nested, RefTarget = "general", Default = "không có",
                Desc = "Phó tướng đi kèm — khai y hệt một tướng đầy đủ, nó ăn ĐÚNG MỘT hàng của tướng chính và mang " +
                       "chỉ số riêng của nó. KHÔNG DÙNG CHUNG ĐƯỢC VỚI FormationId: khai cả hai thì server giữ đội " +
                       "hình và BỎ HẲN phó tướng (có in cảnh báo). Phó tướng cũng luôn bị dựng lại thành 1 hàng đều, " +
                       "nên FormationId khai bên trong phó tướng cũng vô nghĩa." });

            // ── Cách VẼ đơn vị — không đụng tới cách nó đánh ─────────────────────────
            g.Fields.Add(new FieldSpec { Name = "GroupsPerRow", Kind = FieldKind.Int, Default = "0 → 3",
                Desc = "Số NHÓM quân mỗi hàng. Để 0 nghĩa là dùng mặc định 3. Đặt 1 cho tướng đơn độc (boss, đấu tay đôi)." });
            g.Fields.Add(new FieldSpec { Name = "SpriteCols", Kind = FieldKind.Int, Default = "0 → 3",
                Desc = "Số CỘT hình lính vẽ trong mỗi nhóm. Chỉ là cách VẼ — một nhóm 6 hình vẫn có thể đại diện " +
                       "cho hàng nghìn quân. Đặt 1 kèm SpriteRows = 1 để mỗi nhóm chỉ còn đúng MỘT hình." });
            g.Fields.Add(new FieldSpec { Name = "SpriteRows", Kind = FieldKind.Int, Default = "0 → 2",
                Desc = "Số HÀNG hình lính vẽ trong mỗi nhóm. Mặc định 3 cột × 2 hàng = 6 hình một nhóm." });
            g.Fields.Add(new FieldSpec { Name = "UnitScale", Kind = FieldKind.Number, Default = "0 → 1×",
                Desc = "Phóng to hình lính của tướng này, NHÂN lên cỡ lính chung của sân. Để 0 = cỡ lính thường." });
            g.Fields.Add(new FieldSpec { Name = "VisualId", Kind = FieldKind.ArtId, Default = "theo binh chủng",
                Desc = "Chỉ định hình cụ thể theo mã art (UnitVisualDefinition.unitId, vd \"102\"). " +
                       "Bỏ trống = game tự chọn hình theo binh chủng." });
            g.Fields.Add(new FieldSpec { Name = "EngageRows", Kind = FieldKind.Int, Default = "0 → 1",
                Desc = "Số hàng ĐẦU được diễn hoạt cảnh đánh. Để 0 = chỉ hàng đầu vung tay. Đặt 2 cho cung binh " +
                       "để hàng thứ hai cũng bắn theo. Đây là hiệu ứng NHÌN, không thay đổi sát thương." });
            g.Fields.Add(new FieldSpec { Name = "RowShape", Kind = FieldKind.Enum, Allowed = RowShapes, Default = "HangNgang",
                Desc = "ĐƯỜNG CŨ — dáng của hàng đang giao tranh: \"HangNgang\" dàn thẳng, \"CanhCung\" ưỡn giữa lên " +
                       "thành cung, \"CanhTrai\"/\"CanhPhai\" neo thành cột bên hông. Hàng phía sau luôn thẳng, tiến " +
                       "lên hàng đầu mới cong. Nay đã có thư viện đội hình (FormationId) thay thế và làm được nhiều " +
                       "hơn hẳn; khai cả hai thì THƯ VIỆN THẮNG." });
            g.Fields.Add(new FieldSpec { Name = "RowShapes", Kind = FieldKind.List, Allowed = RowShapes, Default = "không khai",
                Desc = "ĐƯỜNG CŨ — dáng RIÊNG cho từng hàng theo thứ tự, vd [\"HangNgang\",\"HangNgang\",\"CanhTrai\"," +
                       "\"CanhPhai\"] cho hai hàng cuối tách ra làm cánh hai bên. Đè lên RowShape chung. " +
                       "Cũng đã có thư viện đội hình (FormationId) thay thế; khai cả hai thì THƯ VIỆN THẮNG." });

            // ── Gãy giáp: đổi hình khi tổn thương ────────────────────────────────────
            g.Fields.Add(new FieldSpec { Name = "LowHpVisualId", Kind = FieldKind.ArtId, Default = "không đổi hình",
                Desc = "Hình \"gãy giáp\" — nhóm nào tụt xuống dưới ngưỡng LowHpPct thì đổi sang hình này ngay tại chỗ. " +
                       "Bỏ trống = quân giữ nguyên hình cho tới lúc chết." });
            g.Fields.Add(new FieldSpec { Name = "LowHpPct", Kind = FieldKind.Number, Default = "0 → 0.5",
                Desc = "Ngưỡng máu để đổi sang hình gãy giáp, ghi theo tỉ lệ 0–1. Để 0 nghĩa là dùng mặc định 0.5 " +
                       "(đổi hình khi còn dưới nửa quân). Không khai LowHpVisualId thì trường này vô nghĩa." });

            // ── Hình lớn giữa hàng cuối ──────────────────────────────────────────────
            g.Fields.Add(new FieldSpec { Name = "LastRowMiddleSingle", Kind = FieldKind.Bool, Default = "false",
                Desc = "Bật thì nhóm ở GIỮA HÀNG CUỐI gom lại thành một hình lớn duy nhất — cách thường dùng để " +
                       "cho thấy chủ tướng đứng sau lưng đội quân. Các nhóm khác không đổi." });
            g.Fields.Add(new FieldSpec { Name = "LastRowMiddleVisualId", Kind = FieldKind.ArtId, Default = "giữ art nhóm",
                Desc = "Hình riêng cho cái hình lớn giữa hàng cuối. Bỏ trống = phóng to hình sẵn có của nhóm đó." });
            g.Fields.Add(new FieldSpec { Name = "LastRowMiddleScale", Kind = FieldKind.Number, Default = "0 → 1.3",
                Desc = "Độ phóng to của hình giữa hàng cuối. Để 0 nghĩa là dùng mặc định 1.3 (to hơn lính thường 30%)." });

            // ── Thiên phú / khắc chế / biến thể ─────────────────────────────────────
            g.Fields.Add(new FieldSpec { Name = "TerrainBonus", Kind = FieldKind.List, Allowed = SchemaStage.Terrains,
                Default = "không khai",
                Desc = "Thiên phú cộng % Lực chiến theo ĐỊA HÌNH, viết dạng cặp tên-địa-hình → tỉ lệ, " +
                       "vd {\"City\": 0.25, \"Plain\": 0.20} = mạnh thêm 25% khi đánh thành, 20% ở đồng bằng. " +
                       "Riêng \"City\" chỉ áp cho phe CÔNG. Tên địa hình gõ sai bị bỏ qua kèm cảnh báo." });
            g.Fields.Add(new FieldSpec { Name = "CounterVsTroop", Kind = FieldKind.List, Allowed = SchemaFormation.Troops,
                Default = "không khai",
                Desc = "Khắc chế RIÊNG của tướng này với từng binh chủng địch, vd {\"CungBinh\": 0.15} = đánh cung " +
                       "binh mạnh thêm 15%. Cộng CHỒNG lên vòng khắc chế chung, không thay thế nó. " +
                       "Nhớ \"ThuongBinh\" chứ không phải \"BoBinh\" — gõ sai thì bị bỏ qua kèm cảnh báo." });
            g.Fields.Add(new FieldSpec { Name = "Skill2Variants", Kind = FieldKind.Nested, RefTarget = "tactic",
                Default = "không khai",
                Desc = "Các BIẾN THỂ của chiến pháp chính theo địa hình — mỗi biến thể là một chiến pháp đầy đủ có " +
                       "khai TerrainTag và JiachengMult. Đánh ở địa hình nào thì game mời người chơi chọn biến thể " +
                       "hợp địa hình đó. Bỏ trống = chiến pháp chính dùng chung cho mọi địa hình." });

            ConfigSchema.Register(g);
        }
    }
}
