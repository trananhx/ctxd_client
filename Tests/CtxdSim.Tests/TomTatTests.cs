using System.Linq;
using Newtonsoft.Json.Linq;
using Xunit;
using Ctxd.Config;

namespace Ctxd.Tests
{
    /// <summary>
    /// Câu tóm tắt tiếng Việt của một bước rule. Đây là LOGIC chứ không phải chuyện vẽ: nó biết
    /// trường nào chỉ có nghĩa khi trường khác mang giá trị nào, và biết mặc định của từng chỗ.
    /// <para>Một câu tóm tắt SAI còn tệ hơn không có câu nào — người dùng tin nó rồi khai ngược ý mình.</para>
    /// </summary>
    public class TomTatTests
    {
        static FieldSpec Truong(string ten) => ConfigSchema.Get("rulestep").Field(ten);

        // ---------- CANARY: bảng chữ khai tay phải phủ đủ bảng mô tả ----------

        /// <summary>
        /// Bảng cụm từ ngắn khai TAY (bảng mô tả giải thích mỗi giá trị bằng cả đoạn văn — đúng việc
        /// của nó, nhưng khối gập chỉ có một dòng). Khai tay thì phải có canary.
        /// <para>Thiếu canary: thêm một giá trị vào <c>TargetScope</c> là câu tóm tắt lặng lẽ in ra
        /// tên enum trần kèm "(?)" — đúng loại trôi đã cắn dự án một lần ở
        /// <c>TacticEffectKind.Fire</c>.</para>
        /// </summary>
        [Fact]
        public void Bang_Chu_Ngan_PHU_DU_Bang_Mo_Ta()
        {
            foreach (var bang in TomTat.CacBang())
            {
                var f = Truong(bang.Key);
                Assert.True(f != null, $"bảng mô tả 'rulestep' không còn trường '{bang.Key}'");
                Assert.NotNull(f.Allowed);

                foreach (var v in f.Allowed)
                {
                    Assert.True(bang.Value.Contains(v, System.StringComparer.OrdinalIgnoreCase),
                        $"giá trị '{v}' của {bang.Key} chưa có cụm từ tiếng Việt trong TomTat — "
                        + "câu tóm tắt sẽ in ra tên enum trần kèm '(?)'.");
                    Assert.DoesNotContain("(?)", TomTat.Chu(bang.Key, v));
                }

                // Và ngược lại: khai thừa một giá trị KHÔNG có trong bảng mô tả cũng là lệch — nó
                // nghĩa là ai đó vừa bỏ một giá trị khỏi enum mà quên dọn ở đây.
                foreach (var k in bang.Value)
                    Assert.True(f.Allowed.Contains(k, System.StringComparer.OrdinalIgnoreCase),
                        $"TomTat còn giữ giá trị '{k}' mà bảng mô tả {bang.Key} không còn nữa.");
            }
        }

        /// <summary>Mặc định nhắc lại trong <see cref="TomTat"/> phải khớp bảng mô tả — không thì
        /// bước rule để trống được tóm tắt bằng một hành vi KHÁC hẳn thứ server làm.</summary>
        [Fact]
        public void Mac_Dinh_Nhac_Lai_Phai_Khop_Bang_Mo_Ta()
        {
            Assert.Equal(TomTat.ScopeMacDinh, Truong("Scope").Default);
            Assert.Equal(TomTat.RowsMacDinh, Truong("Rows").Default);
            Assert.Equal(TomTat.ConditionMacDinh, Truong("Condition").Default);
            Assert.Equal(TomTat.ActionMacDinh, Truong("Action").Default);
            Assert.Equal(TomTat.DistMacDinh, Truong("Dist").Default);
        }

        [Fact]
        public void Gia_Tri_La_KHONG_Duoc_Gia_Vo_Hieu()
        {
            Assert.Equal("EnemyActiv (?)", TomTat.Chu("Scope", "EnemyActiv"));
            Assert.Equal("", TomTat.Chu("Scope", ""));
            Assert.Equal("gì đó", TomTat.Chu("BangKhongCo", "gì đó"));
        }

        // ---------- câu tóm tắt ----------

        /// <summary>Bước rule THẬT, chép từ tướng "machao" trong roster.json.</summary>
        [Fact]
        public void Buoc_Rule_That_Trong_Roster()
        {
            var b = JObject.Parse("{ \"Scope\": \"EnemyAll\", \"Rows\": \"AllRows\", "
                                + "\"TroopFilter\": [\"CungBinh\"], \"Action\": \"Damage\", \"PowerScale\": 1.8 }");
            Assert.Equal("Nhắm mọi tướng địch còn sống · tất cả các hàng · chỉ CungBinh "
                       + "→ luôn chạy → gây sát thương ×1.8, chia đều theo quân số",
                         TomTat.BuocRule(b));
        }

