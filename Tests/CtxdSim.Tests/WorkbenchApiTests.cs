using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;
using Ctxd.Server.Workbench;

namespace Ctxd.Tests
{
    /// <summary>Hợp đồng API của bàn công cụ web. Trang web KHÔNG tự khai bảng mô tả —
    /// nó hỏi máy chủ, nên hình dạng JSON này là hợp đồng phải giữ.</summary>
    public class WorkbenchApiTests
    {
        [Fact]
        public void Schema_Json_Co_Du_7_Bang_Va_Moi_Truong_Deu_Co_Nhan_Tieng_Viet()
        {
            var arr = JArray.Parse(WorkbenchApi.SchemaJson());

            Assert.Equal(Ctxd.Config.ConfigSchema.All.Count, arr.Count);
            foreach (var t in arr)
            {
                Assert.False(string.IsNullOrWhiteSpace((string)t["id"]));
                Assert.False(string.IsNullOrWhiteSpace((string)t["name"]));
                Assert.NotEmpty(t["fields"]);
                foreach (var f in t["fields"])
                {
                    Assert.False(string.IsNullOrWhiteSpace((string)f["name"]));
                    Assert.False(string.IsNullOrWhiteSpace((string)f["desc"]),
                        $"{t["id"]}.{f["name"]} thiếu mô tả");
                    Assert.False(string.IsNullOrWhiteSpace((string)f["kindVi"]),
                        $"{t["id"]}.{f["name"]} thiếu tên kiểu tiếng Việt");
                }
            }
        }

        [Fact]
        public void Schema_Json_Cho_Truong_Chon_Liet_Ke_Du_Gia_Tri_Hop_Le()
        {
            var arr = JArray.Parse(WorkbenchApi.SchemaJson());
            var cell = arr.First(t => (string)t["id"] == "cell");
            var troop = cell["fields"].First(f => (string)f["name"] == "Troop");

            var allowed = troop["allowed"].Select(x => (string)x).ToArray();
            Assert.Equal(new[] { "KyBinh", "ThuongBinh", "CungBinh", "ChienXa", "MuuSi" }, allowed);
        }

        [Fact]
        public void Schema_Json_Giu_Duoc_Tro_Toi_Dau_Cua_Truong_Tham_Chieu()
        {
            var arr = JArray.Parse(WorkbenchApi.SchemaJson());
            var general = arr.First(t => (string)t["id"] == "general");
            var fid = general["fields"].First(f => (string)f["name"] == "FormationId");

            Assert.Equal("formation", (string)fid["refTarget"]);
        }

        [Fact]
        public void Schema_Json_CO_Y_Khong_Xuat_EnumType()
        {
            // Khoá lại một chỗ CỐ TÌNH BỎ: FieldSpec.EnumType không có mặt trong JSON. Nó là
            // System.Type — thừa so với "allowed" (hai thứ luôn khai kèm nhau) và JSON hoá ra
            // chuỗi tên assembly vô nghĩa với JavaScript. Không có test này thì người soát sau
            // tưởng là sót và "sửa" thêm vào, kéo rác vào hợp đồng.
            var arr = JArray.Parse(WorkbenchApi.SchemaJson());
            foreach (var t in arr)
                foreach (var f in t["fields"])
                    Assert.Null(((JObject)f).Property("enumType"));
        }

        // ── Chặn đường dẫn: hàm THUẦN, test được ─────────────────────────────────
        //
        //  Từ task này bàn công cụ có quyền GHI FILE, nên một lỗ ở đây không còn là "lộ file"
        //  mà là GHI ĐÈ file bất kỳ trên máy người dùng. Vì vậy phần chặn phải tách khỏi
        //  HttpListener để soi được bằng bảng, chứ không chỉ thử tay bằng curl.

