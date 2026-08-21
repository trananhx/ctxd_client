using System;
using System.IO;
using Newtonsoft.Json.Linq;
using Xunit;
using Ctxd.Config;
using Ctxd.Server;

namespace Ctxd.Tests
{
    /// <summary>
    /// Kết xuất cây JSON CHO NGƯỜI ĐỌC. Định dạng ở đây là MỘT PHẦN CỦA TÍNH NĂNG: chủ dự án sửa
    /// các file này trực tiếp và bàn giao cho người khác config — cùng lý do đã tốn hẳn một vòng sửa
    /// ở <c>FormationLoader.ToJson</c>.
    /// <para>Cái phải khoá chặt nhất KHÔNG phải là hình thức mà là NỘI DUNG: một lần Lưu đi qua đúng
    /// đường này, nên rơi mất gì ở đây là rơi mất trên đĩa.</para>
    /// </summary>
    public class ConfigDocJsonTests
    {
        sealed class TempDir : IDisposable
        {
            public readonly string Path;
            public TempDir()
            {
                Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(),
                                              "ctxd_docjson_" + Guid.NewGuid().ToString("N"));
                Directory.CreateDirectory(Path);
            }
            public string File(string ten) => System.IO.Path.Combine(Path, ten);
            public void Dispose() { try { Directory.Delete(Path, true); } catch { } }
        }

        // ---------- nội dung không suy suyển ----------

        /// <summary>Đi qua MỌI file cấu hình THẬT của dự án. Một bộ kết xuất chỉ chạy trên dữ liệu
        /// bịa là bộ kết xuất chưa ai dùng thử.</summary>
        [Fact]
        public void Ket_Xuat_Roi_Nap_Lai_KHONG_Doi_Mot_Chut_Noi_Dung_Tren_MOI_FILE_THAT()
        {
            string dir = ScenarioLoader.ResolveDataDir();
            var files = Directory.GetFiles(dir, "*.json");
            Assert.True(files.Length >= 5, "thư mục dữ liệu thật quá ít file: " + dir);

            foreach (string duong in files)
            {
                var goc = JObject.Parse(File.ReadAllText(duong));
                var lai = JObject.Parse(ConfigDocStore.ToJsonNguoiDoc(goc));
                Assert.True(JToken.DeepEquals(goc, lai),
                    "kết xuất làm đổi nội dung của " + System.IO.Path.GetFileName(duong));
            }
        }

        /// <summary>Kết xuất phải BẤT ĐỘNG: xếp lại lần thứ hai không được đổi thêm một ký tự nào.
        /// Không thì mỗi lần bấm Lưu lại sinh một diff mới dù chẳng ai sửa gì.</summary>
        [Fact]
        public void Ket_Xuat_Hai_Lan_Ra_Y_Het_Nhau()
        {
            string dir = ScenarioLoader.ResolveDataDir();
            foreach (string duong in Directory.GetFiles(dir, "*.json"))
            {
                string mot = ConfigDocStore.ToJsonNguoiDoc(JObject.Parse(File.ReadAllText(duong)));
                string hai = ConfigDocStore.ToJsonNguoiDoc(JObject.Parse(mot));
                Assert.Equal(mot, hai);
            }
        }

        // ---------- hình thức ----------

