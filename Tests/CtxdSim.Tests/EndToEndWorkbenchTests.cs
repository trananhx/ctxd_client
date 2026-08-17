using System.Collections.Generic;
using System.IO;
using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;
using Xunit.Abstractions;
using Ctxd.Config;
using Ctxd.Server;
using Ctxd.Battle.Sim;
using Ctxd.Battle.Sim.Net;

namespace Ctxd.Tests
{
    /// <summary>
    /// TỰ CHƠI THỬ TỪ ĐẦU ĐẾN CUỐI — bài kiểm chứng cả chuỗi.
    ///
    /// <para>Câu hỏi thật mà bài này trả lời KHÔNG phải "công cụ có chạy không", mà là
    /// <b>"thứ công cụ tạo ra có thật sự vào được trận đánh không"</b>. Đó là chỗ duy nhất mà mọi
    /// tầng phải khớp nhau CÙNG LÚC: bảng mô tả → mô hình sửa → bộ ghi file → bộ nạp → mô phỏng.
    /// Từng tầng đều có test riêng rồi; cái vỡ được là chỗ NỐI giữa chúng.</para>
    ///
    /// <para>Mọi thứ diễn ra trong thư mục TẠM. Không đụng một byte nào của Server/data.</para>
    /// </summary>
    public class EndToEndWorkbenchTests
    {
        private readonly ITestOutputHelper _out;
        public EndToEndWorkbenchTests(ITestOutputHelper o) { _out = o; }

        // ── Dựng sân chơi tạm ────────────────────────────────────────────────────

