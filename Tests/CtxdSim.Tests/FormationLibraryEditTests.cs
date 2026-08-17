using System;
using System.Collections.Generic;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;
using Ctxd.Config;
using Ctxd.Server;

namespace Ctxd.Tests
{
    /// <summary>
    /// Khoá ngữ nghĩa của <see cref="FormationLibraryEdit"/> — chùm luật của cột "Thư viện đội
    /// hình". Mấy luật này sai thì sai ÂM THẦM: Id trùng làm một đội hình mất hút lúc nạp, nhân bản
    /// nông làm sửa bản sao đổi luôn bản gốc, xoá làm mấy tướng trỏ vào khoảng không.
    /// </summary>
    public class FormationLibraryEditTests
    {
        // ---------- tiện ích dựng dữ liệu ----------

        static FormationLibraryDto Lib(params string[] ids)
        {
            var lib = new FormationLibraryDto();
            foreach (var id in ids)
                lib.Formations.Add(new FormationDto
                {
                    Id = id,
                    Name = id,
                    Cells = { new FormationCellDto { X = 0f, Row = 0 } },
                });
            return lib;
        }

        static List<string> Ids(FormationLibraryDto lib) => lib.Formations.Select(f => f.Id).ToList();

        // ---------- 1. sinh Id ----------

        [Fact]
        public void Id_Chua_Dung_Tra_Luon_Goi_Y_Khi_Con_Trong()
        {
            Assert.Equal("muiten", FormationLibraryEdit.IdChuaDung(Lib("hangngang"), "muiten"));
        }

        [Fact]
        public void Id_Chua_Dung_KHONG_Bao_Gio_Dung_Id_San_Co()
        {
            var lib = Lib("muiten", "muiten_2", "muiten_3");
            Assert.Equal("muiten_4", FormationLibraryEdit.IdChuaDung(lib, "muiten"));
        }

        [Fact]
        public void Id_Chua_Dung_Voi_Goi_Y_DA_CO_Hau_To_So_Thi_Dem_Tiep()
        {
            // "muiten_2" đã có → "muiten_3", KHÔNG phải "muiten_2_2".
            var lib = Lib("muiten", "muiten_2");
            Assert.Equal("muiten_3", FormationLibraryEdit.IdChuaDung(lib, "muiten_2"));
        }

        [Fact]
        public void Id_Chua_Dung_Khong_Phan_Biet_Hoa_Thuong()
        {
            // FormationLibrary tra Id không phân biệt hoa thường — lọt "MuiTen" là hai đội hình
            // giẫm lên nhau lúc nạp, và một trong hai mất hút không một lời.
            Assert.Equal("muiten_2", FormationLibraryEdit.IdChuaDung(Lib("MuiTen"), "muiten"));
        }

        [Fact]
        public void Id_Chua_Dung_Goi_Y_Rong_Hay_Toan_Ky_Tu_Cam_Thi_Ve_Mac_Dinh()
        {
            var lib = Lib();
            Assert.Equal(FormationLibraryEdit.GoiYIdMacDinh, FormationLibraryEdit.IdChuaDung(lib, null));
            Assert.Equal(FormationLibraryEdit.GoiYIdMacDinh, FormationLibraryEdit.IdChuaDung(lib, "   "));
            Assert.Equal(FormationLibraryEdit.GoiYIdMacDinh, FormationLibraryEdit.IdChuaDung(lib, "()[]"));
        }

        [Fact]
        public void Id_Chua_Dung_Luon_Tra_Ve_Mot_Id_DAT_DUOC()
        {
            // Chốt nối hai luật: thứ IdChuaDung sinh ra phải lọt qua chính phép kiểm của DoiId,
            // nếu không thì "Thêm mới" đẻ ra đội hình mà "Đổi Id" từ chối.
            var lib = Lib("muiten");
            foreach (var goiY in new[] { "muiten", "mũi tên", "a.b", "x'y", null, "muiten_2" })
            {
                string moi = FormationLibraryEdit.IdChuaDung(lib, goiY);
                var them = FormationLibraryEdit.ThemMoi(lib, goiY);
                string loi;
                Assert.True(FormationLibraryEdit.IdDatDuoc(lib, them.Id, them.Id, out loi), loi);
                Assert.Equal(moi, them.Id);
            }
        }