        /// <summary>Khối NGẮN gộp một dòng. Đây là cả lý do tồn tại của hàm này:
        /// <c>Formatting.Indented</c> nở <c>TerrainBonus</c> thành bốn dòng và <c>Formation</c> của
        /// Trương Phi thành bốn mươi dòng.</summary>
        [Fact]
        public void Khoi_Ngan_Gop_Mot_Dong()
        {
            // Đủ dài để khối NGOÀI phải xuống dòng, còn hai khối trong thì vẫn gộp được.
            string s = ConfigDocStore.ToJsonNguoiDoc(JObject.Parse(
                "{ \"Id\": \"guanyu\", \"DisplayName\": \"Quan Vũ\", \"Troop\": \"KyBinh\", "
              + "\"NormalAtk\": 640, \"NormalDef\": 320, \"TacticAtk\": 600, \"TacticDef\": 300, "
              + "\"TerrainBonus\": { \"Plain\": 0.25, \"City\": 0.25 }, "
              + "\"TroopFilter\": [\"CungBinh\", \"ChienXa\"] }"));

            Assert.Contains("\n  \"TerrainBonus\": { \"Plain\": 0.25, \"City\": 0.25 },\n", s);
            Assert.Contains("\n  \"TroopFilter\": [\"CungBinh\", \"ChienXa\"]\n", s);
        }

        /// <summary>Cùng một đối tượng phải được viết theo MỘT lối, dù nó nằm trong khối đã gộp hay
        /// chưa — hai lối viết cho cùng một thứ là người đọc file bắt đầu đoán xem chúng khác nhau
        /// chỗ nào.</summary>
        [Fact]
        public void Khoi_Long_Trong_Khoi_Da_Gop_Van_Viet_Cung_Mot_Loi()
        {
            Assert.Equal("{ \"a\": { \"b\": 1 }, \"c\": [1, 2] }\n",
                ConfigDocStore.ToJsonNguoiDoc(JObject.Parse("{ \"a\": { \"b\": 1 }, \"c\": [1,2] }")));
        }

        [Fact]
        public void Khoi_Dai_Thi_Xuong_Dong()
        {
            var g = new JObject();
            for (int i = 0; i < 20; i++) g["truong_rat_dai_so_" + i] = 123456;
            string s = ConfigDocStore.ToJsonNguoiDoc(new JObject { ["G"] = g });

            Assert.Contains("\"G\": {\n", s);
            Assert.Contains("\n    \"truong_rat_dai_so_0\": 123456,\n", s);
        }

        /// <summary><c>"MainTactic"</c> viết tay trong roster.json là khối được gộp một dòng dài nhất —
        /// bề rộng tối đa chọn ra chính là để giữ nó nằm gọn một dòng.</summary>
        [Fact]
        public void MainTactic_Cua_Quan_Vu_Van_Nam_Gon_Mot_Dong()
        {
            string s = ConfigDocStore.ToJsonNguoiDoc(
                JObject.Parse(File.ReadAllText(
                    System.IO.Path.Combine(ScenarioLoader.ResolveDataDir(), "roster.json"))));

            Assert.Contains("\"MainTactic\": { \"Id\": \"wushen\", \"Name\": \"Võ Thần Phụ Thể\", ", s);
        }

        /// <summary>Xuống dòng LF, không CRLF, và kết thúc bằng một dòng trống — đúng luật
        /// <c>Server/data/*.json text eol=lf</c> trong .gitattributes. Sai chỗ này thì mọi test
        /// so-từng-byte sẽ ĐỎ sau một lần clone mới trên Windows.</summary>
        [Fact]
        public void Xuong_Dong_LF_Va_Ket_Thuc_Bang_Mot_Dong_Trong()
        {
            string s = ConfigDocStore.ToJsonNguoiDoc(JObject.Parse("{ \"a\": { \"b\": 1 }, \"c\": [1,2] }"));
            Assert.DoesNotContain("\r", s);
            Assert.EndsWith("\n", s);
        }

        /// <summary>Chữ tiếng Việt KHÔNG được thoát thành <c>ủ</c>: file cấu hình là thứ người
        /// ta đọc bằng mắt, mà một dãy mã unicode thì không ai đọc nổi.</summary>
        [Fact]
        public void Chu_Tieng_Viet_Giu_Nguyen_Chu_Khong_Thoat_Ra_Ma_Unicode()
        {
            string s = ConfigDocStore.ToJsonNguoiDoc(JObject.Parse("{ \"DisplayName\": \"Quan Vũ\" }"));
            Assert.Contains("Quan Vũ", s);
            Assert.DoesNotContain("\\u", s);
        }

