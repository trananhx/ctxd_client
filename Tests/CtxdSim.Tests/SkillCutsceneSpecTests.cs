using System.Collections.Generic;
using Ctxd.Battle.Sim;
using Xunit;

namespace Ctxd.Tests
{
    /// <summary>
    /// Cutscene chiến pháp (bám game gốc `stategyEffect.lua:532-607`): dải banner ngang giữa màn,
    /// nền chọn theo loại chiến pháp, chữ tên chiêu vẽ vào vùng đen. Phần QUYẾT ĐỊNH DỮ LIỆU nằm ở
    /// đây (thuần, không UnityEngine) để test được bằng dotnet; phần VẼ nằm ở Assets/Ctxd/UI.
    /// </summary>
    public class SkillCutsceneSpecTests
    {
        // ── Chọn nền banner ───────────────────────────────────────────────────────
        // Kho art chỉ có 6 nền: sprite/eff/Recruit/{1,3,5,7,9,11}.png — không được trả số nào khác.

        [Theory]
        [InlineData(TacticEffectKind.Damage)]
        [InlineData(TacticEffectKind.AoeDamage)]
        [InlineData(TacticEffectKind.Confusion)]
        [InlineData(TacticEffectKind.InstantTo1Hp)]
        [InlineData(TacticEffectKind.Pushback)]
        [InlineData(TacticEffectKind.Buff)]
        [InlineData(TacticEffectKind.Heal)]
        [InlineData(TacticEffectKind.Rule)]
        [InlineData(TacticEffectKind.Fire)]
        public void BannerIndex_luon_tra_ve_mot_nen_co_that_tren_dia(TacticEffectKind kind)
        {
            int n = SkillCutscene.BannerIndex(kind, awakened: false);
            Assert.Contains(n, new[] { 1, 3, 5, 7, 9, 11 });
        }

        [Fact]
        public void Chieu_giac_tinh_dung_nen_hoanh_trang_nhat()
        {
            // eff/Recruit/1 = tướng cưỡi ngựa, cánh dang, sét đánh — dành cho pha giác tỉnh.
            Assert.Equal(1, SkillCutscene.BannerIndex(TacticEffectKind.Damage, awakened: true));
            Assert.Equal(1, SkillCutscene.BannerIndex(TacticEffectKind.Fire, awakened: true));
        }

        [Fact]
        public void Hoa_cong_dung_nen_chay_thuyen_Xich_Bich()
        {
            // eff/Recruit/11 = biển lửa + thuyền chiến.
            Assert.Equal(11, SkillCutscene.BannerIndex(TacticEffectKind.Fire, awakened: false));
        }

        [Fact]
        public void Danh_don_va_danh_dien_rong_dung_hai_nen_khac_nhau()
        {
            int single = SkillCutscene.BannerIndex(TacticEffectKind.Damage, awakened: false);
            int aoe = SkillCutscene.BannerIndex(TacticEffectKind.AoeDamage, awakened: false);
            Assert.NotEqual(single, aoe);
        }

        // ── Chuẩn hoá tên để tra ảnh thư pháp ─────────────────────────────────────

        [Fact]
        public void Chuan_hoa_bo_dau_va_khoang_trang()
        {
            Assert.Equal("longthuongngaothe", SkillCutscene.NormalizeName("Long Thương Ngạo Thế"));
            Assert.Equal("hoake", SkillCutscene.NormalizeName("  hỏa   kế  "));
            Assert.Equal("dattroirungchuyen", SkillCutscene.NormalizeName("Đất Trời Rung Chuyển"));
        }

        [Fact]
        public void Chuan_hoa_chuoi_rong_khong_no()
        {
            Assert.Equal("", SkillCutscene.NormalizeName(null));
            Assert.Equal("", SkillCutscene.NormalizeName("   "));
        }

        // ── Tra ảnh thư pháp theo TÊN chiến pháp ──────────────────────────────────
        // Thứ tự id ảnh KHÔNG khớp bảng tactic gốc (đã xác minh trong .wiki) → tra theo TÊN.

        [Fact]
        public void Tra_duoc_anh_thu_phap_theo_ten_chien_phap()
        {
            Assert.Equal("warSkillName/1008", SkillCutscene.SkillNameArtKey("Hỏa Kế"));
        }

        [Fact]
        public void Tra_anh_khong_phan_biet_dau_va_hoa_thuong()
        {
            Assert.Equal("warSkillName/1008", SkillCutscene.SkillNameArtKey("hoa ke"));
            Assert.Equal("warSkillName/1008", SkillCutscene.SkillNameArtKey("HỎA KẾ"));
        }

        [Theory]
        // Hai chiêu CÓ THẬT trong roster server (ScenarioLoader / Server/data/*.json) đã tìm được ảnh
        // thư pháp khớp — xác minh bằng mắt trên ảnh gốc, không phải suy đoán.
        [InlineData("Võ Thần Phụ Thể", "warSkillName/32")]
        [InlineData("Hỏa Thiêu Liên Doanh", "warSkillName/34")]
        public void Chien_phap_trong_roster_co_anh_thu_phap_that(string tacticName, string expectedKey)
        {
            Assert.Equal(expectedKey, SkillCutscene.SkillNameArtKey(tacticName));
        }

        [Fact]
        public void Khong_co_hai_ten_khac_nhau_tro_cung_mot_anh()
        {
            // Ảnh trùng nội dung (vd 10 và 22 cùng "Thương Lâm Tiễn Vũ") chỉ được giữ MỘT — nếu không,
            // hai chiêu khác nhau sẽ hiện cùng một bức thư pháp.
            var seen = new Dictionary<string, string>();
            foreach (var name in SkillCutscene.KnownSkillNames)
            {
                var key = SkillCutscene.SkillNameArtKey(name);
                Assert.False(seen.ContainsKey(key), $"'{name}' và '{seen.GetValueOrDefault(key)}' cùng trỏ {key}");
                seen[key] = name;
            }
        }

        [Fact]
        public void Ten_chien_phap_khong_co_anh_thi_tra_null_de_client_roi_ve_chu_thuong()
        {
            Assert.Null(SkillCutscene.SkillNameArtKey("Chiêu Không Tồn Tại Trong Kho"));
            Assert.Null(SkillCutscene.SkillNameArtKey(null));
        }
    }
}