        /// <summary>Bước trống rỗng vẫn phải ra một câu ĐÚNG — đó là câu người dùng nhìn thấy ngay
        /// sau khi bấm "+ Thêm bước rule", và nó phải nói đúng thứ server sẽ làm.</summary>
        [Fact]
        public void Buoc_Trong_Rong_Duoc_Tom_Tat_Theo_Mac_Dinh()
        {
            Assert.Equal("Nhắm tướng địch đang ra trận · hàng đầu → luôn chạy "
                       + "→ gây sát thương ×1, chia đều theo quân số",
                         TomTat.BuocRule(new JObject()));
            Assert.Equal("", TomTat.BuocRule(null));
        }

        /// <summary><c>RowCount</c> chỉ có nghĩa khi <c>Rows = FrontNRows</c>, <c>RowIndex</c> chỉ có
        /// nghĩa khi <c>Rows = RowIndex</c>. In cả thứ đang bị bỏ qua là dạy người đọc tin vào một
        /// con số không ai dùng tới.</summary>
        [Fact]
        public void Chi_Nhac_Con_So_Dang_THAT_SU_Co_Tac_Dung()
        {
            var n_hang = JObject.Parse("{ \"Rows\": \"FrontNRows\", \"RowCount\": 3, \"RowIndex\": 7 }");
            Assert.Contains("3 hàng đầu", TomTat.BuocRule(n_hang));
            Assert.DoesNotContain("7", TomTat.BuocRule(n_hang));

            var mot_hang = JObject.Parse("{ \"Rows\": \"RowIndex\", \"RowIndex\": 2, \"RowCount\": 9 }");
            Assert.Contains("riêng hàng số 2", TomTat.BuocRule(mot_hang));
            Assert.DoesNotContain("9", TomTat.BuocRule(mot_hang));
        }

        [Fact]
        public void Dieu_Kien_Lay_Dung_Truong_Di_Kem()
        {
            Assert.Contains("chỉ khi mục tiêu còn dưới 30% quân",
                TomTat.BuocRule(JObject.Parse("{ \"Condition\": \"TargetHpBelowPct\", \"CondValue\": 0.3 }")));

            Assert.Contains("chỉ khi địa hình là Water",
                TomTat.BuocRule(JObject.Parse("{ \"Condition\": \"TerrainIs\", \"CondTerrain\": \"Water\", \"CondValue\": 0.9 }")));

            Assert.Contains("chỉ khi trong mục tiêu có ChienXa",
                TomTat.BuocRule(JObject.Parse("{ \"Condition\": \"TargetTroopPresent\", \"CondTroop\": \"ChienXa\" }")));

            Assert.Contains("ăn may 25% số lần",
                TomTat.BuocRule(JObject.Parse("{ \"Condition\": \"Chance\", \"CondValue\": 0.25 }")));

            // Điều kiện không cần con số thì đừng bịa ra con số.
            Assert.Contains("chỉ khi mình đang đầy sĩ khí",
                TomTat.BuocRule(JObject.Parse("{ \"Condition\": \"ActorMoraleFull\", \"CondValue\": 0.5 }")));
        }

        [Fact]
        public void Hanh_Dong_Lay_Dung_Truong_Di_Kem()
        {
            Assert.Contains("xoá sổ nhóm ngay lập tức",
                TomTat.BuocRule(JObject.Parse("{ \"Action\": \"InstantKill\" }")));
            Assert.Contains("ép quân còn lại về 1%",
                TomTat.BuocRule(JObject.Parse("{ \"Action\": \"SetToHpPct\", \"HpPct\": 0.01 }")));
            Assert.Contains("gây hỗn loạn 2 hiệp",
                TomTat.BuocRule(JObject.Parse("{ \"Action\": \"Confuse\", \"ConfuseTurns\": 2 }")));
            Assert.Contains("thổi bay 800 quân",
                TomTat.BuocRule(JObject.Parse("{ \"Action\": \"Pushback\", \"PushbackTroops\": 800 }")));
            Assert.Contains("hồi quân ×1.5",
                TomTat.BuocRule(JObject.Parse("{ \"Action\": \"Heal\", \"HealScale\": 1.5 }")));
        }

