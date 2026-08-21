using System.Linq;
using Xunit;
using Ctxd.Config;

namespace Ctxd.Tests
{
    /// <summary>Bảng mô tả trường — khai một lần, dùng cho sinh form + soát lỗi + xuất tài liệu.</summary>
    public class ConfigSchemaTests
    {
        [Fact]
        public void FieldSpec_Mac_Dinh_La_Khong_Bat_Buoc()
        {
            var f = new FieldSpec { Name = "X", Kind = FieldKind.Number };
            Assert.False(f.Required);
            Assert.Null(f.Allowed);
            Assert.Null(f.RefTarget);
        }

        [Fact]
        public void TypeSpec_Tra_Duoc_Truong_Theo_Ten_Khong_Phan_Biet_Hoa_Thuong()
        {
            var t = new TypeSpec { Id = "thu", Name = "Thử" };
            t.Add(new FieldSpec { Name = "Troop", Kind = FieldKind.Enum });

            Assert.NotNull(t.Field("Troop"));
            Assert.NotNull(t.Field("troop"));
            Assert.Null(t.Field("khongco"));
        }

        [Fact]
        public void ConfigSchema_Dang_Ky_Va_Tra_Cuu_Duoc()
        {
            // ConfigSchema tự nạp mọi bảng khi truy cập lần đầu.
            Assert.NotEmpty(ConfigSchema.All);
            Assert.All(ConfigSchema.All, t => Assert.False(string.IsNullOrEmpty(t.Id)));
            Assert.All(ConfigSchema.All, t => Assert.NotEmpty(t.Fields));
        }

        [Fact]
        public void Moi_Truong_Deu_Co_Mo_Ta_Tieng_Viet()
        {
            // Bảng này VỪA LÀ tài liệu bàn giao — trường không có mô tả là trường vô dụng.
            foreach (var t in ConfigSchema.All)
                foreach (var f in t.Fields)
                    Assert.False(string.IsNullOrWhiteSpace(f.Desc), $"{t.Id}.{f.Name} thiếu mô tả");
        }

        [Fact]
        public void Truong_Kieu_Enum_Phai_Liet_Ke_Gia_Tri_Hop_Le()
        {
            foreach (var t in ConfigSchema.All)
                foreach (var f in t.Fields.Where(x => x.Kind == FieldKind.Enum))
                    Assert.True(f.Allowed != null && f.Allowed.Length > 0,
                        $"{t.Id}.{f.Name} là enum nhưng không khai giá trị hợp lệ");
        }

        [Fact]
        public void Truong_Kieu_Tham_Chieu_Phai_Khai_Tro_Toi_Dau()
        {
            foreach (var t in ConfigSchema.All)
                foreach (var f in t.Fields.Where(x => x.Kind == FieldKind.Ref))
                    Assert.False(string.IsNullOrEmpty(f.RefTarget),
                        $"{t.Id}.{f.Name} là tham chiếu nhưng không khai RefTarget");
        }

        [Fact]
        public void Khong_Co_Ten_Truong_Trung_Trong_Cung_Mot_Bang()
        {
            foreach (var t in ConfigSchema.All)
            {
                var dup = t.Fields.GroupBy(f => f.Name.ToLowerInvariant()).Where(g => g.Count() > 1).ToList();
                Assert.True(dup.Count == 0, $"{t.Id} có trường trùng tên: {string.Join(", ", dup.Select(g => g.Key))}");
            }
        }

        [Fact]
        public void Bang_Doi_Hinh_Phu_HET_Field_Cua_FormationDto()
        {
            // Chống trôi: thêm field vào DTO mà quên khai bảng thì test này ĐỎ.
            var t = ConfigSchema.Get("formation");
            Assert.NotNull(t);
            foreach (var f in typeof(Ctxd.Server.FormationDto).GetFields())
                Assert.True(t.Field(f.Name) != null, $"FormationDto.{f.Name} chưa được khai trong bảng 'formation'");
            foreach (var f in t.Fields)
                Assert.True(typeof(Ctxd.Server.FormationDto).GetField(f.Name) != null,
                    $"bảng 'formation' khai trường '{f.Name}' không có thật trong FormationDto");
        }