        static string ThuMucTam()
        {
            string d = Path.Combine(Path.GetTempPath(), "ctxd_e2e_" + System.Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(d);
            return d;
        }

        /// <summary>Tướng tối thiểu đủ để ra trận. Viết bằng JObject y như tab Tướng đang làm —
        /// KHÔNG qua DTO, để nếu bảng mô tả và DTO lệch nhau thì bài này cũng vấp.</summary>
        static JObject Tuong(string id, string ten, string binhChung, int quan, string doiHinhId = null)
        {
            var o = new JObject
            {
                ["Id"] = id,
                ["DisplayName"] = ten,
                ["Troop"] = binhChung,
                ["TroopCapacity"] = quan,
                ["NormalAtk"] = 600, ["NormalDef"] = 300,
                ["TacticAtk"] = 560, ["TacticDef"] = 280,
                ["Strategy"] = 80, ["Resilience"] = 0.1,
                ["Rows"] = 4,
            };
            if (doiHinhId != null) o["FormationId"] = doiHinhId;
            return o;
        }

        // ── BÀI CHÍNH ────────────────────────────────────────────────────────────

        [Fact]
        public void Tu_Tao_Doi_Hinh_Tuong_Man_Choi_Roi_DANH_MOT_TRAN_THAT()
        {
            string dir = ThuMucTam();
            try
            {
                // ═══ BƯỚC 1: tạo đội hình bằng ĐÚNG API mà nút "+ Thêm mới" gọi ═══
                var lib = new FormationLibraryDto();
                var dto = FormationLibraryEdit.ThemMoi(lib, "muitengiao");
                Assert.Equal("muitengiao", dto.Id);

                var mh = FormationEditModel.Open(dto);
                mh.SetName("Mũi Tên Giáo");
                mh.SetDesc("Ba hàng nhọn đầu — bài tự chơi thử dựng ra");

                // Xoá sạch ô mẫu rồi tự xếp, đúng như người dùng ngồi kéo.
                while (mh.Cells.Count > 0) { mh.Selected = 0; mh.RemoveSelected(); }

                // Hàng 0: mũi nhọn — ô giữa NHÔ VỀ PHÍA ĐỊCH (Y âm).
                mh.AddCell(0f, -1f, 0);
                mh.AddCell(-1f, 0f, 0);
                mh.AddCell(1f, 0f, 0);
                // Hàng 1: cung binh xoè hai bên.
                int cung = mh.AddCell(2f, 1f, 1);
                mh.Selected = cung;
                mh.SetCellText("Troop", "CungBinh");
                // Hàng 2: một ô nặng, chia binh gấp đôi.
                int nang = mh.AddCell(0f, 2f, 2);
                mh.Selected = nang;
                mh.SetCellText("Troop", "ChienXa");
                mh.SetCellNumber("Weight", 2f);

                // Soi gương để có cánh trái — đúng nút "Đối xứng ngang".
                mh.MirrorHorizontal();
                int soO = mh.Cells.Count;
                _out.WriteLine($"[1] Xếp xong đội hình: {soO} ô (sau khi soi gương)");
                Assert.True(soO >= 6, "soi gương phải sinh thêm ô ở nửa trái");

                // Bám lưới: mọi toạ độ phải là bội của 0.5.
                foreach (var o in mh.Cells)
                {
                    Assert.Equal(o.X, FormationEditModel.Snap(o.X), 4);
                    Assert.Equal(o.Y, FormationEditModel.Snap(o.Y), 4);
                }

                // ═══ BƯỚC 2: LƯU ra đĩa bằng đúng đường mà nút "Lưu" gọi ═══
                // Ghi bản vừa sửa đè lên đúng chỗ cũ trong thư viện.
                // (KHÔNG dùng DatLai: hàm đó viết riêng cho đường khôi phục sau khi Unity nạp lại
                //  mã và cố ý KHÔNG kiểm trùng Id — gọi nhầm ở đây là sinh ra hai mục cùng Id.)
                var daSua = mh.ToDto();
                int viTri = lib.Formations.FindIndex(f => f.Id == daSua.Id);
                Assert.True(viTri >= 0, "ThemMoi phải đã đưa đội hình vào thư viện");
                lib.Formations[viTri] = daSua;
                Assert.True(ConfigDocStore.WriteFormations(dir, lib, out var loiGhi), loiGhi);
                _out.WriteLine($"[2] Đã ghi formations.json ({new FileInfo(Path.Combine(dir, "formations.json")).Length} byte)");

                // ═══ BƯỚC 3: tạo TƯỚNG trỏ vào đội hình vừa xếp ═══
                var roster = new JObject
                {
                    ["Generals"] = new JArray
                    {
                        Tuong("luonhon", "Lữ Hồn", "KyBinh", 15000, "muitengiao"),
                        Tuong("thachvan", "Thạch Vân", "ThuongBinh", 12000),
                    }
                };
                Assert.True(ConfigDocStore.Write(dir, "roster.json", roster.ToString(), out var loiR), loiR);
                _out.WriteLine("[3] Đã tạo 2 tướng, tướng đầu dùng đội hình vừa xếp");

                // ═══ BƯỚC 4: dựng MÀN CHƠI + ĐỊA HÌNH ═══
                var kichBan = new JObject
                {
                    ["Terrain"] = "Mountain",           // địa hình: vùng núi
                    ["Seed"] = 20260817,
                    ["OffenseNation"] = "Thục",
                    ["DefenseNation"] = "Sơn Tặc",
                    ["Offense"] = new JArray { Tuong("luonhon", "Lữ Hồn", "KyBinh", 15000, "muitengiao") },
                    ["Defense"] = new JArray { Tuong("sontac", "Sơn Tặc Vương", "ThuongBinh", 13000) },
                };
                Assert.True(ConfigDocStore.Write(dir, "stage_e2e.json", kichBan.ToString(), out var loiK), loiK);

                var stages = new JObject
                {
                    ["Stages"] = new JArray
                    {
                        new JObject
                        {
                            ["Id"] = "stage_e2e", ["Name"] = "Ải Núi Thử Nghiệm",
                            ["Terrain"] = "Mountain", ["DefenseNation"] = "Sơn Tặc",
                            ["Desc"] = "Màn do bài tự chơi thử dựng ra.", ["EnemyCount"] = 1, ["Locked"] = false,
                        }
                    }
                };
                Assert.True(ConfigDocStore.Write(dir, "stages.json", stages.ToString(), out var loiS), loiS);
                _out.WriteLine("[4] Đã dựng màn 'stage_e2e' — địa hình Vùng Núi");

                // ═══ BƯỚC 5: SOÁT LỖI — mọi thứ vừa tạo phải SẠCH ═══
                var input = ConfigDocStore.LoadForValidation(dir, null, out var hong);
                Assert.Empty(hong);
                var loi = ConfigValidator.Validate(input);
                foreach (var i in loi) _out.WriteLine("    " + i);
                Assert.Empty(loi);
                _out.WriteLine("[5] Bộ soát lỗi: 0 phát hiện — dữ liệu tự tạo hợp lệ");

                // ═══ BƯỚC 6: NẠP LẠI TỪ ĐĨA rồi ĐÁNH MỘT TRẬN THẬT ═══
                var thuVien = FormationLoader.Load(dir);
                Assert.Equal(1, thuVien.Count);

                var kb = Wire.Deserialize<ScenarioDto>(File.ReadAllText(Path.Combine(dir, "stage_e2e.json")));
                var setup = kb.ToSetup(thuVien);
                Assert.Equal(Terrain.Mountain, setup.Terrain);

                var phien = new BattleSession(setup);
                var moDau = phien.Begin();
                Assert.NotEmpty(moDau);

                // Hình học đội hình PHẢI tới được trận đánh — đây là mắt xích hay đứt nhất.
                var quanCong = phien.Snapshot().Offense.Queue[0];
                Assert.Equal("muitengiao", quanCong.FormationId);
                Assert.All(quanCong.Formation, h => Assert.True(h.Free, "hàng dựng từ thư viện phải mang cờ Free"));
                var oGiua = quanCong.Formation[0].Groups.First(g => g.Ox == 0f);
                Assert.Equal(-1f, oGiua.Oy, 3);   // đúng ô mũi nhọn đã xếp ở bước 1
                _out.WriteLine($"[6] Vào trận: {quanCong.DisplayName} — {quanCong.Formation.Count} hàng, "
                             + $"ô mũi nhọn ở (0, {oGiua.Oy}) đúng như lúc xếp");

                // Đánh tới khi ngã ngũ.
                int hiep = 0;
                var theTran = new[] { Stance.TanCong, Stance.DotKich, Stance.PhongThu };
                while (phien.Snapshot().Outcome == BattleOutcome.Ongoing && hiep < 200)
                {
                    phien.Step(new TurnInput(theTran[hiep % 3], awaken: false, cast: hiep % 4 == 3));
                    hiep++;
                }

                var ketQua = phien.Snapshot().Outcome;
                _out.WriteLine($"[7] TRẬN KẾT THÚC sau {hiep} hiệp — kết quả: {ketQua}");
                Assert.NotEqual(BattleOutcome.Ongoing, ketQua);
            }
            finally { Directory.Delete(dir, true); }
        }

        /// <summary>Chống hồi quy cho đúng thứ dễ đứt nhất: tỉ trọng chia binh người dùng gõ trên
        /// công cụ phải ra đúng số quân trong trận, không bị làm tròn mất.</summary>
        [Fact]
        public void Ti_Trong_Go_Tren_Cong_Cu_Ra_Dung_So_Quan_Trong_Tran()
        {
            var lib = new FormationLibraryDto();
            var dto = FormationLibraryEdit.ThemMoi(lib, "chiabinh");
            var mh = FormationEditModel.Open(dto);
            while (mh.Cells.Count > 0) { mh.Selected = 0; mh.RemoveSelected(); }

            mh.AddCell(-1f, 0f, 0); mh.Selected = 0; mh.SetCellNumber("Weight", 3f);
            mh.AddCell(1f, 0f, 0);  mh.Selected = 1; mh.SetCellNumber("Weight", 1f);

            var spec = mh.ToDto().ToSpec(null);
            var hang = FormationBuilder.FromCells(spec, 8000, TroopType.KyBinh);

            Assert.Equal(6000, hang[0].Groups[0].MaxSoldiers);
            Assert.Equal(2000, hang[0].Groups[1].MaxSoldiers);
            Assert.Equal(8000, hang[0].Groups.Sum(g => g.MaxSoldiers));
        }

        /// <summary>Thế chiến xếp trên công cụ phải tới được trận đánh, và KHÔNG đụng thế chờ.</summary>
        [Fact]
        public void The_Chien_Xep_Tren_Cong_Cu_Toi_Duoc_Tran_Danh()
        {
            var lib = new FormationLibraryDto();
            var dto = FormationLibraryEdit.ThemMoi(lib, "cungthu");
            var mh = FormationEditModel.Open(dto);
            while (mh.Cells.Count > 0) { mh.Selected = 0; mh.RemoveSelected(); }

            int o = mh.AddCell(0f, 0f, 0);
            mh.Selected = o;
            mh.TheChien = true;                 // công tắc "Thế chiến" trên tab
            mh.MoveSelected(0f, -0.5f, snap: true);

            var c = mh.Cells[0];
            Assert.Equal(0f, c.Y, 4);           // thế chờ KHÔNG bị đụng
            Assert.Equal(-0.5f, c.EY.Value, 4); // thế chiến ghi đúng chỗ

            var hang = FormationBuilder.FromCells(mh.ToDto().ToSpec(null), 3000, TroopType.CungBinh);
            var back = Wire.Deserialize<RowSnapshot>(Wire.Serialize(new RowSnapshot
            {
                Free = hang[0].Free,
                Groups = { new GroupSnapshot { Ox = hang[0].Groups[0].Ox, Oy = hang[0].Groups[0].Oy,
                                               Ex = hang[0].Groups[0].Ex, Ey = hang[0].Groups[0].Ey } }
            }));
            Assert.True(back.Free);
            Assert.Equal(-0.5f, back.Groups[0].Ey.Value, 3);
        }
    }
}
