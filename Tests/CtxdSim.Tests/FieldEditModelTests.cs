using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;
using Ctxd.Config;
using Ctxd.Server;

namespace Ctxd.Tests
{
    /// <summary>
    /// Nửa LOGIC của bộ vẽ ô nhập: đọc/ghi giá trị trên cây JSON thô, dựng danh sách chọn, kể ra
    /// khoá lạ. Phần vẽ (<c>FieldDrawer</c>) cần cả Unity mới chạy nên không test được — đó chính là
    /// lý do mọi quyết định "ghi cái gì xuống file" phải nằm ở đây.
    /// </summary>
    public class FieldEditModelTests
    {
        static FieldSpec Truong(string loai, string ten)
        {
            var spec = ConfigSchema.Get(loai);
            Assert.NotNull(spec);
            var f = spec.Field(ten);
            Assert.True(f != null, $"bảng mô tả '{loai}' không có trường '{ten}'");
            return f;
        }

        // ---------- tra khoá không phân biệt hoa thường ----------

        /// <summary>
        /// <c>JObject</c> tra khoá CÓ phân biệt hoa thường, còn Newtonsoft nạp vào DTO thì KHÔNG.
        /// File gõ <c>"troop"</c> vẫn chạy được trong game; nếu công cụ cứ thế thêm <c>"Troop"</c>
        /// thì file có HAI khoá cùng nghĩa và không ai đoán được cái nào thắng lúc nạp.
        /// </summary>
        [Fact]
        public void Ghi_De_Len_Dung_Khoa_Da_Co_Du_Go_Khac_Hoa_Thuong()
        {
            var o = JObject.Parse("{ \"troop\": \"KyBinh\" }");
            var f = Truong("general", "Troop");

            Assert.Equal("troop", FieldEditModel.TenKhoaThat(o, "Troop"));
            Assert.Equal("KyBinh", FieldEditModel.LayChu(o, f));

            Assert.True(FieldEditModel.DatChu(o, f, "CungBinh"));
            Assert.Single(o.Properties());                       // KHÔNG đẻ thêm khoá thứ hai
            Assert.Equal("troop", ((JProperty)o.First).Name);    // và giữ nguyên cách người ta gõ
            Assert.Equal("CungBinh", FieldEditModel.LayChu(o, f));
        }

        [Fact]
        public void Khoa_Moi_Thi_Dung_Ten_Chuan_Cua_Bang_Mo_Ta()
        {
            var o = new JObject();
            Assert.True(FieldEditModel.DatChu(o, Truong("general", "Troop"), "MuuSi"));
            Assert.Equal("Troop", ((JProperty)o.First).Name);
        }

        [Fact]
        public void Vang_Mat_Va_Khai_Null_Di_Chung_Mot_Duong()
        {
            var f = Truong("general", "DisplayName");
            Assert.Null(FieldEditModel.Lay(new JObject(), f));
            Assert.Null(FieldEditModel.Lay(JObject.Parse("{ \"DisplayName\": null }"), f));
            Assert.False(FieldEditModel.Co(JObject.Parse("{ \"DisplayName\": null }"), f));
            Assert.Equal("", FieldEditModel.LayChu(JObject.Parse("{ \"DisplayName\": null }"), f));
        }

        // ---------- ghi: chỉ báo "đã đổi" khi THẬT SỰ đổi ----------

        /// <summary>
        /// Ô nhập số của IMGUI round-trip qua chuỗi MỖI FRAME. Nếu ghi lại cùng một giá trị mà vẫn
        /// báo "đã đổi" thì cửa sổ tự bật "● chưa lưu" dù chưa ai chạm vào gì — và người dùng quen
        /// mắt, rồi bỏ qua cả lần báo THẬT.
        /// </summary>
        [Fact]
        public void Ghi_Lai_Dung_Gia_Tri_Cu_KHONG_Tinh_La_Doi()
        {
            var o = JObject.Parse("{ \"NormalAtk\": 640, \"FiveStar\": true, \"Id\": \"guanyu\" }");

            Assert.False(FieldEditModel.DatSo(o, Truong("general", "NormalAtk"), 640d));
            Assert.False(FieldEditModel.DatDungSai(o, Truong("general", "FiveStar"), true));
            Assert.False(FieldEditModel.DatChu(o, Truong("general", "Id"), "guanyu"));

            Assert.True(FieldEditModel.DatSo(o, Truong("general", "NormalAtk"), 641d));
        }