        [Fact]
        public void Bang_O_Phu_HET_Field_Cua_FormationCellDto()
        {
            var t = ConfigSchema.Get("cell");
            Assert.NotNull(t);
            foreach (var f in typeof(Ctxd.Server.FormationCellDto).GetFields())
                Assert.True(t.Field(f.Name) != null, $"FormationCellDto.{f.Name} chưa được khai trong bảng 'cell'");
            foreach (var f in t.Fields)
                Assert.True(typeof(Ctxd.Server.FormationCellDto).GetField(f.Name) != null,
                    $"bảng 'cell' khai trường '{f.Name}' không có thật trong FormationCellDto");
        }

        [Fact]
        public void Truong_Troop_Cua_O_Liet_Ke_Dung_5_Binh_Chung()
        {
            var f = ConfigSchema.Get("cell").Field("Troop");
            Assert.Equal(FieldKind.Enum, f.Kind);
            Assert.Equal(new[] { "KyBinh", "ThuongBinh", "CungBinh", "ChienXa", "MuuSi" }, f.Allowed);
            Assert.DoesNotContain("BoBinh", f.Allowed);   // bẫy kinh điển: bộ binh = ThuongBinh
        }

        [Fact]
        public void Bang_Tuong_Phu_HET_Field_Cua_GeneralDto()
        {
            var t = ConfigSchema.Get("general");
            Assert.NotNull(t);
            foreach (var f in typeof(Ctxd.Server.GeneralDto).GetFields())
                Assert.True(t.Field(f.Name) != null, $"GeneralDto.{f.Name} chưa được khai trong bảng 'general'");
            foreach (var f in t.Fields)
                Assert.True(typeof(Ctxd.Server.GeneralDto).GetField(f.Name) != null,
                    $"bảng 'general' khai trường '{f.Name}' không có thật trong GeneralDto");
        }

        [Fact]
        public void FormationId_Cua_Tuong_La_Tham_Chieu_Toi_Doi_Hinh()
        {
            var f = ConfigSchema.Get("general").Field("FormationId");
            Assert.Equal(FieldKind.Ref, f.Kind);
            Assert.Equal("formation", f.RefTarget);
        }

        [Fact]
        public void Bang_Chien_Phap_Va_Buoc_Rule_Phu_HET_Field()
        {
            foreach (var (id, dto) in new (string, System.Type)[]
                     { ("tactic", typeof(Ctxd.Server.TacticDto)), ("rulestep", typeof(Ctxd.Server.RuleStepDto)) })
            {
                var t = ConfigSchema.Get(id);
                Assert.NotNull(t);
                foreach (var f in dto.GetFields())
                    Assert.True(t.Field(f.Name) != null, $"{dto.Name}.{f.Name} chưa khai trong bảng '{id}'");
                foreach (var f in t.Fields)
                    Assert.True(dto.GetField(f.Name) != null, $"bảng '{id}' khai '{f.Name}' không có thật");
            }
        }

        [Fact]
        public void Cac_Enum_Cua_Rule_Engine_Duoc_Liet_Ke_Day_Du()
        {
            var t = ConfigSchema.Get("rulestep");
            Assert.Contains("EnemyActive", t.Field("Scope").Allowed);
            Assert.Contains("AllyAll", t.Field("Scope").Allowed);
            Assert.Contains("FrontRow", t.Field("Rows").Allowed);
            Assert.Contains("AllRows", t.Field("Rows").Allowed);
            Assert.Contains("Damage", t.Field("Action").Allowed);
            Assert.Contains("Buff", t.Field("Action").Allowed);
        }

        [Fact]
        public void Bang_Man_Choi_Va_Kich_Ban_Phu_HET_Field()
        {
            foreach (var (id, dto) in new (string, System.Type)[]
                     { ("stage", typeof(Ctxd.Battle.Sim.Net.StageInfo)), ("scenario", typeof(Ctxd.Server.ScenarioDto)) })
            {
                var t = ConfigSchema.Get(id);
                Assert.NotNull(t);
                foreach (var f in dto.GetFields())
                    Assert.True(t.Field(f.Name) != null, $"{dto.Name}.{f.Name} chưa khai trong bảng '{id}'");
                foreach (var f in t.Fields)
                    Assert.True(dto.GetField(f.Name) != null, $"bảng '{id}' khai '{f.Name}' không có thật");
            }
        }

        [Fact]
        public void Dia_Hinh_Liet_Ke_Dung_6_Gia_Tri()
        {
            var f = ConfigSchema.Get("scenario").Field("Terrain");
            Assert.Equal(new[] { "Plain", "Mountain", "Forest", "Water", "City", "Pass" }, f.Allowed);
        }