        [Theory]
        // Hợp lệ — phải QUA, nếu không thì công cụ vô dụng.
        [InlineData("roster.json", true)]
        [InlineData("stage_khanhvang.json", true)]
        [InlineData("Formations.JSON", true)]          // hoa thường không phải lý do từ chối
        // Vượt thư mục, dạng thô.
        [InlineData("..", false)]
        [InlineData("../roster.json", false)]
        [InlineData("..\\roster.json", false)]
        [InlineData("..%5c", false)]
        // Vượt thư mục, che bằng %xx — bắt được CHỈ KHI soi sau khi giải mã.
        [InlineData("%2e%2e", false)]
        [InlineData("%2e%2e%2f", false)]
        [InlineData("%2e%2e%2froster.json", false)]
        // Đường dẫn tuyệt đối.
        [InlineData("C:\\Windows\\System32\\x.json", false)]
        [InlineData("/etc/passwd", false)]
        // Có dấu phân cách = đi vào thư mục con, không phải một tên file.
        [InlineData("sub/roster.json", false)]
        [InlineData("sub\\roster.json", false)]
        // Tên rỗng / trắng.
        [InlineData("", false)]
        [InlineData("   ", false)]
        // Ngoài danh sách trắng đuôi.
        [InlineData("roster.txt", false)]
        [InlineData("roster", false)]
        [InlineData(".json", false)]                   // chỉ có đuôi, không có thân tên
        [InlineData("roster.json.bak", false)]
        public void Duong_Dan_Du_Lieu_Chi_Cho_Qua_Ten_File_Json_Nam_TRONG_Thu_Muc_Du_Lieu(string ten, bool mongDoi)
        {
            string dir = Path.Combine(Path.GetTempPath(), "ctxd_wb_path");
            bool ok = WorkbenchApi.SafeDataPath(dir, ten, out var full, out var err);

            Assert.Equal(mongDoi, ok);
            if (ok)
            {
                Assert.True(string.IsNullOrEmpty(err), "qua rồi thì không được kèm lời than");
                // Lưới cuối: đường dẫn thật PHẢI nằm trong thư mục dữ liệu.
                Assert.StartsWith(Path.GetFullPath(dir), full, StringComparison.OrdinalIgnoreCase);
            }
            else
            {
                Assert.False(string.IsNullOrEmpty(err), "từ chối thì phải nói VÌ SAO, không im lặng");
            }
        }

        [Fact]
        public void Duong_Dan_Du_Lieu_TU_CHOI_Ky_Tu_NUL_Cai_Ma_Windows_Cat_Chuoi_Tai_Do()
        {
            // "roster.json\0.txt": nhiều API Win32 cắt chuỗi ở NUL nên kiểm đuôi bằng phần đuôi
            // NHÌN THẤY sẽ bảo ".txt" hỏng, còn hệ điều hành lại mở "roster.json". Chặn thẳng.
            Assert.False(WorkbenchApi.SafeDataPath(Path.GetTempPath(), "roster.json\0.txt", out _, out var err));
            Assert.False(string.IsNullOrEmpty(err));
        }

        // ── Ghi file ─────────────────────────────────────────────────────────────

        [Fact]
        public void Ghi_File_Tao_Ban_Sao_Luu_Truoc_Khi_Ghi_De()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ctxd_wb_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string f = Path.Combine(dir, "roster.json");
                File.WriteAllText(f, "{\"Generals\":[]}");

                Assert.True(WorkbenchApi.WriteFile(dir, "roster.json", "{\"Generals\":[{\"Id\":\"x\"}]}", out var err), err);

