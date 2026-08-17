using Ctxd.Battle.Sim;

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
                EnumType = typeof(TroopType), Default = "ThuongBinh",
                Desc = "Binh chủng của tướng — quyết định hình lính, và quyết định tướng này bắt nạt được ai khi " +
                       "ĐÁNH THƯỜNG. Vòng khắc chế: bộ (ThuongBinh) khắc cung · cung (CungBinh) khắc kỵ · " +
                       "kỵ (KyBinh) khắc xe · xe (ChienXa) khắc bộ; riêng mưu sĩ (MuuSi) đứng NGOÀI vòng, " +
                       "không khắc ai và không bị ai khắc. Khắc chế chỉ cộng vào đòn ĐÁNH THƯỜNG, chiến pháp " +
                       "không được hưởng. Bộ binh viết là \"ThuongBinh\", KHÔNG có \"BoBinh\": gõ sai thì server " +
                       "nuốt im lặng và tướng tự thành ThuongBinh — trận vẫn chạy, chỉ là khắc chế tính theo " +
                       "binh chủng mà bạn không hề chọn." });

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
                Desc = "Mưu lược (计策) — KHÔNG quyết định chiến pháp có nổ hay không (cái đó do sĩ khí), cũng KHÔNG " +
                       "giúp né đòn. Nó làm đúng hai việc, cả hai đều là đấu trí tay đôi với tướng địch: " +
                       "(1) khi hai bên ra thế trận hoà nhau, bên mưu lược cao hơn được ĐÁNH TRƯỚC — bằng điểm thì " +
                       "phe công đi trước; (2) khi CẢ HAI cùng thả chiến pháp trong một hiệp, bên hơn mưu lược từ " +
                       "30 điểm trở lên HOÁ GIẢI chiêu của đối phương (đối phương mất lượt nộ, chỉ còn đánh thường), " +
                       "hơn từ 60 điểm trở lên thì chiêu đó bị PHẢN NGƯỢC lên chính người vừa thi triển. " +
                       "Tướng đang dùng đòn thức tỉnh miễn nhiễm cả hai mức." });
            g.Fields.Add(new FieldSpec { Name = "Resilience", Kind = FieldKind.Number, Default = "0.1",
                Desc = "Lì đòn (韧性) — KHÔNG dính gì tới tinh thần hay sĩ khí. Đây là một XÁC SUẤT ghi theo tỉ lệ 0–1: " +
                       "0.1 nghĩa là 10% số lần bị trúng chiến pháp, sát thương nhận vào bị CHIA ĐÔI. " +
                       "Chỉ đỡ CHIẾN PHÁP, hoàn toàn không đỡ đòn đánh thường. Khai quá 1.0 cũng chỉ tính là 1.0 " +
                       "(tức lần nào cũng đỡ). VÀ NÓ KHÔNG ĐỠ ĐƯỢC ĐÒN THỨC TỈNH: chiến pháp thức tỉnh xuyên thẳng " +
                       "qua, bỏ qua cả phòng thủ lẫn lì đòn — đừng trông vào chỉ số này để chặn tướng thức tỉnh. " +
                       "Với chiến pháp thường thì đây là chỉ số thủ mạnh nhất game." });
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
                Desc = "Đánh dấu tướng 5 sao. ĐÂY KHÔNG PHẢI NHÃN TRANG TRÍ — tướng 5 sao VÀO TRẬN VỚI THANH NỘ ĐẦY " +
                       "SẴN, tức có thể thả chiến pháp ngay hiệp 1 thay vì phải đánh vài hiệp gom nộ. Bật hay tắt cờ " +
                       "này làm lệch kết quả trận đấu, đừng bật chỉ vì muốn thẻ tướng trông oách. " +
                       "Ngoài ra nó cộng thẳng một cục lớn vào Lực chiến khoe trên thẻ." });
            g.Fields.Add(new FieldSpec { Name = "CanAwaken", Kind = FieldKind.Bool, Default = "false",
                Desc = "Cho phép tướng THỨC TỈNH. Chỉ thật sự thức tỉnh khi chiến pháp Skill2 cũng được đánh dấu " +
                       "là chiến pháp thức tỉnh (IsAwakening) — bật mình trường này không đủ." });
            g.Fields.Add(new FieldSpec { Name = "StartAwakened", Kind = FieldKind.Bool, Default = "false",
                Desc = "Cho tướng quyền dùng đòn thức tỉnh ngay từ đầu trận, khỏi cần Skill2 mang cờ IsAwakening. " +
                       "Đây chỉ là QUYỀN, không phải đòn tự nổ: muốn ra đòn thức tỉnh vẫn phải đủ nộ và vẫn phải " +
                       "bấm nút thi triển như thường." });

            // ── Chiến pháp ───────────────────────────────────────────────────────────
            g.Fields.Add(new FieldSpec { Name = "Skill1", Kind = FieldKind.Nested, RefTarget = "tactic", Default = "không có",
                Desc = "Chiến pháp phụ — CẢNH BÁO: tướng KHÔNG BAO GIỜ tự thi triển chiến pháp ở ô này. Điều kiện " +
                       "thả chiến pháp đòi có Skill2, nên tướng chỉ khai Skill1 thì cả trận chỉ biết đánh thường " +
                       "(roster mặc định đang mắc đúng lỗi này ở tướng \"huangzhong\"). Ô này chỉ dùng để: làm mắt " +
                       "xích cho chiến pháp khác nối chuỗi tới bằng NextTacticId, hiện tên dự phòng trên thẻ tướng " +
                       "khi không có Skill2, và cho nút thử tay khi soát lỗi. " +
                       "MUỐN TƯỚNG BIẾT DÙNG CHIÊU THÌ KHAI VÀO Skill2." });
            g.Fields.Add(new FieldSpec { Name = "Skill2", Kind = FieldKind.Nested, RefTarget = "tactic", Default = "không có",
                Desc = "Chiến pháp CHÍNH — và là ô DUY NHẤT tướng thật sự thi triển được. Bỏ trống thì tướng vĩnh " +
                       "viễn chỉ đánh thường, dù sĩ khí có đầy tới đâu và dù đã khai Skill1. " +
                       "Đây cũng là ô mang cờ thức tỉnh, và là tên chiến pháp khoe trên thẻ tướng." });

            // ── Đội hình: đường THƯ VIỆN (mới) và đường KHAI TAY (cũ) ────────────────
            g.Fields.Add(new FieldSpec { Name = "FormationId", Kind = FieldKind.Ref, RefTarget = "formation", Default = "không khai",
                Desc = "Trỏ tới một đội hình trong thư viện formations.json. ĐÂY LÀ CÁCH XẾP QUÂN ĐƯỢC KHUYẾN NGHỊ. " +
                       "Khai trường này thì thư viện THẮNG: nó quyết cả số hàng lẫn chỗ đứng, còn Formation / Rows / " +
                       "RowShape / RowShapes khai tay đều bị bỏ qua. Trỏ vào một Id không có trong thư viện, hoặc vào " +
                       "một đội hình rỗng ô, thì server cảnh báo rồi cho tướng rơi về đường cũ — và tướng KHÔNG ăn " +
                       "hệ số thưởng của đội hình." });
            g.Fields.Add(new FieldSpec { Name = "Formation", Kind = FieldKind.List, Allowed = SchemaFormation.Troops,
                EnumType = typeof(TroopType), Default = "không khai",
                Desc = "ĐƯỜNG CŨ — bảng binh chủng theo từng hàng, vd [[\"KyBinh\",\"KyBinh\"],[\"CungBinh\"]] nghĩa là " +
                       "hàng đầu 2 nhóm kỵ binh, hàng sau 1 nhóm cung binh. Nay đã có thư viện đội hình (FormationId) " +
                       "thay thế; khai cả hai thì THƯ VIỆN THẮNG và bảng này bị bỏ qua hoàn toàn. " +
                       "Bỏ trống cả hai = quân dàn thành khối vuông đều theo Rows × GroupsPerRow." });
            g.Fields.Add(new FieldSpec { Name = "Deputy", Kind = FieldKind.Nested, RefTarget = "general", Default = "không có",
                Desc = "Phó tướng đi kèm — khai y hệt một tướng đầy đủ. Nó CẮT một hàng của tướng chính ra làm quân " +
                       "của mình: chỉ số đánh/thủ/mưu lược và chiến pháp là của riêng nó, NHƯNG quân số thì KHÔNG — " +
                       "TroopCapacity khai cho phó tướng bị VỨT HOÀN TOÀN, quân của nó luôn đúng bằng một hàng của " +
                       "tướng chính. Ba trường hợp phó tướng bị bỏ: (1) tướng chính có khai FormationId — server giữ " +
                       "đội hình, bỏ phó tướng, có in cảnh báo; (2) tướng chính chỉ có 1 hàng — bỏ ÂM THẦM, không một " +
                       "dòng cảnh báo nào, đây là cái bẫy khó tìm nhất; (3) FormationId khai bên trong bản thân phó " +
                       "tướng thì vô nghĩa vì phó tướng luôn bị dựng lại thành 1 hàng đều." });

            // ── Cách VẼ đơn vị — không đụng tới cách nó đánh ─────────────────────────
            g.Fields.Add(new FieldSpec { Name = "GroupsPerRow", Kind = FieldKind.Int, Default = "0 → 3",
                Desc = "Số NHÓM quân mỗi hàng. Để 0 nghĩa là dùng mặc định 3. Đặt 1 cho tướng đơn độc (boss, đấu tay đôi). " +
                       "VÔ HIỆU khi tướng dùng FormationId: đội hình thư viện tự quyết mỗi hàng có bao nhiêu nhóm " +
                       "bằng chính số ô bạn khai trong hàng đó." });
            g.Fields.Add(new FieldSpec { Name = "SpriteCols", Kind = FieldKind.Int, Default = "0 → 3",
                Desc = "Số CỘT hình lính vẽ trong mỗi nhóm. Chỉ là cách VẼ — một nhóm 6 hình vẫn có thể đại diện " +
                       "cho hàng nghìn quân. Đặt 1 kèm SpriteRows = 1 để mỗi nhóm chỉ còn đúng MỘT hình." });
            g.Fields.Add(new FieldSpec { Name = "SpriteRows", Kind = FieldKind.Int, Default = "0 → 2",
                Desc = "Số HÀNG hình lính vẽ trong mỗi nhóm. Mặc định 3 cột × 2 hàng = 6 hình một nhóm." });
            g.Fields.Add(new FieldSpec { Name = "UnitScale", Kind = FieldKind.Number, Default = "0 → 1×",
                Desc = "Phóng to hình lính của tướng này, NHÂN lên cỡ lính chung của sân. Để 0 = cỡ lính thường." });
            g.Fields.Add(new FieldSpec { Name = "VisualId", Kind = FieldKind.ArtId, Default = "theo binh chủng",
                Desc = "Mã HÌNH LÍNH cho tướng này, vd \"102\". Bỏ trống = game tự chọn hình theo binh chủng. " +
                       "Danh sách mã có sẵn nằm ở Assets/Ctxd/Sample/Visuals/ — tên file unit_102.asset nghĩa là " +
                       "mã \"102\". Hiện có 8 mã: 2, 10, 31, 33, 43, 67, 102, 1001." });
            g.Fields.Add(new FieldSpec { Name = "EngageRows", Kind = FieldKind.Int, Default = "0 → 1",
                Desc = "Số hàng ĐẦU được diễn hoạt cảnh đánh. Để 0 = chỉ hàng đầu vung tay. Đặt 2 cho cung binh " +
                       "để hàng thứ hai cũng bắn theo. Đây là hiệu ứng NHÌN, không thay đổi sát thương." });
            g.Fields.Add(new FieldSpec { Name = "RowShape", Kind = FieldKind.Enum, Allowed = RowShapes,
                EnumType = typeof(RowShape), Default = "HangNgang",
                Desc = "ĐƯỜNG CŨ — dáng của hàng đang giao tranh: \"HangNgang\" dàn thẳng, \"CanhCung\" ưỡn giữa lên " +
                       "thành cung, \"CanhTrai\"/\"CanhPhai\" neo thành cột bên hông. Hàng phía sau luôn thẳng, tiến " +
                       "lên hàng đầu mới cong. Nay đã có thư viện đội hình (FormationId) thay thế và làm được nhiều " +
                       "hơn hẳn; khai cả hai thì THƯ VIỆN THẮNG." });
            g.Fields.Add(new FieldSpec { Name = "RowShapes", Kind = FieldKind.List, Allowed = RowShapes,
                EnumType = typeof(RowShape), Default = "không khai",
                Desc = "ĐƯỜNG CŨ — dáng RIÊNG cho từng hàng theo thứ tự, vd [\"HangNgang\",\"HangNgang\",\"CanhTrai\"," +
                       "\"CanhPhai\"] cho hai hàng cuối tách ra làm cánh hai bên. Đè lên RowShape chung. " +
                       "Cũng đã có thư viện đội hình (FormationId) thay thế; khai cả hai thì THƯ VIỆN THẮNG." });

            // ── Gãy giáp: đổi hình khi tổn thương ────────────────────────────────────
            g.Fields.Add(new FieldSpec { Name = "LowHpVisualId", Kind = FieldKind.ArtId, Default = "không đổi hình",
                Desc = "Mã hình \"gãy giáp\" — nhóm nào tụt xuống dưới ngưỡng LowHpPct thì đổi sang hình này ngay tại " +
                       "chỗ, cho người chơi thấy đội quân đang tơi tả. Bỏ trống = quân giữ nguyên hình cho tới lúc " +
                       "chết. Tra mã ở Assets/Ctxd/Sample/Visuals/ (xem thêm ở VisualId)." });
            g.Fields.Add(new FieldSpec { Name = "LowHpPct", Kind = FieldKind.Number, Default = "0 → 0.5",
                Desc = "Ngưỡng máu để đổi sang hình gãy giáp, ghi theo tỉ lệ 0–1. Để 0 nghĩa là dùng mặc định 0.5 " +
                       "(đổi hình khi còn dưới nửa quân). Không khai LowHpVisualId thì trường này vô nghĩa." });

            // ── Hình lớn giữa hàng cuối ──────────────────────────────────────────────
            g.Fields.Add(new FieldSpec { Name = "LastRowMiddleSingle", Kind = FieldKind.Bool, Default = "false",
                Desc = "Bật thì nhóm ở GIỮA HÀNG CUỐI gom lại thành một hình lớn duy nhất — cách thường dùng để cho " +
                       "thấy chủ tướng đứng sau lưng đội quân. Các nhóm khác không đổi, quân số cũng không đổi. " +
                       "VÔ HIỆU khi tướng dùng FormationId — đội hình thư viện không có khái niệm \"nhóm giữa hàng " +
                       "cuối\", bật lên sẽ KHÔNG THẤY GÌ XẢY RA. Muốn có hình lớn trong đội hình thư viện thì khai " +
                       "Scale / SpriteCols / SpriteRows ngay trên Ô mình chọn." });
            g.Fields.Add(new FieldSpec { Name = "LastRowMiddleVisualId", Kind = FieldKind.ArtId, Default = "giữ art nhóm",
                Desc = "Mã hình riêng cho cái hình lớn giữa hàng cuối (xem VisualId để biết tra mã ở đâu). " +
                       "Bỏ trống = phóng to hình sẵn có của nhóm đó. Cũng VÔ HIỆU khi dùng FormationId." });
            g.Fields.Add(new FieldSpec { Name = "LastRowMiddleScale", Kind = FieldKind.Number, Default = "0 → 1.3",
                Desc = "Độ phóng to của hình giữa hàng cuối. Để 0 nghĩa là dùng mặc định 1.3 (to hơn lính thường 30%). " +
                       "Cũng VÔ HIỆU khi dùng FormationId." });

            // ── Thiên phú / khắc chế / biến thể ─────────────────────────────────────
            g.Fields.Add(new FieldSpec { Name = "TerrainBonus", Kind = FieldKind.Map, Allowed = SchemaStage.Terrains,
                EnumType = typeof(Terrain), Default = "không khai",
                Desc = "Thiên phú theo ĐỊA HÌNH: bảng cặp tên-địa-hình → tỉ lệ, vd {\"City\": 0.25, \"Plain\": 0.20}. " +
                       "Nó nhân thẳng vào SÁT THƯƠNG tướng gây ra (cả đánh thường lẫn chiến pháp) — 0.25 nghĩa là " +
                       "đánh mạnh thêm 25% khi trận diễn ra ở địa hình đó. Riêng \"City\" CHỈ áp cho phe CÔNG; " +
                       "tướng thủ khai City cũng không được gì. Tên địa hình gõ sai bị bỏ qua kèm cảnh báo." });
            g.Fields.Add(new FieldSpec { Name = "CounterVsTroop", Kind = FieldKind.Map, Allowed = SchemaFormation.Troops,
                EnumType = typeof(TroopType), Default = "không khai",
                Desc = "Khắc chế RIÊNG của tướng này với từng binh chủng địch: bảng cặp tên-binh-chủng → tỉ lệ, " +
                       "vd {\"CungBinh\": 0.15} = đánh cung binh mạnh thêm 15%. Cộng CHỒNG lên vòng khắc chế chung " +
                       "(xem trường Troop), không thay thế nó. CHỈ áp cho đòn ĐÁNH THƯỜNG — chiến pháp không được " +
                       "hưởng một chút nào. Nhớ \"ThuongBinh\" chứ không phải \"BoBinh\": gõ sai thì cặp đó bị bỏ " +
                       "qua kèm cảnh báo, tướng mất trắng phần khắc chế mà bạn tưởng đã cho nó." });
            g.Fields.Add(new FieldSpec { Name = "Skill2Variants", Kind = FieldKind.Nested, RefTarget = "tactic", IsList = true,
                Default = "không khai",
                Desc = "Các BIẾN THỂ của chiến pháp chính theo địa hình. Mỗi biến thể là một chiến pháp đầy đủ, khai " +
                       "y như Skill2, có thêm hai trường của bảng Chiến pháp: TerrainTag (gắn với địa hình nào) và " +
                       "JiachengMult (đánh ở địa hình đó thì mạnh thêm bao nhiêu). " +
                       "LÚC RA ĐÒN, GAME TỰ CHỌN biến thể khớp địa hình trận đấu — người chơi không được chọn. " +
                       "Có một bảng mời chọn hiện lên nhưng hiện mới là bản nháp: nó chỉ chào tối đa 3 mục (chiến " +
                       "pháp gốc + 2 biến thể đầu tiên, khai nhiều hơn thì phần dư không được chào), và lựa chọn của " +
                       "người chơi chưa được dùng tới. Khai bao nhiêu biến thể cũng được, nhưng nếu hai biến thể cùng " +
                       "gắn một địa hình thì cái khai TRƯỚC thắng. Bỏ trống = chiến pháp chính dùng chung mọi địa hình." });

            ConfigSchema.Register(g);
        }
    }
}