        [Fact]
        public void Moi_Danh_Sach_Gia_Tri_Khop_Enum_That_Trong_Ma_Nguon()
        {
            // Chống trôi enum: ai APPEND giá trị mới vào enum (đã xảy ra với TacticEffectKind.Fire)
            // mà quên cập nhật bảng thì test này ĐỎ — không phải chờ người soát bắt bằng mắt.
            // Allowed và EnumType đi LIỀN NHAU cả hai chiều: khai một cái mà quên cái kia cũng ĐỎ,
            // nếu không thì trường List/Map chứa tên enum bỏ trống Allowed sẽ lọt lưới trong im lặng.
            int soTruongDaChot = 0;
            foreach (var t in ConfigSchema.All)
                foreach (var f in t.Fields)
                {
                    if (f.Allowed == null && f.EnumType == null) continue;
                    Assert.True(f.EnumType != null, $"{t.Id}.{f.Name} khai Allowed nhưng không khai EnumType");
                    Assert.True(f.Allowed != null, $"{t.Id}.{f.Name} khai EnumType nhưng không khai Allowed");
                    Assert.True(f.EnumType.IsEnum, $"{t.Id}.{f.Name}: EnumType '{f.EnumType.Name}' không phải enum");
                    Assert.Equal(System.Enum.GetNames(f.EnumType), f.Allowed);
                    soTruongDaChot++;
                }
            // Ngưỡng 18: hạ từ 20 hôm 2026-08-20 khi general.RowShape/RowShapes (2 trường Allowed)
            // rời bảng cùng enum dáng hàng. Tụt DƯỚI 18 mới là bảng hụt thật.
            Assert.True(soTruongDaChot >= 18, $"chỉ chốt được {soTruongDaChot} trường có Allowed — nghi bảng bị hụt");
        }

        [Fact]
        public void Truong_List_Map_Chua_Ten_Enum_Khong_Duoc_Bo_Trong_Allowed()
        {
            // Chốt chặn tường minh cho NĂM trường List/Map mà giá trị bên trong là TÊN ENUM.
            // Chúng không phải Kind = Enum nên không bị luật enum thường bắt, mà đây lại đúng là
            // chỗ hay gõ sai nhất ("BoBinh"). Xoá Allowed/EnumType khỏi bất kỳ trường nào là ĐỎ.
            // (general.RowShapes rời danh sách 2026-08-20 — đường enum dáng hàng đã bỏ khỏi bảng.)
            var batBuoc = new[]
            {
                ("formation", "FavouredTroops"), ("general", "Formation"),
                ("general", "TerrainBonus"),     ("general", "CounterVsTroop"), ("rulestep", "TroopFilter"),
            };
            foreach (var (bang, truong) in batBuoc)
            {
                var f = ConfigSchema.Get(bang).Field(truong);
                Assert.True(f != null, $"{bang}.{truong} biến mất khỏi bảng");
                Assert.True(f.Kind == FieldKind.List || f.Kind == FieldKind.Map,
                    $"{bang}.{truong} nay là {f.Kind} — xem lại danh sách chốt này");
                Assert.True(f.EnumType != null && f.Allowed != null,
                    $"{bang}.{truong} chứa tên enum nhưng bỏ trống Allowed/EnumType — người config gõ sai sẽ không ai bắt");
            }
        }

        [Fact]
        public void Truong_Kieu_Enum_Bat_Buoc_Khai_EnumType()
        {
            foreach (var t in ConfigSchema.All)
                foreach (var f in t.Fields.Where(x => x.Kind == FieldKind.Enum))
                    Assert.True(f.EnumType != null && f.Allowed != null,
                        $"{t.Id}.{f.Name} là enum nhưng thiếu EnumType/Allowed");
        }