                Assert.True(File.Exists(f + ".bak"), "phải sao lưu .bak trước khi ghi đè");
                Assert.Contains("\"x\"", File.ReadAllText(f));
                Assert.Contains("\"Generals\":[]", File.ReadAllText(f + ".bak"));
            }
            finally { Directory.Delete(dir, true); }
        }

        [Theory]
        [InlineData("../Program.cs")]
        [InlineData("sub/roster.json")]
        [InlineData("roster.txt")]
        [InlineData("")]
        public void Ghi_File_TU_CHOI_Ten_Nguy_Hiem(string ten)
        {
            string dir = Path.GetTempPath();
            Assert.False(WorkbenchApi.WriteFile(dir, ten, "{}", out _));
        }

        [Fact]
        public void Ghi_File_TU_CHOI_JSON_Hong_De_Khong_Pha_File_Dang_Chay()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ctxd_wb_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string f = Path.Combine(dir, "roster.json");
                File.WriteAllText(f, "{\"Generals\":[]}");

                Assert.False(WorkbenchApi.WriteFile(dir, "roster.json", "{ hong hoc", out var err));
                Assert.False(string.IsNullOrEmpty(err));
                Assert.Equal("{\"Generals\":[]}", File.ReadAllText(f));   // file cũ KHÔNG bị đụng
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void Ghi_File_TU_CHOI_JSON_Hop_Le_Nhung_Khong_Phai_Doi_Tuong_Goc()
        {
            // "[1,2,3]" và "123" đều là JSON đúng cú pháp nhưng KHÔNG file config nào có dạng đó —
            // nạp lên là danh sách rỗng, im lặng. Chặn ngay chứ đừng để người dùng lưu được.
            string dir = Path.Combine(Path.GetTempPath(), "ctxd_wb_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                Assert.False(WorkbenchApi.WriteFile(dir, "roster.json", "[1,2,3]", out var e1));
                Assert.False(string.IsNullOrEmpty(e1));
                Assert.False(WorkbenchApi.WriteFile(dir, "roster.json", "123", out var e2));
                Assert.False(string.IsNullOrEmpty(e2));
                Assert.False(File.Exists(Path.Combine(dir, "roster.json")));
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void Ghi_Formations_Giu_Dinh_Dang_MOT_DONG_MOI_O()
        {
            // Định dạng một-dòng-mỗi-ô của formations.json là thứ đã phải sửa hẳn một vòng mới có
            // (FormationLoader.ToJson). Ghi thẳng chuỗi thô mà người dùng gửi lên sẽ phá nó ngay lần
            // lưu ĐẦU TIÊN — nên đường ghi phải nạp qua DTO rồi kết xuất lại bằng ToJson.
            string dir = Path.Combine(Path.GetTempPath(), "ctxd_wb_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                // Cố tình gửi lên bản "mỗi trường một dòng" — đúng thứ trình duyệt hay sinh ra.
                string xau = JObject.Parse(@"{ 'Formations': [ { 'Id': 'thunghiem', 'Name': 'Thử',
                                 'Cells': [ { 'X': 1.0, 'Y': 2.0, 'Row': 0 },
                                            { 'X': -1.0, 'Y': 2.0, 'Row': 1 } ] } ] }")
                             .ToString(Newtonsoft.Json.Formatting.Indented);
                Assert.Contains("\n", xau);

                Assert.True(WorkbenchApi.WriteFile(dir, "formations.json", xau, out var err), err);

                string daGhi = File.ReadAllText(Path.Combine(dir, "formations.json"));
                var dongCoO = daGhi.Split('\n').Where(l => l.Contains("\"X\"")).ToList();
                Assert.Equal(2, dongCoO.Count);
                // Mỗi ô nằm TRỌN trên một dòng: X, Y, Row cùng dòng và dòng đó tự đóng ngoặc.
                foreach (var d in dongCoO)
                {
                    Assert.Contains("\"Y\"", d);
                    Assert.Contains("\"Row\"", d);
                    Assert.Contains("}", d);
                }
                // Vẫn phải là JSON nạp lại được, không chỉ đẹp mắt.
                Assert.Equal("thunghiem", (string)JObject.Parse(daGhi)["Formations"][0]["Id"]);
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void Ghi_Lai_Formations_THAT_Khong_Lam_Xao_Tron_File()
        {
            // Lưới đi kèm cái trên: đúng khuôn thì chưa đủ, lưu lại y nguyên bản đang có cũng phải ra
            // ĐÚNG TỪNG BYTE. Nếu test này đỏ nghĩa là đường lưu sẽ nắn lại file thật ngay lần bấm Lưu
            // đầu tiên — người dùng mở git diff ra thấy cả trăm dòng đổi mà mình chưa sửa gì.
            string src = Path.Combine(Ctxd.Server.ScenarioLoader.ResolveDataDir(), "formations.json");
            string goc = File.ReadAllText(src);

            string dir = Path.Combine(Path.GetTempPath(), "ctxd_wb_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                Assert.True(WorkbenchApi.WriteFile(dir, "formations.json", goc, out var err), err);
                // So sau khi chuẩn hoá xuống dòng: git trên Windows có thể đã đổi CRLF/LF của bản trên đĩa,
                // đó là chuyện của git chứ không phải chuyện định dạng mà test này canh.
                Assert.Equal(goc.Replace("\r\n", "\n"),
                             File.ReadAllText(Path.Combine(dir, "formations.json")).Replace("\r\n", "\n"));
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void Doc_File_Tra_Noi_Dung_THO_Va_Tra_Null_Khi_Ten_Xau_Hoac_Thieu_File()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ctxd_wb_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                File.WriteAllText(Path.Combine(dir, "roster.json"), "{\n  \"Generals\": []\n}\n");

                // Thô = từng ký tự như trên đĩa, KHÔNG đi qua vòng parse-rồi-in-lại: người dùng đang
                // sửa file bằng tay, xuống dòng và thụt lề của họ là một phần công sức.
                Assert.Equal("{\n  \"Generals\": []\n}\n", WorkbenchApi.ReadFile(dir, "roster.json"));
                Assert.Null(WorkbenchApi.ReadFile(dir, "../Program.cs"));
                Assert.Null(WorkbenchApi.ReadFile(dir, "khongco.json"));
            }
            finally { Directory.Delete(dir, true); }
        }

        // ── Liệt kê file ─────────────────────────────────────────────────────────

        [Fact]
        public void Liet_Ke_File_Phan_Loai_Dung_Bon_Kieu_Va_Bo_Qua_File_Khong_Phai_Json()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ctxd_wb_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                foreach (var t in new[] { "roster.json", "formations.json", "stages.json",
                                          "stage_khanhvang.json", "scenario.json" })
                    File.WriteAllText(Path.Combine(dir, t), "{}");
                File.WriteAllText(Path.Combine(dir, "formations.json.bak"), "{}");   // bản sao lưu, KHÔNG phải file config
                File.WriteAllText(Path.Combine(dir, "ghichu.txt"), "x");

                var arr = JArray.Parse(WorkbenchApi.ListFiles(dir));
                var kieu = arr.ToDictionary(x => (string)x["name"], x => (string)x["type"]);

                Assert.Equal(5, arr.Count);
                Assert.Equal("roster", kieu["roster.json"]);
                Assert.Equal("formations", kieu["formations.json"]);
                Assert.Equal("stages", kieu["stages.json"]);
                Assert.Equal("scenario", kieu["stage_khanhvang.json"]);
                Assert.Equal("scenario", kieu["scenario.json"]);
                // Ba file gốc lên đầu theo thứ tự CỐ ĐỊNH — menu nhảy chỗ giữa hai lần mở trang là
                // thứ làm người dùng bấm nhầm file.
                Assert.Equal(new[] { "roster.json", "formations.json", "stages.json" },
                             arr.Take(3).Select(x => (string)x["name"]).ToArray());
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void Liet_Ke_File_Thieu_Thu_Muc_Thi_Mang_RONG_Chu_Khong_Nem()
        {
            var arr = JArray.Parse(WorkbenchApi.ListFiles(
                Path.Combine(Path.GetTempPath(), "ctxd_khong_ton_tai_" + Guid.NewGuid().ToString("N"))));
            Assert.Empty(arr);
        }

        // ── Soát lỗi ─────────────────────────────────────────────────────────────

        [Fact]
        public void Validate_Json_Tra_Ve_Mang_Rong_Khi_Du_Lieu_That_SACH()
        {
            string dir = Ctxd.Server.ScenarioLoader.ResolveDataDir();
            var arr = JArray.Parse(WorkbenchApi.ValidateJson(dir, null));
            Assert.Empty(arr);
        }

        [Fact]
        public void Validate_Json_Tra_Du_Nam_Khoa_Cho_Moi_Phat_Hien()
        {
            string dir = Path.Combine(Path.GetTempPath(), "ctxd_wb_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                File.WriteAllText(Path.Combine(dir, "roster.json"),
                    "{ \"Generals\": [ { \"Id\": \"x\", \"Troop\": \"BoBinh\", \"TroopCapacity\": 9000 } ] }");

                var arr = JArray.Parse(WorkbenchApi.ValidateJson(dir, null));
                var loi = arr.First(x => (string)x["path"] == "Generals[0].Troop");

                Assert.Equal("Error", (string)loi["level"]);
                Assert.Equal("roster.json", (string)loi["file"]);
                Assert.False(string.IsNullOrWhiteSpace((string)loi["message"]));
                Assert.Contains("ThuongBinh", (string)loi["suggestion"]);
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void Validate_Json_BAO_File_Hong_Cu_Phap_Chu_Khong_Nem()
        {
            // Một dấu phẩy thừa không được làm câm cả lượt soát, và càng không được làm 500 cả
            // máy chủ — người dùng phải thấy CHÍNH cái file mình vừa làm hỏng.
            string dir = Path.Combine(Path.GetTempPath(), "ctxd_wb_" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                File.WriteAllText(Path.Combine(dir, "roster.json"), "{ hong hoc");
                File.WriteAllText(Path.Combine(dir, "stage_hong.json"), "{ cung hong");

                var arr = JArray.Parse(WorkbenchApi.ValidateJson(dir, null));

                Assert.Contains(arr, x => (string)x["file"] == "roster.json" && (string)x["level"] == "Error");
                Assert.Contains(arr, x => (string)x["file"] == "stage_hong.json" && (string)x["level"] == "Error");
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void Validate_Json_Thieu_Thu_Muc_Thi_Mang_RONG_Chu_Khong_Nem()
        {
            var arr = JArray.Parse(WorkbenchApi.ValidateJson(
                Path.Combine(Path.GetTempPath(), "ctxd_khong_ton_tai_" + Guid.NewGuid().ToString("N")), null));
            Assert.Empty(arr);
        }

        // ── Kho ngoại hình + FX ──────────────────────────────────────────────────

        [Fact]
        public void Art_Json_Liet_Ke_Ma_Ngoai_Hinh_Va_FX_That_Trong_Repo()
        {
            string root = WorkbenchApi.RepoRootFromDataDir(Ctxd.Server.ScenarioLoader.ResolveDataDir());
            var o = JObject.Parse(WorkbenchApi.ArtJson(root));

            var visuals = o["visualIds"].Select(x => (string)x).ToArray();
            var fx = o["fx"].Select(x => (string)x).ToArray();

            // Mã ngoại hình = phần sau "unit_" của tên file, KHÔNG kèm "unit_" cũng không kèm ".asset"
            // — đó là đúng chuỗi người dùng gõ vào trường VisualId.
            Assert.Contains("10", visuals);
            Assert.Contains("1001", visuals);
            Assert.DoesNotContain(visuals, v => v.StartsWith("unit_") || v.EndsWith(".asset"));
            // Đường dẫn FX tương đối, dấu gạch xuôi, bỏ đuôi — đúng chuỗi khai trong config.
            Assert.Contains("eff/formation/att/top/1", fx);
            Assert.DoesNotContain(fx, f => f.Contains("\\") || f.EndsWith(".prefab"));
        }

        [Fact]
        public void Art_Json_Thieu_Thu_Muc_Thi_Hai_Mang_RONG_Chu_Khong_Nem()
        {
            var o = JObject.Parse(WorkbenchApi.ArtJson(
                Path.Combine(Path.GetTempPath(), "ctxd_khong_ton_tai_" + Guid.NewGuid().ToString("N"))));
            Assert.Empty(o["visualIds"]);
            Assert.Empty(o["fx"]);
        }
    }
}