        // ---------- 2. thêm mới ----------

        [Fact]
        public void Them_Moi_Cho_Ra_Doi_Hinh_CO_O_Va_Duoc_Them_Vao_Thu_Vien()
        {
            var lib = Lib("hangngang");
            var moi = FormationLibraryEdit.ThemMoi(lib, "doihinh");

            Assert.Equal(2, lib.Formations.Count);
            Assert.Same(moi, lib.Formations[1]);
            Assert.Equal("doihinh", moi.Id);
            // Rỗng thì bộ soát lỗi kêu LỖI ngay khi vừa bấm "Thêm mới" — xem test dưới.
            Assert.Equal(FormationLibraryEdit.SoOCuaDoiHinhMoi, moi.Cells.Count);
            Assert.Equal(new[] { -1f, 0f, 1f }, moi.Cells.Select(c => c.X).ToArray());
            Assert.All(moi.Cells, c => Assert.Equal(0, c.Row));
        }

        [Fact]
        public void Doi_Hinh_VUA_TAO_Phai_SACH_Voi_Bo_Soat_Loi()
        {
            // Đây mới là lý do thật của việc sinh sẵn 3 ô: người dùng bấm "Thêm mới" rồi bấm
            // "Soát lỗi" phải thấy SẠCH, chứ không phải một dòng đỏ cho thứ họ vừa tạo ra.
            var lib = Lib();
            FormationLibraryEdit.ThemMoi(lib, null);

            var input = new ValidationInput { Formations = JObject.Parse(FormationLoader.ToJson(lib)) };
            var issues = ConfigValidator.Validate(input);

            Assert.True(issues.Count == 0,
                "đội hình vừa tạo đã bị soát lỗi kêu: " + string.Join(" | ", issues.Select(i => i.Message)));
        }