        [Fact]
        public void Kieu_Khai_Trong_Bang_Khop_Kieu_That_Cua_DTO()
        {
            // Test đối chiếu kia chỉ so TÊN trường; đây là lớp thứ hai so KIỂU.
            // Chính vì thiếu lớp này mà TerrainBonus (Dictionary) từng lọt qua với Kind = List.
            foreach (var (id, dto) in DtoCuaBang())
            {
                var t = ConfigSchema.Get(id);
                foreach (var f in t.Fields)
                {
                    var raw = dto.GetField(f.Name).FieldType;
                    var ft = System.Nullable.GetUnderlyingType(raw) ?? raw;
                    bool dict = ft.IsGenericType && ft.GetGenericTypeDefinition() == typeof(System.Collections.Generic.Dictionary<,>);
                    bool list = ft.IsGenericType && ft.GetGenericTypeDefinition() == typeof(System.Collections.Generic.List<>);
                    string wat = $"{id}.{f.Name} khai {f.Kind} nhưng DTO là {ft.Name}";

                    switch (f.Kind)
                    {
                        case FieldKind.Bool:   Assert.True(ft == typeof(bool), wat); break;
                        case FieldKind.Int:    Assert.True(ft == typeof(int) || ft == typeof(ulong), wat); break;
                        case FieldKind.Number: Assert.True(ft == typeof(double) || ft == typeof(float), wat); break;
                        case FieldKind.Text:
                        case FieldKind.Ref:
                        case FieldKind.ArtId:
                        case FieldKind.Enum:   Assert.True(ft == typeof(string), wat); break;
                        case FieldKind.Map:    Assert.True(dict, wat); break;
                        case FieldKind.List:   Assert.True(list && !dict, wat); break;
                        case FieldKind.Nested:
                            Assert.False(dict, wat);
                            Assert.True(f.IsList == list,
                                $"{id}.{f.Name}: IsList={f.IsList} nhưng DTO {(list ? "LÀ" : "KHÔNG phải")} danh sách");
                            break;
                    }
                }
            }
        }

        /// <summary>Bảng → lớp dữ liệu thật. Gom một chỗ để các test đối chiếu dùng chung.</summary>
        private static (string, System.Type)[] DtoCuaBang() => new (string, System.Type)[]
        {
            ("formation", typeof(Ctxd.Server.FormationDto)),
            ("cell",      typeof(Ctxd.Server.FormationCellDto)),
            ("general",   typeof(Ctxd.Server.GeneralDto)),
            ("tactic",    typeof(Ctxd.Server.TacticDto)),
            ("rulestep",  typeof(Ctxd.Server.RuleStepDto)),
            ("stage",     typeof(Ctxd.Battle.Sim.Net.StageInfo)),
            ("scenario",  typeof(Ctxd.Server.ScenarioDto)),
        };

        // ── ConfigDocGen: xuất bảng mô tả ra tài liệu tra cứu docs/config-reference.md ──

        [Fact]
        public void Tai_Lieu_Sinh_Ra_Co_Du_Moi_Bang_Va_Moi_Truong()
        {
            var md = ConfigDocGen.ToMarkdown();

            Assert.False(string.IsNullOrWhiteSpace(md));
            foreach (var t in ConfigSchema.All)
            {
                Assert.Contains(t.Name, md);
                foreach (var f in t.Fields)
                    Assert.Contains("`" + f.Name + "`", md);
            }
        }

        [Fact]
        public void Tai_Lieu_Liet_Ke_Gia_Tri_Hop_Le_Cua_Enum()
        {
            var md = ConfigDocGen.ToMarkdown();
            Assert.Contains("ThuongBinh", md);   // TroopType
            Assert.Contains("Plain", md);        // Terrain ("CanhCung" rời mẫu thử 2026-08-20 — enum dáng hàng đã bỏ)
            Assert.Contains("EnemyActive", md);  // TargetSelect
        }

        /// <summary>
        /// Lưới THI HÀNH lời hứa "tài liệu không bao giờ lệch code" — thứ trước nay chỉ được HỨA BẰNG
        /// CHỮ ở bản thiết kế (mục 6.7) và ở cuối docs/formations-guide.md ("sinh tự động nên luôn khớp
        /// mã nguồn"), mà không có gì thi hành.
        /// <para>Hai test docgen bên trên chỉ soi chuỗi <see cref="ConfigDocGen.ToMarkdown"/> vừa sinh
        /// ra — chúng KHÔNG hề mở file .md đã commit. Hệ quả: sửa một Desc trong Schema*.cs mà quên
        /// chạy gendocs thì toàn bộ test vẫn xanh, còn tài liệu bàn giao âm thầm nói sai. Đúng căn
        /// bệnh im lặng mà cả nhánh này sinh ra để chữa, tái phát ngay trong sản phẩm chữa nó.</para>
        /// <para>Test này đọc file THẬT trên đĩa và so từng ký tự.</para>
        /// </summary>
        [Fact]
        public void Tai_Lieu_Da_Commit_Phai_KHOP_Voi_Ma_Nguon()
        {
            string goc = GocRepo();
            string duong = System.IO.Path.Combine(goc, "docs", "config-reference.md");
            Assert.True(System.IO.File.Exists(duong),
                        $"không thấy '{duong}' — tài liệu tra cứu phải được commit, sinh lại bằng:\n  "
                        + ConfigDocGen.LenhSinhLai);

            // Chuẩn hoá xuống dòng: file trên đĩa là CRLF (Windows), còn chuỗi sinh ra tuỳ nền tảng —
            // để test đỏ vì chuyện đó là dạy người ta bỏ qua màu đỏ.
            string tren_dia = ChuanHoa(System.IO.File.ReadAllText(duong));
            string tu_ma_nguon = ChuanHoa(ConfigDocGen.ToMarkdown());

            Assert.True(tren_dia == tu_ma_nguon,
                        "docs/config-reference.md ĐÃ LỆCH khỏi bảng mô tả trong Schema*.cs.\n"
                        + "Sinh lại rồi commit kèm:\n  " + ConfigDocGen.LenhSinhLai + "\n"
                        + DongLechDauTien(tren_dia, tu_ma_nguon));
        }