        /// <summary>Ô nhập số trả về <c>double</c>, nên ghi thẳng là biến MỌI chỉ số nguyên trong
        /// roster thành <c>640.0</c> ngay lần Lưu đầu — một diff dài dằng dặc không đổi chút nghĩa nào.</summary>
        [Fact]
        public void So_Tron_Duoc_Ghi_Thanh_So_Nguyen()
        {
            var o = new JObject();
            var f = Truong("general", "NormalAtk");

            FieldEditModel.DatSo(o, f, 640d);
            Assert.Equal(JTokenType.Integer, o["NormalAtk"].Type);
            Assert.Equal("{\"NormalAtk\":640}", o.ToString(Newtonsoft.Json.Formatting.None));

            FieldEditModel.DatSo(o, f, 0.14d);
            Assert.Equal(JTokenType.Float, o["NormalAtk"].Type);
        }

        /// <summary>"Bỏ trống = dùng mặc định" là quy ước của cả bộ config, nên ô nhập xoá trắng phải
        /// XOÁ HẲN khoá. Để lại <c>""</c> là ghi vào file một điều vô nghĩa mà người đọc sau lại
        /// tưởng là cố ý.</summary>
        [Fact]
        public void Xoa_Trang_O_Nhap_Thi_Xoa_Han_Khoa()
        {
            var o = JObject.Parse("{ \"DisplayName\": \"Quan Vũ\" }");
            var f = Truong("general", "DisplayName");

            Assert.True(FieldEditModel.DatChu(o, f, "   "));
            Assert.Empty(o.Properties());
            Assert.False(FieldEditModel.DatChu(o, f, ""));      // đã trống rồi thì không phải "đổi"
        }

        [Fact]
        public void Ep_Kieu_Rong_Tay_Y_Het_Newtonsoft()
        {
            var o = JObject.Parse("{ \"NormalAtk\": \"640\", \"Rows\": \"4\", \"FiveStar\": \"true\", "
                                + "\"Level\": 1.9, \"Formation\": [] }");
            Assert.Equal(640d, FieldEditModel.LaySo(o, Truong("general", "NormalAtk")));
            Assert.Equal(4L, FieldEditModel.LayNguyen(o, Truong("general", "Rows")));
            Assert.True(FieldEditModel.LayDungSai(o, Truong("general", "FiveStar")));
            Assert.Equal(1L, FieldEditModel.LayNguyen(o, Truong("general", "Level")));

            // Hình dạng KHÔNG ép nổi thì trả mặc định chứ không được ném — cửa sổ Editor phải mở lên
            // được cho người dùng còn nhìn thấy chỗ sai.
            Assert.Equal(-1d, FieldEditModel.LaySo(o, Truong("general", "Formation"), -1d));
        }

        // ---------- danh sách chọn ----------

        [Fact]
        public void Danh_Sach_Chon_Co_Muc_Chua_Khai_O_Dau()
        {
            var f = Truong("general", "Troop");
            var ds = FieldEditModel.DungDanhSachChon(f, "", f.Allowed);

            Assert.Equal(f.Allowed.Length + 1, ds.Nhan.Length);
            Assert.Null(ds.GiaTri[0]);                       // chọn mục đầu = XOÁ khoá
            Assert.Equal(0, ds.ChiSo);
            Assert.False(ds.DangChonGiaTriLa);
            Assert.Contains(f.Default, ds.Nhan[0]);          // nhãn nói luôn mặc định là gì
        }

        [Fact]
        public void Danh_Sach_Chon_Tro_Dung_Muc_Dang_Co()
        {
            var f = Truong("general", "Troop");
            var ds = FieldEditModel.DungDanhSachChon(f, "cungbinh", f.Allowed);   // không phân biệt hoa thường
            Assert.Equal("CungBinh", FieldEditModel.GiaTriTai(ds, ds.ChiSo));
            Assert.False(ds.DangChonGiaTriLa);
        }

        /// <summary>
        /// Giá trị lạ (ai đó gõ tay sai trong file) phải được GHÉP THÊM kèm dấu cảnh báo, KHÔNG bị
        /// lặng lẽ nắn về mặc định. Nắn im lặng nghĩa là: người dùng mở tướng lên xem, chưa sửa gì,
        /// bấm Lưu — và một dòng họ gõ tay biến mất.
        /// </summary>
        [Fact]
        public void Gia_Tri_La_Duoc_Giu_Lai_Kem_Canh_Bao()
        {
            var f = Truong("general", "Troop");
            var ds = FieldEditModel.DungDanhSachChon(f, "BoBinh", f.Allowed);   // bẫy kinh điển

            Assert.True(ds.DangChonGiaTriLa);
            Assert.Equal("BoBinh", FieldEditModel.GiaTriTai(ds, ds.ChiSo));
            Assert.Contains("BoBinh", ds.Nhan[ds.ChiSo]);
            Assert.Equal(f.Allowed.Length + 2, ds.Nhan.Length);
        }