        [Fact]
        public void Them_Moi_Hai_Lan_Lien_Khong_Ra_Hai_Id_Trung_Nhau()
        {
            var lib = Lib();
            var a = FormationLibraryEdit.ThemMoi(lib, null);
            var b = FormationLibraryEdit.ThemMoi(lib, null);
            var c = FormationLibraryEdit.ThemMoi(lib, null);

            Assert.Equal(3, new[] { a.Id, b.Id, c.Id }.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        }

        [Fact]
        public void Them_Moi_Khong_Co_Thu_Vien_Thi_Tra_Null_Chu_Khong_Nem()
        {
            Assert.Null(FormationLibraryEdit.ThemMoi(null, "x"));
        }

        // ---------- 3. nhân bản ----------

        [Fact]
        public void Nhan_Ban_Nam_Ngay_Sau_Ban_Goc_Va_Doi_Ca_Id_Lan_Name()
        {
            var lib = Lib("muiten", "hangngang");
            var ban = FormationLibraryEdit.NhanBan(lib, "muiten");

            Assert.Equal(new[] { "muiten", "muiten_2", "hangngang" }, Ids(lib).ToArray());
            Assert.Equal("muiten_2", ban.Id);
            Assert.Equal("muiten" + FormationLibraryEdit.HauToBanSao, ban.Name);
        }

        [Fact]
        public void Nhan_Ban_La_Ban_Sao_SAU_Sua_Ban_Moi_KHONG_Dung_Ban_Goc()
        {
            var lib = Lib();
            var goc = new FormationDto
            {
                Id = "goc", Name = "Gốc", Desc = "mô tả",
                FavouredTroops = new List<string> { "CungBinh" },
                Cells =
                {
                    new FormationCellDto { X = 1f, Y = 2f, Row = 1, Troop = "KyBinh" },
                    new FormationCellDto { X = -1f, Row = 0 },
                },
            };
            lib.Formations.Add(goc);

            var ban = FormationLibraryEdit.NhanBan(lib, "goc");

            // Danh sách ô là danh sách KHÁC…
            Assert.NotSame(goc.Cells, ban.Cells);
            ban.Cells.Add(new FormationCellDto { X = 9f });
            Assert.Equal(2, goc.Cells.Count);

            // …và TỪNG Ô cũng là đối tượng khác (chép nông thì đây mới là chỗ cắn).
            Assert.NotSame(goc.Cells[0], ban.Cells[0]);
            ban.Cells[0].X = 42f;
            ban.Cells[0].Troop = "MuuSi";
            Assert.Equal(1f, goc.Cells[0].X);
            Assert.Equal("KyBinh", goc.Cells[0].Troop);

            // Danh sách binh chủng ưa thích cũng vậy.
            Assert.NotSame(goc.FavouredTroops, ban.FavouredTroops);
            ban.FavouredTroops.Add("ChienXa");
            Assert.Single(goc.FavouredTroops);

            // Và ngược lại: sửa bản GỐC không đụng bản sao.
            goc.Desc = "đổi rồi";
            Assert.Equal("mô tả", ban.Desc);
        }

        [Fact]
        public void Nhan_Ban_Khong_Danh_Roi_Mot_Truong_Nao()
        {
            // Chống trôi: thêm trường vào FormationDto/FormationCellDto mà quên chép trong ChepSau
            // thì bản sao mất dữ liệu trong im lặng. Đỏ ngay ở đây.
            var o = new FormationCellDto
            {
                X = 1.25f, Y = -0.5f, EX = 0.75f, EY = -0.6f, Row = 3, Neo = true,
                Troop = "CungBinh", VisualId = "43", Scale = 1.4f,
                SpriteCols = 4, SpriteRows = 3, Weight = 2.5f,
            };
            var goc = new FormationDto
            {
                Id = "goc", Name = "Gốc", Desc = "mô tả",
                NormalAtkMult = 1.1, NormalDefMult = 1.2, TacticAtkMult = 1.3, TacticDefMult = 1.4,
                FavouredTroops = new List<string> { "CungBinh" },
                Cells = { o },
            };

            var truongO = typeof(FormationCellDto).GetFields();
            var truongDoiHinh = typeof(FormationDto).GetFields();
            var oMacDinh = new FormationCellDto();
            var doiHinhMacDinh = new FormationDto();
            foreach (var f in truongO)
                Assert.False(Equals(f.GetValue(o), f.GetValue(oMacDinh)),
                    $"dữ liệu thử để ô.'{f.Name}' ở mặc định — trường này KHÔNG thật sự được kiểm");
            foreach (var f in truongDoiHinh)
                Assert.False(Equals(f.GetValue(goc), f.GetValue(doiHinhMacDinh)),
                    $"dữ liệu thử để '{f.Name}' ở mặc định — trường này KHÔNG thật sự được kiểm");

            var ban = FormationLibraryEdit.ChepSau(goc);

            foreach (var f in truongO)
                Assert.True(Equals(f.GetValue(o), f.GetValue(ban.Cells[0])), $"ChepSau đánh rơi ô.'{f.Name}'");
            foreach (var f in truongDoiHinh)
            {
                // Hai trường DANH SÁCH so riêng ở dưới: bản sao SÂU cố ý dựng danh sách MỚI, nên
                // Equals (so tham chiếu) ở đây sẽ kêu oan đúng cái ta muốn có.
                if (f.Name == "Cells" || f.Name == "FavouredTroops") continue;
                Assert.True(Equals(f.GetValue(goc), f.GetValue(ban)), $"ChepSau đánh rơi '{f.Name}'");
            }
            Assert.Equal(goc.FavouredTroops, ban.FavouredTroops);
            Assert.NotSame(goc.FavouredTroops, ban.FavouredTroops);
            Assert.Equal(goc.Cells.Count, ban.Cells.Count);
        }

        [Fact]
        public void Nhan_Ban_Doi_Hinh_Khong_Co_That_Thi_Tra_Null_Va_Khong_Dong_Thu_Vien()
        {
            var lib = Lib("muiten");
            Assert.Null(FormationLibraryEdit.NhanBan(lib, "khongcothat"));
            Assert.Null(FormationLibraryEdit.NhanBan(lib, null));
            Assert.Single(lib.Formations);
        }

        // ---------- 4. xoá ----------

        [Fact]
        public void Xoa_Dung_Cai_Duoc_Chi_Va_Khong_Dung_Cai_Khac()
        {
            var lib = Lib("a", "b", "c");
            Assert.True(FormationLibraryEdit.Xoa(lib, "b"));
            Assert.Equal(new[] { "a", "c" }, Ids(lib).ToArray());
        }

        [Fact]
        public void Xoa_Id_Khong_Co_That_Thi_Tra_False_Va_Khong_Dong_Gi()
        {
            var lib = Lib("a", "b");
            Assert.False(FormationLibraryEdit.Xoa(lib, "z"));
            Assert.False(FormationLibraryEdit.Xoa(lib, ""));
            Assert.False(FormationLibraryEdit.Xoa(null, "a"));
            Assert.Equal(2, lib.Formations.Count);
        }

        [Fact]
        public void Xoa_Theo_Chi_So_Lay_Dung_Cai_Dang_Mo_Ke_Ca_Khi_File_Co_Id_Trung()
        {
            // File gõ tay có thể có hai Id trùng (bộ soát lỗi kêu, nhưng vẫn mở ra được). Lúc đó
            // xoá theo Id là xoá nhầm cái người dùng không hề chọn.
            var lib = Lib("trung", "trung", "khac");
            lib.Formations[1].Name = "cái thứ hai";

            Assert.True(FormationLibraryEdit.XoaTaiChiSo(lib, 1));

            Assert.Equal(new[] { "trung", "khac" }, Ids(lib).ToArray());
            Assert.Equal("trung", lib.Formations[0].Name);          // cái còn lại là cái ĐẦU
        }

        [Fact]
        public void Xoa_Theo_Chi_So_Ngoai_Khoang_Thi_Tu_Choi()
        {
            var lib = Lib("a");
            Assert.False(FormationLibraryEdit.XoaTaiChiSo(lib, -1));
            Assert.False(FormationLibraryEdit.XoaTaiChiSo(lib, 1));
            Assert.Single(lib.Formations);
        }

        // ---------- 5. đổi Id ----------

        [Fact]
        public void Doi_Id_Doi_That_Va_Khong_Keu_Gi()
        {
            var lib = Lib("cu", "khac");
            string loi;

            Assert.True(FormationLibraryEdit.DoiId(lib, "cu", "moi", out loi));

            Assert.Equal("", loi);
            Assert.Equal(new[] { "moi", "khac" }, Ids(lib).ToArray());
        }

        [Fact]
        public void Doi_Id_Thanh_CHINH_NO_Thi_Duoc_Chu_Khong_Bao_Trung_Voi_Minh()
        {
            var lib = Lib("muiten");
            string loi;

            Assert.True(FormationLibraryEdit.DoiId(lib, "muiten", "muiten", out loi));
            Assert.Equal("", loi);

            // Đổi hoa thường cũng là "chính nó" — phải đi lọt và phải ĐỔI THẬT.
            Assert.True(FormationLibraryEdit.DoiId(lib, "muiten", "MuiTen", out loi));
            Assert.Equal("MuiTen", lib.Formations[0].Id);
        }

        [Fact]
        public void Doi_Id_TU_CHOI_Khi_Trung_Id_Cua_Doi_Hinh_KHAC()
        {
            var lib = Lib("a", "b");
            string loi;

            Assert.False(FormationLibraryEdit.DoiId(lib, "a", "b", out loi));
            Assert.Contains("b", loi);
            Assert.Equal(new[] { "a", "b" }, Ids(lib).ToArray());     // không đổi gì cả

            // Kể cả khi chỉ khác hoa thường: thư viện tra Id không phân biệt hoa thường.
            Assert.False(FormationLibraryEdit.DoiId(lib, "a", "B", out loi));
            Assert.NotEqual("", loi);
        }

        [Fact]
        public void Doi_Id_TU_CHOI_Id_Rong()
        {
            var lib = Lib("a");
            string loi;

            Assert.False(FormationLibraryEdit.DoiId(lib, "a", "", out loi));
            Assert.NotEqual("", loi);
            Assert.False(FormationLibraryEdit.DoiId(lib, "a", "   ", out loi));
            Assert.False(FormationLibraryEdit.DoiId(lib, "a", null, out loi));
            Assert.Equal("a", lib.Formations[0].Id);
        }

        [Fact]
        public void Doi_Id_TU_CHOI_Ky_Tu_La_Va_Noi_RO_Ky_Tu_Nao()
        {
            var lib = Lib("a");
            string loi;

            Assert.False(FormationLibraryEdit.DoiId(lib, "a", "mui ten", out loi));
            Assert.Contains("khoảng trắng", loi);                     // không in ra một dấu ' ' vô hình

            foreach (char c in FormationLibraryEdit.KyTuCam)
                Assert.False(FormationLibraryEdit.DoiId(lib, "a", "mui" + c + "ten", out loi),
                    $"ký tự '{c}' lọt vào Id");

            Assert.Equal("a", lib.Formations[0].Id);
        }

        [Fact]
        public void Doi_Id_Cho_Phep_Chu_Co_Dau_Va_Tu_Cat_Khoang_Trang_Thua()
        {
            // Chữ có dấu KHÔNG bị cấm (dự án viết tiếng Việt), còn khoảng trắng thừa ở hai đầu thì
            // cắt lặng lẽ — nó vô hình, giữ lại là hai Id trông y hệt mà máy coi là khác nhau.
            var lib = Lib("a");
            string loi;

            Assert.True(FormationLibraryEdit.DoiId(lib, "a", "  mũitên  ", out loi), loi);
            Assert.Equal("mũitên", lib.Formations[0].Id);
        }

        [Fact]
        public void Doi_Id_TU_CHOI_Khi_Khong_Tim_Ra_Doi_Hinh_Nguon()
        {
            var lib = Lib("a");
            string loi;
            Assert.False(FormationLibraryEdit.DoiId(lib, "khongcothat", "moi", out loi));
            Assert.NotEqual("", loi);
        }

        [Fact]
        public void Id_Dat_Duoc_Chi_KIEM_Chu_Khong_Doi_Gi()
        {
            var lib = Lib("a", "b");
            string loi;
            Assert.True(FormationLibraryEdit.IdDatDuoc(lib, "a", "moi", out loi));
            Assert.Equal(new[] { "a", "b" }, Ids(lib).ToArray());
        }

        // ---------- 6. ai đang trỏ tới đội hình này ----------

        static JObject Roster() => JObject.Parse(@"{
            'Generals': [
              { 'Id': 'guanyu',  'FormationId': 'canhcung' },
              { 'Id': 'zhangfei', 'Rows': 4 },
              { 'Id': 'zhaoyun', 'FormationId': 'CANHCUNG',
                'Deputy': { 'Id': 'guanping', 'FormationId': 'muiten' } }
            ]}".Replace('\'', '"'));

        static JObject Stage() => JObject.Parse(@"{
            'Terrain': 'Plain',
            'Offense': [ { 'Id': 'guanyu', 'FormationId': 'canhcung' } ],
            'Defense': [ { 'Id': 'zhangjiao' } ]
            }".Replace('\'', '"'));

        static Dictionary<string, JObject> HaiFile()
            => new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase)
            {
                { "roster.json", Roster() },
                { "stage_khanhvang.json", Stage() },
            };