        /// <summary>Cách RẢI chỉ có nghĩa khi đòn thật sự chia ra nhiều nhóm — nói kèm ở đòn hồi quân
        /// hay xoá sổ là nói thừa, mà nói thừa nhiều lần thì người ta thôi đọc.</summary>
        [Fact]
        public void Cach_Rai_Chi_Noi_Kem_Don_Chia_Ra_Nhieu_Nhom()
        {
            Assert.Contains("dồn hết vào nhóm đầu",
                TomTat.BuocRule(JObject.Parse("{ \"Action\": \"Damage\", \"Dist\": \"FocusFrontFirst\" }")));
            Assert.Contains("chia đều theo quân số",
                TomTat.BuocRule(JObject.Parse("{ \"Action\": \"Pushback\", \"PushbackTroops\": 100 }")));

            Assert.DoesNotContain("chia đều",
                TomTat.BuocRule(JObject.Parse("{ \"Action\": \"Heal\", \"Dist\": \"EvenByHp\" }")));
            Assert.DoesNotContain("chia đều",
                TomTat.BuocRule(JObject.Parse("{ \"Action\": \"InstantKill\" }")));
        }

        /// <summary>Bảng mô tả nói rõ: hệ số ≤ 0 bị server coi như không khai và tự về 1.0. Câu tóm
        /// tắt phải nói thứ server LÀM, không phải thứ file GHI — không thì người dùng gõ 0 để tắt
        /// sát thương một bước, đọc tóm tắt thấy "×0", và tin là mình vừa tắt được.</summary>
        [Fact]
        public void He_So_Am_Hoac_Khong_Tu_Ve_Mot()
        {
            Assert.Contains("×1,",
                TomTat.BuocRule(JObject.Parse("{ \"Action\": \"Damage\", \"PowerScale\": 0 }")));
            Assert.Contains("×1,",
                TomTat.BuocRule(JObject.Parse("{ \"Action\": \"Damage\", \"PowerScale\": -3 }")));
        }

        [Fact]
        public void Toi_Da_Nhom_Chi_Noi_Khi_That_Su_Co_Gioi_Han()
        {
            Assert.Contains("tối đa 1 nhóm", TomTat.BuocRule(JObject.Parse("{ \"MaxGroups\": 1 }")));
            Assert.DoesNotContain("tối đa", TomTat.BuocRule(JObject.Parse("{ \"MaxGroups\": 0 }")));
        }

        // ---------- dòng tóm tắt chung ----------

        [Fact]
        public void Dong_Tom_Tat_Cua_Tuong_Va_Chien_Phap()
        {
            Assert.Equal("Quan Vũ  ·  guanyu",
                TomTat.Dong(ConfigSchema.Get("general"),
                            JObject.Parse("{ \"Id\": \"guanyu\", \"DisplayName\": \"Quan Vũ\" }")));

            Assert.Equal("Võ Thần Phụ Thể  ·  wushen",
                TomTat.Dong(ConfigSchema.Get("tactic"),
                            JObject.Parse("{ \"Id\": \"wushen\", \"Name\": \"Võ Thần Phụ Thể\" }")));

            // Không có tên hiển thị thì chỉ còn Id; không có gì thì trả rỗng chứ đừng vẽ dấu gạch.
            Assert.Equal("volley", TomTat.Dong(ConfigSchema.Get("tactic"), JObject.Parse("{ \"Id\": \"volley\" }")));
            Assert.Equal("", TomTat.Dong(ConfigSchema.Get("tactic"), new JObject()));
            Assert.Equal("", TomTat.Dong(null, null));
        }

        /// <summary>Bảng mô tả gọi bước rule là "rulestep", nên <see cref="TomTat.Dong"/> phải rẽ
        /// sang câu đầy đủ chứ không đi tìm <c>DisplayName</c> (bước rule không có trường đó).</summary>
        [Fact]
        public void Dong_Cua_Buoc_Rule_La_Ca_Cau()
        {
            string s = TomTat.Dong(ConfigSchema.Get("rulestep"),
                                   JObject.Parse("{ \"Action\": \"InstantKill\" }"));
            Assert.StartsWith("Nhắm ", s);
            Assert.Contains("xoá sổ nhóm ngay lập tức", s);
        }

        [Fact]
        public void Doi_Ti_Le_Ra_Phan_Tram_Cho_Nguoi_Doc()
        {
            Assert.Equal("30%", TomTat.PhanTram(0.3d));
            Assert.Equal("1%", TomTat.PhanTram(0.01d));
            Assert.Equal("0%", TomTat.PhanTram(0d));
            Assert.Equal("1.8", TomTat.SoGon(1.8d));
            Assert.Equal("2", TomTat.SoGon(2.0d));
        }
    }
}