        /// <summary>
        /// Mọi <see cref="FieldKind"/> phải dịch được sang TIẾNG VIỆT. Nhánh <c>default</c> của
        /// ConfigDocGen trả về tên enum tiếng Anh, nên thêm kiểu thứ 11 mà quên dịch là chữ "Duration"
        /// hay "Color" trôi thẳng vào tài liệu bàn giao mà không ai hay. <see cref="ConfigDocGen.ToMarkdown"/>
        /// không bắt được ca này: kiểu mới chưa trường nào dùng thì không hiện ra để mà soi.
        /// </summary>
        [Fact]
        public void Moi_FieldKind_Deu_Duoc_Dich_Sang_Tieng_Viet()
        {
            foreach (FieldKind k in System.Enum.GetValues(typeof(FieldKind)))
            {
                string ten = ConfigDocGen.TenKieu(k);
                Assert.False(string.IsNullOrWhiteSpace(ten), $"FieldKind.{k} chưa có tên tiếng Việt");
                Assert.False(string.Equals(ten, k.ToString(), System.StringComparison.OrdinalIgnoreCase),
                    $"FieldKind.{k} rơi vào nhánh default của ConfigDocGen.TenKieu — tài liệu bàn giao sẽ "
                    + $"hiện nguyên chữ tiếng Anh '{ten}'. Thêm một 'case' dịch nó ra tiếng Việt.");
            }
        }

        /// <summary>Xuống dòng về cùng một kiểu, và bỏ dòng trắng thừa ở cuối file — CRLF/LF và một
        /// dấu xuống dòng thừa không phải là "tài liệu lệch mã nguồn".</summary>
        private static string ChuanHoa(string s)
            => (s ?? "").Replace("\r\n", "\n").Replace("\r", "\n").TrimEnd('\n');

        /// <summary>Chỉ ra DÒNG đầu tiên khác nhau — báo "hai chuỗi dài 8000 ký tự không bằng nhau"
        /// thì người đọc vẫn phải tự đi tìm.</summary>
        private static string DongLechDauTien(string tren_dia, string tu_ma_nguon)
        {
            var a = tren_dia.Split('\n');
            var b = tu_ma_nguon.Split('\n');
            for (int i = 0; i < System.Math.Max(a.Length, b.Length); i++)
            {
                string x = i < a.Length ? a[i] : "(hết file)";
                string y = i < b.Length ? b[i] : "(hết file)";
                if (x == y) continue;
                return $"Lệch từ dòng {i + 1}:\n  trên đĩa   : {Cat(x)}\n  từ mã nguồn: {Cat(y)}";
            }
            return "";
        }

        private static string Cat(string s) => s.Length <= 160 ? s : s.Substring(0, 160) + "…";

        /// <summary>Gốc repo: đi ngược từ thư mục chạy test tới khi gặp một thư mục vừa có "docs" vừa
        /// có "Server" — cùng khuôn với ScenarioLoader.ResolveDataDir và Program.ResolveDocsDir, vì số
        /// cấp phải lùi đổi theo cấu hình build.</summary>
        private static string GocRepo()
        {
            var d = new System.IO.DirectoryInfo(System.AppContext.BaseDirectory);
            for (int i = 0; i < 8 && d != null; i++, d = d.Parent)
                if (System.IO.Directory.Exists(System.IO.Path.Combine(d.FullName, "docs"))
                    && System.IO.Directory.Exists(System.IO.Path.Combine(d.FullName, "Server")))
                    return d.FullName;
            Assert.Fail($"không tìm thấy gốc repo (thư mục có cả docs/ và Server/) khi đi ngược từ {System.AppContext.BaseDirectory}");
            return null;
        }
    }
}
