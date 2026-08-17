using Ctxd.Battle.Sim;

namespace Ctxd.Config
{
    /// <summary>
    /// Bảng mô tả trường của CHIẾN PHÁP và BƯỚC RULE — nguồn cho form, soát lỗi, và tài liệu bàn giao.
    /// <para>Chiến pháp có HAI cách khai loại trừ nhau: kiểu ĐÚC SẴN (trường Kind, nhanh, ít lựa chọn) và
    /// CHƯƠNG TRÌNH RULE (trường Program, tự ghép "chọn ai → xét điều kiện → làm gì"). Khai Program thì
    /// Kind bị bỏ qua — mô tả phải nói to điều đó, vì đây là chỗ dễ tưởng nhầm nhất.</para>
    /// </summary>
    internal static class SchemaTactic
    {
        /// <summary>9 kiểu hiệu ứng đúc sẵn (enum TacticEffectKind).</summary>
        internal static readonly string[] Kinds =
            { "Damage", "AoeDamage", "Confusion", "InstantTo1Hp", "Pushback", "Buff", "Heal", "Rule", "Fire" };

        /// <summary>Chọn ai làm mục tiêu (enum TargetScope).</summary>
        internal static readonly string[] Scopes = { "EnemyActive", "EnemyAll", "AllySelf", "AllyActive", "AllyAll" };

        /// <summary>Chọn hàng nào của mục tiêu (enum RowMode).</summary>
        internal static readonly string[] RowModes = { "FrontRow", "FrontNRows", "AllRows", "RowIndex" };

        /// <summary>Điều kiện cổng chặn (enum ConditionKind).</summary>
        internal static readonly string[] Conditions =
            { "Always", "TargetHpBelowPct", "TargetHpAbovePct", "ActorMoraleFull", "TerrainIs", "TargetTroopPresent", "Chance" };

        /// <summary>Việc cần làm (enum ActionKind).</summary>
        internal static readonly string[] Actions =
            { "Damage", "InstantKill", "SetToHpPct", "Confuse", "Pushback", "Heal", "Buff" };

        /// <summary>Cách rải sát thương lên các nhóm (enum Distribution).</summary>
        internal static readonly string[] Distributions = { "EvenByHp", "FocusFrontFirst" };