        /// <summary>Tên khoá phải được thoát ĐÚNG CÁCH. Tự ghép dấu ngoặc kép quanh nó thì một khoá
        /// có dấu nháy trong tên đủ làm hỏng cả file — và file hỏng là cả game không nạp được.</summary>
        [Fact]
        public void Ten_Khoa_La_Van_Thoat_Dung_De_File_Khong_Hong()
        {
            var o = new JObject();
            o["khoá \" có nháy"] = 1;
            o["dòng\nmới"] = 2;

            string s = ConfigDocStore.ToJsonNguoiDoc(o);
            var lai = JObject.Parse(s);            // ném ở đây nghĩa là ta vừa sinh ra một file hỏng
            Assert.True(JToken.DeepEquals(o, lai));
        }

        [Fact]
        public void Cay_Rong_Va_Null_Khong_Lam_Sap()
        {
            Assert.Equal("{}\n", ConfigDocStore.ToJsonNguoiDoc(null));
            Assert.Equal("{}\n", ConfigDocStore.ToJsonNguoiDoc(new JObject()));
            Assert.Contains("\"a\": []", ConfigDocStore.ToJsonNguoiDoc(JObject.Parse("{ \"a\": [] }")));
            Assert.Contains("\"a\": {}", ConfigDocStore.ToJsonNguoiDoc(JObject.Parse("{ \"a\": {} }")));
            Assert.Contains("\"a\": null", ConfigDocStore.ToJsonNguoiDoc(JObject.Parse("{ \"a\": null }")));
        }

        // ---------- đọc / ghi ----------

        [Fact]
        public void Doc_Cay_JSON_Tho_Bao_Loi_Ro_Rang()
        {
            using (var t = new TempDir())
            {
                string loi;
                Assert.Null(ConfigDocStore.ReadJObject(t.Path, "khong-co.json", out loi));
                Assert.Contains("không đọc được", loi);

                File.WriteAllText(t.File("hong.json"), "{ \"a\": ");
                Assert.Null(ConfigDocStore.ReadJObject(t.Path, "hong.json", out loi));
                Assert.Contains("không phải JSON hợp lệ", loi);

                File.WriteAllText(t.File("tot.json"), "{ \"a\": 1 }");
                Assert.NotNull(ConfigDocStore.ReadJObject(t.Path, "tot.json", out loi));
                Assert.Equal("", loi);
            }
        }

        /// <summary>Ghi cây JSON vẫn phải đi qua HẾT chốt chặn của <c>Write</c> — tên file lạ không
        /// được lọt, và ghi đè thì phải để lại đường lùi.</summary>
        [Fact]
        public void Ghi_Cay_JSON_Van_Qua_Du_Chot_Chan()
        {
            using (var t = new TempDir())
            {
                string loi;
                Assert.False(ConfigDocStore.WriteJObject(t.Path, "../thoat.json", new JObject(), out loi));
                Assert.False(ConfigDocStore.WriteJObject(t.Path, "x.json", null, out loi));
                Assert.Contains("không có nội dung", loi);

                Assert.True(ConfigDocStore.WriteJObject(t.Path, "x.json", JObject.Parse("{\"a\":1}"), out loi), loi);
                Assert.False(File.Exists(t.File("x.json.bak")));   // lần ghi ĐẦU: chưa có gì để lùi

                Assert.True(ConfigDocStore.WriteJObject(t.Path, "x.json", JObject.Parse("{\"a\":2}"), out loi), loi);
                Assert.True(File.Exists(t.File("x.json.bak")));
                Assert.Contains("\"a\": 1", File.ReadAllText(t.File("x.json.bak")));
                Assert.Contains("\"a\": 2", File.ReadAllText(t.File("x.json")));
            }
        }
    }
}