        [Fact]
        public void Tim_Noi_Dung_Bat_Duoc_Ca_Roster_Lan_Stage()
        {
            var noi = FormationLibraryEdit.TimNoiDungDoiHinh(HaiFile(), "canhcung");

            Assert.Equal(new[]
            {
                "roster.json:Generals[0](guanyu)",
                "roster.json:Generals[2](zhaoyun)",              // 'CANHCUNG' — không phân biệt hoa thường
                "stage_khanhvang.json:Offense[0](guanyu)",
            }, noi.ToArray());
        }

        [Fact]
        public void Tim_Noi_Dung_Chui_Xuong_Ca_Cho_Long_Sau()
        {
            // Phó tướng cũng khai FormationId được — bỏ sót nó là báo "không ai dùng" cho một đội
            // hình vẫn đang có người trỏ tới, rồi xoá mất.
            var noi = FormationLibraryEdit.TimNoiDungDoiHinh(HaiFile(), "muiten");
            Assert.Equal(new[] { "roster.json:Generals[2](zhaoyun).Deputy(guanping)" }, noi.ToArray());
        }

        [Fact]
        public void Tim_Noi_Dung_Doi_Hinh_Khong_Ai_Dung_Thi_Rong()
        {
            Assert.Empty(FormationLibraryEdit.TimNoiDungDoiHinh(HaiFile(), "hangngang"));
            Assert.Empty(FormationLibraryEdit.TimNoiDungDoiHinh(HaiFile(), ""));
            Assert.Empty(FormationLibraryEdit.TimNoiDungDoiHinh(null, "canhcung"));
        }

