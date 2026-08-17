using Ctxd.Battle.Sim;

namespace Ctxd.Config
{
    /// <summary>
    /// Bảng mô tả trường của MÀN CHƠI và KỊCH BẢN — nguồn cho form, soát lỗi, và tài liệu bàn giao.
    /// <para>Một màn chơi nằm ở HAI file: thẻ giới thiệu trong stages.json (bảng "stage") và trận đánh thật
    /// trong &lt;Id&gt;.json (bảng "scenario"). Hai file này KHÔNG tự đồng bộ với nhau — mô tả phải nói rõ
    /// chỗ nào là lời quảng cáo, chỗ nào là sự thật, vì lệch nhau thì thẻ màn nói dối người chơi.</para>
    /// </summary>
    internal static class SchemaStage
    {
        /// <summary>6 địa hình. Giữ ở đây vì địa hình là thuộc tính của CHIẾN TRƯỜNG — tướng và chiến pháp
        /// chỉ mượn lại danh sách này để khai thiên phú / biến thể.</summary>
        internal static readonly string[] Terrains = { "Plain", "Mountain", "Forest", "Water", "City", "Pass" };

        internal static void Register()
        {
            // ── MÀN CHƠI: thẻ giới thiệu ở màn "Chọn màn" ─────────────────────────────
            var s = new TypeSpec { Id = "stage", Name = "Màn chơi", Owner = "stages.json" };
            s.Add(new FieldSpec { Name = "Id", Kind = FieldKind.Text, Required = true,
                Desc = "Khoá màn chơi, và đồng thời LÀ TÊN FILE kịch bản: Id \"stage_quando\" nghĩa là trận đánh " +
                       "thật nằm ở Server/data/stage_quando.json. Đổi Id mà quên đổi tên file thì bấm vào màn sẽ " +
                       "không tìm thấy kịch bản và game rơi về một trận mặc định dựng sẵn." });
            s.Add(new FieldSpec { Name = "Name", Kind = FieldKind.Text,
                Desc = "Tên màn hiện trên thẻ, vd \"Đại Chiến Quan Độ\"." });
            s.Add(new FieldSpec { Name = "Terrain", Kind = FieldKind.Enum, Allowed = Terrains,
                EnumType = typeof(Terrain), Default = "không khai",
                Desc = "Địa hình GHI TRÊN THẺ để người chơi biết trước. Đây CHỈ là nhãn quảng cáo — địa hình thật " +
                       "của trận nằm ở trường Terrain trong file kịch bản. Sửa một bên mà quên bên kia thì thẻ hứa " +
                       "một đằng, đánh ra một nẻo, và không có gì báo lỗi cả." });
            s.Add(new FieldSpec { Name = "DefenseNation", Kind = FieldKind.Text,
                Desc = "Tên phe địch hiện trên thẻ, vd \"Viên Thiệu\". Cũng chỉ là nhãn: tên phe dùng trong trận " +
                       "lấy từ file kịch bản, phải tự giữ cho khớp." });
            s.Add(new FieldSpec { Name = "Desc", Kind = FieldKind.Text,
                Desc = "Một dòng dẫn truyện trên thẻ, vd \"200 — Tào vs Viên\". Thuần trang trí." });
            s.Add(new FieldSpec { Name = "EnemyCount", Kind = FieldKind.Int, Default = "0",
                Desc = "Số tướng địch KHOE trên thẻ. Con số này gõ tay, KHÔNG tự đếm từ file kịch bản — thêm tướng " +
                       "vào kịch bản mà quên sửa đây thì thẻ báo sai quân số địch." });
            s.Add(new FieldSpec { Name = "Locked", Kind = FieldKind.Bool, Default = "false",
                Desc = "Bật thì màn bị khoá: thẻ hiện mờ và người chơi không bấm vào được. Dùng cho các màn chưa mở." });
            ConfigSchema.Register(s);

            // ── KỊCH BẢN: trận đánh thật ──────────────────────────────────────────────
            var sc = new TypeSpec { Id = "scenario", Name = "Kịch bản trận đánh", Owner = "scenario.json / <Id>.json" };
            sc.Add(new FieldSpec { Name = "Terrain", Kind = FieldKind.Enum, Allowed = Terrains,
                EnumType = typeof(Terrain), Default = "Plain",
                Desc = "Địa hình THẬT của trận: \"Plain\" đồng bằng · \"Mountain\" vùng núi · \"Forest\" đất rừng · " +
                       "\"Water\" sông nước · \"City\" thành trì · \"Pass\" quan ải. Gõ sai tên thì server lặng lẽ " +
                       "đánh ở Plain.\n\n" +
                       "**Địa hình TỰ NÓ KHÔNG LÀM GÌ CẢ — nó chỉ là cái công tắc.** Đổi từ \"Plain\" sang " +
                       "\"Mountain\" mà không tướng nào khai `TerrainBonus`, không chiến pháp nào gắn `TerrainTag`, " +
                       "và `EnableCityTower` không bật, thì trận đánh diễn ra GIỐNG HỆT tới từng con số — chỉ đổi " +
                       "mỗi chữ hiện trên màn hình. Đây là chỗ hiểu nhầm tốn thời gian nhất: người config đổi địa " +
                       "hình rồi ngồi chờ trận khác đi mà không có gì khác. Muốn địa hình có sức nặng thì phải khai " +
                       "một trong ba thứ trên. (Có bài test ghim lại sự thật này: " +
                       "`Doi_Dia_Hinh_Ma_Khong_Tuong_Nao_Khai_Thien_Phu_Thi_Tran_Danh_Y_HET_Nhau`.)" });
            sc.Add(new FieldSpec { Name = "Seed", Kind = FieldKind.Int, Default = "20260630",
                Desc = "Hạt giống ngẫu nhiên. Cùng một hạt giống với cùng một đội hình thì trận đánh diễn ra GIỐNG " +
                       "HỆT NHAU tới từng con số — rất tiện để dựng lại đúng một tình huống khi đi soát lỗi. " +
                       "Muốn mỗi lần đánh mỗi khác thì đổi số này." });
            sc.Add(new FieldSpec { Name = "OffenseNation", Kind = FieldKind.Text, Default = "Thục",
                Desc = "Tên phe CÔNG hiện trong trận, vd \"Thục\". Chỉ là nhãn hiển thị, không đổi một con số nào." });
            sc.Add(new FieldSpec { Name = "DefenseNation", Kind = FieldKind.Text, Default = "Ngụy",
                Desc = "Tên phe THỦ hiện trong trận, vd \"Ngụy\". Cũng chỉ là nhãn hiển thị." });
            sc.Add(new FieldSpec { Name = "EnableCityTower", Kind = FieldKind.Bool, Default = "false",
                Desc = "Bật trụ tên công thành: phe thủ có tháp bắn tỉa phe công mỗi hiệp. " +
                       "CHỈ CÓ TÁC DỤNG KHI Terrain = \"City\" — bật ở địa hình khác thì không có gì xảy ra." });
            sc.Add(new FieldSpec { Name = "AdvanceClashPct", Kind = FieldKind.Number, Default = "0 → tắt",
                Desc = "Tỉ lệ quân (0–1) mà hàng vừa tiến lên phải trả giá cho cú \"va nhẹ\" lúc đổi hàng: hàng đầu " +
                       "chết sạch, hàng sau xông lên và sứt mẻ một ít. Để 0 = TẮT hẳn, và đó là mặc định — bật lên " +
                       "sẽ làm lệch kết quả mọi trận cũ, nên chỉ bật cho từng màn cụ thể khi thật sự muốn." });
            sc.Add(new FieldSpec { Name = "Offense", Kind = FieldKind.Nested, RefTarget = "general", IsList = true,
                Required = true,
                Desc = "Đội hình phe CÔNG — danh sách tướng, khai theo thứ tự ra trận. Ở màn chơi có cho người chơi " +
                       "chọn tướng thì danh sách này bị THAY bằng tướng người chơi chọn." });
            sc.Add(new FieldSpec { Name = "Defense", Kind = FieldKind.Nested, RefTarget = "general", IsList = true,
                Required = true,
                Desc = "Đội hình phe THỦ — quân địch của màn. Đây là danh sách bị nhân lên theo độ khó: chọn độ khó " +
                       "cao thì quân số của từng tướng ở đây được nhân dày lên (Khó ×1.6, Địa Ngục ×2.4, Chiến Thần ×3.5)." });
            sc.Add(new FieldSpec { Name = "OffenseReserve", Kind = FieldKind.Nested, RefTarget = "general", IsList = true,
                Default = "không có",
                Desc = "Quân dự bị của phe CÔNG (借兵 — \"Mượn Binh\"). Không ra trận ngay: khi bấm mượn binh thì tướng " +
                       "MẠNH NHẤT trong danh sách này được đưa vào cuối hàng chờ, và bị xoá khỏi danh sách dự bị. " +
                       "Bỏ trống KHÔNG có nghĩa là không mượn được: hết dự bị thì game tự dựng một tướng viện binh " +
                       "chung chung để đưa vào, nên nút Mượn Binh không bao giờ trống tay. Muốn kiểm soát viện binh " +
                       "là ai thì phải khai đủ ở đây." });
            sc.Add(new FieldSpec { Name = "DefenseReserve", Kind = FieldKind.Nested, RefTarget = "general", IsList = true,
                Default = "không có",
                Desc = "Quân dự bị của phe THỦ, dùng y như trên cho phía địch — kể cả chuyện bỏ trống vẫn có viện " +
                       "binh chung chung tự sinh ra." });
            ConfigSchema.Register(sc);
        }
    }
}