        internal static void Register()
        {
            // ── CHIẾN PHÁP ────────────────────────────────────────────────────────────
            var t = new TypeSpec { Id = "tactic", Name = "Chiến pháp", Owner = "roster.json / stage_*.json → Skill1, Skill2" };
            t.Fields.Add(new FieldSpec { Name = "Id", Kind = FieldKind.Text, Required = true,
                Desc = "Khoá duy nhất của chiến pháp, vd \"wushen\". Chiến pháp khác nối chuỗi tới nó bằng đúng " +
                       "chuỗi này ở trường NextTacticId." });
            t.Fields.Add(new FieldSpec { Name = "Name", Kind = FieldKind.Text, Default = "= Id",
                Desc = "Tên hiển thị khi tướng thi triển, vd \"Võ Thần Phụ Thể\". Bỏ trống thì game hiện luôn Id." });
            t.Fields.Add(new FieldSpec { Name = "Kind", Kind = FieldKind.Enum, Allowed = Kinds,
                EnumType = typeof(TacticEffectKind), Default = "Damage",
                Desc = "Kiểu hiệu ứng ĐÚC SẴN: \"Damage\" đánh một mục tiêu · \"AoeDamage\" đánh lan nhiều hàng · " +
                       "\"Confusion\" gây hỗn loạn · \"InstantTo1Hp\" vắt kiệt xuống sát mức chết · \"Pushback\" đẩy " +
                       "lùi · \"Fire\" hoả công cháy dai nhiều hiệp · \"Rule\" chương trình tự ghép. " +
                       "Hai kiểu cần nói rõ: \"Heal\" hồi quân cho CHÍNH TƯỚNG THI TRIỂN (không phải cho đồng minh, " +
                       "không phải cho mục tiêu), lượng hồi = sức đánh chiến pháp × Power; và \"Buff\" hiện làm Y HỆT " +
                       "\"Heal\", chỉ khác là có thêm vầng sáng dưới chân — nó KHÔNG tăng một chỉ số nào cả, " +
                       "đừng dùng nó với ý cộng sức đánh. " +
                       "LƯU Ý: nếu có khai Program thì trường này BỊ BỎ QUA HOÀN TOÀN — server tự đặt thành \"Rule\", " +
                       "nên đừng mất công chỉnh Kind rồi thắc mắc sao không thấy đổi gì." });
            t.Fields.Add(new FieldSpec { Name = "RowsHit", Kind = FieldKind.Int, Default = "1",
                Desc = "Số hàng quân địch bị đòn quét qua. Nhưng nó còn NHÂN SÁT THƯƠNG lên: mỗi hàng thêm khoảng " +
                       "+35% (2 hàng = +35%, 3 hàng = +70%). " +
                       "CẨN THẬN VỚI CHIẾN PHÁP DÙNG Program: chương trình tự chọn hàng nên RowsHit không còn quyết " +
                       "định đánh trúng đâu — NHƯNG phần nhân sát thương thì VẪN ÁP. Một chiêu Program còn sót " +
                       "\"RowsHit\": 3 từ bản cũ sẽ âm thầm mạnh hơn 70% so với con số bạn đang cân, " +
                       "nên chuyển sang Program thì nhớ đưa RowsHit về 1." });
            t.Fields.Add(new FieldSpec { Name = "Power", Kind = FieldKind.Number, Default = "1.0",
                Desc = "Hệ số mạnh yếu của chiến pháp, nhân vào sức đánh chiến pháp (TacticAtk) của tướng. " +
                       "1.0 = đánh ngang sức chiến pháp gốc, 1.9 = mạnh gần gấp đôi." });
            t.Fields.Add(new FieldSpec { Name = "IsAwakening", Kind = FieldKind.Bool, Default = "false",
                Desc = "Đánh dấu đây là chiến pháp THỨC TỈNH. Khi tướng đã thức tỉnh, đòn này bỏ qua phòng thủ, " +
                       "bỏ qua may rủi và KHÔNG THỂ BỊ NÉ. Đây cũng là cờ mà CanAwaken của tướng chờ đợi: " +
                       "tướng bật CanAwaken nhưng chiến pháp chính không bật cờ này thì không bao giờ thức tỉnh." });
            t.Fields.Add(new FieldSpec { Name = "FixedPower", Kind = FieldKind.Number, Default = "0 → Power × 2",
                Desc = "Hệ số mạnh yếu dùng RIÊNG khi đã thức tỉnh, thay cho Power. Để 0 nghĩa là tự lấy Power nhân đôi. " +
                       "Không thức tỉnh thì trường này không có tác dụng gì." });
            t.Fields.Add(new FieldSpec { Name = "ConfusionTurns", Kind = FieldKind.Int, Default = "1",
                Desc = "Số hiệp địch bị HỖN LOẠN. Hỗn loạn làm ĐÚNG MỘT VIỆC: khoá chiến pháp, địch không thi triển " +
                       "được trong ngần ấy hiệp. Nó KHÔNG làm quân đánh lung tung và KHÔNG làm mất lượt — địch vẫn " +
                       "đánh thường bình thường, vẫn nhắm đúng mục tiêu, chỉ là không ra chiêu được. " +
                       "Khai 1 = địch câm chiêu 1 hiệp. Chỉ dùng khi Kind = \"Confusion\"." });
            t.Fields.Add(new FieldSpec { Name = "PushbackTroops", Kind = FieldKind.Int, Default = "0",
                Desc = "Số quân bị thổi bay THÊM ngoài sát thương thường, khi Kind = \"Pushback\". Địch né được đòn " +
                       "thì không mất quân nào. Đây là con số quân TUYỆT ĐỐI, không phải phần trăm." });
            t.Fields.Add(new FieldSpec { Name = "NextTacticId", Kind = FieldKind.Ref, RefTarget = "tactic", Default = "không nối",
                Desc = "Nối CHUỖI sang chiến pháp kế: thi triển xong đòn này thì nổ tiếp đòn kia trong cùng lượt. " +
                       "Mỗi mắt xích sau yếu dần đi. Game tự chặn vòng lặp nếu lỡ nối quay ngược lại. " +
                       "Chiến pháp được trỏ tới phải tồn tại trong trận, không thì chuỗi đứt ở đó." });
            t.Fields.Add(new FieldSpec { Name = "Undodgeable", Kind = FieldKind.Bool, Default = "false",
                Desc = "Bật thì đòn này KHÔNG BAO GIỜ bị né (必中). Chiến pháp thức tỉnh vốn đã không né được, " +
                       "nên trường này dành cho chiến pháp thường muốn chắc ăn." });
            t.Fields.Add(new FieldSpec { Name = "GrantsLuanwu", Kind = FieldKind.Bool, Default = "false",
                Desc = "Bật thì thi triển xong tướng nhận trạng thái LOẠN VŨ trong 2 hiệp. Loạn Vũ KHÔNG cho thêm " +
                       "đòn hay thêm lượt — nó nhân SÁT THƯƠNG CHIẾN PHÁP lên 1.6 lần trong thời gian còn hiệu lực." });
            t.Fields.Add(new FieldSpec { Name = "TerrainTag", Kind = FieldKind.Enum, Allowed = SchemaStage.Terrains,
                EnumType = typeof(Terrain), Default = "không gắn",
                Desc = "Gắn chiến pháp này với MỘT địa hình, dùng cho các biến thể trong Skill2Variants của tướng. " +
                       "Đánh đúng địa hình đó thì đòn được nhân thêm theo JiachengMult. Bỏ trống = không gắn địa hình " +
                       "nào, và JiachengMult trở nên vô nghĩa." });
            t.Fields.Add(new FieldSpec { Name = "JiachengMult", Kind = FieldKind.Number, Default = "1.0",
                Desc = "\"Gia thành\" — nhân sát thương khi địa hình trận đấu KHỚP với TerrainTag. 1.0 = không thưởng. " +
                       "Không khai TerrainTag thì không bao giờ khớp, nên số này nằm im." });
            t.Fields.Add(new FieldSpec { Name = "Program", Kind = FieldKind.Nested, RefTarget = "rulestep", IsList = true,
                Default = "không khai",
                Desc = "CHƯƠNG TRÌNH RULE — danh sách các bước chạy lần lượt, mỗi bước là một câu \"chọn ai → " +
                       "xét điều kiện → làm gì\". Đây là cách khai chiến pháp linh hoạt, làm được những thứ Kind đúc " +
                       "sẵn không làm nổi (vd: chỉ đốt xe địch ở hai hàng đầu nếu chúng dưới 30% quân). " +
                       "Khai một bước trở lên thì Kind tự thành \"Rule\" và mọi giá trị Kind khai tay bị bỏ qua." });
            ConfigSchema.Register(t);

            // ── BƯỚC RULE: một câu lệnh trong chương trình ────────────────────────────
            var s = new TypeSpec { Id = "rulestep", Name = "Bước rule", Owner = "chiến pháp → Program" };

            // CHỌN AI
            s.Fields.Add(new FieldSpec { Name = "Scope", Kind = FieldKind.Enum, Allowed = Scopes,
                EnumType = typeof(TargetScope), Default = "EnemyActive",
                Desc = "Chọn NGƯỜI hứng bước này: \"EnemyActive\" tướng địch đang ra trận · \"EnemyAll\" mọi tướng địch " +
                       "còn sống · \"AllyAll\" mọi tướng phe mình còn sống · \"AllyActive\" tướng phe mình đang ra " +
                       "trận. Còn \"AllySelf\" hiện CHẠY Y HỆT \"AllyActive\" — nó KHÔNG có nghĩa \"chính tướng đang " +
                       "thi triển\" như tên gọi gợi ý, mà cũng trả về tướng đang ra trận của phe mình. Hai cái này " +
                       "hiện không phân biệt được, đừng dựa vào sự khác nhau giữa chúng. " +
                       "Cứu chữa thì nhớ chọn phe MÌNH, không thì đi hồi quân cho địch." });
            s.Fields.Add(new FieldSpec { Name = "Rows", Kind = FieldKind.Enum, Allowed = RowModes,
                EnumType = typeof(RowMode), Default = "FrontRow",
                Desc = "Chọn HÀNG nào của người đã chọn ở trên: \"FrontRow\" chỉ hàng đầu · \"FrontNRows\" mấy hàng đầu " +
                       "(số hàng lấy từ RowCount) · \"AllRows\" tất cả các hàng · \"RowIndex\" đúng một hàng cụ thể " +
                       "(số thứ tự lấy từ RowIndex)." });
            s.Fields.Add(new FieldSpec { Name = "RowCount", Kind = FieldKind.Int, Default = "1",
                Desc = "Số hàng đầu bị quét — CHỈ dùng khi Rows = \"FrontNRows\". Đặt ở chế độ khác thì bị bỏ qua." });
            s.Fields.Add(new FieldSpec { Name = "RowIndex", Kind = FieldKind.Int, Default = "0",
                Desc = "Số thứ tự hàng bị nhắm, đếm từ 0 (0 là hàng đầu) — CHỈ dùng khi Rows = \"RowIndex\". " +
                       "Đừng nhầm với trường Rows ở ngay trên: Rows chọn KIỂU, RowIndex mới là con số." });
            s.Fields.Add(new FieldSpec { Name = "TroopFilter", Kind = FieldKind.List, Allowed = SchemaFormation.Troops,
                EnumType = typeof(TroopType), Default = "không lọc",
                Desc = "Chỉ đánh vào các nhóm thuộc binh chủng liệt kê, vd [\"ChienXa\"] để chuyên trị xe. " +
                       "Bỏ trống = đánh mọi binh chủng. Nhớ \"ThuongBinh\" chứ không phải \"BoBinh\" — gõ sai thì " +
                       "cái tên đó lặng lẽ không lọc được gì, bước rule vẫn chạy nhưng trượt hết mục tiêu định nhắm." });
            s.Fields.Add(new FieldSpec { Name = "MaxGroups", Kind = FieldKind.Int, Default = "0 → không giới hạn",
                Desc = "Giới hạn số NHÓM bị dính, đếm từ đầu danh sách đã chọn. Để 0 = không giới hạn. " +
                       "Đặt 1 cho các đòn chỉ định đúng một nhóm." });

            // XÉT ĐIỀU KIỆN
            s.Fields.Add(new FieldSpec { Name = "Condition", Kind = FieldKind.Enum, Allowed = Conditions,
                EnumType = typeof(ConditionKind), Default = "Always",
                Desc = "Cổng chặn — không thoả thì bước này bị bỏ qua (các bước khác vẫn chạy). " +
                       "\"Always\" luôn chạy · \"TargetHpBelowPct\"/\"TargetHpAbovePct\" mục tiêu dưới/trên ngưỡng quân " +
                       "· \"ActorMoraleFull\" mình đang đầy sĩ khí · \"TerrainIs\" đúng địa hình · " +
                       "\"TargetTroopPresent\" trong mục tiêu có mặt một binh chủng nào đó · \"Chance\" ăn may theo xác suất." });
            s.Fields.Add(new FieldSpec { Name = "CondValue", Kind = FieldKind.Number, Default = "0",
                Desc = "Con số đi kèm điều kiện, ghi theo tỉ lệ 0–1: là NGƯỠNG QUÂN với TargetHpBelowPct/AbovePct " +
                       "(0.3 = còn dưới 30%), là XÁC SUẤT với Chance (0.25 = một phần tư số lần). " +
                       "Điều kiện khác thì không dùng tới." });
            s.Fields.Add(new FieldSpec { Name = "CondTerrain", Kind = FieldKind.Enum, Allowed = SchemaStage.Terrains,
                EnumType = typeof(Terrain), Default = "Plain",
                Desc = "Địa hình cần khớp — CHỈ dùng khi Condition = \"TerrainIs\". Ở điều kiện khác thì bị bỏ qua." });
            s.Fields.Add(new FieldSpec { Name = "CondTroop", Kind = FieldKind.Enum, Allowed = SchemaFormation.Troops,
                EnumType = typeof(TroopType), Default = "CungBinh",
                Desc = "Binh chủng cần có mặt — CHỈ dùng khi Condition = \"TargetTroopPresent\". " +
                       "Vẫn là \"ThuongBinh\" chứ không phải \"BoBinh\": gõ sai thì server im lặng dùng CungBinh " +
                       "và điều kiện xét nhầm binh chủng." });

            // LÀM GÌ
            s.Fields.Add(new FieldSpec { Name = "Action", Kind = FieldKind.Enum, Allowed = Actions,
                EnumType = typeof(ActionKind), Default = "Damage",
                Desc = "Việc bước này làm: \"Damage\" gây sát thương · \"InstantKill\" xoá sổ nhóm ngay lập tức · " +
                       "\"SetToHpPct\" ép quân còn lại về đúng một tỉ lệ · \"Confuse\" gây hỗn loạn · " +
                       "\"Pushback\" thổi bay một số quân cố định · \"Heal\" hồi quân cho hàng đầu của MỤC TIÊU đã " +
                       "chọn ở trên (khác với Kind = \"Heal\" của chiến pháp đúc sẵn, cái đó luôn hồi cho chính " +
                       "người thi triển) · \"Buff\" tăng cường. " +
                       "LƯU Ý \"Buff\" hiện chạy Y HỆT \"Heal\" (cùng hồi quân theo HealScale) — chưa có hiệu ứng " +
                       "tăng chỉ số riêng, đừng trông đợi nó cộng sức đánh." });
            s.Fields.Add(new FieldSpec { Name = "PowerScale", Kind = FieldKind.Number, Default = "1.0",
                Desc = "Hệ số mạnh yếu riêng của bước này, nhân vào sát thương — CHỈ dùng khi Action = \"Damage\". " +
                       "Cho phép làm chương trình kiểu \"đánh hàng đầu thật mạnh (1.5) rồi vét các hàng sau nhẹ (0.4)\". " +
                       "Số ≤ 0 bị coi như không khai và tự về 1.0, nên không thể dùng 0 để tắt sát thương của một bước." });
            s.Fields.Add(new FieldSpec { Name = "Dist", Kind = FieldKind.Enum, Allowed = Distributions,
                EnumType = typeof(Distribution), Default = "EvenByHp",
                Desc = "Cách RẢI sát thương lên các nhóm đã chọn: \"EvenByHp\" chia theo quân số (nhóm đông chịu " +
                       "nhiều hơn, tổn thất trông đều tay) · \"FocusFrontFirst\" dồn hết vào nhóm đầu cho tới khi nó " +
                       "chết rồi mới sang nhóm sau (nhìn ra đòn xuyên phá)." });
            s.Fields.Add(new FieldSpec { Name = "HpPct", Kind = FieldKind.Number, Default = "0",
                Desc = "Tỉ lệ quân còn lại sau đòn, ghi 0–1 — CHỈ dùng khi Action = \"SetToHpPct\". " +
                       "Đặt 0.01 để vắt kiệt địch xuống sát mức chết mà chưa giết hẳn." });
            s.Fields.Add(new FieldSpec { Name = "ConfuseTurns", Kind = FieldKind.Int, Default = "1",
                Desc = "Số hiệp gây hỗn loạn — CHỈ dùng khi Action = \"Confuse\". Cũng như ở chiến pháp đúc sẵn, " +
                       "hỗn loạn chỉ KHOÁ CHIẾN PHÁP của mục tiêu: nó vẫn đánh thường đúng mục tiêu, không mất lượt." });
            s.Fields.Add(new FieldSpec { Name = "PushbackTroops", Kind = FieldKind.Int, Default = "0",
                Desc = "Số quân bị thổi bay — CHỈ dùng khi Action = \"Pushback\". Là con số quân TUYỆT ĐỐI, " +
                       "không phải phần trăm, và được rải theo Dist." });
            s.Fields.Add(new FieldSpec { Name = "HealScale", Kind = FieldKind.Number, Default = "1.0",
                Desc = "Hệ số hồi quân, nhân vào sức đánh chiến pháp (TacticAtk) của người thi triển — dùng khi " +
                       "Action = \"Heal\" hoặc \"Buff\". Số ≤ 0 bị coi như không khai và tự về 1.0." });
            ConfigSchema.Register(s);
        }
    }
}