        [Fact]
        public void Tim_Noi_Dung_KHONG_Tinh_Chinh_Cho_Khai_Trong_Thu_Vien()
        {
            // formations.json khai "Id", không phải "FormationId" — bản thân định nghĩa KHÔNG được
            // tính là một chỗ tham chiếu, nếu không thì đội hình nào cũng "đang có 1 chỗ dùng".
            var lib = Lib("canhcung");
            var cacFile = new Dictionary<string, JObject>
            {
                { "formations.json", JObject.Parse(FormationLoader.ToJson(lib)) },
            };
            Assert.Empty(FormationLibraryEdit.TimNoiDungDoiHinh(cacFile, "canhcung"));
        }

        [Fact]
        public void Tim_Noi_Dung_Thu_Tu_ON_DINH_Giua_Cac_Lan_Goi()
        {
            // Danh sách này đi thẳng vào hộp thoại xác nhận; nhảy lung tung giữa hai lần bấm là
            // người dùng hết tin nó.
            var a = new Dictionary<string, JObject>
            {
                { "zz.json", Stage() }, { "aa.json", Stage() }, { "mm.json", Stage() },
            };
            var lan1 = FormationLibraryEdit.TimNoiDungDoiHinh(a, "canhcung");
            var lan2 = FormationLibraryEdit.TimNoiDungDoiHinh(a, "canhcung");

            Assert.Equal(lan1, lan2);
            Assert.Equal("aa.json:Offense[0](guanyu)", lan1[0]);
            Assert.Equal("zz.json:Offense[0](guanyu)", lan1[2]);
        }