        /// <summary>Danh sách chọn của IMGUI đổi số mục giữa hai frame, nên tra ngoài khoảng là
        /// chuyện thường — và tuyệt đối không được ném giữa lần vẽ.</summary>
        [Fact]
        public void Tra_Ngoai_Khoang_Tra_Ve_Null_Chu_Khong_Nem()
        {
            var f = Truong("general", "Troop");
            var ds = FieldEditModel.DungDanhSachChon(f, "", f.Allowed);
            Assert.Null(FieldEditModel.GiaTriTai(ds, -1));
            Assert.Null(FieldEditModel.GiaTriTai(ds, 999));
            Assert.Null(FieldEditModel.GiaTriTai(null, 0));
        }

        // ---------- thiếu bắt buộc / khoá lạ ----------

        [Fact]
        public void Thieu_Bat_Buoc_Dung_Mot_Luat_Voi_Bo_Soat_Loi()
        {
            var f = Truong("general", "Id");
            Assert.True(f.Required);
            Assert.True(FieldEditModel.ThieuBatBuoc(new JObject(), f));
            Assert.True(FieldEditModel.ThieuBatBuoc(JObject.Parse("{ \"Id\": null }"), f));
            Assert.True(FieldEditModel.ThieuBatBuoc(JObject.Parse("{ \"Id\": \"  \" }"), f));
            Assert.False(FieldEditModel.ThieuBatBuoc(JObject.Parse("{ \"Id\": \"guanyu\" }"), f));

            // Trường KHÔNG bắt buộc thì bỏ trống là chuyện bình thường, đừng tô đỏ.
            Assert.False(FieldEditModel.ThieuBatBuoc(new JObject(), Truong("general", "DisplayName")));
        }

        /// <summary>Form dựng theo bảng mô tả nên khoá lạ KHÔNG sinh ra ô nhập nào — không kể ra thì
        /// người dùng không có cách nào thấy nó tồn tại, mà game thì đang vứt nó đi trong im lặng.</summary>
        [Fact]
        public void Khoa_La_Duoc_Ke_Ra_Theo_Dung_Thu_Tu_Trong_File()
        {
            var o = JObject.Parse("{ \"Id\": \"x\", \"Trooop\": \"KyBinh\", \"Rows\": 4, \"ghiChu\": 1 }");
            var la = FieldEditModel.KhoaLa(o, ConfigSchema.Get("general"));
            Assert.Equal(new[] { "Trooop", "ghiChu" }, la.ToArray());
        }

        [Fact]
        public void Chu_Giai_Lay_Nguyen_Van_Bang_Mo_Ta()
        {
            var f = Truong("general", "Troop");
            string s = FieldEditModel.ChuGiai(f);
            Assert.Contains(f.Desc, s);
            Assert.Contains(f.Default, s);
            Assert.Equal(f.Name, FieldEditModel.Nhan(f));

            Assert.Contains("BẮT BUỘC", FieldEditModel.ChuGiai(Truong("general", "Id")));
        }

        // ---------- vòng tròn trên DỮ LIỆU THẬT ----------

        /// <summary>
        /// Mở tướng THẬT từ <c>roster.json</c>, sửa một trường rồi kiểm rằng KHÔNG mất trường nào
        /// khác — kể cả khoá lạ. Đây đúng là lý do cả tầng này làm việc trên <c>JObject</c> chứ không
        /// trên DTO: DTO nuốt khoá lạ trong im lặng, và lần Lưu đầu tiên là xoá mất dòng người ta gõ.
        /// </summary>
        [Fact]
        public void Sua_Mot_Truong_Tren_Roster_That_KHONG_Danh_Roi_Gi()
        {
            string duong = Path.Combine(ScenarioLoader.ResolveDataDir(), "roster.json");
            Assert.True(File.Exists(duong), "không thấy roster.json thật: " + duong);

            var goc = JObject.Parse(File.ReadAllText(duong));
            var arr = (JArray)goc["Generals"];
            Assert.NotEmpty(arr);

            var g = (JObject)arr[0];
            g["ghiChuLa"] = "đừng đánh rơi tôi";           // khoá lạ do người dùng gõ tay
            int soKhoaTruoc = g.Properties().Count();

            Assert.True(FieldEditModel.DatSo(g, Truong("general", "NormalAtk"), 999d));
            Assert.Equal(soKhoaTruoc, g.Properties().Count());
            Assert.Equal("đừng đánh rơi tôi", (string)g["ghiChuLa"]);
            Assert.Equal("guanyu", (string)g["Id"]);
        }
    }
}