        [Fact]
        public void Tim_Noi_Dung_Chay_Duoc_Tren_DU_LIEU_THAT()
        {
            // Lưới an toàn cuối: roster.json thật của dự án đang cho guanyu dùng "canhcung".
            List<string> hong;
            var cacFile = ConfigDocStore.DocMoiFileJson(ScenarioLoader.ResolveDataDir(), out hong);
            Assert.Empty(hong);
            Assert.True(cacFile.ContainsKey("roster.json"));

            var noi = FormationLibraryEdit.TimNoiDungDoiHinh(cacFile, "canhcung");
            Assert.Contains("roster.json:Generals[0](guanyu)", noi);
        }

        // ---------- 7. tóm tắt cho hộp thoại ----------

        [Fact]
        public void Tom_Tat_Ke_Vai_Cho_Dau_Roi_Dem_So_Cho_Con_Lai()
        {
            var noi = new List<string> { "mot", "hai", "ba", "bon" };

            string s = FormationLibraryEdit.TomTatNoiDung(noi, 2);

            Assert.Contains("mot", s);
            Assert.Contains("hai", s);
            Assert.DoesNotContain("ba", s);          // "ba" và "bon" bị cắt, chỉ còn con số
            Assert.DoesNotContain("bon", s);
            Assert.Contains("và 2 chỗ nữa", s);
        }

        [Fact]
        public void Tom_Tat_Vua_Du_Cho_Thi_KHONG_Noi_Them_Cau_Con_Nua()
        {
            string s = FormationLibraryEdit.TomTatNoiDung(new List<string> { "a", "b" }, 2);
            Assert.DoesNotContain("nữa", s);

            Assert.Equal("", FormationLibraryEdit.TomTatNoiDung(null, 3));
            Assert.Equal("", FormationLibraryEdit.TomTatNoiDung(new List<string>(), 3));
        }
    }
}
